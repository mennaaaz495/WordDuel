import base64
import io
import unittest
import wave
from unittest.mock import patch

import computer
from duel import Room, session, rooms

def act(room, seat, action, text=""):
    room.act(seat, dict(action=action,text=text))

def recording():
    stream=io.BytesIO()
    with wave.open(stream,"wb") as f:
        f.setparams((1,2,16000,0,"NONE",""));f.writeframes(bytes(8000))
    return base64.b64encode(stream.getvalue()).decode()

class DuelRules(unittest.TestCase):
    def setUp(self):
        self.r=Room({});self.r.phase="Play"
    def test_deck_and_final(self):
        r=self.r
        from collections import Counter
        self.assertEqual(set(Counter(r.deck+r.p[0]["hand"]+r.p[1]["hand"]).values()),{2})
        self.assertEqual(len(r.deck),44)
        for _ in range(52):
            i=r.turn;act(r,i,"guess",r.p[1-i]["hand"][0])
        self.assertEqual(r.phase,"Final")
        with self.assertRaisesRegex(ValueError,"Clear every lost letter"):
            act(r,r.turn,"finish")
        self.assertEqual(sum(p["score"] for p in r.p),52)

    def test_empty_hand_can_ask_but_cannot_be_asked(self):
        r=self.r
        r.deck.clear()
        r.p[0]["hand"]=[]
        r.p[1]["hand"]=["B"]
        r.p[0]["words"]=["cat"]
        r.turn=1
        with self.assertRaisesRegex(ValueError,"no cards"):
            act(r,1,"guess","B")
        r.advance()
        self.assertEqual(r.turn,0)
        act(r,0,"guess","X")
        act(r,0,"skipVoice")
        self.assertEqual((r.phase,r.turn),("Play",0))
        act(r,0,"guess","B")
        self.assertEqual((r.phase,r.turn),("Final",0))

    def test_accepted_story_wins_immediately_online_despite_score(self):
        a=session(dict(action="create"))
        b=session(dict(action="join",room=a["room"]))
        r=rooms[a["room"]]
        r.p[0]["score"]=99
        r.p[1]["words"]=["cat"]
        r.p[1]["sentences"]=["The cat ran home."]
        r.turn=1
        text="The cat ran home. It went away. It slept."
        send=lambda view,action,**fields: session(dict(action=action,room=view["room"],token=view["token"],**fields))
        submitted=send(b,"story",text=text)
        self.assertEqual((submitted["phase"],submitted["storyAccepted"]),("Play",False))
        result=send(a,"approve")
        self.assertEqual((result["phase"],result["winner"],result["reason"]),("Result",1,"story_complete"))
        self.assertTrue(send(b,"state")["finished"])
        with self.assertRaisesRegex(ValueError,"not active"):
            send(a,"guess",text="B")
        send(a,"leave");send(b,"leave")

    def test_final_practice_removes_one_loss_then_wins(self):
        r=self.r
        r.deck.clear()
        r.phase="Final"
        r.p[0]["story"]="An accepted story."
        r.p[0]["lost"]=["B","B"]
        r.p[1]["words"]=["cat"]
        with self.assertRaisesRegex(ValueError,"Clear every lost letter"):
            act(r,0,"finish")
        for remaining in (1,0):
            act(r,0,"practiceLetter","B")
            r.act(0,dict(action="voice",audio=recording()))
            act(r,1,"approve")
            self.assertEqual(len(r.p[0]["lost"]),remaining)
            if remaining:
                self.assertEqual(r.phase,"Final")
                act(r,1,"passCraft")
        self.assertEqual((r.phase,r.winner,r.reason),("Result",0,"story_complete"))

    def test_solo_computer_story_waits_for_review(self):
        r=Room(dict(solo=True));r.turn=1
        r.phase="Final";r.deck.clear()
        r.p[0]["score"]=99
        r.p[1]["words"]=["cat"]
        r.p[1]["sentences"]=["I like the cat today."]
        computer.schedule(r)
        self.assertEqual(r.plan[0],"story")
        with patch("computer.time.monotonic",return_value=r.think_at+1):
            act(r,0,"state")
        self.assertTrue(r.pending["review"])
        act(r,0,"approve")
        self.assertEqual((r.phase,r.winner,r.reason),("Result",1,"story_complete"))

    def test_no_possible_story_uses_scores_and_can_draw(self):
        for scores,winner in (((2,10),1),((10,2),0),((2,2),-1)):
            with self.subTest(scores=scores):
                r=Room({});r.phase="Play";r.deck.clear()
                for player,score in zip(r.p,scores):player["hand"]=[];player["score"]=score
                r.advance()
                self.assertEqual((r.phase,r.winner,r.reason),("Result",winner,"stuck"))

    def test_leave_and_timeout_forfeit_even_if_remaining_score_is_lower(self):
        for timed_out in (False,True):
            with self.subTest(timed_out=timed_out):
                a=session(dict(action="create"))
                b=session(dict(action="join",room=a["room"]))
                r=rooms[a["room"]]
                r.p[1]["score"]=99
                send=lambda view,action: session(dict(action=action,room=view["room"],token=view["token"]))
                if timed_out:
                    r.last_seen[1]-=121
                else:
                    send(b,"leave")
                result=send(a,"state")
                self.assertEqual((result["winner"],result["reason"],result["opponentScore"]),(0,"forfeit",99))
                if timed_out:send(b,"leave")
                send(a,"leave")
    def test_optional_teacher(self):
        import duel,json
        r=self.r;r.phase="Final"
        data=dict(text="The cat happy is.",token=r.tokens[0],consent=True)
        with patch.dict("os.environ",{"GEMINI_API_KEY":"mock"}),patch("duel.teacher_enabled",return_value=True),patch("duel.urllib.request.urlopen") as call:
            with self.assertRaises(ValueError):duel.teach(r,dict(data,consent=False))
            with self.assertRaises(ValueError):duel.teach(r,dict(data,token="bad"))
            call.assert_not_called()
            call.return_value.__enter__.return_value.read.return_value=b'{}'
            self.assertIn("unavailable",duel.teach(r,data)["teacherExplanation"])
            r.teacher_after[0]=0
            call.side_effect=TimeoutError()
            self.assertIn("unavailable",duel.teach(r,data)["teacherExplanation"])
            r.teacher_after[0]=0;call.side_effect=None
            answer=json.dumps(dict(explanation="Move is first.",suggestion="The cat is happy."))
            call.return_value.__enter__.return_value.read.return_value=json.dumps({"candidates":[{"content":{"parts":[{"text":answer}]}}]}).encode()
            for _ in range(2):self.assertEqual(duel.teach(r,data)["teacherSuggestion"],"The cat is happy.")
            self.assertEqual(call.call_count,3)
            self.assertEqual((r.p[0]["score"],r.pending,r.turn),(0,None,0))

    def test_no_mic_defers_without_unearned_mastery(self):
        r=Room(dict(guided=True));r.phase="Play"
        r.p[1]["hand"]=list("ABCD")
        act(r,0,"guess","R")
        act(r,0,"deferVoice")
        self.assertEqual((r.turn,r.rejected,r.p[0]["retry"],r.p[0]["score"]),(1,0,[],0))
        self.assertEqual(r.p[0]["lost"],["R"])

    def test_hint_credit_and_replay(self):
        r=self.r
        with self.assertRaises(ValueError):act(r,0,"hint","1")
        r.p[0]["score"]=3
        act(r,0,"hint","1")
        with self.assertRaises(ValueError):act(r,0,"hint","1")
        with self.assertRaises(ValueError):act(r,1,"hint","1")
        act(r,0,"hint","2")
        self.assertEqual((r.view(0)["hintLevel"],r.view(1)["hintLevel"],r.turn,r.p[0]["score"]),(2,0,0,3))

    def test_weighted_deck_and_bonus(self):
        from collections import Counter
        for bonus in (True,False):
            r=Room(dict(guided=True,weighted=True,bonusTurn=bonus));r.phase="Play"
            counts=Counter(r.deck+r.p[0]["hand"]+r.p[1]["hand"])
            self.assertEqual(len(counts),26)
            self.assertEqual((counts["A"],counts["J"],counts["T"]),(3,1,2))
            act(r,0,"guess",r.p[1]["hand"][0]);act(r,1,"draw")
            self.assertEqual((r.turn,r.round_used),(0 if bonus else 1,1))
            r.round_used=9
            i=r.turn;act(r,i,"guess",r.p[1-i]["hand"][0]);act(r,1-i,"draw")
            self.assertEqual((r.phase,r.turn,r.round_used),("Final",1-i,0))

    def test_guided_practice_changes_turn_once(self):
        for seat in (0,1):
            r=Room(dict(guided=True,bonusTurn=True));r.phase="Final";r.turn=seat
            r.p[seat]["practiceTiles"]=list("CAT")
            act(r,seat,"practice","cat");act(r,1-seat,"approve")
            self.assertEqual((r.pending["kind"],r.turn,r.round_used),("wordVoice",seat,0))
            r.act(seat,dict(action="voice",audio=recording()));act(r,1-seat,"reject","Unclear")
            self.assertEqual((r.turn,r.round_used,r.rejected),(seat,0,0))
            r.act(seat,dict(action="voice",audio=recording()));act(r,1-seat,"approve")
            self.assertEqual((r.turn,r.round_used,r.p[seat]["score"],r.pending),(1-seat,1,4,None))
            with self.assertRaises(ValueError):act(r,1-seat,"approve")
            self.assertEqual(r.turn,1-seat)

    def test_double_tiles(self):
        r=self.r
        r.p[0]["won"]=list("BOK")
        with self.assertRaisesRegex(ValueError,"counts"):act(r,0,"words","book")
        r.p[0]["won"].append("O")
        r.minimum=4
        self.assertTrue(r.can_progress(0))
        act(r,0,"words","book");act(r,1,"approve")
        self.assertEqual(r.view(0)["availableWon"],[])
        self.assertEqual(r.p[0]["words"],["book"])

    def test_guided_assets(self):
        import wave
        from pathlib import Path
        scripts=Path(__file__).resolve().parents[1]
        assets=scripts.parent/"Resources"
        if not (assets/"Phonics").exists():self.skipTest("Unity assets not deployed")
        guide={r[0]:r for r in (line.split("|") for line in (assets/"PhonicsGuide.txt").read_text().splitlines() if not line.startswith("#"))}
        rows=(scripts/"Server/Resources/DuelPhonicsWords.txt").read_text().splitlines()
        self.assertEqual(len(rows),26)
        for line in rows:
            letter,*words=line.split()
            self.assertEqual(len(words),5)
            for vowel,word in zip("AEIOU",words):
                key=("_" if letter in "AEIOU" else letter)+vowel
                clip=guide[word][2] if word in guide else key
                if clip!="-":self.assertTrue((assets/"Phonics"/(clip+".wav")).exists(),clip)
                with wave.open(str(assets/"PhonicsWords"/(word+".wav"))) as sound:
                    self.assertEqual((sound.getnchannels(),sound.getframerate()),(1,16000))

    def test_audio_quality_is_not_a_mistake(self):
        r=self.r
        act(r,0,"guess",next(c for c in "ABCDE" if c not in r.p[1]["hand"]))
        for reason in ("Too quiet","Unclear"):
            r.act(0,dict(action="voice",audio=recording()))
            act(r,1,"reject",reason)
            self.assertEqual((r.rejected,r.p[0]["retry"],r.turn),(0,[],0))
            self.assertFalse(r.pending.get("review"))
            self.assertNotIn("audio",r.pending)

    def test_miss_reject_retry(self):
        r=self.r;x=next(c for c in "ABCDE" if c not in r.p[1]["hand"])
        before=r.p[0]["hand"][:]
        act(r,0,"guess",x)
        self.assertEqual(len(r.deck),44)
        self.assertEqual(r.p[0]["hand"],before)
        self.assertEqual(r.view(1)["opponentLosses"],[x])
        self.assertEqual(r.view(1)["opponentHand"],4)
        self.assertEqual(r.view(1)["hand"],r.p[1]["hand"])
        with self.assertRaises(ValueError):act(r,1,"guess","A")
        for decision in ("reject","approve"):
            r.act(0,dict(action="voice",audio=recording()));act(r,1,decision)
        self.assertEqual((r.turn,r.p[0]["score"],r.p[0]["retry"]),(1,2,[x]))
    def test_per_vowel_retry_and_only_one_copy_cleared(self):
        r=Room(dict(perVowel=True));r.phase="Play"
        r.p[1]["hand"]=list("CATS");r.p[0]["lost"]=["B"]
        act(r,0,"guess","B")
        self.assertEqual(r.view(1)["steps"],["Ba","Be","Bi","Bo","Bu"])
        for step in range(5):
            self.assertEqual(r.view(0)["step"],step)
            self.assertEqual(r.p[0]["lost"],["B","B"])
            self.assertEqual(r.p[0]["score"],0)
            r.act(0,dict(action="voice",audio=recording()))
            self.assertTrue(r.view(1)["audio"])
            if step==2:
                act(r,1,"reject","Wrong vowel")
                self.assertEqual(r.view(0)["retryCount"],1)
                self.assertIn("Wrong vowel",r.notice)
                r.act(0,dict(action="voice",audio=recording()))
            old=r.view(1)["voiceId"]
            r.act(1,dict(action="approve",voiceId=old))
            with self.assertRaises(ValueError):r.act(1,dict(action="approve",voiceId=old))
        self.assertEqual((r.p[0]["lost"],r.p[0]["mastered"],r.p[0]["score"]),(["B"],["B"],2))
        self.assertEqual(r.view(1)["otherLosses"],1)

    def test_missed_bot_vowel_is_the_published_spoken_sound(self):
        r=Room(dict(solo=True));r.turn=1
        r.start_letter_practice("B")
        r.p[1]["lost"]=["B"]
        with patch("computer.random.random",return_value=.999),patch("computer.random.randrange",return_value=1):
            computer.schedule(r)
        self.assertEqual(r.view(0)["botSpoken"],"Be")
        with patch("computer.time.monotonic",return_value=r.think_at+1):
            act(r,0,"state")
        self.assertEqual(r.view(0)["botMove"],"Computer said Be instead of Ba.")
        self.assertEqual(r.p[1]["lost"],["B"])

    def test_word_voice_and_skip_preserve_counts(self):
        r=self.r;p=r.p[0];p["lost"]=list("BOOKB")
        act(r,0,"practice","book");act(r,1,"approve")
        self.assertEqual(p["lost"],list("BOOKB"))
        act(r,0,"skipVoice");self.assertEqual(p["retry"],["book"])
        self.assertEqual(p["practice"],[])
        act(r,0,"practice","book");act(r,1,"approve")
        r.act(0,dict(action="voice",audio=recording()));act(r,1,"approve")
        self.assertEqual((p["lost"],p["practice"]),(["B"],["book"]))
        x=next(c for c in "ABCDE" if c not in r.p[1]["hand"])
        act(r,0,"guess",x);act(r,0,"skipVoice")
        self.assertEqual((p["lost"],r.turn),(["B",x],1))

    def test_solo_voice_checks_every_vowel_without_clearing_on_mismatch(self):
        r=Room(dict(solo=True))
        r.p[1]["hand"]=list("CATS")
        act(r,0,"guess","B")
        self.assertEqual(r.view(0)["steps"],["Ba","Be","Bi","Bo","Bu"])
        audio=recording()
        with patch("computer.speech",return_value={"status":"vowel"}) as speech:
            r.act(0,dict(action="voice",audio=audio))
        self.assertEqual(speech.call_args.args[:2],("phonics","BA"))
        self.assertEqual((r.pending["step"],r.p[0]["lost"],r.p[0]["score"]),(0,["B"],0))
        self.assertIn("vowel sounded different",r.notice)
        with patch("computer.speech",side_effect=ValueError("Unavailable")):
            r.act(0,dict(action="voice",audio=audio))
        self.assertIn("unavailable",r.notice)
        for step,vowel in enumerate("AEIOU"):
            self.assertEqual((r.pending["step"],r.p[0]["lost"]),(step,["B"]))
            with patch("computer.speech",return_value={"status":"correct"}) as speech:
                r.act(0,dict(action="voice",audio=audio))
                self.assertEqual(speech.call_args.args[:2],("phonics","B"+vowel))
        self.assertEqual((r.p[0]["lost"],r.p[0]["score"]),([],2))
        self.assertIn("matched the example",r.notice)

    def test_close_vowel_gets_three_stars_and_advances(self):
        r=Room(dict(solo=True));r.p[1]["hand"]=list("CATS")
        act(r,0,"guess","B")
        with patch("computer.speech",return_value={"status":"close","stars":3}):
            r.act(0,dict(action="voice",audio=recording()))
        self.assertEqual((r.view(0)["phonicsStars"],r.view(0)["phonicsTarget"],r.pending["step"]),(3,"Ba",1))
        self.assertEqual(r.p[0]["lost"],["B"])

    def test_four_card_cap_replenishes_only_an_open_slot(self):
        for solo in (False,True):
            with self.subTest(solo=solo):
                r=Room(dict(solo=solo));r.phase="Play"
                r.p[0]["hand"]=list("CATS");r.p[1]["hand"]=list("FROG")
                act(r,0,"guess","G")
                self.assertEqual((len(r.p[0]["hand"]),len(r.p[1]["hand"]),len(r.deck)),(4,4,43))
                r.p[0]["hand"].pop()
                x=next(c for c in "XYZ" if c not in r.p[1]["hand"])
                act(r,0,"guess",x)
                self.assertEqual((len(r.p[0]["hand"]),len(r.p[1]["hand"]),len(r.deck)),(4,4,42))

    def test_bot_exposes_which_letter_it_asked_for(self):
        r=Room(dict(solo=True));r.turn=1;r.p[0]["hand"]=list("CATS")
        computer.schedule(r)
        with patch.object(r.memory,"choose",return_value="X"),patch("computer.time.monotonic",return_value=r.think_at+1):
            act(r,0,"state")
        state=r.view(0)
        self.assertEqual((state["kind"],state["target"]),("answerGuess","X"))
        self.assertEqual(r.p[1]["lost"],[])
        for _ in range(2):act(r,0,"state")
        self.assertEqual(r.pending["kind"],"answerGuess")
        with self.assertRaisesRegex(ValueError,"You do not have X"):
            act(r,0,"answerGuess","yes")
        act(r,0,"answerGuess","no")
        state=r.view(0)
        self.assertEqual(state["botMove"],"You said No. The computer will practice X.")
        self.assertEqual((state["botPlan"],state["steps"][state["step"]]),("voice","Xa"))
        self.assertIn("X",r.memory.absent)
        self.assertEqual([len(p["hand"]) for p in r.p],[4,4])

    def test_bot_waits_for_yes_before_receiving_the_letter(self):
        r=Room(dict(solo=True));r.turn=1;r.p[0]["hand"]=list("GOAT")
        computer.schedule(r)
        with patch.object(r.memory,"choose",return_value="G"),patch("computer.time.monotonic",return_value=r.think_at+1):
            act(r,0,"state")
        self.assertEqual(r.p[1]["won"],[])
        self.assertIn("G",r.p[0]["hand"])
        with self.assertRaisesRegex(ValueError,"You have G"):
            act(r,0,"answerGuess","no")
        act(r,0,"answerGuess","yes")
        self.assertEqual(r.p[1]["won"],["G"])
        self.assertEqual([len(p["hand"]) for p in r.p],[4,4])
        self.assertEqual(r.view(0)["botMove"],"You gave the computer G.")
        for level in ("easy","normal","hard"):
            self.assertNotEqual(r.memory.choose(level,r.p[1]["hand"],r.p[1]["won"],[],len(r.deck)),"G")

    def test_piles_and_last_draw(self):
        r=self.r
        for _ in range(2):act(r,0,"guess",r.p[1]["hand"][0])
        self.assertEqual(r.view(1)["opponentWins"],r.p[0]["won"])
        self.assertEqual(r.view(0)["combo"],2)
        r.deck.clear()
        x=next(c for c in "ABCDE" if c not in r.p[1]["hand"])
        act(r,0,"guess",x)
        self.assertEqual((r.combo,len(r.p[0]["hand"]),r.view(0)["remaining"]),(0,4,0))
    def test_crafting(self):
        r=self.r;p=r.p[0];p["won"]=list("CAT");p["lost"]=list("DOG")
        for word in ("cod","tat","a"):
            with self.assertRaises(ValueError):act(r,0,"words",word)
        act(r,0,"words","cat");act(r,1,"approve")
        with self.assertRaises(ValueError):act(r,0,"words","CAT")
        with self.assertRaises(ValueError):act(r,0,"sentences","The dog ran home.")
        act(r,0,"sentences","The cat ran home.");act(r,1,"approve")
        with self.assertRaises(ValueError):act(r,0,"sentences","THE CAT RAN HOME!")
        act(r,0,"story","The cat ran home. It was wet. It fell asleep.");act(r,1,"approve")
        before=p["score"];act(r,0,"practice","dog");act(r,1,"approve");self.assertEqual(p["score"],before)
        r.act(0,dict(action="voice",audio=recording()));act(r,1,"approve")
        self.assertEqual(p["score"],before+6)
    def test_computer_turn(self):
        r=Room({"solo":True,"keep":False});self.assertEqual(r.phase,"Play")
        act(r,0,"guess",r.p[1]["hand"][0]);self.assertEqual(r.turn,1)
        act(r,0,"state");self.assertIsNone(r.pending);self.assertEqual(r.turn,1)
        with patch("computer.time.monotonic",return_value=r.think_at+1):act(r,0,"state")
        self.assertTrue(r.pending or r.turn==0)
    def test_public_memory(self):
        memory=computer.Memory()
        with patch("computer.random.random",return_value=.59):
            memory.observe(1,"A",False,False,"easy")
            self.assertIn("A",memory.absent)
            memory.observe(0,"B",False,False,"easy")
            self.assertNotIn("B",memory.asks)
        memory.observe(0,"Q",False,True,"normal")
        self.assertEqual(memory.choose("normal",list("CATS"),[],[],43),"Q")
        memory.observe(1,"Q",False,False,"hard")
        for _ in range(30):
            self.assertNotIn(memory.choose("hard",list("CATS"),[],[],43),"QCAST")
        memory.observe(0,"A",False,True,"hard")
        self.assertLess(memory.absent["Q"],memory.draws)
        self.assertEqual(memory.choose("hard",[],[],list("ABCDEFGHIJKLMNOPQRSTUVWXYZ"*2)[:-1],0),"Z")

    def test_strategy_cannot_read_private_hand(self):
        class PublicOnly(dict):
            def __getitem__(self,key):
                if key=="hand":raise AssertionError("hidden hand read")
                return super().__getitem__(key)
        r=Room(dict(solo=True,difficulty="HARD"))
        r.p[0]=PublicOnly(r.p[0]);r.turn=1
        computer.schedule(r)
        with patch("computer.time.monotonic",return_value=r.think_at+1):
            computer.play(r)
            self.assertEqual(r.pending["kind"],"answerGuess")

    def test_writing_timing_and_rejection(self):
        r=Room(dict(solo=True));r.turn=1
        for text,kind in [("CAT","words"),("CATXY","sentences"),("CATXYJZV","story")]:
            r.p[1]["won"]=list(text)
            r.plan=r.think_at=None
            with patch("computer.time.monotonic",return_value=42):
                computer.schedule(r)
                self.assertTrue(43<=r.think_at<=44.2)
                self.assertEqual(r.plan[0],kind)
                computer.play(r);self.assertIsNone(r.pending)
            with patch("computer.time.monotonic",return_value=r.think_at+.01):
                act(r,0,"state")
                self.assertTrue(r.pending["review"])
                act(r,0,"reject" if kind=="story" else "approve")
                self.assertEqual(r.plan[0],"guess")
        self.assertFalse(r.p[1]["story"])

    def test_voice_chances_and_spacing(self):
        for level,roll,passed in [("easy",.6,False),("Normal",.6,True),("normal",.8,False),("hard",.8,True)]:
            r=Room(dict(solo=True,difficulty=level));r.turn=1
            r.pending=dict(kind="letterVoice",text="A",points=2)
            with patch("computer.time.monotonic",return_value=10),patch("computer.random.random",return_value=roll):
                computer.schedule(r);act(r,0,"state")
                self.assertEqual(r.plan[0],"voice");self.assertEqual(r.turn,1)
            with patch("computer.time.monotonic",return_value=13):
                act(r,0,"state")
                self.assertIsNone(r.pending);self.assertEqual(r.turn,0)
                self.assertEqual(r.p[1]["score"],2 if passed else 0)

    def test_session_reset(self):
        old=session(dict(action="create",solo=True,difficulty="hard"))
        session(dict(action="leave",room=old["room"],token=old["token"]))
        self.assertNotIn(old["room"],rooms)
        a=session(dict(action="create",keep=False,hard=True))
        b=session(dict(action="join",room=a["room"]))
        r=rooms[a["room"]];r.phase="Result";r.p[0]["score"]=10;r.p[1]["lost"].append("X")
        def again(view):return session(dict(action="rematch",room=view["room"],token=view["token"]))
        waiting=again(b)
        self.assertEqual((waiting["phase"],waiting["room"],waiting["rematchVote"]),("Result",a["room"],1))
        self.assertIsNone(r.next_room)
        second=again(a)
        first=session(dict(action="state",room=b["room"],token=b["token"]))
        self.assertEqual(first["room"],second["room"])
        self.assertEqual(again(b)["token"],first["token"])
        self.assertNotEqual(first["room"],a["room"])
        self.assertNotEqual(first["token"],b["token"])
        self.assertEqual((second["phase"],second["remaining"],second["opponentScore"],first["lost"]),("Play",44,0,[]))
        self.assertFalse(second["keep"])
        self.assertEqual(rooms[first["room"]].minimum,3)

    def test_declining_rematch_does_not_create_a_new_room(self):
        a=session(dict(action="create"));b=session(dict(action="join",room=a["room"]))
        r=rooms[a["room"]];r.phase="Result"
        def send(who,action):return session(dict(action=action,room=who["room"],token=who["token"]))
        send(a,"rematch")
        send(b,"declineRematch")
        self.assertEqual(send(a,"state")["opponentRematchVote"],-1)
        self.assertIsNone(r.next_room)
        self.assertEqual(send(a,"rematch")["room"],a["room"])
        send(a,"leave");send(b,"leave")

    def test_lost_vowels_and_recorded_words_are_separate_from_story(self):
        r=self.r;r.per_vowel=True
        r.p[0]["lost"]=list("BAT")
        r.start_letter_practice("B")
        for step in range(5):
            self.assertEqual(r.view(0)["step"],step)
            r.act(0,dict(action="voice",audio=recording()))
            act(r,1,"approve")
        self.assertNotIn("B",r.p[0]["lost"])
        self.assertCountEqual(r.view(0)["practicePool"],list("BAT"))
        r.turn=0
        act(r,0,"practice","bat");act(r,1,"approve")
        self.assertEqual(r.pending["kind"],"wordVoice")
        r.act(0,dict(action="voice",audio=recording()));act(r,1,"approve")
        self.assertEqual(r.p[0]["practice"],["bat"])
        self.assertFalse(r.view(0)["practicePool"])
        self.assertFalse(r.p[0]["words"])
        with self.assertRaisesRegex(ValueError,"won word"):
            act(r,0,"sentences","The bat flew home.")
        with self.assertRaisesRegex(ValueError,"won word"):
            act(r,0,"story","The bat flew home. It flew far. It slept.")

        r.p[0]["won"]=list("CAT")
        act(r,0,"words","cat");act(r,1,"approve")
        self.assertIsNone(r.pending)
        act(r,0,"sentences","Yesterday I go home with the cat.")
        state=r.view(1)
        self.assertTrue(any(issue["type"]=="tense" and issue["suggestion"]=="went" for issue in state["issues"]))
        act(r,1,"reject","Try past tense.")
        act(r,0,"sentences","Yesterday I went home with the cat.");act(r,1,"approve")
        act(r,0,"story","Yesterday I went home with the cat. It slept. It woke up.")
        act(r,1,"approve")
        self.assertEqual(r.phase,"Result")
        self.assertEqual(r.view(0)["bestWord"],"cat")
        self.assertEqual(r.view(0)["yourStats"]["sentences"],1)
        self.assertGreater(r.view(0)["yourStats"]["storyScore"],0)

    def test_ai_retry_and_feedback(self):
        r=self.r;r.ai=r.auto=True;r.p[0]["lost"]=list("DOG")
        with patch.object(r,"judge",side_effect=[(False,1,"Try the vowel"),(True,4,"Good")]):
            act(r,0,"practice","dog");act(r,1,"approve");r.act(0,dict(action="voice",audio=recording()))
            self.assertEqual(r.p[0]["score"],0);self.assertIn("Try",r.notice)
            r.act(0,dict(action="voice",audio=recording()));self.assertEqual(r.p[0]["score"],6)
if __name__=="__main__":unittest.main()

