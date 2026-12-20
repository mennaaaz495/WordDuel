"""Local opt-in speech relay. Sends each requested WAV to the selected API without saving it."""
import sys, urllib.error
import base64, getpass, io, json, re, time, urllib.request, wave, secrets, hmac
from pathlib import Path
from http.server import BaseHTTPRequestHandler, HTTPServer

LANG = {"en":"en-US","ar":"ar-EG","es":"es-ES","zh":"zh-CN"}

CLIPS=Path(__file__).resolve().parent/"Assets"/"Resources"
SAMPLES=[("en","rabbit",CLIPS/"PhonicsWords/rabbit.wav"),
         ("es","sol",CLIPS/"CourseSpeech/es/sol.wav"),
         ("ar","قمر",CLIPS/"CourseSpeech/ar/قمر.wav"),
         ("zh","猫",CLIPS/"CourseSpeech/zh/猫.wav")]

def sample_check(server):
    options="en/es/zh" if server.provider=="Lingolix" else "en/es/ar/zh"
    choice=input(f"Optional game clip test, no microphone. Type {options} (one request), or Enter to skip: ").strip().lower()
    if choice not in options.split("/"):return
    for course,word,path in SAMPLES:
        if choice!=course:continue
        try:
            server.remaining-=1
            result=assess(server.resource,server.secret,course,word,path.read_bytes())
            if result["status"]=="rated":print(server.provider,"test OK:",course,result["accuracy"],"/100")
            elif result["status"] in ("quota","key","slow"):
                raise SystemExit("Test stopped: "+result["status"]+". Check your free quota, API key or rate limit.")
            else:print(server.provider,"did not return a reliable score.")
        except Exception as err:
            print("Sample check failed:",getattr(err,"code",type(err).__name__))
            raise SystemExit("Check resource, key, quota and connection. No microphone audio sent.")
        break

class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args):
        return None

def lingolix_result(data):
    if data.get("assessable") is False:
        return {"status":"noisy" if data.get("reason")=="noisy" else "no_speech"}
    words=data.get("words")
    if not words or any(w.get("is_scored") is False for w in words):
        return {"status":"unclear"}
    value=data.get("overall")
    if type(value) not in (int,float) or not 0<=value<=1:
        raise ValueError("Invalid overall score")
    result={"status":"rated","accuracy":round(value*100),
            "error":any(w.get("is_error") is True for w in words)}
    weak=[]
    for word in words:
        for part in word.get("syllables",[]) or []:
            if part.get("is_scored") is False or part.get("is_extra"):continue
            score=part.get("accuracy")
            label=part.get("text","")
            if type(score) in (int,float) and 0<=score<.75 and label.isalpha() and len(label)<=8:
                weak.append((score,label))
    if weak:result["focus"]=min(weak)[1]
    return result

def lingolix(secret,course,target,audio):
    if course not in ("en","es","zh"):raise ValueError("Unsupported course")
    boundary="WordDuel"+secrets.token_hex(20)
    parts=[]
    for name,value in (("language_code",course),("sentence",target)):
        parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="{name}"\r\n\r\n{value}\r\n'.encode())
    parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="speechdata"; filename="take.wav"\r\nContent-Type: audio/wav\r\n\r\n'.encode())
    parts.extend([audio,f"\r\n--{boundary}--\r\n".encode()])
    request=urllib.request.Request("https://api.lingolix.com/api/pronunciation/v4/check",b"".join(parts),
        {"Authorization":"Bearer "+secret,"Content-Type":"multipart/form-data; boundary="+boundary})
    try:
        with urllib.request.build_opener(NoRedirect()).open(request,timeout=7) as response:
            return lingolix_result(json.loads(response.read(131072)))
    except urllib.error.HTTPError as err:
        if err.code in (401,403):return {"status":"key"}
        if err.code==402:return {"status":"quota"}
        if err.code==429:return {"status":"slow"}
        raise

def assess(resource, secret, course, target, audio):
    if (resource is not None and not re.fullmatch(r"[a-z0-9][a-z0-9-]{0,62}",resource)) or course not in LANG:
        raise ValueError()
    if not 1 <= len(target) <= 48 or not all(c.isalpha() or c in " '-" or 0x64b<=ord(c)<=0x652 for c in target):
        raise ValueError()
    with wave.open(io.BytesIO(audio)) as wav:
        if wav.getparams()[:3]!=(1,2,16000) or not 1600<=wav.getnframes()<=192000 or len(wav.readframes(192000))!=2*wav.getnframes():
            raise ValueError()
    if resource is None:return lingolix(secret,course,target,audio)
    params=dict(ReferenceText=target,GradingSystem="HundredMark",Granularity="Phoneme",Dimension="Comprehensive",EnableMiscue=True)
    url=f"https://{resource}.cognitiveservices.azure.com/stt/speech/recognition/conversation/cognitiveservices/v1?language={LANG[course]}&format=detailed"
    request=urllib.request.Request(url,audio,{"Ocp-Apim-Subscription-Key":secret,
        "Content-Type":"audio/wav; codecs=audio/pcm; samplerate=16000",
        "Pronunciation-Assessment":base64.b64encode(json.dumps(params,ensure_ascii=False).encode()).decode()})
    with urllib.request.build_opener(NoRedirect()).open(request,timeout=6) as response:
        data=json.loads(response.read(65536))
    if data.get("RecognitionStatus")!="Success":
        return {"status":"unclear"}
    best=data["NBest"][0]
    details=best.get("PronunciationAssessment",best)
    score=details["AccuracyScore"]
    if type(score) not in (int,float) or not 0<=score<=100 or not best.get("Words"):
        raise ValueError()
    words=best["Words"]
    if any(w.get("PronunciationAssessment",w).get("ErrorType") in ("Insertion","Omission") for w in words):
        return {"status":"unclear"}
    if len(words)>1 and course!="zh" and " " not in target:
        return {"status":"unclear"}
    result={"status":"rated","accuracy":round(score)}
    # Only report an actual phoneme returned by the service, never infer one.
    weak=[]
    for word in words:
        for part in word.get("Phonemes",[]) or []:
            value=part.get("PronunciationAssessment",part).get("AccuracyScore")
            label=part.get("Phoneme","")
            if type(value) in (float,int) and 0<=value<60 and label.isalpha() and len(label)<=8:
                weak.append((value,label))
    if weak:result["focus"]=min(weak)[1]
    return result

class Bridge(BaseHTTPRequestHandler):
    def log_message(self,*args): pass
    def setup(self):
        super().setup()
        self.connection.settimeout(8)
    def reply(self,result):
        payload=json.dumps(result).encode()
        self.send_response(200)
        self.send_header("Content-Type","application/json")
        self.send_header("Cache-Control","no-store")
        self.send_header("Content-Length",str(len(payload)))
        self.end_headers()
        self.wfile.write(payload)
    def allowed(self):
        return (self.headers.get("Host")=="127.0.0.1:8767" and not self.headers.get("Origin")
                and self.headers.get("X-WordDuel")=="speech-v1")
    def do_GET(self):
        if self.path!="/ready" or not self.allowed():
            return self.send_error(403)
        self.reply(dict(status="ready",autoWords=getattr(self.server,"auto_words",False),provider=getattr(self.server,"provider","Azure"),session=self.server.session,remaining=self.server.remaining))
    def do_POST(self):
        if (self.path!="/word" or not self.allowed() or not hmac.compare_digest(
                self.headers.get("X-Duel-Session","").encode(),self.server.session.encode()) or
                self.headers.get_content_type()!="application/json"):
            return self.send_error(403)
        try:
            self.connection.settimeout(8)
            size=int(self.headers.get("Content-Length",0))
            if not 1<=size<=514000: raise ValueError()
            req=json.loads(self.rfile.read(size))
            if req["consent"] is not True or self.server.remaining<=0 or time.monotonic()<self.server.next_call:
                return self.send_error(429)
            self.server.remaining-=1
            self.server.next_call=time.monotonic()+1
            result=assess(self.server.resource,self.server.secret,req["course"],req["target"],base64.b64decode(req["audio"],validate=True))
        except Exception as err:
            print("Speech unavailable",getattr(err,"code",type(err).__name__))
            return self.send_error(503)
        if result["status"] in ("quota","key"):self.server.remaining=0
        self.reply(result)

if __name__=="__main__":
    with HTTPServer(("127.0.0.1",8767),Bridge) as server:
        server.session=secrets.token_hex(16)
        if sys.argv[1:]==["--lingolix"]:
            server.provider="Lingolix"
            server.resource=None
            print("Lingolix Free · personal evaluation only. Check your EUR 0 plan in the portal.")
            print("English, Spanish and Mandarin go to Lingolix when enabled. Arabic stays offline.")
            server.secret=getpass.getpass("Lingolix API key (hidden, session only): ").strip()
            if not server.secret or not server.secret.isascii() or not server.secret.isprintable():
                raise SystemExit("Missing or invalid key.")
        else:
            server.provider="Azure"
            print("Use a dedicated Speech resource. Check Pricing tier in Azure first.")
            if input("Type F0 to confirm you checked Free F0 (not S0): ").strip().upper()!="F0":
                raise SystemExit("Trial cancelled. No audio sent.")
            server.resource=input("Azure Speech resource name (not the URL): ").strip().lower()
            server.secret=getpass.getpass("Azure Speech key (hidden): ").strip()
            if not server.secret or not re.fullmatch("[a-z0-9][a-z0-9-]{0,62}",server.resource):
                raise SystemExit("Missing key or invalid resource name.")
        print("While this helper runs, WordDuel automatically sends recorded practice words, target text and language to", server.provider)
        server.auto_words=input("Allow this for this session? Type YES to continue: ").strip().upper()=="YES"
        if not server.auto_words:raise SystemExit("Cancelled. No audio sent.")
        server.remaining=30
        server.next_call=0
        sample_check(server)
        print("Ready. Automatic word scoring via",server.provider,server.remaining,"requests left. Ctrl+C stops.")
        try: server.serve_forever()
        except KeyboardInterrupt: pass
