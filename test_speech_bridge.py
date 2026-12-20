import base64, json, unittest, io, wave
from unittest.mock import patch
from speech_bridge import assess, LANG

class SpeechTest(unittest.TestCase):
    def test_ready_consent(self):
        from types import SimpleNamespace
        from speech_bridge import Bridge
        for provider in ("Lingolix","Azure"):
            server=SimpleNamespace(provider=provider,remaining=30,session="dummy")
            data={}
            request=SimpleNamespace(server=server,path="/ready",allowed=lambda:True,reply=data.update)
            Bridge.do_GET(request)
            self.assertFalse(data["autoWords"])
            server.auto_words=True
            Bridge.do_GET(request)
            self.assertTrue(data["autoWords"])
            self.assertEqual(data["provider"],provider)
            self.assertEqual(data["remaining"],30)
    def setUp(self):
        buf=io.BytesIO()
        with wave.open(buf,"wb") as wav:
            wav.setparams((1,2,16000,0,"NONE",""))
            wav.writeframes(bytes(6400))
        self.audio=buf.getvalue()
    def call(self,lang="en",word="rabbit"):
        return assess("unit-test","dummy",lang,word,self.audio)
    @patch("speech_bridge.urllib.request.build_opener")
    def test_scores(self,opener):
        fetch=opener.return_value.open
        for lang,word,grade in (("ar","بيت",0),("es","niño",44),("en","rabbit",81),("zh","中国",100)):
            fetch.return_value.__enter__.return_value.read.return_value=json.dumps(dict(RecognitionStatus="Success",NBest=[dict(AccuracyScore=grade,Words=[dict(ErrorType="None")])])).encode()
            self.assertEqual(self.call(lang,word),dict(status="rated",accuracy=grade))
            req=fetch.call_args.args[0]
            self.assertIn(LANG[lang],req.full_url)
            self.assertEqual(json.loads(base64.b64decode(req.get_header("Pronunciation-assessment")))["ReferenceText"],word)
            self.assertEqual(req.data,self.audio)
    @patch("speech_bridge.urllib.request.build_opener")
    def test_uncertain(self,opener):
        for data in (dict(RecognitionStatus="NoMatch"),dict(RecognitionStatus="Success",NBest=[dict(AccuracyScore=99,Words=[dict(ErrorType="Omission")])])):
            opener.return_value.open.return_value.__enter__.return_value.read.return_value=json.dumps(data).encode()
            self.assertEqual(self.call(),dict(status="unclear"))
    @patch("speech_bridge.urllib.request.build_opener")
    def test_invalid(self,opener):
        with self.assertRaises(ValueError):self.call("xx")
        with self.assertRaises(ValueError):self.call("en","<tag>")
        opener.assert_not_called()
    @patch("speech_bridge.urllib.request.build_opener")
    def test_phone(self,opener):
        fetch=opener.return_value.open
        fetch.return_value.__enter__.return_value.read.return_value=json.dumps(dict(RecognitionStatus="Success",NBest=[dict(
            PronunciationAssessment=dict(AccuracyScore=72.6),Words=[dict(Phonemes=[
                dict(Phoneme="r",AccuracyScore=44),dict(Phoneme="ae",PronunciationAssessment=dict(AccuracyScore=32))])])])).encode()
        self.assertEqual(self.call("en","ra"),dict(status="rated",accuracy=73,focus="ae"))
        config=json.loads(base64.b64decode(fetch.call_args.args[0].get_header("Pronunciation-assessment")))
        self.assertEqual(config["ReferenceText"],"ra")
        self.assertEqual(config["Granularity"],"Phoneme")
        self.assertFalse(config.get("EnableProsodyAssessment",False))
    @patch("speech_bridge.urllib.request.build_opener")
    def test_sample_files(self,opener):
        from speech_bridge import SAMPLES
        fetch=opener.return_value.open
        fetch.return_value.__enter__.return_value.read.return_value=json.dumps(dict(RecognitionStatus="Success",NBest=[dict(
            AccuracyScore=88,Words=[dict(ErrorType="None")])])).encode()
        for course,target,file in SAMPLES:
            self.assertEqual(assess("test","dummy",course,target,file.read_bytes())["accuracy"],88)
    @patch("speech_bridge.assess")
    def test_local_bridge(self,evaluate):
        import http.client, threading
        from speech_bridge import Bridge, HTTPServer
        evaluate.return_value={"status":"rated","accuracy":79}
        with HTTPServer(("127.0.0.1",0),Bridge) as server:
            server.session="a"*32
            server.remaining=1
            server.next_call=0
            server.resource="unit-test"
            server.secret="dummy"
            worker=threading.Thread(target=server.serve_forever,daemon=True)
            worker.start()
            def request(path,**extra):
                headers={"Host":"127.0.0.1:8767","X-WordDuel":"speech-v1","Content-Type":"application/json","X-Duel-Session":server.session}
                headers.update(extra)
                conn=http.client.HTTPConnection(*server.server_address,timeout=3)
                try:
                    data=json.dumps(dict(target="ra",course="en",consent=True,audio=base64.b64encode(self.audio).decode()))
                    conn.request("GET" if path=="/ready" else "POST",path,data if path!="/ready" and headers["X-Duel-Session"]==server.session else None,headers)
                    resp=conn.getresponse()
                    return resp.status,resp.read()
                finally:conn.close()
            try:
                self.assertEqual(request("/ready",Origin="https://example.com")[0],403)
                self.assertEqual(request("/word",**{"X-Duel-Session":"bad"})[0],403)
                self.assertEqual(json.loads(request("/ready")[1])["remaining"],1)
                evaluate.assert_not_called()
                self.assertEqual(json.loads(request("/word")[1])["accuracy"],79)
                self.assertEqual(request("/word")[0],429)
                evaluate.assert_called_once_with("unit-test","dummy","en","ra",self.audio)
            finally:server.shutdown();worker.join()
