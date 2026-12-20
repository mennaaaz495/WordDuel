"""Offline classroom heuristics. Token spans refer to the original submission."""
import json
import re
from collections import defaultdict
from functools import lru_cache
from pathlib import Path
from typing import Protocol

DATA = Path(__file__).resolve().parents[2] / "Resources" / "Language"
RULES = json.loads((DATA / "grammar.json").read_text())
TOKEN = re.compile("[A-Za-z]+(?:['’][A-Za-z]+)*")
SENTENCE = re.compile(r"[^.!?]+[.!?]*")
VERBS = {}
BASES = {}
WRONG = {}
for row in RULES["verbs"]:
    base, past, part, third, ing = forms = row.split()
    BASES[base] = forms
    for word in forms:
        VERBS.setdefault(word, forms)
    if past != base+"ed" and not past.endswith("ed"):
        WRONG[base+"ed"] = past
VERBS.update(BASES)
for word in ("am","are","were"):
    VERBS[word] = BASES["be"]

class ISpellChecker(Protocol):
    def check(self, word: str) -> bool: ...
    def suggest(self, word: str) -> list: ...

class IGrammarChecker(Protocol):
    def inspect(self, text: str, kind: str) -> list: ...

def distance(a, b):
    """Unrestricted Damerau-Levenshtein distance, including adjacent swaps."""
    n,m=len(a),len(b)
    inf=n+m
    d=[[0]*(m+2) for _ in range(n+2)]
    for i in range(n+1): d[i+1][0]=inf;d[i+1][1]=i
    for j in range(m+1): d[0][j+1]=inf;d[1][j+1]=j
    last={}
    for i,x in enumerate(a,1):
        match=0
        for j,y in enumerate(b,1):
            row,col=last.get(y,0),match
            if x==y:match=j
            d[i+1][j+1]=min(d[i][j]+(x!=y),d[i+1][j]+1,d[i][j+1]+1,
                              d[row][col]+i-row+j-col-1)
        last[x]=i
    return d[n+1][m+1]

class Dictionary:
    def __init__(self):
        self.words=set((DATA/"words.txt").read_text().split())
        self.common=set((Path(__file__).parent/"english.txt").read_text().split())
        self.words.update(self.common)
        self.lengths=defaultdict(list)
        for w in sorted(self.words):self.lengths[len(w)].append(w)
    def check(self,word):
        return word.lower().replace("’","'") in self.words
    @lru_cache(maxsize=2048)
    def suggest(self,word):
        word=word.lower()
        rank=lambda w:(w not in self.common,w)
        splits=[(word[:i],word[i:]) for i in range(len(word)+1)] if len(word)<=40 else []
        one=set()
        for a,b in splits:
            if b:one.add(a+b[1:])
            if len(b)>1:one.add(a+b[1]+b[0]+b[2:])
            for c in "abcdefghijklmnopqrstuvwxyz":
                one.add(a+c+b)
                if b:one.add(a+c+b[1:])
        nearest=sorted((one & self.words)-{word},key=rank)
        if len(nearest)>=3:return nearest[:3]
        best=[(1,*rank(w)) for w in nearest]
        chars=set(word)
        for size in sorted(range(max(1,len(word)-2),len(word)+3),key=lambda s:abs(s-len(word))):
            for w in self.lengths.get(size,()):
                if w in one or w==word:continue
                if len(best)==3 and max(len(chars-set(w)),len(set(w)-chars),abs(len(word)-size))>best[-1][0]:continue
                candidate=(distance(word,w),*rank(w))
                if len(best)<3 or candidate<best[-1]:
                    best=sorted(best+[candidate])[:3]
        return [item[2] for item in best]

def vowel_sound(word):
    if word.startswith(("hour","honest","honor","heir")):return True
    if word.startswith(("uni","use","user","euro","one","once")):return False
    return word[0] in "aeiou"

def tense(word):
    forms=VERBS.get(word)
    if word in ("will","shall"):return "future"
    if not forms:return ""
    if word in ("was","were") or word==forms[1] and word!=forms[0]:return "past"
    if word in (forms[0],forms[3],"am","are"):return "present"
    return ""

class RuleBasedGrammarChecker:
    def __init__(self,spelling):self.spelling=spelling
    def inspect(self,text,kind):
        issues=[]
        def add(a,b,typ,hint,suggestion="",soft=False,choices=None):
            word=text[a:b]
            if word[:1].isupper() and suggestion:suggestion=suggestion[:1].upper()+suggestion[1:]
            if any(i["start"]==a and i["end"]==b and i["type"]==typ for i in issues):return
            issues.append(dict(start=a,end=b,word=word,type=typ,hint=hint,suggestion=suggestion,soft=soft,choices=choices or []))
        for m in TOKEN.finditer(text):
            w=m[0].lower()
            if w in WRONG:
                add(*m.span(),"tense","This verb has a special past form.",WRONG[w])
            elif not self.spelling.check(w):
                choices=self.spelling.suggest(w)
                add(*m.span(),"spelling","Check this spelling. Try a nearby word.",choices[0] if choices else "",choices=choices)
        if kind in ("words","practice"):return issues
        previous=""
        for s in SENTENCE.finditer(text):
            sentence=s[0];tokens=list(TOKEN.finditer(sentence))
            if not tokens:continue
            offset=s.start()
            def mark(m,g,typ,hint,fix="",soft=False):
                add(offset+m.start(g),offset+m.end(g),typ,hint,fix,soft)
            if not tokens[0][0][0].isupper():mark(tokens[0],0,"capitalization","Start your sentence with a capital.",tokens[0][0].capitalize())
            last=sentence.rstrip()
            if last[-1] not in ".!?":
                i=offset+len(last)-1;add(i,i+1,"punctuation","Finish the sentence with a punctuation mark.",text[i]+".")
            order=re.match(r"^\s*(?:(?:the|my|your|a|an) [a-z]+|he|she|it|they|we|you|i)\s+((?:very )?(?:happy|sad|hungry|sleepy|tired|angry|small|big|cold|hot|kind|quiet|ready|excited|blue|red|green))\s+(is|are|am|was|were)\s*[.!?]*$",sentence,re.I)
            if order:
                adj,verb=order.groups()
                add(offset+order.start(1),offset+order.end(2),"word order",
                    f"Put '{verb}' before '{adj}' to describe the subject.",verb+" "+adj)
            missing=re.match(r"^\s*(?:the|my|your|a|an) (?:cat|dog|bird|boy|girl|book|owl|rabbit|fox|child) ((?:very )?(?:happy|sad|hungry|sleepy|tired|angry|small|big|cold|hot|kind|quiet|ready|excited|blue|red|green))\s*[.!?]*$",sentence,re.I)
            if missing:mark(missing,1,"incomplete","Add 'is' to link the subject to its description.","is "+missing[1])
            if re.match(r"^\s*(?:the|my|a) (?:book|pen|desk|lamp|chair) (?:eats|drinks|sleeps|laughs|sings|runs)\b",sentence,re.I):
                mark(tokens[0],0,"meaning","Can this object do that? If this is a fantasy story, keep it.","",True)
            for r in RULES["rules"]:
                for m in re.finditer(r["pattern"],sentence,re.I):
                    w=m[1].lower();mode=r["form"];f=VERBS.get(w);fix=w
                    if mode=="repeat":
                        add(offset+m.start(),offset+m.end(),r["type"],r["hint"],m[1]);continue
                    if mode=="article":fix="an" if vowel_sound(m[2].lower()) else "a"
                    elif mode.startswith("="):fix=mode[1:]
                    elif f:
                        if mode=="base":fix=f[0]
                        elif w in (f[0],f[3],"am","are") and (w!=f[1] or w=="be"):
                            fix=f[3] if mode=="third" else ("am" if mode=="first" else "are") if f[0]=="be" else f[0]
                    if w!=fix:mark(m,1,r["type"],r["hint"],fix)
            marker=next((k for k in ("past","future","present") if re.search(RULES[k],sentence,re.I)),"")
            subjects=list(re.finditer(RULES["subject"],sentence,re.I))
            first="";first_subject=None
            for m in subjects:
                word=m[2].lower();form=VERBS.get(word);actual=tense(word)
                if not actual:continue
                wanted=marker or first
                if wanted and actual!=wanted:
                    if form and not (wanted=="past" and form[1]==word):
                        third=m[1].lower() not in ("i","we","you","they")
                        fix=form[1] if wanted=="past" else "will "+form[0] if wanted=="future" else form[3] if third else form[0]
                        if form[0]=="be" and wanted!="future":
                            fix=("were" if m[1].lower() in ("we","you","they") else "was") if wanted=="past" else ("is" if third else "am" if m[1].lower()=="i" else "are")
                        mark(m,2,"tense","Match the time word." if marker else "Keep these actions in the same tense.",fix)
                    elif actual=="future":mark(m,2,"tense","Check whether this action belongs in the future.")
                if not first:first=actual;first_subject=m
            if kind=="story" and previous and first and first!=previous and not marker:
                mark(first_subject,2,"tense","Time changed here. Add a time word if you meant to switch.",soft=True)
            if first:previous=first
        return sorted(issues,key=lambda i:(i["start"],i["end"]))

SPELL=Dictionary()
GRAMMAR=RuleBasedGrammarChecker(SPELL)
