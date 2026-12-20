import concurrent.futures
import http.client
import json
import threading
import time
import unittest
from unittest.mock import patch

import duel
from test_duel import recording


class MultiplayerProtocolTests(unittest.TestCase):
    def setUp(self):
        with duel.registry:
            duel.rooms.clear()
        config = patch.dict("os.environ", {
            "DUEL_API_TOKEN": "local-test-key",
            "DUEL_ALLOWED_ORIGINS": "https://game.example",
            "DUEL_RATE_PER_MINUTE": "600",
        })
        config.start()
        self.addCleanup(config.stop)
        self.server = duel.DuelHTTPServer(("127.0.0.1", 0))
        worker = threading.Thread(target=self.server.serve_forever, daemon=True)
        worker.start()
        self.addCleanup(self.server.server_close)
        self.addCleanup(worker.join, 2)
        self.addCleanup(self.server.shutdown)

    def http(self, payload=None, *, path="/", token=True, extra=None):
        headers = {"Content-Type": "application/json"}
        if token:
            headers["Authorization"] = "Bearer local-test-key"
        headers.update(extra or {})
        conn = http.client.HTTPConnection("127.0.0.1", self.server.server_port, timeout=4)
        try:
            conn.request("GET" if payload is None else "POST", path,
                         None if payload is None else json.dumps(payload), headers)
            response = conn.getresponse()
            raw = response.read()
            return response.status, json.loads(raw) if raw else None
        finally:
            conn.close()

    def send(self, action, seat=None, **fields):
        data = dict(action=action, **fields)
        if seat is not None:
            data.update(room=seat["room"], token=seat["token"])
        return self.http(data)

    def pair(self):
        _, host = self.send("create")
        _, guest = self.send("join", room=host["room"])
        _, started = self.send("state", host)
        return started, guest, duel.rooms[host["room"]]

    def wait_for_park(self, room, seat):
        deadline = time.monotonic()+1
        while time.monotonic()<deadline:
            with room.lock:
                if room.waiting[seat]:
                    return
            time.sleep(.005)
        self.fail("Long poll did not park.")

    def test_two_step_practice(self):
        _,a=self.send("create",guided=True,coach=True)
        _,b=self.send("join",room=a["room"],coach=True)
        room=duel.rooms[a["room"]]
        with room.lock:room.p[1]["hand"]=list("ABCD")
        _,s=self.send("guess",a,text="R")
        self.assertEqual(s["steps"],["ra","rabbit"])
        self.assertEqual(s["soundId"],"RA")
        old=s["voiceId"]
        for i in range(2):
            self.assertEqual(self.send("voice",a,audio=recording(),voiceId=s["voiceId"])[0],200)
            status,s=self.send("approve",b,voiceId=s["voiceId"])
            self.assertEqual(status,200,s)
            self.assertEqual(s["turn"],i)
            if i==0:
                self.assertEqual(s["step"],1)
                self.assertEqual(self.send("voice",a,audio=recording(),voiceId=old)[0],400)
        self.assertEqual(s["opponentScore"],2)
        self.assertEqual(s["roundUsed"],1)
        with room.lock:
            room.turn=0
            room.start_letter_practice("R")
            self.assertEqual(room.pending["steps"],["re","red"])
            room.start_letter_practice("X")
            self.assertEqual(room.pending["steps"],["wax"])

    def test_self_built_books(self):
        self.server.burst=400
        for row in """en|R|CATR|cat|rat|DOG|dog|The cat is happy.|The cat is happy. It runs home. It sleeps.
es|B|SOLA|sol|sal|PAN|pan|El sol brilla.|El sol brilla. Me gusta el verano. Voy al parque.
ar|ج|قمرل|قمر|قلم|باب|باب|رأيت قمر اليوم.|رأيت قمر اليوم. كان جميلا. عدت للبيت.
zh|书|山水火|山水|山火|小猫|小猫|我喜欢山水。|我喜欢山水。今天下雨了。我回家了。""".splitlines():
            c,letter,won,first,second,lost,training,sentence,story=row.split("|")
            with self.subTest(course=c):
                status,h=self.send("create",course=c,guided=True,coach=True,ownBook=True,wordLessons=True)
                self.assertEqual(status,200,h)
                status,g=self.send("join",room=h["room"],course="en",coach=True,ownBook=True,wordLessons=True)
                self.assertEqual(status,200,g)
                room=duel.rooms[h["room"]]
                with room.lock:room.p[1]["hand"]=[won[0]]*4
                def send(who,action,expected=200,**kw):
                    status,result=self.send(action,who,**kw)
                    self.assertEqual(status,expected,(c,action,result))
                    return result
                self.assertEqual(h["wordLessons"],c in ("en","ar"))
                q=send(h,"guess",text=letter)
                self.assertEqual(q["lost"],[letter])
                expected=["rabbit","red","rip","rock","rush"] if c=="en" else [q["steps"][0]]
                if c=="ar":
                    self.assertEqual(q["steps"],["جمل"])
                    self.assertEqual(q["soundId"],"")
                self.assertEqual(q["steps"],expected)
                if c=="en":
                    self.assertEqual(q["exampleWords"],expected)
                    self.assertEqual(q["soundId"],"")
                ids=set()
                for index,item in enumerate(expected):
                    self.assertEqual(room.turn,0)
                    self.assertEqual(q["step"],index)
                    self.assertNotIn(q["voiceId"],ids)
                    ids.add(q["voiceId"])
                    send(h,"voice",audio=recording(),voiceId=q["voiceId"])
                    q=send(g,"approve",voiceId=q["voiceId"])
                self.assertEqual(room.p[0]["practiceTiles"],[letter])
                self.assertEqual(room.turn,1)
                with room.lock:
                    room.phase="Final";room.turn=0;room.round_used=0
                    room.p[0]["won"]=list(won)
                    room.p[0]["practiceTiles"]+=list(lost)
                send(h,"words",400,text=training)
                send(h,"practice",400,text=first)
                for w in (first,second):
                    q=send(h,"words",text=w)
                    self.assertEqual(q["kind"],"words")
                    send(g,"approve")
                    send(g,"passCraft")
                self.assertEqual(room.p[0]["words"],[first,second])
                send(h,"words",400,text=first)
                send(h,"sentences",text=sentence)
                send(g,"approve");send(g,"passCraft")
                send(h,"story",400,text=story)
                q=send(h,"practice",text=training)
                self.assertEqual(q["kind"],"wordVoice")
                self.assertEqual(q["practice"],[])
                send(h,"voice",audio=recording(),voiceId=q["voiceId"])
                send(g,"approve",voiceId=q["voiceId"])
                send(g,"passCraft")
                q=send(h,"story",text=story)
                self.assertEqual(q["practice"],[training])
                self.assertEqual(q["availableWon"],list(won))
                self.assertEqual(q["practicePool"],[letter]+list(lost))
                self.assertEqual(send(g,"approve")["phase"],"Result")

    def test_courses_over_http(self):
        self.server.burst=200  # accelerated fixture only
        for code,card,count in (("ar","ي",28),("zh","水",28),("es","Ñ",27)):
            for size in (26,52):
                status,host=self.send("create",course=code,guided=True,deckSize=size,weighted=True)
                self.assertEqual(status,200,host)
                self.assertEqual(host["remaining"],count*(size//26)-8)
                self.assertFalse(host["weighted"])
                status,guest=self.send("join",room=host["room"],course="en")
                self.assertEqual(guest["course"],code)
                room=duel.rooms[host["room"]]
                self.assertEqual(len(room.distribution),count)
                self.assertEqual(len(guest["hand"]),4)
                self.assertEqual(self.send("guess",host,text="!")[0],400)
                with room.lock:
                    room.p[1]["hand"]=[room.alphabet[0]]*4
                status,miss=self.send("guess",host,text=card)
                self.assertEqual(status,200,miss)
                self.assertEqual(miss["exampleWords"],duel.COURSES[code][card])
                for step in range(5):
                    status,v=self.send("voice",host,audio=recording(),voiceId=miss["voiceId"])
                    self.assertEqual(status,200,v)
                    status,miss=self.send("approve",guest,voiceId=miss["voiceId"])
                    self.assertEqual(status,200,miss)
                self.assertEqual(miss["turn"],1)
                self.assertEqual(miss["opponentScore"],2)
                self.assertEqual(self.send("guess",guest,text=room.p[0]["hand"][0])[1]["kind"],"draw")
                self.assertEqual(self.send("draw",host)[1]["turn"],0)
        self.assertEqual(self.send("create",course="unknown",guided=True)[0],400)

    def test_course_books_require_wins(self):
        self.server.burst=100
        for code,card in (("es","Ñ"),("zh","水"),("ar","ق")):
            _,host=self.send("create",course=code,guided=True)
            _,guest=self.send("join",room=host["room"],course="en")
            room=duel.rooms[host["room"]]
            word=duel.COURSES[code][card][0]
            with room.lock:
                room.phase="Final"
                room.p[0]["practiceTiles"]=[card]
            self.assertEqual(self.send("words",host,text=word)[0],400)
            with room.lock:
                room.p[0]["won"]=[card]
            for chapter in ("words","sentences","story"):
                value=word if chapter=="words" else next(iter(duel.lesson_choices(code,chapter,room.p[0])))
                self.assertEqual(self.send(chapter,host,text="cat")[0],400)
                status,review=self.send(chapter,host,text=value)
                self.assertEqual(status,200,review)
                status,approved=self.send("approve",guest)
                self.assertEqual(status,200,approved)
                if chapter!="story":self.assertEqual(self.send("passCraft",guest)[0],200)
            self.assertEqual(approved["winner"],0)
            self.assertEqual(approved["opponentScore"],28)

    def test_join_wakes_long_poll_and_unchanged_has_no_body(self):
        _, host = self.send("create")
        room = duel.rooms[host["room"]]
        with patch.object(duel, "POLL_SECONDS", .24):
            with concurrent.futures.ThreadPoolExecutor() as pool:
                poll = pool.submit(self.send, "state", host, version=host["version"], wait=True)
                self.wait_for_park(room,0)
                status, guest = self.send("join", room=host["room"])
                self.assertEqual(status,200)
                status, updated = poll.result()
        self.assertEqual((status,updated["phase"],updated["version"]),(200,"Play",guest["version"]))
        self.assertNotEqual(guest["token"],updated["token"])
        self.assertEqual(self.send("state",updated,version=updated["version"],wait=False),(204,None))
        with patch.object(duel, "POLL_SECONDS", .16):
            start = time.monotonic()
            self.assertEqual(self.send("state",updated,version=updated["version"],wait=True),(204,None))
            self.assertGreaterEqual(time.monotonic()-start,.12)

    def test_audio_outside_snapshots_and_only_reviewer_can_fetch(self):
        a,b,room = self.pair()
        miss = next(letter for letter in "ABCDEFGHIJKLMNOPQRSTUVWXYZ" if letter not in b["hand"])
        _, challenge = self.send("guess",a,text=miss,moveVersion=a["moveVersion"])
        _, submitted = self.send("voice",a,audio=recording(),voiceId=challenge["voiceId"])
        self.assertNotIn("audio",submitted)
        self.assertFalse(submitted["audioId"])
        _, review = self.send("state",b)
        self.assertNotIn("audio",review)
        self.assertRegex(review["audioId"],r"^[0-9a-f]+-[0-9a-f]{64}$")
        self.assertEqual(self.send("state",b,version=review["version"]),(204,None))
        self.assertEqual(self.send("audio",a,audioId=review["audioId"])[0],400)
        status,result = self.send("audio",b,audioId=review["audioId"])
        self.assertEqual((status,result["audioId"]),(200,review["audioId"]))
        self.assertEqual(result["audio"],recording())
        self.assertEqual(self.send("approve",b,moveVersion=review["moveVersion"])[0],200)
        self.assertEqual(self.send("audio",b,audioId=review["audioId"])[0],400)

    def test_no_double_move_and_emote_does_not_restart_timer(self):
        a,b,room = self.pair()
        before = room.deadline
        status, emote = self.send("emote",b,emote=4)
        self.assertEqual((status,emote["emote"],emote["emoteId"]),(200,4,1))
        self.assertEqual(room.deadline,before)
        self.assertEqual(self.send("emote",b,emote=1)[0],400)
        data = dict(text=b["hand"][0],moveVersion=a["moveVersion"],requestId="unique-request-very-first")
        _, first = self.send("guess",a,**data)
        _, duplicate = self.send("guess",a,**data)
        self.assertEqual(first["score"],1)
        self.assertEqual((first["version"],first["score"]),(duplicate["version"],duplicate["score"]))
        self.assertEqual(self.send("guess",a,text=b["hand"][1],moveVersion=a["moveVersion"])[0],400)

    def test_disconnect_countdown_same_token_resume_and_forfeit(self):
        a,b,room = self.pair()
        with room.lock:
            room.last_seen[1]=time.monotonic()-duel.PRESENCE_SECONDS-1
        _, waiting = self.send("state",a)
        self.assertTrue(waiting["opponentDisconnected"])
        self.assertTrue(waiting["timerPaused"])
        self.assertGreater(waiting["reconnectRemaining"],55)
        self.assertLessEqual(waiting["reconnectRemaining"],60)
        _, returned = self.send("state",b)
        self.assertEqual(returned["token"],b["token"])
        self.assertFalse(returned["timerPaused"])
        _, recovered = self.send("state",a)
        self.assertFalse(recovered["opponentDisconnected"])
        with room.lock:
            room.last_seen[1]=time.monotonic()-duel.PRESENCE_SECONDS-duel.GRACE_SECONDS-1
        _, result = self.send("state",a)
        self.assertEqual((result["phase"],result["winner"],result["reason"]),("Result",a["seat"],"forfeit"))

    def test_asking_and_review_timeouts_pass_with_optional_penalty(self):
        a,b,room = self.pair()
        with room.lock:
            self.assertAlmostEqual(room.deadline-time.monotonic(),60,delta=1)
            room.deadline=time.monotonic()-1
            room.p[0]["score"]=3
        _, passed = self.send("state",a)
        self.assertEqual((passed["turn"],passed["score"]),(1,2))
        self.assertIn("Turn skipped.",passed["notice"])
        with room.lock:
            room.pending=dict(kind="words",text="dog",review=True)
            room.timer(time.monotonic())
            self.assertAlmostEqual(room.deadline-time.monotonic(),120,delta=1)
            room.deadline=time.monotonic()-1
        with patch.object(duel,"TIMEOUT_PENALTY",0):
            _, reviewed = self.send("state",a)
        self.assertEqual((reviewed["turn"],reviewed["kind"],reviewed["score"]),(1,"",2))
        self.assertNotIn("Time penalty",reviewed["notice"])

    def test_quick_match_alternates_and_ends_on_points(self):
        self.server.burst=90
        status,host=self.send("create",guided=True,keep=True,perVowel=True)
        self.assertEqual(status,200)
        _,guest=self.send("join",room=host["room"])
        seats=(host,guest)
        room=duel.rooms[host["room"]]
        for turn in range(10):
            seat=turn%2
            _,picker=self.send("state",seats[seat])
            _,receiver=self.send("state",seats[1-seat])
            self.assertEqual((picker["turn"],picker["roundUsed"],picker["roundLimit"]),(seat,turn,10))
            miss=turn==0
            letter=next(x for x in "ZYXWVUTSRQPONMLKJIHGFEDCBA" if x not in receiver["hand"]) if miss else receiver["hand"][0]
            status,reply=self.send("guess",seats[seat],text=letter)
            self.assertEqual(status,200,reply)
            if miss:
                self.assertEqual((reply["turn"],reply["phase"],reply["roundUsed"],reply["kind"],reply["score"]),
                                 (seat,"Play",turn,"letterVoice",0))
                self.assertEqual((reply["lost"],reply["lastAction"],reply["lastLetter"]),([letter],"miss",letter))
                self.assertEqual(self.send("skipVoice",host)[0],400)
                self.assertEqual(self.send("guess",guest,text=letter)[0],400)
                self.assertEqual(reply["timerDuration"],0)
                for _ in range(2):
                    self.assertEqual(self.send("voice",host,audio=recording(),voiceId=reply["voiceId"])[0],200)
                    _,review=self.send("reject",guest,text="Wrong vowel")
                    _,reply=self.send("state",host)
                    self.assertEqual((review["turn"],reply["step"],reply["kind"]),(seat,0,"letterVoice"))
                for sound in range(5):
                    self.assertEqual(reply["step"],sound)
                    status,review=self.send("voice",host,audio=recording(),voiceId=reply["voiceId"])
                    self.assertEqual((status,review["turn"],review["roundUsed"]),(200,seat,turn))
                    status,approved=self.send("approve",guest)
                    self.assertEqual(status,200,approved)
                    _,reply=self.send("state",host)
                self.assertEqual((reply["lost"],reply["score"],reply["lastAction"],reply["lastPoints"]),
                                 ([],2,"letterVoice",2))
            else:
                self.assertEqual((reply["lastAction"],reply["lastLetter"],reply["lastPoints"]),("win",letter,1))
                self.assertEqual((reply["turn"],reply["kind"],reply["opponentHand"],reply["remaining"]),
                                 (seat,"draw",3,picker["remaining"]))
                status,reply=self.send("draw",seats[1-seat])
                self.assertEqual(status,200,reply)
                self.assertEqual(len(reply["hand"]),4)
                self.assertEqual(reply["remaining"],picker["remaining"]-1)
            self.assertEqual((reply["turn"],reply["kind"]),(1-seat,""))
        self.assertEqual((reply["phase"],reply["roundUsed"],reply["roundLimit"]),("Final",0,6))
        with room.lock:
            room.p[0]["won"]+=list("CAT")
        previous=room.deadline
        status,paid=self.send("hint",host,text="1")
        self.assertEqual((status,paid["hintLevel"],paid["roundUsed"],room.deadline),(200,1,0,previous))
        _,review=self.send("words",host,text="cat")
        self.assertEqual((review["turn"],review["roundUsed"],review["reviewing"]),(0,0,True))
        _,approved=self.send("approve",guest)
        self.assertEqual((approved["turn"],approved["roundUsed"],approved["lastPoints"]),(1,1,4))
        for turn in range(1,6):
            status,reply=self.send("passCraft",seats[turn%2])
            self.assertEqual(status,200,reply)
        self.assertEqual((reply["phase"],reply["winner"],reply["reason"],reply["opponentScore"]),
                         ("Result",0,"turn_limit",10))

    def test_deck_choice_and_replacement_belongs_to_the_giver(self):
        self.assertEqual(self.send("create",guided=True,deckSize=27)[0],400)
        for total in (26,52):
            with self.subTest(total=total):
                status,host=self.send("create",guided=True,deckSize=total)
                self.assertEqual((status,host["deckSize"],host["remaining"]),(200,total,total-8))
                status,guest=self.send("join",room=host["room"],deckSize=78-total)
                self.assertEqual((status,guest["deckSize"]),(200,total))
                room=duel.rooms[host["room"]]
                with room.lock:
                    cards=room.deck+room.p[0]["hand"]+room.p[1]["hand"]
                    self.assertEqual(len(cards),total)
                    self.assertTrue(all(cards.count(c)==total//26 for c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ"))
                letter=guest["hand"][0]
                status,pending=self.send("guess",host,text=letter)
                self.assertEqual((status,pending["kind"],pending["roundUsed"]),(200,"draw",0))
                self.assertEqual(self.send("draw",host)[0],400)
                self.assertEqual(self.send("guess",guest,text=letter)[0],400)
                status,drawn=self.send("draw",guest,requestId="draw-once")
                self.assertEqual((status,len(drawn["hand"]),drawn["remaining"],drawn["roundUsed"]),
                                 (200,4,total-9,1))
                status,duplicate=self.send("draw",guest,requestId="draw-once")
                self.assertEqual((status,duplicate["version"],duplicate["hand"],duplicate["remaining"]),
                                 (200,drawn["version"],drawn["hand"],drawn["remaining"]))
                self.assertEqual(self.send("draw",guest,requestId="new-request")[0],400)

    def test_quick_match_timeout_advances_submitters_turn_without_deducting_points(self):
        _,host=self.send("create",guided=True)
        self.send("join",room=host["room"])
        room=duel.rooms[host["room"]]
        with room.lock:
            room.phase="Final"
            room.p[0]["score"]=4
            room.p[1]["score"]=2
            room.pending=dict(kind="words",text="cat",review=True)
            room.deadline=time.monotonic()-1
        _,reply=self.send("state",host)
        self.assertEqual((reply["turn"],reply["score"],reply["opponentScore"],reply["roundUsed"],
                          reply["lastAction"],reply["kind"]),(1,4,2,1,"timeout",""))

    def test_access_checks_and_room_cap(self):
        self.assertEqual(self.http(path="/health",token=False),(200,{"ok":True,"apiVersion":2,"learningReport":True,"guidedRounds":True,"immediatePhonics":True,"deckDraw":True,"phonicsWords":True}))
        self.assertEqual(self.http({"action":"create"},token=False)[0],403)
        self.assertEqual(self.http({"action":"create"},extra={"Origin":"https://other.example"})[0],403)
        self.assertEqual(self.http({"action":[]})[0],400)
        self.assertEqual(self.http({"action":"create","solo":"yes"})[0],400)
        with patch.object(duel,"MAX_ROOMS",1):
            self.assertEqual(self.send("create")[0],200)
            self.assertEqual(self.send("create")[0],400)

    def test_cleanup_releases_inactive_room(self):
        _, host = self.send("create")
        room = duel.rooms[host["room"]]
        with room.lock:
            room.active=time.monotonic()-duel.ROOM_TTL-1
        deadline = time.monotonic()+2
        while time.monotonic()<deadline:
            with duel.registry:
                if host["room"] not in duel.rooms:
                    break
            time.sleep(.02)
        self.assertEqual(self.send("state",host)[0],400)


if __name__ == "__main__":
    unittest.main()

