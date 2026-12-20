using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using static ScreenManager;

public sealed partial class OnlineDuel {
    // Personal desktop trial. This address never comes from a multiplayer room.
    const string TrialHost="http://127.0.0.1:8767";
    string trialSession,trialMessage="";
    bool trialSounds,checkingTrial,useLingolix;
    string TrialName=>useLingolix?"Lingolix":"Azure";
    bool TrialAllowed(string course,bool isolated)=>TrialEnabled && (!isolated || trialSounds) &&
        (!useLingolix || course=="en" || course=="zh" || course=="es");
    bool TrialEnabled=>!string.IsNullOrEmpty(trialSession);
    [Serializable] sealed class SpeechRequest {
        public string target,audio,course;
        public bool consent=true;
    }
    [Serializable] sealed class SpeechResult {
        public string status,session,focus,provider;
        public bool error,autoWords;
        public int accuracy,remaining;
    }
    static SpeechResult ReadSpeech(UnityWebRequest req){
        if(req.result!=UnityWebRequest.Result.Success || req.downloadedBytes>4096)return null;
        try{return JsonUtility.FromJson<SpeechResult>(req.downloadHandler.text);}
        catch(ArgumentException){return null;}
    }
    static void TrialHeaders(UnityWebRequest req,int timeout){
        req.SetRequestHeader("X-WordDuel","speech-v1");
        req.redirectLimit=0;req.timeout=timeout;
    }
    const string SavedCoach="Duel.Lingolix.Consent.v1";
    string lastTakeSource="";
    int SavedMode=>Application.isBatchMode?0:PlayerPrefs.GetInt(SavedCoach,0);
    void RestoreCoach(){
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        if(!Application.isBatchMode && !checkingTrial)StartCoroutine(CheckTrial());
#endif
    }
    IEnumerator CheckTrial(){
        checkingTrial=true;
        using(var req=UnityWebRequest.Get(TrialHost+"/ready")){
            TrialHeaders(req,2);
            yield return req.SendWebRequest();
            var info=ReadSpeech(req);
            bool lingolix=info?.provider=="Lingolix";
            // A new helper obtains session consent at launch. Older helpers need existing consent.
            if(info!=null && info.status=="ready" && (lingolix || info.provider=="Azure")
                && (info.autoWords || lingolix && SavedMode>0) && info.session?.Length==32 && info.remaining>0){
                useLingolix=lingolix;
                trialSounds=!info.autoWords && lingolix && SavedMode==2;
                trialSession=info.session;
            }else trialSession=null;
        }
        checkingTrial=false;
    }
    static int TrialStars(int score)=>score>=90?5:score>=75?4:score>=60?3:score>=40?2:1;
    bool ApplyTrialScore(int score,string focus,bool flagged,VoiceCoach evaluator,string audio,string target,string clip){
        if(score<0 || score>100)return false;
        practiceGrade=TrialStars(score);
        evaluator.Remember(audio,target,clip,new PhonicsAcoustics.Assessment(TrialName.ToLowerInvariant(),practiceGrade));
        string tip=!flagged && practiceGrade>=4?(Arabic?"نطق واضح":"Clear match"):
            (Arabic?"اسمعي المثال وحاولي تاني":"Listen and compare");
        if(!string.IsNullOrEmpty(focus) && focus.Length<=8 && (flagged || practiceGrade<5))
            tip=(Arabic?"ركّزي على الصوت ":"Practice sound ")+focus;
        coachTip=TrialName+" · "+score+"/100 · "+tip;
        captureMessage=Arabic?"اسمعي تسجيلك، أعيدي أو كمّلي":"Listen back, retry or continue.";
        scoring=false;return true;
    }
    IEnumerator AssessTrial(int epoch,VoiceCoach evaluator,string audio,string target,string clip,string course){
        string session=trialSession;
        lastTakeSource=TrialName;
        var payload=new SpeechRequest{target=target,audio=audio,course=course};
        using(var req=new UnityWebRequest(TrialHost+"/word","POST")){
            req.uploadHandler=new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload)));
            req.downloadHandler=new DownloadHandlerBuffer();
            TrialHeaders(req,9);
            req.SetRequestHeader("Content-Type","application/json");
            req.SetRequestHeader("X-Duel-Session",session);
            captureMessage=Arabic?"جاري تقييم النطق":TrialName+" · checking pronunciation…";
            var operation=req.SendWebRequest();
            while(!operation.isDone){
                if(epoch!=scoreEpoch || trialSession!=session){req.Abort();yield break;}
                yield return null;
            }
            if(epoch!=scoreEpoch || trialSession!=session)yield break;
            var result=ReadSpeech(req);
            if(result!=null && result.status=="rated" && req.downloadHandler.text.Contains("\"accuracy\"")){
                if(useLingolix && !string.IsNullOrEmpty(clip) && result.accuracy>=0 && result.accuracy<90){
                    // Written syllables can represent a different vowel than our isolated recording.
                    var match=System.Threading.Tasks.Task.Run(()=>evaluator.Assess(audio,target,clip));
                    while(!match.IsCompleted && epoch==scoreEpoch)yield return null;
                    if(epoch!=scoreEpoch || session!=trialSession)yield break;
                    if(!match.IsFaulted && match.Result.Stars>=4 && match.Result.Stars>TrialStars(result.accuracy)){
                        practiceGrade=match.Result.Stars;
                        lastTakeSource=Arabic?"النجوم من مطابقة صوت الدرس":"Stars from the lesson sound";
                        coachTip="Lingolix "+result.accuracy+"/100 · "+(Arabic?"صوتك قريب من المثال":"Strong lesson match");
                        captureMessage=Arabic?"المقطع مطابق لنطق الدرس":"The short sound matches the lesson.";
                        scoring=false;yield break;
                    }
                }
                ApplyTrialScore(result.accuracy,result.focus,result.error,evaluator,audio,target,clip);
            }
            else if(result!=null && (result.status=="noisy" || result.status=="no_speech")){
                scoring=false;practiceGrade=0;
                captureMessage=result.status=="noisy"?(Arabic?"الدوشة عالية. جرّبي مكان أهدى وسجّلي تاني.":"Too noisy to grade. Move closer and try again."):
                    (Arabic?"مفيش كلام واضح. راجعي المايك وسجّلي تاني.":"No speech detected. Check the microphone and retry.");
            }else if(result!=null && (result.status=="key" || result.status=="quota")){
                trialSession=null;trialSounds=false;
                trialMessage=result.status=="quota"?TrialName+" · quota used up":TrialName+" · check API key";
                lastTakeSource=trialMessage+" · offline";
                Toast(trialMessage);
            }else{
                if(req.responseCode==403 || req.result==UnityWebRequest.Result.ConnectionError){
                    trialSession=null;
                    lastTakeSource=TrialName+" · "+(Arabic?"الاتصال مقطوع، تقييم محلي":"disconnected · offline");
                }else lastTakeSource=TrialName+(result?.status=="slow"?" · rate limit · offline":" · ungraded · offline");
            }
        }
    }
}
