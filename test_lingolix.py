import unittest,io,json,wave,urllib.error
from unittest.mock import patch
from speech_bridge import SAMPLES,assess,lingolix_result,CLIPS

class LingolixTests(unittest.TestCase):
    @patch("speech_bridge.urllib.request.build_opener")
    def test_english_word_lessons(self,opener):
        fetch=opener.return_value.open
        fetch.return_value.__enter__.return_value.read.return_value=b'{"overall":0.84,"words":[{"is_scored":true}]}'
        lessons={}
        for row in (CLIPS.parent/"Scripts/Server/Resources/EnglishLessons.txt").read_text(encoding="utf8").splitlines():
            letter,word,cue,clip,en,ar=row.split("|")
            lessons.setdefault(letter,[]).append(word)
            self.assertTrue(cue and en and ar)
            for path in (CLIPS/"CardSounds"/(clip+".wav"), CLIPS/"PhonicsWords"/(word+".wav")):
                with wave.open(str(path)) as f:
                    self.assertGreater(f.getnframes(),0)
            self.assertEqual(assess(None,"dummy","en",word,path.read_bytes())["accuracy"],84)
            self.assertIn(b'name="sentence"\r\n\r\n'+word.encode()+b'\r\n',fetch.call_args.args[0].data)
        self.assertEqual(len(lessons),26)
        self.assertEqual(lessons["R"],"rabbit red rip rock rush".split())
        self.assertEqual(lessons["U"],["up","use","rule"])
        for letter,words in lessons.items():
            self.assertGreaterEqual(len(words),2 if letter in "AEIOU" else 5)
        self.assertEqual(fetch.call_count,sum(map(len,lessons.values())))

    def test_ungraded(self):
        for reason in ('noisy','no_speech'):
            self.assertEqual(lingolix_result(dict(assessable=False,reason=reason,overall=1)),dict(status=reason))
        for words in ([],[dict(is_scored=False)]):
            self.assertEqual(lingolix_result(dict(words=words,overall=0)),dict(status='unclear'))
    def test_range(self):
        for n in (None,True,1.1,-.1,float('nan')):
            with self.assertRaises(ValueError):lingolix_result(dict(words=[{}],overall=n))
        for n in (0,.15,.75,1):
            self.assertEqual(lingolix_result(dict(words=[dict(is_scored=True)],overall=n))['accuracy'],round(100*n))
    def test_feedback(self):
        data=dict(overall=.47,assessable=True,words=[dict(is_scored=True,is_error=True,
            syllables=[dict(text='rab',accuracy=.92),dict(text='bit',accuracy=.32),dict(text='extra',accuracy=0,is_extra=True)])])
        self.assertEqual(lingolix_result(data),dict(status='rated',accuracy=47,error=True,focus='bit'))
    @patch('speech_bridge.urllib.request.build_opener')
    def test_languages(self,opener):
        fetch=opener.return_value.open
        fetch.return_value.__enter__.return_value.read.return_value=json.dumps(dict(overall=.84,words=[dict(is_scored=True)])).encode()
        for lang,target,path in SAMPLES+[('en','ra',CLIPS/'CardSounds/enRA.wav')]:
            audio=path.read_bytes()
            if lang=='ar':
                before=fetch.call_count
                with self.assertRaises(ValueError):assess(None,'dummy',lang,target,audio)
                self.assertEqual(before,fetch.call_count)
                continue
            self.assertEqual(assess(None,'dummy',lang,target,audio)['accuracy'],84)
            req=fetch.call_args.args[0]
            self.assertEqual(req.full_url,'https://api.lingolix.com/api/pronunciation/v4/check')
            self.assertEqual(req.get_header('Authorization'),'Bearer dummy')
            self.assertIn(b'name="speechdata"',req.data)
            self.assertIn(audio,req.data)
            self.assertIn(b'name="sentence"\r\n\r\n'+target.encode()+b'\r\n',req.data)
            self.assertIn(b'name="language_code"\r\n\r\n'+lang.encode()+b'\r\n',req.data)
    @patch('speech_bridge.urllib.request.build_opener')
    def test_no_extra_requests(self,opener):
        fetch=opener.return_value.open
        for status,reason in ((401,'key'),(403,'key'),(402,'quota'),(429,'slow')):
            fetch.side_effect=urllib.error.HTTPError('https://api.lingolix.com',status,'test',{},None)
            self.assertEqual(assess(None,'dummy','en','rabbit',SAMPLES[0][2].read_bytes()),dict(status=reason))
        self.assertEqual(fetch.call_count,4)
    @patch('speech_bridge.urllib.request.build_opener')
    def test_reject_invalid_input(self,opener):
        for data in (b'bad',b''):
            with self.assertRaises((ValueError,EOFError,wave.Error)):assess(None,'dummy','en','rabbit',data)
        with self.assertRaises(ValueError):assess(None,'dummy','en','bad\r\n',SAMPLES[0][2].read_bytes())
        opener.assert_not_called()
