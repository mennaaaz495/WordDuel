import base64
import json
import os
import random
import re
import subprocess
import tempfile
import time
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).parent
from language import GRAMMAR
NOUNS = "cat dog fox bat ant owl bee bird rat fish duck frog goat lamb bear wolf cow seal lion tiger deer mole horse yak hare newt ape hen mouse ox pig".split()

def speech(mode, text, audio=None, alternatives=()):
    with tempfile.TemporaryDirectory() as folder:
        path = Path(folder) / "voice.wav"
        if audio:
            path.write_bytes(base64.b64decode(audio, validate=True))
        try:
            result = subprocess.run(["powershell.exe", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", str(ROOT/"Speech.ps1"),mode,str(path),text," ".join(alternatives)],
                                    capture_output=True, timeout=30, check=True, creationflags=getattr(subprocess,"CREATE_NO_WINDOW",0))
        except (OSError, subprocess.SubprocessError) as error:
            raise ValueError("Local English speech service unavailable. Use a Windows server with English speech installed, or configure AI review.") from error
        if mode=="speak":
            return base64.b64encode(path.read_bytes()).decode()
        return json.loads(result.stdout.decode(errors="ignore"))

def phonics_review(audio, letter, step):
    vowel="AEIOU"[step]
    target=("_" if letter in "AEIOU" else letter)+vowel
    sound=target.lstrip("_")
    try:
        review=speech("phonics",target,audio)
        result=review.get("status","unclear")
        stars=review.get("stars",5 if result=="correct" else 2 if result in ("vowel","sound") else 1)
    except (OSError,ValueError):
        result="unavailable";stars=0
    if result=="correct":
        return True,stars,"Correct. "+sound+" matched the example."
    if result=="close":
        return True,stars,"Close enough. Next time, match the vowel in "+sound+" more clearly."
    return False,stars,{
        "vowel":"Try again. The vowel sounded different. Listen to "+sound+" and repeat it.",
        "sound":"Try again. Match the first sound in "+sound+".",
        "unavailable":"This pronunciation example is unavailable. Try again later.",
        "quiet":"The recording was too quiet. Check the microphone level, then try again."
    }.get(result,"Try again. I couldn't confirm "+sound+". Listen and say only that sound.")

def pronunciation_review(audio, expected):
    expected = expected.lower()
    try:
        alternatives = tuple(word for word in GRAMMAR.spelling.suggest(expected)
                             if re.fullmatch("[a-z]+",word))
        result = speech("recognize",expected,audio,alternatives)
    except (OSError, ValueError):
        return False,0,"Offline English speech recognition is unavailable. Check that English (United States) speech is installed."
    heard = result.get("text","")
    if result.get("confident") and heard == expected:
        return True,4,'Correct. I heard "'+expected+'".'
    if result.get("confident") and heard:
        return False,2,'Try again. I heard "'+heard+'". Say "'+expected+'".'
    return False,1,'Try again. I couldn\'t confirm "'+expected+'". Listen to the example and say the word once.'

def review(q):
    kind,text=q["kind"],q["text"].lower()
    if kind.endswith("Voice"):
        expected=q.get("steps",[text])[q.get("step",0)]
        return pronunciation_review(q["audio"],expected)
    issues=GRAMMAR.inspect(q["text"],kind)
    hard=next((issue for issue in issues if not issue["soft"]),None)
    return hard is None,0 if issues else 2,hard["hint"] if hard else "Local English checks passed."

class Memory:
    """Only receives public outcomes. A new player draw can invalidate a miss."""
    def __init__(self):
        self.asks=Counter()
        self.absent={}
        self.draws=0
        self.history=[]
        self.last_guess=""

    def observe(self,seat,letter,hit,player_drew,difficulty):
        if player_drew:self.draws+=1
        if seat==0 and difficulty=="easy" and random.random()<.6:return
        self.history.append((seat,letter,hit,self.draws))
        if seat==0:self.asks[letter]+=1
        elif not hit:self.absent[letter]=self.draws
        else:self.absent.pop(letter,None)

    def choose(self,difficulty,own,captures,rival_captures,deck_size,copies=2):
        seen=Counter(own+captures+rival_captures)
        letters="ABCDEFGHIJKLMNOPQRSTUVWXYZ"
        distribution=Counter({c:copies for c in letters}) if isinstance(copies,int) else copies
        unknown=[c for c in letters if seen[c]<distribution[c]]
        possible=[c for c in unknown if self.absent.get(c)!=self.draws] or unknown or list(letters)
        if len(possible)>1 and self.last_guess in possible:possible.remove(self.last_guess)
        if difficulty=="easy":return random.choice(possible)
        # Unknown positions consist of the deck and the other hand. After a
        # known miss, only subsequent draws can contain the missing letter.
        hand_size=sum(distribution.values())-sum(seen.values())-deck_size
        def rank(c):
            if difficulty=="normal":return self.asks[c],distribution[c]-seen[c]
            slots=hand_size if c not in self.absent else min(hand_size,self.draws-self.absent[c])
            pool=slots+deck_size
            miss=1.0
            for i in range(min(distribution[c]-seen[c],pool)):miss*=(deck_size-i)/(pool-i)
            return 1-miss,self.asks[c]
        best=max(map(rank,possible))
        return random.choice([c for c in possible if rank(c)==best])

def writing(room):
    bot=room.p[1];pool=Counter(bot["won"])-Counter("".join(bot["words"]).upper());final=room.phase=="Final"
    if not final and len(bot["won"])<=room.last_write:return None
    def available(kind,text):return (kind,text) not in room.skipped
    if bot["words"]:
        first="I like the "+bot["words"][0]+" today."
        if not bot["sentences"] and available("sentences",first) and (final or len(bot["won"])>=5):
            return "sentences",first
        story=(bot["sentences"][0].rstrip(".!?") if bot["sentences"] else first.rstrip("."))+". It likes the sun. It lives by a tree."
        if bot["sentences"] and not bot["story"] and available("story",story) and (final or len(bot["won"])>=8):
            return "story",story
    for word in NOUNS:
        if available("words",word) and len(word)>=room.minimum and word not in bot["words"] and not (Counter(word.upper())-pool):
            return "words",word
    return None

def schedule(room):
    pending=room.pending or {}
    acting=1-room.turn if pending.get("kind")=="draw" else room.turn
    if acting!=1 or room.phase not in ("Play","Final") or pending.get("review") or pending.get("kind")=="answerGuess":
        room.think_at=None;room.plan=None
    elif room.think_at is None:
        bot=room.p[1]
        if pending.get("kind")=="draw":
            room.plan=("draw","")
        elif room.pending:
            q=room.pending
            steps=q.get("steps",[q["text"]])
            step=q.get("step",0)
            spoken=""
            if not room.ai:
                chance={"easy":.55,"normal":.75,"hard":.9}[room.difficulty]**(1/len(steps))
                if (room.required_pronunciation() and q.get("tries",0)) or random.random()<chance:
                    spoken=steps[step]
                elif len(steps)>1:
                    spoken=steps[(step+random.randrange(1,len(steps)))%len(steps)]
            room.plan=("voice",spoken)
        elif room.guided and room.phase=="Play":
            room.plan=("guess","")
        elif room.guided:
            room.plan=writing(room) or (("practiceLetter",bot["lost"][0]) if bot["lost"] else ("passCraft",""))
        elif room.phase=="Final" and bot["story"] and bot["lost"]:
            room.plan=("practiceLetter",bot["lost"][0])
        else:
            room.plan=writing(room) or ("passCraft" if room.phase=="Final" else "guess","")
        room.think_at=time.monotonic()+random.uniform(1.0,2.2)

def play(room):
    schedule(room)
    if room.think_at is None or time.monotonic()<room.think_at:return
    action,text=room.plan
    room.think_at=room.plan=None
    bot=room.p[1]
    if action=="voice":
        if room.ai:
            prompt=room.sound_examples(room.pending["text"]).replace("/"," ")
            room.act(1,dict(action="voice",audio=speech("speak",prompt)))
        else:
            sound=room.pending.get("steps",[room.pending["text"]])[room.pending.get("step",0)]
            if text==sound:
                room.bot_move="Computer matched "+sound+"."
                room.accept(room.pending["points"],room.bot_move)
            else:
                missed=room.pending["text"]
                room.rejected+=1;bot["retry"].append(missed)
                room.bot_move="Computer said "+text+" instead of "+sound+"." if text else "Computer missed "+sound+"."
                if room.required_pronunciation():
                    room.pending["tries"]=room.pending.get("tries",0)+1
                    room.notice=room.bot_move
                    schedule(room)
                    return
                room.pending=None;room.notice=room.bot_move+" No points."
                if room.guided:room.end_guided_turn("skip",missed)
                else:
                    room.turn=0;room.advance()
    else:
        if action=="guess":
            text=room.memory.choose(room.difficulty,bot["hand"],bot["won"],room.p[0]["won"],len(room.deck),room.distribution)
            room.memory.last_guess=text
            room.pending=dict(kind="answerGuess",text=text,prompt="Do you have "+text+"?")
            room.bot_move=room.notice="Computer asks: Do you have "+text+"?"
            return
        if action in ("words","sentences","story"):room.last_write=len(bot["won"])
        room.act(1,dict(action=action,text=text))
        if action=="draw":room.bot_move="Computer drew a replacement card."
        if action=="words":room.bot_move="Computer submitted "+text+"."
        elif action in ("sentences","story"):room.bot_move="Computer submitted a "+("story." if action=="story" else "sentence.")
        elif action=="passCraft":room.bot_move="Computer passed its crafting turn."
        elif action=="practiceLetter":room.bot_move="Computer is practicing "+text+"."
    schedule(room)
