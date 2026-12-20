using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using Debug=UnityEngine.Debug;

public interface ITextToSpeech : IDisposable
{
    IEnumerator Prepare(string story);
    bool Ready { get; }
    float[] WordStarts { get; }
    float Duration { get; }
    void Play();
    bool Playing { get; }
    int CurrentCharacter { get; }
    void Stop();
}

public sealed class FallbackTTS : ITextToSpeech
{
    readonly float wordsPerMinute,pause;
    public bool Ready=>true;
    public float[] WordStarts { get; private set; }
    public float Duration { get; private set; }
    public bool Playing=>false;
    public int CurrentCharacter=>-1;
    public FallbackTTS(float wordsPerMinute,float pause){
        this.wordsPerMinute=wordsPerMinute;this.pause=pause;
    }
    public IEnumerator Prepare(string story){
        var words=Regex.Matches(story,@"\S+").Cast<Match>().ToArray();
        WordStarts=new float[words.Length];
        Duration=0;
        for(int i=0;i<words.Length;i++){
            WordStarts[i]=Duration;
            string word=words[i].Value.TrimEnd('"','\'','”','’',')');
            Duration+=60f/Mathf.Max(1,wordsPerMinute)+
                (word.EndsWith(".") || word.EndsWith("!") || word.EndsWith("?")?pause:0);
        }
        yield break;
    }
    public void Play(){}
    public void Stop(){}
    public void Dispose(){}
}

// Story playback uses operating-system voices and keeps recording/word practice separate.
public sealed class PlatformTTS : ITextToSpeech
{
    readonly AudioSource source;
    readonly DuelSettings settings;
    readonly float nativeVolume;
    AudioClip clip;
    string text;
    public bool Ready { get; private set; }
    public float[] WordStarts { get; private set; }
    public float Duration { get; private set; }
    public PlatformTTS(AudioSource source,DuelSettings settings,float nativeVolume){
        this.source=source;this.settings=settings;this.nativeVolume=nativeVolume;
    }

    public IEnumerator Prepare(string story){
        text=story;
#if UNITY_ANDROID && !UNITY_EDITOR
        try { InitAndroid(); } catch(AndroidJavaException e){Debug.LogWarning(e.Message);}
        float until=Time.realtimeSinceStartup+settings.storyVoiceTimeout;
        while(engine!=null && status==int.MinValue && Time.realtimeSinceStartup<until)yield return null;
        if(engine!=null && status==0){
            try { Ready=SelectOfflineAndroidVoice(); } catch(AndroidJavaException e){Debug.LogWarning(e.Message);}
        }
#elif UNITY_IOS && !UNITY_EDITOR
        Ready=DuelStoryAvailable()!=0;
#else
        if(Application.platform!=RuntimePlatform.WindowsEditor && Application.platform!=RuntimePlatform.WindowsPlayer)yield break;
        string script=Path.Combine(Application.streamingAssetsPath,"WordDuel","Speech.ps1");
        int rate=settings.storyWindowsRate;
        float pause=settings.storySentencePause,pitch=settings.storyNativePitch;
        var task=Task.Run(()=>RenderWindows(script,story,rate,pause,pitch));
        float until=Time.realtimeSinceStartup+settings.storyVoiceTimeout;
        while(!task.IsCompleted && Time.realtimeSinceStartup<until)yield return null;
        if(!task.IsCompleted || task.IsFaulted || task.Result.samples==null)yield break;
        var result=task.Result;
        clip=AudioClip.Create("Offline story narration",result.samples.Length,1,result.rate,false);
        clip.SetData(result.samples,0);
        WordStarts=result.starts;
        Duration=clip.length;
        Ready=true;
#endif
        yield break;
    }

    public void Play(){
        if(!Ready)return;
#if UNITY_ANDROID && !UNITY_EDITOR
        try {
            var sentences=Regex.Matches(text,@"[^.!?]+[.!?]*").Cast<Match>().ToArray();
            using(var bundle=new AndroidJavaObject("android.os.Bundle")){
                bundle.Call("putFloat","volume",nativeVolume);
                for(int i=0;i<sentences.Length;i++){
                string trimmed=sentences[i].Value.TrimStart();
                int start=sentences[i].Index+sentences[i].Length-trimmed.Length;
                if(engine.Call<int>("speak",trimmed.TrimEnd(),i==0?0:1,bundle,"duel-story-"+start)!=0){
                    Ready=false;Stop();break;
                }
                    if(i+1<sentences.Length)
                        engine.Call<int>("playSilentUtterance",(long)(settings.storySentencePause*1000),1,"duel-pause-"+i);
                }
            }
        }catch(AndroidJavaException e){Ready=false;Debug.LogWarning(e.Message);}
#elif UNITY_IOS && !UNITY_EDITOR
        DuelStorySpeak(text,settings.storyNativeRate,settings.storyNativePitch,settings.storySentencePause,nativeVolume);
#else
        if(clip){source.clip=clip;source.Play();}
#endif
    }
    public bool Playing {
        get {
#if UNITY_ANDROID && !UNITY_EDITOR
            return Ready && engine!=null && engine.Call<bool>("isSpeaking");
#elif UNITY_IOS && !UNITY_EDITOR
            return Ready && DuelStorySpeaking()!=0;
#else
            return source && source.isPlaying && source.clip==clip;
#endif
        }
    }
    public int CurrentCharacter {
        get {
#if UNITY_ANDROID && !UNITY_EDITOR
            return progress==null?-1:progress.Call<int>("getCharacter");
#elif UNITY_IOS && !UNITY_EDITOR
            return DuelStoryCharacter();
#else
            return -1;
#endif
        }
    }
    public void Stop(){
#if UNITY_ANDROID && !UNITY_EDITOR
        if(engine!=null)engine.Call<int>("stop");
#elif UNITY_IOS && !UNITY_EDITOR
        DuelStoryStop();
#else
        if(source && source.clip==clip){source.Stop();source.clip=null;}
#endif
    }
    public void Dispose(){
        Stop();
#if UNITY_ANDROID && !UNITY_EDITOR
        if(engine!=null){engine.Call("shutdown");engine.Dispose();engine=null;}
        progress?.Dispose();progress=null;
#endif
        if(clip)UnityEngine.Object.Destroy(clip);
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    AndroidJavaObject engine,progress;
    volatile int status=int.MinValue;
    sealed class InitListener : AndroidJavaProxy {
        readonly PlatformTTS owner;
        public InitListener(PlatformTTS owner):base("android.speech.tts.TextToSpeech$OnInitListener"){this.owner=owner;}
        public void onInit(int value){owner.status=value;}
    }
    void InitAndroid(){
        using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
            engine=new AndroidJavaObject("android.speech.tts.TextToSpeech",activity,new InitListener(this));
    }
    bool SelectOfflineAndroidVoice(){
        using(var voices=engine.Call<AndroidJavaObject>("getVoices"))
        using(var items=voices?.Call<AndroidJavaObject>("iterator")){
            if(items==null)return false;
            while(items.Call<bool>("hasNext")){
                using(var voice=items.Call<AndroidJavaObject>("next"))
                using(var locale=voice.Call<AndroidJavaObject>("getLocale")){
                    if(locale.Call<string>("getLanguage")!="en" || voice.Call<bool>("isNetworkConnectionRequired"))continue;
                    using(var features=voice.Call<AndroidJavaObject>("getFeatures"))
                        if(features!=null && features.Call<bool>("contains","notInstalled"))continue;
                    if(engine.Call<int>("setVoice",voice)!=0)continue;
                    engine.Call<int>("setSpeechRate",settings.storyNativeRate);
                    engine.Call<int>("setPitch",settings.storyNativePitch);
                    progress=new AndroidJavaObject("com.wordduel.storyvoice.DuelSpeechProgress");
                    engine.Call<int>("setOnUtteranceProgressListener",progress);
                    return true;
                }
            }
        }
        return false;
    }
#endif
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")]static extern int DuelStoryAvailable();
    [DllImport("__Internal")]static extern void DuelStorySpeak(string story,float rate,float pitch,float pause,float volume);
    [DllImport("__Internal")]static extern int DuelStorySpeaking();
    [DllImport("__Internal")]static extern int DuelStoryCharacter();
    [DllImport("__Internal")]static extern void DuelStoryStop();
#endif

    static (float[] samples,int rate,float[] starts) RenderWindows(string script,string story,int rate,float pause,float pitch){
        string stem=Path.Combine(Path.GetTempPath(),"word-duel-story-"+Guid.NewGuid().ToString("N"));
        string input=stem+".txt",output=stem+".wav";
        try{
            File.WriteAllText(input,story,new UTF8Encoding(true));
            string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),@"WindowsPowerShell\v1.0\powershell.exe");
            int pitchPercent=(int)Math.Round((pitch-1)*100);
            string tuning="rate="+rate.ToString(CultureInfo.InvariantCulture)+":"+pause.ToString(CultureInfo.InvariantCulture)+
                ":"+pitchPercent.ToString(CultureInfo.InvariantCulture);
            // Only temporary file paths and numeric settings go on the command line.
            using(var process=Process.Start(new ProcessStartInfo{
                FileName=exe,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,
                Arguments=$"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{script}\" story \"{output}\" \"{input}\" \"{tuning}\""
            })){
                var markers=process.StandardOutput.ReadToEndAsync();
                if(!process.WaitForExit(16000)){process.Kill();return default;}
                if(process.ExitCode!=0)return default;
                float[] frames=PhonicsAcoustics.ReadWave(File.ReadAllBytes(output),out int frequency);
                float[] timing=markers.Result.Trim().Split(new[]{','},StringSplitOptions.RemoveEmptyEntries)
                    .Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();
                return (frames,frequency,timing);
            }
        }finally{
            File.Delete(input);File.Delete(output);
        }
    }
}
public sealed class CloudTTS : ITextToSpeech
{
    public bool Ready=>false;
    public float[] WordStarts=>null;
    public float Duration=>0;
    public bool Playing=>false;
    public int CurrentCharacter=>-1;
    public IEnumerator Prepare(string story){yield break;}
    public void Play(){}
    public void Stop(){}
    public void Dispose(){}
}
