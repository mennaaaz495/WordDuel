import unittest

from duel import Room, available_letters
from language import GRAMMAR, SPELL, distance


class BookLanguage(unittest.TestCase):
    def test_teacher(self):
        for text in ("The cat happy is.","The cat happy."):
            issue=GRAMMAR.inspect(text,"sentences")[0]
            fixed=text[:issue["start"]]+issue["suggestion"]+text[issue["end"]:]
            self.assertEqual(fixed,"The cat is happy.")
            self.assertFalse(GRAMMAR.inspect(fixed,"sentences"))
        self.assertTrue(GRAMMAR.inspect("The book drinks water.","sentences")[0]["soft"])
        self.assertFalse(GRAMMAR.inspect("The cat drinks water.","sentences"))

    def test_dictionary(self):
        self.assertTrue(SPELL.check("Library"))
        self.assertGreaterEqual(len(SPELL.words),100000)
        self.assertEqual(distance("CA","ABC"),2)
        self.assertEqual(distance("freind","friend"),1)
        self.assertIn("friend",SPELL.suggest("freind"))
        self.assertEqual(len(SPELL.suggest("freind")),3)

    def test_rules_mark_original_span(self):
        cases=[
            ("we run","we","We"),("we run","n","n."),("She are here.","are","is"),
            ("We has time.","has","have"),("He do well.","do","does"),
            ("Yesterday I go home.","go","went"),("I ate tomorrow.","ate","will eat"),
            ("I went and I eat.","eat","ate"),("She can went.","went","go"),
            ("I did ate.","ate","eat"),("I want to ran.","ran","run"),
            ("I goed home.","goed","went"),("She eated lunch.","eated","ate"),
            ("It is a apple.","a","an"),("The the cat ran.","The the","The"),
            ("They usually walks.","walks","walk"),("In 2010 I go home.","go","went"),
        ]
        for text,word,fix in cases:
            with self.subTest(text=text,word=word):
                issues=GRAMMAR.inspect(text,"sentences")
                self.assertTrue(any(text[i["start"]:i["end"]]==word and i["suggestion"]==fix
                                    and i["hint"] for i in issues),issues)
        self.assertFalse(GRAMMAR.inspect("He will eat an apple.","sentences"))
        self.assertTrue(any(i["soft"] for i in GRAMMAR.inspect("I walked home. I like apples.","story")))

    def test_solo_story_revision_and_lock(self):
        r=Room({"solo":True})
        p=r.p[0];p["won"]=list("CAT");p["words"]=["cat"];p["sentences"]=["The cat ran home."]
        self.assertEqual(available_letters(p),[])
        def submit(text):r.act(0,dict(action="story",text=text))
        submit("The cat ran home. It goed away. It slept.")
        self.assertEqual(p["story"],"");self.assertTrue(r.view(0)["issues"])
        submit("The cat ran home. It went away. It slept.")
        self.assertEqual(p["score"],18)
        self.assertEqual((r.phase,r.winner,r.reason),("Result",0,"story_complete"))
        with self.assertRaisesRegex(ValueError,"not active"):submit(p["story"])

    def test_peer_keeps_final_say(self):
        r=Room({});r.phase="Play";r.p[0]["words"]=["cat"]
        r.act(0,dict(action="sentences",text="The cat will eated lunch."))
        self.assertTrue(r.view(1)["issues"]);self.assertTrue(r.view(1)["reviewing"])
        r.act(1,dict(action="reject",text="Try eat after will."))
        self.assertIn("Try eat",r.notice)
        first_report=r.view(0)["grammar"]
        self.assertIn(dict(type="tense",count=1),first_report)
        self.assertEqual(r.view(1)["grammar"],[])
        r.act(0,dict(action="sentences",text="The cat will eated lunch."))
        r.act(1,dict(action="approve"))
        self.assertEqual(r.p[0]["score"],8)
        self.assertEqual(r.view(0)["grammar"],first_report)
        r.p[1]["words"]=["dog"]
        r.turn=1
        r.act(1,dict(action="sentences",text="She are here with the dog."))
        self.assertIn(dict(type="agreement",count=1),r.view(1)["grammar"])
        self.assertEqual(r.view(0)["grammar"],first_report)
