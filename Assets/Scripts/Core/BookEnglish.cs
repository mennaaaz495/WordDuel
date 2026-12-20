using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

[Serializable] public sealed class LanguageIssue {
    public int start,end;
    public string word,type,hint,suggestion;
    public string[] choices;
    public bool soft;
}

// A classroom rubric for common English patterns. It cannot parse arbitrary clauses or infer meaning.
public sealed class BookEnglish : ISpellChecker,IGrammarChecker
{
    [Serializable] class Rule {public string pattern,form,hint,type;}
    [Serializable] class Rules {public string[] verbs;public Rule[] rules;public string past,future,present,subject;}
    readonly Rules data;
    readonly HashSet<string> words,common;
    readonly ILookup<int,string> lengths;
    readonly Dictionary<string,string[]> verbs=new Dictionary<string,string[]>(),cache=new Dictionary<string,string[]>();
    readonly Dictionary<string,string> irregularErrors=new Dictionary<string,string>();
    static BookEnglish shared;
    public static BookEnglish Load(){
        if(shared==null)shared=new BookEnglish(Resources.Load<TextAsset>("Language/words").text,
            Resources.Load<TextAsset>("DuelEnglish").text,Resources.Load<TextAsset>("Language/grammar").text);
        return shared;
    }
    public BookEnglish(string dictionary,string familiar,string grammar){
        common=new HashSet<string>(Regex.Split(familiar,@"\s+").Where(w=>w.Length>0));
        words=new HashSet<string>(Regex.Split(dictionary,@"\s+").Where(w=>w.Length>0));words.UnionWith(common);
        lengths=words.ToLookup(w=>w.Length);data=JsonUtility.FromJson<Rules>(grammar);
        var roots=new Dictionary<string,string[]>();
        foreach(string row in data.verbs){
            var f=row.Split(' ');roots[f[0]]=f;
            foreach(var w in f)if(!verbs.ContainsKey(w))verbs[w]=f;
            if(!f[1].EndsWith("ed"))irregularErrors[f[0]+"ed"]=f[1];
        }
        foreach(var item in roots)verbs[item.Key]=item.Value;
        foreach(string w in new[]{"am","are","were"})verbs[w]=verbs["be"];
    }
    public bool Check(string word)=>words.Contains(word.ToLowerInvariant().Replace('’','\''));
    // All candidates come from the same dictionary used at submission.
    public bool CanFormWord(IEnumerable<string> letters,int minimum,IEnumerable<string> excluded)=>
        Discover(letters,minimum,excluded,false)!=null;

    static readonly string[] Themes={"book","read","page","pen","ink","owl","lamp","desk","map","key","cat","dog","sun","bat","hat","bed","red","run","sit","cup","box","bag","rat","fox","fish","egg","ant","log","net","top","bus","car","star","moon","tree","bird","rain","ring","door","chair","paper","story"};
    public string Discover(IEnumerable<string> letters,int minimum,IEnumerable<string> excluded,bool advanced){
        string tiles=string.Concat(letters).ToLowerInvariant();
        if(tiles.Length<minimum)return null;
        var used=new HashSet<string>(excluded,StringComparer.OrdinalIgnoreCase);
        int[] counts=new int[26];
        foreach(char c in tiles)if(c>='a' && c<='z')counts[c-'a']++;
        bool Fits(string w){
            if(w.Length<minimum || w.Length>tiles.Length || used.Contains(w))return false;
            for(int i=0;i<w.Length;i++){
                int index=w[i]-'a';
                if(index<0 || index>=26 || counts[index]==0)return false;
                int need=1;
                for(int j=0;j<i;j++)if(w[j]==w[i])need++;
                if(need>counts[index])return false;
            }
            return true;
        }
        foreach(string w in Themes)if(words.Contains(w) && Fits(w))return w;
        int max=Math.Min(tiles.Length,24);
        for(int i=minimum;i<=max;i++){
            int length=advanced?max-i+minimum:i;
            if(!advanced && minimum==2 && max>2)length=i==max?2:i+1;
            foreach(string w in lengths[length])if(common.Contains(w) && Fits(w))return w;
        }
        for(int i=minimum;i<=tiles.Length;i++)
            foreach(string w in lengths[i])if(Fits(w))return w;
        return null;
    }
    public string CheckWords(string[] items)=>items.Any(w=>!Check(w))?"Check this spelling.":null;
    public string CheckSentence(string text)=>Inspect(text,"sentences").FirstOrDefault(i=>!i.soft)?.hint;
    public string[] Suggest(string word){
        word=word.ToLowerInvariant();
        lock(cache){if(cache.TryGetValue(word,out var known))return known;}
        var best=new List<(int distance,int rank,string text)>();
        for(int length=Math.Max(1,word.Length-2);length<=word.Length+2;length++){
            foreach(string candidate in lengths[length]){
                if(candidate==word)continue;
                if(best.Count==3 && Math.Abs(length-word.Length)>best[2].distance)continue;
                if(best.Count==3 && best[2].distance<=2 && !WithinEdits(word,candidate,best[2].distance))continue;
                int d=Distance(word,candidate);
                if(best.Count==3 && d>best[2].distance)continue;
                best.Add((d,common.Contains(candidate)?0:1,candidate));
                best.Sort((a,b)=>a.distance!=b.distance?a.distance.CompareTo(b.distance):
                    a.rank!=b.rank?a.rank.CompareTo(b.rank):string.CompareOrdinal(a.text,b.text));
                if(best.Count>3)best.RemoveAt(3);
            }
        }
        var result=best.Select(c=>c.text).ToArray();
        lock(cache){if(cache.Count>=2048)cache.Clear();cache[word]=result;}
        return result;
    }
    // A swap changes at most two unmatched characters. This cheap lower bound never removes a closer word.
    static bool WithinEdits(string a,string b,int limit){
        int missing=0;
        foreach(char c in a)if(b.IndexOf(c)<0 && ++missing>limit)return false;
        missing=0;
        foreach(char c in b)if(a.IndexOf(c)<0 && ++missing>limit)return false;
        return true;
    }
    public static int Distance(string a,string b){
        int n=a.Length,m=b.Length,inf=n+m;
        var matrix=new int[n+2,m+2];
        var seen=new Dictionary<char,int>();
        for(int i=0;i<=n;i++){matrix[i+1,0]=inf;matrix[i+1,1]=i;}
        for(int j=0;j<=m;j++){matrix[0,j+1]=inf;matrix[1,j+1]=j;}
        for(int i=1;i<=n;i++){
            int match=0;
            for(int j=1;j<=m;j++){
                seen.TryGetValue(b[j-1],out int row);int col=match;
                bool same=a[i-1]==b[j-1];if(same)match=j;
                matrix[i+1,j+1]=Math.Min(Math.Min(matrix[i,j]+(same?0:1),matrix[i+1,j]+1),
                    Math.Min(matrix[i,j+1]+1,matrix[row,col]+i-row+j-col-1));
            }
            seen[a[i-1]]=i;
        }
        return matrix[n+1,m+1];
    }
    string Tense(string w){
        if(w=="will" || w=="shall")return "future";
        if(!verbs.TryGetValue(w,out var f))return "";
        if(w=="was" || w=="were" || w==f[1] && w!=f[0])return "past";
        return w==f[0] || w==f[3] || w=="am" || w=="are"?"present":"";
    }
    static bool Vowel(string word){
        if(Regex.IsMatch(word,"^(hour|honest|honor|heir)"))return true;
        return !Regex.IsMatch(word,"^(uni|use|user|euro|one|once)") && "aeiou".Contains(word[0]);
    }
    public LanguageIssue[] Inspect(string text,string kind){
        var issues=new List<LanguageIssue>();
        void Add(int start,int length,string type,string hint,string fix="",bool soft=false,string[] choices=null){
            if(issues.Any(i=>i.start==start && i.end==start+length && i.type==type))return;
            string original=text.Substring(start,length);
            if(fix.Length>0 && char.IsUpper(original[0]))fix=char.ToUpperInvariant(fix[0])+fix.Substring(1);
            issues.Add(new LanguageIssue{start=start,end=start+length,word=original,type=type,hint=hint,
                suggestion=fix,soft=soft,choices=choices??Array.Empty<string>()});
        }
        const string token=@"[A-Za-z]+(?:['’][A-Za-z]+)*";
        foreach(Match m in Regex.Matches(text,token)){
            string w=m.Value.ToLowerInvariant();
            if(irregularErrors.TryGetValue(w,out string past))Add(m.Index,m.Length,"tense","This verb has a special past form.",past);
            else if(!Check(w)){
                var choices=Suggest(w);
                Add(m.Index,m.Length,"spelling","Check this spelling. Try a nearby word.",choices.FirstOrDefault()??"",false,choices);
            }
        }
        if(kind=="words" || kind=="practice")return issues.ToArray();
        string previous="";
        foreach(Match sent in Regex.Matches(text,@"[^.!?]+[.!?]*")){
            string sentence=sent.Value;
            var opening=Regex.Match(sentence,token);
            if(!opening.Success)continue;
            void Mark(Group g,string type,string hint,string fix="",bool soft=false)=>Add(sent.Index+g.Index,g.Length,type,hint,fix,soft);
            if(!char.IsUpper(opening.Value[0]))Mark(opening,"capitalization","Start your sentence with a capital.",
                char.ToUpperInvariant(opening.Value[0])+opening.Value.Substring(1));
            int last=sentence.TrimEnd().Length-1;
            if(!".!?".Contains(sentence[last]))Add(sent.Index+last,1,"punctuation","Finish the sentence with a punctuation mark.",sentence[last]+".");
            var order=Regex.Match(sentence,@"^\s*(?:(?:the|my|your|a|an) [a-z]+|he|she|it|they|we|you|i)\s+((?:very )?(?:happy|sad|hungry|sleepy|tired|angry|small|big|cold|hot|kind|quiet|ready|excited|blue|red|green))\s+(is|are|am|was|were)\s*[.!?]*$",RegexOptions.IgnoreCase);
            if(order.Success){
                var adj=order.Groups[1];var verb=order.Groups[2];
                Add(sent.Index+adj.Index,verb.Index+verb.Length-adj.Index,"word order",
                    "Put '"+verb.Value+"' before '"+adj.Value+"' to describe the subject.",verb.Value+" "+adj.Value);
            }
            var missing=Regex.Match(sentence,@"^\s*(?:the|my|your|a|an) (?:cat|dog|bird|boy|girl|book|owl|rabbit|fox|child) ((?:very )?(?:happy|sad|hungry|sleepy|tired|angry|small|big|cold|hot|kind|quiet|ready|excited|blue|red|green))\s*[.!?]*$",RegexOptions.IgnoreCase);
            if(missing.Success)Mark(missing.Groups[1],"incomplete","Add 'is' to link the subject to its description.","is "+missing.Groups[1].Value);
            if(Regex.IsMatch(sentence,@"^\s*(?:the|my|a) (?:book|pen|desk|lamp|chair) (?:eats|drinks|sleeps|laughs|sings|runs)\b",RegexOptions.IgnoreCase))
                Mark(opening,"meaning","Can this object do that? If this is a fantasy story, keep it.","",true);
            foreach(var rule in data.rules){
                foreach(Match m in Regex.Matches(sentence,rule.pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)){
                    var g=m.Groups[1];string w=g.Value.ToLowerInvariant(),fix=w;
                    if(rule.form=="repeat"){Mark(m,rule.type,rule.hint,g.Value);continue;}
                    if(rule.form=="article")fix=Vowel(m.Groups[2].Value.ToLowerInvariant())?"an":"a";
                    else if(rule.form.StartsWith("="))fix=rule.form.Substring(1);
                    else if(verbs.TryGetValue(w,out var f)){
                        if(rule.form=="base")fix=f[0];
                        else if((w==f[0] || w==f[3] || w=="am" || w=="are") && (w!=f[1] || w=="be"))
                            fix=rule.form=="third"?f[3]:f[0]=="be"?(rule.form=="first"?"am":"are"):f[0];
                    }
                    if(fix!=w)Mark(g,rule.type,rule.hint,fix);
                }
            }
            string lower=sentence.ToLowerInvariant();
            string marker=Regex.IsMatch(lower,data.past)?"past":Regex.IsMatch(lower,data.future)?"future":
                Regex.IsMatch(lower,data.present)?"present":"";
            string first="";Group firstVerb=null;
            foreach(Match m in Regex.Matches(sentence,data.subject,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)){
                var verb=m.Groups[2];string w=verb.Value.ToLowerInvariant(),actual=Tense(w);
                if(actual=="")continue;
                string wanted=marker==""?first:marker;
                if(wanted!="" && actual!=wanted){
                    if(verbs.TryGetValue(w,out var f) && !(wanted=="past" && f[1]==w)){
                        string subject=m.Groups[1].Value.ToLowerInvariant();
                        bool plural=subject=="we" || subject=="they" || subject=="you";
                        string fix=wanted=="past"?f[1]:wanted=="future"?"will "+f[0]:!plural && subject!="i"?f[3]:f[0];
                        if(f[0]=="be" && wanted!="future")fix=wanted=="past"?(plural?"were":"was"):plural?"are":subject=="i"?"am":"is";
                        Mark(verb,"tense",marker==""?"Keep these actions in the same tense.":"Match the time word.",fix);
                    }else if(actual=="future")Mark(verb,"tense","Check whether this action belongs in the future.");
                }
                if(first==""){first=actual;firstVerb=verb;}
            }
            if(kind=="story" && firstVerb!=null && previous!="" && first!=previous && marker=="")
                Mark(firstVerb,"tense","Time changed here. Add a time word if you meant to switch.",soft:true);
            if(first!="")previous=first;
        }
        return issues.OrderBy(i=>i.start).ThenBy(i=>i.end).ToArray();
    }
}
