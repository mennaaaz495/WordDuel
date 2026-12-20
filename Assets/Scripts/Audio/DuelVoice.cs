using System;
using System.Collections;
using System.IO;
using UnityEngine;

public sealed partial class OnlineDuel
{
    const string WebMicrophoneNote="Microphone recording is unavailable in WebGL.";
    static bool CanUseMicrophone=>Application.platform!=RuntimePlatform.WebGLPlayer;
    readonly PeerJudge peerJudge=new();
    float[] micWindow=new float[320];
    string draftWav="",reason="",voiceKey="",listeningTo;
    string captureMessage="";
    VoiceCoach voiceCoach;
    bool Coaching=>state!=null && state.coach && (state.kind=="letterVoice" || state.ownBook && state.kind=="wordVoice");
    int scoreEpoch,practiceGrade;
    bool scoring;
#if !UNITY_WEBGL || UNITY_EDITOR
    float peakMeter;
#endif
    string coachTip="";
    void ResetTake(){
        scoreEpoch++;lastTakeSource="";scoring=false;unratedTake=false;practiceGrade=0;coachTip="";
#if !UNITY_WEBGL || UNITY_EDITOR
        peakMeter=0;
#endif
    }
    bool unratedTake;
    readonly OfflinePhones offlinePhones=new OfflinePhones();
    string PhoneFolder {
        get{
#if UNITY_EDITOR_WIN
            return Path.GetFullPath(Path.Combine(Application.dataPath,"../OfflineCoach/win"));
#elif UNITY_STANDALONE_WIN
            return Path.Combine(Application.dataPath,"OfflineCoach");
#else
            return null;
#endif
        }
    }
    bool HasCoach=>PhoneFolder!=null && File.Exists(Path.Combine(PhoneFolder,"Coach.exe")) &&
        File.Exists(Path.Combine(PhoneFolder,"multilingual.onnx")) && File.Exists(Path.Combine(PhoneFolder,Course+".bin")) &&
        (Learning || File.Exists(Path.Combine(PhoneFolder,"model.int8.onnx")));
    void ContinueUnrated(VoiceCoach judge,string wav,string word,string clip,string message){
        judge.Remember(wav,word,clip,new PhonicsAcoustics.Assessment("unclear",0));
        unratedTake=true;
        captureMessage=message;
    }
    IEnumerator RateTake(){
        int epoch=scoreEpoch;
        scoring=true;
        captureMessage="Recording received. Comparing sounds…";
        var reference=state.kind=="wordVoice"?state.target:state.steps[state.step];
        string isolated=state.step==0?state.soundId:"";
        var recorded=draftWav;
        if(voiceCoach==null){
            IPronunciationJudge recognition=null;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if(!Learning)recognition=new WindowsSpeech(Path.Combine(Application.streamingAssetsPath,"WordDuel","Speech.ps1"));
#endif
            voiceCoach=new VoiceCoach(new LocalPhonicsJudge(),new ExampleWordJudge(recognition,Course));
        }
        var evaluator=voiceCoach;
        string course=Course,folder=HasCoach?PhoneFolder:null;
        if(!TrialEnabled && string.IsNullOrEmpty(isolated))RestoreCoach();
        while(checkingTrial && epoch==scoreEpoch)yield return null;
        if(epoch!=scoreEpoch)yield break;
        lastTakeSource=Arabic?"تقييم محلي":"Offline scoring";
        bool attempted=TrialAllowed(course,!string.IsNullOrEmpty(isolated));
        if(attempted){
            yield return AssessTrial(epoch,evaluator,recorded,reference,isolated,course);
            if(epoch!=scoreEpoch || !scoring)yield break;
            captureMessage=Arabic?"التقييم السحابي غير مؤكد. بنجرّب التقييم المحلي":TrialName+" unavailable or unclear. Checking offline…";
        }
        var task=System.Threading.Tasks.Task.Run(()=>{
            var grade=evaluator.Assess(recorded,reference,isolated);
            if(folder==null || (grade.Stars>=4 && string.IsNullOrEmpty(isolated)) || grade.Status=="quiet")return grade;
            var phones=offlinePhones.Evaluate(folder,recorded,reference,isolated,course);
            var result=OfflinePhones.Combine(grade,phones);
            if(result.Status=="unavailable")result=new PhonicsAcoustics.Assessment("unclear",1);
            evaluator.Remember(recorded,reference,isolated,result);
            return result;
        });
        while(!task.IsCompleted && epoch==scoreEpoch)yield return null;
        if(epoch!=scoreEpoch)yield break;
        scoring=false;
        if(!task.IsFaulted && task.Result.Status=="unavailable"){
            ContinueUnrated(evaluator,recorded,reference,isolated,"No reliable rating. Listen back or continue ungraded.");yield break;
        }
        if(task.IsFaulted || task.Result.Status=="quiet" || (task.Result.Stars==0 && task.Result.Status!="unclear")){
            captureMessage="Could not compare this take. Retry or practice later.";
            yield break;
        }
        if(task.Result.Status=="unclear"){
            ContinueUnrated(evaluator,recorded,reference,isolated,"Uncertain match. Retry or continue ungraded.");
            yield break;
        }
        practiceGrade=task.Result.Stars;
        coachTip=practiceGrade>=4?"Great match!":practiceGrade==3?"Close! Listen again if you like.":
            task.Result.Status=="vowel"?"Try the vowel again or continue.":"I heard audio but could not confirm the sound.";
        if(task.Result.Status=="phones")coachTip=practiceGrade>=4?"Offline AI · Good sound match!":
            practiceGrade==3?"Offline AI · Close. Try matching the example.":"Offline AI · Listen and compare the sounds.";
        if(task.Result.Status=="other")coachTip=string.IsNullOrEmpty(isolated)?"I heard a different word. Listen and compare.":"Listen to the short sound again. Skip the example word.";
        if(Arabic && course=="ar")coachTip=practiceGrade>=4?"نطق قريب من المثال":practiceGrade==3?"قريبة، اسمعي المثال تاني":"قارني تسجيلك بالكلمة كاملة";
        if(attempted)coachTip=(Arabic?"تقييم محلي · ":"Offline · ")+coachTip;
        captureMessage=practiceGrade>=3?"Listen back, retry or continue.":state.solo?"Retry or continue without mastery credit.":"Retry or send it to your opponent.";
    }
    float recordingStart,captureRequested,voiceLevel,reviewStart;
    int lastCaptureFrame;
    bool askingPermission,captureReady,voiceQueued,voiceSubmitting;
    AudioClip reviewClip,draftPreview;
    Coroutine examplesRoutine;
    string MicChoice {
        get=>PlayerPrefs.GetString("DuelMicrophone","");
        set{PlayerPrefs.SetString("DuelMicrophone",value);PlayerPrefs.Save();}
    }

    IEnumerator BeginRecording()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        Toast(WebMicrophoneNote);
        yield break;
#else
        if(askingPermission || recording || busy || voiceSubmitting || scoring)yield break;
        string original=voiceKey;
        askingPermission=true;
        captureMessage="Checking microphone permission…";
#if UNITY_ANDROID && !UNITY_EDITOR
        if(!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone)){
            var callbacks=new UnityEngine.Android.PermissionCallbacks();
            bool finished=false;
            callbacks.PermissionGranted+=_=>finished=true;callbacks.PermissionDenied+=_=>finished=true;
            UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone,callbacks);
            float until=Time.realtimeSinceStartup+24;
            while(!finished && original==voiceKey && Time.realtimeSinceStartup<until)yield return null;
        }
        bool allowed=UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone);
#else
        if(!Application.HasUserAuthorization(UserAuthorization.Microphone))
            yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
        bool allowed=Application.HasUserAuthorization(UserAuthorization.Microphone);
#endif
        if(allowed && original==voiceKey && wheel && Mine){
            StopExample();
            captureMessage="Starting microphone… Wait for Speak now.";
            if(!Coaching){
                Audio.Play(AudioManager.Cue.MicStart);
                yield return new WaitForSecondsRealtime(.23f);
            }
        }
        askingPermission=false;
        if(original!=voiceKey || !wheel || !Mine || state.reviewing || screens.Current!=ScreenManager.Page.Table)yield break;
        if(!allowed){captureMessage="Microphone permission is off.";yield break;}
        string[] names=Microphone.devices;
        if(names.Length==0){captureMessage="No microphone found.";yield break;}
        device=ChosenDevice(names);
        capture=StartDeviceCapture(device);
        if(!capture){captureMessage="Microphone could not start. Check the device in Settings.";yield break;}
        ResetTake();draftWav="";
        micWindow=new float[Mathf.Max(80,capture.frequency/50)*capture.channels];
        Audio.SetCapturing(true);
        captureRequested=Time.realtimeSinceStartup;
        lastCaptureFrame=0;
        captureReady=false;voiceLevel=0;recording=true;
#endif
    }

#if !UNITY_WEBGL || UNITY_EDITOR
    string ChosenDevice(string[] devices)=>Array.IndexOf(devices,MicChoice)>=0?MicChoice:null;
    static float MicLevel(float rms)=>Mathf.InverseLerp(-62,-16,20*Mathf.Log10(Mathf.Max(.00001f,rms)));
    static AudioClip StartDeviceCapture(string name,bool test=false)
    {
        int low=0,high=0;
        try{Microphone.GetDeviceCaps(name,out low,out high);}
        catch(Exception){}
        int preferred=high>0 && low<=high?Mathf.Clamp(DuelVoicePcm.Rate,Mathf.Max(8000,low),Mathf.Max(8000,high)):DuelVoicePcm.Rate;
        int fallback=AudioSettings.outputSampleRate;
        if(fallback<8000 || fallback>192000)fallback=48000;
        if(high>0 && low<=high)fallback=Mathf.Clamp(fallback,Mathf.Max(8000,low),Mathf.Max(8000,high));
        try{
            var clip=Microphone.Start(name,test,test?1:DuelVoicePcm.Seconds,preferred);
            if(clip || preferred==fallback)return clip;
        }catch(Exception){if(preferred==fallback)return null;}
        try{return Microphone.Start(name,test,test?1:DuelVoicePcm.Seconds,fallback);}
        catch(Exception){return null;}
    }

    int CapturePosition()
    {
        try{return Microphone.GetPosition(device);}
        catch(Exception){return 0;}
    }
#endif

    void EndMicrophone()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        if(recording){
            try{Microphone.End(device);}
            catch(Exception){}
        }
#endif
    }

    void StopRecordingAtPosition()=>StopCapture(false);
    void StopAndSubmitRecording()=>StopCapture(true);

    void StopCapture(bool send)
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        FinishRecording(Mathf.Max(lastCaptureFrame,CapturePosition()),send);
#endif
    }

    void FinishRecording(int count,bool send,string problem=null)
    {
        if(!recording)return;
        byte[] wav=null;
        if(capture){
            int rate=capture.frequency,channels=capture.channels;
            int frames=Mathf.Clamp(count,0,Mathf.Min(capture.samples,rate*DuelVoicePcm.Seconds));
            if(problem==null && (long)frames*DuelVoicePcm.Rate < (long)DuelVoicePcm.MinimumFrames*rate)
                problem="That take was too short. Wait for Speak now, then try again.";
            if(problem==null){
                // Read captured frames while the device still owns its clip.
                var samples=new float[frames*channels];
                try{
                    if(capture.GetData(samples,0))wav=DuelVoicePcm.Encode(samples,channels,rate,frames);
                }catch(Exception){}
                if(wav==null)problem="Could not read the microphone. Choose a device in Settings and retry.";
            }
        }
        EndMicrophone();
        recording=false;captureReady=false;voiceLevel=0;
        Audio.SetCapturing(false);
        if(capture)Destroy(capture);
        capture=null;
        if(wav==null){
            captureMessage=problem??"Microphone did not return audio. Try again.";
            return;
        }
        if(draftPreview)Destroy(draftPreview);draftPreview=null;
        problem=DuelVoicePcm.Prepare(wav);
        if(problem!=null){draftWav="";captureMessage=problem;return;}
        draftWav=Convert.ToBase64String(wav);
        captureMessage="Recording ready. Play it back or submit it.";
        if(Coaching)StartCoroutine(RateTake());
        else if(send)SubmitVoice();
        else Audio.Play(AudioManager.Cue.MicStop);
    }

    void Meter()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        if(!recording || !capture)return;
        int pos=CapturePosition();
        lastCaptureFrame=Mathf.Max(lastCaptureFrame,pos);
        float now=Time.realtimeSinceStartup;
        if(!captureReady){
            if(pos<Math.Min(micWindow.Length/capture.channels,capture.samples)){
                if(now-captureRequested>=3)FinishRecording(0,false,"Microphone did not return audio. Try again.");
                return;
            }
            captureReady=true;
            recordingStart=now-pos/(float)capture.frequency;
            captureMessage="Speak now";
        }
        bool ended;
        try{ended=!Microphone.IsRecording(device);}
        catch(Exception){ended=true;}
        float elapsed=now-recordingStart;
        if(ended || elapsed>=DuelVoicePcm.Seconds){
            // Unity resets the position when a non-looping capture finishes naturally.
            int frames=pos==0 && elapsed>=DuelVoicePcm.Seconds-.16f?capture.samples:lastCaptureFrame;
            FinishRecording(frames,false);
            return;
        }
        int windowFrames=micWindow.Length/capture.channels;
        if(pos>=windowFrames && capture.GetData(micWindow,pos-windowFrames)){
            float energy=0;foreach(float x in micWindow)energy+=x*x;
            float rms=Mathf.Sqrt(energy/micWindow.Length);
            float level=MicLevel(rms);
            voiceLevel=Mathf.Max(level,voiceLevel-Time.unscaledDeltaTime*2.5f);
            peakMeter=Mathf.Max(peakMeter,rms);
            captureMessage=peakMeter>=.002f?"Microphone is picking up audio.":elapsed>1?"Very low input. Check your microphone in Settings.":"Speak now";
        }
#endif
    }

    static AudioClip DecodeWav(string wav,out float[] samples)
    {
        samples=PhonicsAcoustics.ReadWave(Convert.FromBase64String(wav),out int rate);
        if(samples==null || samples.Length==0)throw new InvalidDataException("The recording is not a supported PCM WAV.");
        var clip=AudioClip.Create("Duel recording",samples.Length,1,rate,false);
        clip.SetData(samples,0);
        return clip;
    }

    void Listen()
    {
        if(!reviewClip)return;
        speaker.clip=reviewClip;speaker.Play();reviewStart=Time.realtimeSinceStartup;listeningTo=state.audio;
    }

    void PreviewCapture()
    {
        if(string.IsNullOrEmpty(draftWav) || recording || voiceSubmitting)return;
        StopExample();
        if(!draftPreview){
            try{draftPreview=DecodeWav(draftWav,out _);}
            catch(Exception){captureMessage="This recording could not be played.";return;}
        }
        speaker.clip=draftPreview;speaker.Play();
    }

    void StopExample()
    {
        if(examplesRoutine!=null){StopCoroutine(examplesRoutine);examplesRoutine=null;}
        if(speaker)speaker.Stop();
        ReleaseTeachingClip();
        listeningTo=null;demoStep=-1;
    }

    void ClearVoice()
    {
        ResetTake();StopExample();
        if(recording){EndMicrophone();recording=false;if(Audio)Audio.SetCapturing(false);}
        if(capture)Destroy(capture);capture=null;
        if(reviewClip)Destroy(reviewClip);reviewClip=null;
        if(draftPreview)Destroy(draftPreview);draftPreview=null;
        if(speaker)speaker.clip=null;
        draftWav=reason=captureMessage="";heard=false;peerJudge.Listened(null);voiceLevel=0;
        captureReady=voiceQueued=voiceSubmitting=false;
    }

    void SubmitVoice()
    {
        if(string.IsNullOrEmpty(draftWav) || recording || voiceSubmitting || voiceQueued || scoring || (Coaching && practiceGrade==0 && !unratedTake))return;
        voiceQueued=true;
        captureMessage="Submitting recording…";
        DispatchVoice();
    }

    void DispatchVoice()
    {
        if(!voiceQueued || busy)return;
        voiceQueued=false;
        if(state==null || !Mine || state.reviewing || string.IsNullOrEmpty(draftWav) || recording)return;
        voiceSubmitting=true;
        StopExample();
        Send("voice","",draftWav);
    }

    void VoiceSubmissionFailed()
    {
        voiceSubmitting=false;
        if(!string.IsNullOrEmpty(draftWav))captureMessage="Couldn’t submit. Your take is saved. Try Submit recording again.";
    }

    void OnApplicationPause(bool paused)
    {
        if(!paused)return;
        if(recording)StopCapture(false);
        if(listeningTo!=null)StopExample();
    }

    void CheckPlayback()
    {
        if(listeningTo==null || speaker.isPlaying)return;
        if(reviewClip && speaker.clip==reviewClip && state?.audio==listeningTo &&
            Time.realtimeSinceStartup-reviewStart>=reviewClip.length-.035f){
            peerJudge.Listened(listeningTo);heard=true;
        }
        listeningTo=null;
    }
}

