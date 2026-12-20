using System;
using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using static ScreenManager;

public sealed partial class OnlineDuel
{
    bool victoryPlaying, ownsVictorySlow, victoryCameraCaptured;
    float savedTimeScale;
    Coroutine victoryRun,storyPreparation;
    ITextToSpeech narrator;
    RectTransform victoryOverlay,storyPage;
    TextMeshProUGUI storyWords,storyCaption;
    Transform victoryBook;
    Vector3 victoryBookHome,victoryEye;
    Quaternion victoryBookRotation,victoryLook;
    AudioSource storyAudio;
    RectTransform[] confetti;
    float confettiStart;
    bool HasVictoryCamera=>victoryPlaying;

    void SetupVictory(){
        storyAudio=Audio.Source(AudioManager.Bus.Voice);
        storyAudio.volume=settings.storyVoiceVolume;
        store.GameOver+=s=>{
            if(s.reason=="story_complete" && !string.IsNullOrWhiteSpace(VictoryStory(s)))
                StartVictory(s,true);
        };
    }
    static string VictoryStory(State s)=>s.winner==s.seat?s.story:s.winner>=0?s.otherStory:
        (!string.IsNullOrWhiteSpace(s.story)?s.story:s.otherStory);

    void StartVictory(State snapshot,bool fanfare){
        StopVictory();
        string story=VictoryStory(snapshot);
        if(string.IsNullOrWhiteSpace(story))return;
        victoryPlaying=true;
        if(panel)panel.gameObject.SetActive(false);
        overlay.SetAsLastSibling();
        victoryOverlay=Box(overlay,"Victory sequence",0,0,1672,941);
        bool winner=snapshot.winner==snapshot.seat;
        if(!winner)Art(victoryOverlay,null,new Color(0,0,.07f,settings.victoryLoserDim));
        Label(victoryOverlay,winner?"VICTORY":snapshot.winner<0?"MATCH COMPLETE":"GOOD EFFORT",420,100,832,104,64,settings.gold);
        Btn(victoryOverlay,"Skip",1470,821,160,60,FinishVictory);
        if(fanfare)MakeConfetti();
        storyCaption=Label(victoryOverlay,"",330,726,1012,82,34,settings.cream);
        storyCaption.richText=true;storyCaption.gameObject.SetActive(captions);
        if(captions)Art(Box(victoryOverlay,"Story backing",310,720,1052,94),null,settings.ink)
            .transform.SetSiblingIndex(storyCaption.transform.GetSiblingIndex());
        victoryRun=StartCoroutine(VictorySequence(snapshot,story,fanfare));
    }
    IEnumerator VictorySequence(State snapshot,string story,bool fanfare){
        yield return null;
        if(glide!=null){StopCoroutine(glide);glide=null;}
        travelling=readingBook=false;
        if(spread)spread.gameObject.SetActive(false);
        if(farSpread)farSpread.gameObject.SetActive(false);
        var view=table.View.transform;
        victoryEye=view.position;victoryLook=view.rotation;victoryCameraCaptured=true;
        victoryBook=(snapshot.winner<0 || snapshot.winner==snapshot.seat?nearCards[0]:farCards[0]).parent.Find("Story book");
        Vector3 focus=table.Center;
        if(victoryBook){
            victoryBookHome=victoryBook.position;victoryBookRotation=victoryBook.rotation;
            storyPage=PageCanvas(victoryBook,760,420,"Victory story pages",out Bounds bounds);
            focus=bounds.center;
            storyPage.SetParent(victoryBook,true);
            Art(storyPage,null,settings.parchment);
            storyWords=Label(storyPage,"",25,28,710,364,38,settings.ink);
            storyWords.richText=true;
        }
        table.BeginCelebration(focus);
        if(fanfare && !Visuals.ReduceMotion){
            savedTimeScale=Time.timeScale;
            Time.timeScale=settings.victorySlowMotion;
            ownsVictorySlow=true;

        }
        if(fanfare && snapshot.winner==snapshot.seat)Audio.Play(AudioManager.Cue.Cheer,.55f);
        if(Course=="zh")story=string.Join(" ",story.Select(c=>c.ToString()));
        Match[] tokens=Regex.Matches(story,@"\S+").Cast<Match>().ToArray();
        string[] words=tokens.Select(m=>m.Value).ToArray();
        ITextToSpeech prepared=Learning?(ITextToSpeech)new FallbackTTS(settings.storyWordsPerMinute,settings.storySentencePause):new PlatformTTS(storyAudio,settings,Audio.NativeVoiceVolume);
        narrator=prepared;
        storyPreparation=StartCoroutine(prepared.Prepare(story));
        float start=Time.unscaledTime;
        Vector3 direction=victoryEye-focus;
        direction.y=0;
        if(direction.sqrMagnitude<.01f)direction=Vector3.back;
        direction=direction.normalized;
        Vector3 cameraOrbit=focus+direction*settings.victoryOrbitRadius+Vector3.up*settings.victoryCameraHeight;
        bool burst=false;
        float intro=Visuals.ReduceMotion?.35f:settings.victoryOrbitTime;
        while(Time.unscaledTime-start<intro){
            float elapsed=Time.unscaledTime-start;
            float progress=Mathf.Clamp01(elapsed/intro);
            if(ownsVictorySlow && elapsed>=settings.victorySlowTime)RestoreTime();
            float lift=Visuals.ReduceMotion?0:DuelTween.EaseInOutCubic(progress)*settings.victoryBookLift;
            Vector3 lifted=focus+Vector3.up*lift;
            if(victoryBook)victoryBook.SetPositionAndRotation(victoryBookHome+Vector3.up*lift,
                victoryBookRotation*Quaternion.Euler(0,progress*settings.victoryBookTwist,0));
            Vector3 orbit=lifted+Quaternion.Euler(0,progress*settings.victoryOrbitAngle,0)*(direction*settings.victoryOrbitRadius)+Vector3.up*settings.victoryCameraHeight;
            cameraOrbit=Vector3.Lerp(victoryEye,orbit,DuelTween.EaseInOutCubic(progress));
            if(!Visuals.ReduceMotion)view.SetPositionAndRotation(cameraOrbit,Quaternion.Slerp(victoryLook,
                Quaternion.LookRotation(lifted-orbit),DuelTween.EaseInOutCubic(progress)));
            else if(victoryBook){
                Vector3 eye=focus+direction*settings.victoryOrbitRadius+Vector3.up*settings.victoryCameraHeight;
                view.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));
            }
            float crownProgress=Mathf.Clamp01((progress-.22f)/.44f);
            table.CelebrationPose(lifted,elapsed,progress,Visuals.ReduceMotion?crownProgress:DuelTween.EaseOutBack(crownProgress),false);
            if(fanfare && !burst && progress>=.44f){table.VictoryFireworks();burst=true;confettiStart=Time.unscaledTime;}
            DrawConfetti();
            yield return null;
        }
        RestoreTime();
        yield return storyPreparation;
        storyPreparation=null;
        var timing=new FallbackTTS(settings.storyWordsPerMinute,settings.storySentencePause);
        yield return timing.Prepare(story);
        Audio.SetNarrating(true);
        if(prepared.Ready)prepared.Play();
        bool voice=prepared.Ready;
        if(!voice){prepared.Dispose();narrator=timing;}
        float[] marks=voice && prepared.WordStarts?.Length==words.Length?prepared.WordStarts:timing.WordStarts;
        float length=voice && prepared.Duration>0?prepared.Duration:timing.Duration;
        start=Time.unscaledTime;
        int index=-1;
        float readingLift=Visuals.ReduceMotion?0:settings.victoryBookLift;
        Vector3 readingFocus=focus+Vector3.up*readingLift;
        Vector3 push=Vector3.Lerp(cameraOrbit,readingFocus,settings.storyPushFraction);
        do{
            float elapsed=Time.unscaledTime-start;
            float reading=Visuals.ReduceMotion?0:Mathf.Clamp01(elapsed/Mathf.Max(.1f,length));
            Vector3 floating=Visuals.ReduceMotion?Vector3.zero:Vector3.up*(settings.victoryFloatHeight*Mathf.Sin(elapsed*settings.victoryFloatSpeed));
            if(victoryBook)victoryBook.position=victoryBookHome+Vector3.up*readingLift+floating;
            Vector3 point=readingFocus+floating;
            Vector3 eye=Vector3.Lerp(cameraOrbit,push,DuelTween.EaseInOutCubic(reading));
            if(!Visuals.ReduceMotion)view.SetPositionAndRotation(eye,Quaternion.LookRotation(point-eye));
            table.CelebrationPose(point,elapsed,1,1,true);
            int character=voice?prepared.CurrentCharacter:-1;
            while(index+1<marks.Length && (character>=0?tokens[index+1].Index<=character:elapsed>=marks[index+1])){
                index++;
                RenderStoryWords(words,index);
                if(!voice)Audio.Play(AudioManager.Cue.Page,settings.victoryWhooshVolume);
                if(Regex.IsMatch(words[index],@"[.!?][""')\u201d\u2019]*$"))
                    table.StoryPunctuation(point,words[index].Contains("!"));
            }
            yield return null;
        }while(Time.unscaledTime-start<length || (voice && prepared.Playing && Time.unscaledTime-start<length+settings.storyVoiceTimeout));
        yield return new WaitForSecondsRealtime(settings.storyEndHold);
        victoryRun=null;
        FinishVictory();
    }
    void RenderStoryWords(string[] words,int index){
        if(Course=="ar"){
            if(storyWords)SetUiText(storyWords,string.Join(" ",words.Take(index+1)),true);
            SetUiText(storyCaption,words[Mathf.Clamp(index,0,words.Length-1)],true);
            return;
        }
        int start=Mathf.Max(0,(index/20)*20);
        if(storyWords){
            string gold=ColorUtility.ToHtmlStringRGB(settings.gold);
            storyWords.text=string.Join(" ",words.Skip(start).Take(20).Select((word,i)=>{
                string safe=word.Replace("<","＜").Replace(">","＞");
                return start+i==index?"<mark=#2D170C><color=#"+gold+">"+safe+"</color></mark>":safe;
            }));
        }
        int captionStart=Mathf.Max(0,index-3);
        string highlight=ColorUtility.ToHtmlStringRGB(settings.gold);
        storyCaption.text=string.Join(" ",words.Skip(captionStart).Take(7).Select((word,i)=>{
            string safe=word.Replace("<","＜").Replace(">","＞");
            return captionStart+i==index?"<color=#"+highlight+"><b>"+safe+"</b></color>":safe;
        }));
    }
    void MakeConfetti(){
        confettiStart=float.PositiveInfinity;
        confetti=new RectTransform[Visuals.ReduceMotion?0:Mathf.RoundToInt(settings.victoryUiConfetti*Visuals.Density)];
        for(int i=0;i<confetti.Length;i++){
            var flake=Box(victoryOverlay,"Gold confetti",0,0,9+(i%4)*3,14);
            Art(flake,null,i%3==0?settings.parchment:settings.gold);
            flake.gameObject.SetActive(false);
            confetti[i]=flake;
        }
    }
    void DrawConfetti(){
        if(confetti==null || float.IsPositiveInfinity(confettiStart))return;
        for(int i=0;i<confetti.Length;i++){
            float elapsed=Time.unscaledTime-confettiStart-(i%8)*.035f;
            var flake=confetti[i];
            bool active=elapsed>=0 && elapsed<settings.victoryUiConfettiTime;
            flake.gameObject.SetActive(active);
            if(!active)continue;
            float spread=((i*67)%181-90)*7;
            flake.anchoredPosition=new Vector2(836+spread*elapsed,-165+(195+i%11*16)*elapsed-250*elapsed*elapsed);
            flake.localRotation=Quaternion.Euler(0,0,i*34+elapsed*220);
        }
    }
    void RestoreTime(){
        if(ownsVictorySlow){Time.timeScale=savedTimeScale;ownsVictorySlow=false;}
    }
    void FinishVictory(){
        StopVictory();
        if(state?.phase=="Result")Show(Page.Result);
    }
    void StopVictory(){
        if(victoryRun!=null){StopCoroutine(victoryRun);victoryRun=null;}
        if(storyPreparation!=null){StopCoroutine(storyPreparation);storyPreparation=null;}
        narrator?.Dispose();narrator=null;
        RestoreTime();
        if(victoryBook)victoryBook.SetPositionAndRotation(victoryBookHome,victoryBookRotation);
        victoryBook=null;
        if(storyPage)Destroy(storyPage.gameObject);
        storyPage=null;
        if(victoryOverlay)Destroy(victoryOverlay.gameObject);
        victoryOverlay=null;confetti=null;
        if(victoryPlaying && Audio)Audio.SetNarrating(false);
        if(victoryPlaying && table){
            table.EndCelebration();
            if(victoryCameraCaptured)table.View.transform.SetPositionAndRotation(victoryEye,victoryLook);
        }
        victoryCameraCaptured=false;
        victoryPlaying=false;
    }
}
