using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ScreenManager;

public sealed partial class OnlineDuel
{
    RectTransform wheel,card,playhead,karaoke,referee;
    RectTransform[] orbs,meters;
    TextMeshProUGUI syllable,example,clockLabel,feedback,captureStatus;
    Button previewBtn,saveTakeBtn;
    string displayedCaptureMessage;
    Button recordBtn,stopBtn,redoBtn,submitBtn,hearBtn,skipBtn;
    PhonicsGraphic countdown,mouth;
    float wheelStart,retryShakeUntil;
    int demoStep=-1;
    UnityEngine.UI.Button deferPractice;
    string promptedVoice="";
    TextMeshProUGUI sung;
    RectTransform sweepMask;
    readonly string[] vowelExamples={"apple · ant","egg · end","ink · igloo","ox · olive","up · umbrella"};
    string[] Steps {
        get{
            if(state.steps!=null && state.steps.Length>0)return state.steps;
            if(state.kind=="wordVoice")return new[]{state.target};
            var values=new string[5];
            for(int i=0;i<5;i++)values[i]="AEIOU".Contains(state.target)?"AEIOU"[i].ToString():state.target+"aeiou"[i];
            return values;
        }
    }
    PhonicsGraphic Shape(Transform parent,string name,float x,float y,float w,float h,PhonicsGraphic.Style style,Color color){
        var r=Box(parent,name,x,y,w,h);
        var g=r.gameObject.AddComponent<PhonicsGraphic>();g.style=style;g.color=color;g.raycastTarget=false;return g;
    }
    string[] visibleSteps;
    string[] lessonRow;
    bool WordLesson=>lessonRow!=null;
    string WordProgress=>
        Arabic?"كلمة "+(state.step+1)+" / "+visibleSteps.Length+"  ·  اسمعي "+lessonRow[2]:
        Tr("Word {0} / {1} · Hear {2}",state.step+1,visibleSteps.Length,lessonRow[2]);

    bool HasExampleWords=>state.exampleWords!=null && state.exampleWords.Length==visibleSteps.Length;
    string ExampleWord=>HasExampleWords?state.exampleWords[state.step]:"";
    RectTransform coachRating;
    Button compareBtn;
    readonly PhonicsGraphic[] gradeShapes=new PhonicsGraphic[5];
    TMPro.TMP_Text coachStars,coachFeedback;
    int renderedStars;
    AudioClip CoachClip(int index)=>index==0 && !string.IsNullOrEmpty(state.soundId)?
        Resources.Load<AudioClip>((state.ownBook?"CardSounds/":"Phonics/")+state.soundId):
        LessonSound(state.kind=="wordVoice"?state.target:state.steps[index]);
    bool IsPerStep=>state.perVowel && state.kind=="letterVoice" && (Coaching || visibleSteps.Length>1);
    TextMeshProUGUI takeSourceLabel,listenTitle,listenText;
    string previousSource;
    AudioClip teachingClip;
    void VoiceScreen(){
        takeSourceLabel=listenTitle=listenText=null;previousSource=null;
        compareBtn=null;coachRating=null;renderedStars=-1;wheel=panel;wheelStart=Time.unscaledTime;demoStep=-1;skipBtn=null;
        visibleSteps=Steps;
        lessonRow=null;
        if(state.ownBook && state.kind=="letterVoice" && state.course=="en" && string.IsNullOrEmpty(state.soundId))
            lessonRow=PhonicsWords.Lesson(state.target).Find(row=>row[1]==visibleSteps[state.step]);
        if(state.ownBook && state.kind=="letterVoice" && Course=="ar" && string.IsNullOrEmpty(state.soundId)){
            var sound=DuelCourse.CardSound("ar",state.target);
            var tips=ArabicArticulation(state.target);
            lessonRow=new[]{state.target,ExampleWord,sound[3],sound[2],tips[0],tips[1]};
        }
        bool review=!Mine && state.reviewing;
        bool learner=Mine && !state.reviewing;
        bool required=state.guided && state.phase=="Play" && state.kind=="letterVoice";
        var shade=Box(wheel,"Full-screen backdrop",-8192,-8192,18056,17325);
        Art(shade,null,settings.ink,true);
        Label(wheel,review?"Pronunciation review":WordLesson && learner?(Arabic?"دورك · سجّلي الكلمة كاملة":"Your turn · record the whole word"):required?(Mine?"Your turn · pronounce the lost letter":"Opponent’s turn · pronunciation"):
            state.kind=="wordVoice"?"Word practice":"Phonics Wheel",40,20,1200,85,48,settings.gold);
        if((required || HasExampleWords) && !review){
            var instructions=Box(wheel,"Pronunciation instructions",52,163,471,292);
            Surface(instructions,DuelButtonFace.Style.Panel);
            Label(instructions,Tr("Lost letter: {0}",state.target),20,22,431,57,34,settings.gold);
            Label(instructions,WordLesson?WordProgress:state.ownBook?Tr("Record the sound only"):Coaching?Tr(state.step==0 && visibleSteps.Length==2?"1 / 2 · Sound":visibleSteps.Length==2?"2 / 2 · Word":"Word practice"):Tr("Sound {0} of {1}",state.step+1,visibleSteps.Length),20,84,431,48,25);
            Label(instructions,WordLesson?Tr(Mine?"Record only “{0}”.":"Listen for “{0}”.",ExampleWord):state.ownBook?Tr("Say the sound “{0}”.",visibleSteps[0]):HasExampleWords?(Mine?Tr(Coaching && state.step==0 && visibleSteps.Length==2?"Say the sound “{0}”.":"Record only “{0}”.",ExampleWord):Tr("Listen for “{0}”.",ExampleWord)):
                "Listen, then repeat.",20,138,431,61,29,settings.gold);
            if(required || state.ownBook)Label(instructions,WordLesson?lessonRow[Arabic?5:4]:state.ownBook?Tr("Listen only · {0}",ExampleWord):Coaching?(visibleSteps.Length==2 && state.step==0?Tr("Next word · {0}",visibleSteps[1]):"Finish this word to pass the turn."):"Finish all five examples to earn +2 and pass the turn.",
                20,207,431,62,21);
        }
        Btn(wheel,"Settings",1428,34,193,58,()=>{if(!recording){StopExample();Show(Page.Settings);}});
        string prompt=required && Arabic?RequiredPhonicsHint(learner,review):state.notice;
        feedback=Label(wheel,prompt,162,835,1348,47,22,settings.gold);
        if(HasExampleWords && Mine && !state.reviewing)
            SetUiText(feedback,(state.notice??"").StartsWith("Try again. I heard")?
                state.notice+" "+Tr("Listen again: {0}.",PhonicsWords.Guide(ExampleWord)?[1]??visibleSteps[state.step].ToUpperInvariant()):
                string.IsNullOrWhiteSpace(state.notice) || state.notice.StartsWith("Listen, then repeat")
                ?Tr("Listen to the sound and example, then say only “{0}”.",ExampleWord):state.notice);
        if(Coaching && learner)SetUiText(feedback,state.notice=="Retry or practice later."?state.notice:WordLesson?Tr("Record only “{0}”.",ExampleWord):"Listen first. Record just the part shown.");
        captureStatus=null;displayedCaptureMessage=null;
        referee=Box(wheel,"Referee",571,887,530,43);Art(referee,null,settings.ink);
        takeSourceLabel=Label(referee,state.solo?Coaching?"Estimated sound match":"Offline speech check":"Opponent reviews your recording",0,0,530,43,20,settings.dim);
        if(review){ReviewPanel();return;}
        BuildWheel();
        if(state.kind=="wordVoice" && Coaching)
            Label(wheel,Meaning(state.target),60,465,460,81,34,settings.gold,true);
        if(HasExampleWords){
            if(Coaching || Learning)Label(wheel,Meaning(ExampleWord),60,465,460,81,34,settings.gold,true);
            var tip=Learning || Coaching?null:PhonicsWords.Guide(ExampleWord);
            if(tip!=null)Label(wheel,tip[4],60,465,460,81,23,settings.cream);
            var picture=Resources.Load<Texture2D>("PhonicsImages/"+ExampleWord);
            if(picture)Art(Box(wheel,"Word picture",1345,192,180,180),picture);
        }
        if(state.guided && learner && !required && !HasExampleWords && !Coaching)Label(wheel,state.kind=="letterVoice"?"Clear this letter for +2. Two tries per sound.":"Say the practice word for +4. Two tries.",65,547,467,91,26,settings.gold);
        if(Coaching && learner){
            coachRating=Box(wheel,"Practice rating",1098,418,512,145);
            Surface(coachRating,DuelButtonFace.Style.Panel);
            for(int i=0;i<5;i++)gradeShapes[i]=Shape(coachRating,"Rating star",46+i*60,13,50,46,PhonicsGraphic.Style.Star,settings.dim);
            coachStars=Label(coachRating,"",350,6,134,61,34,settings.gold);
            compareBtn=Btn(wheel,"Hear example",72,558,380,66,()=>{if(!recording){StopExample();examplesRoutine=StartCoroutine(HearExample());}});
            compareBtn.gameObject.SetActive(false);
            coachFeedback=Label(coachRating,"",12,68,488,69,22);
            coachRating.gameObject.SetActive(false);
        }
        if(!Coaching && learner && state.phonicsStars>0){
            var rating=Box(wheel,"Recording stars",1090,439,470,95);
            Art(rating,null,settings.ink);
            Label(rating,Tr("Last attempt: {0}",state.phonicsTarget),12,2,446,41,24,settings.cream);
            int stars=Mathf.Clamp(state.phonicsStars,1,5);
            for(int i=0;i<5;i++)Shape(rating,"Pronunciation star",48+i*50,48,39,37,
                PhonicsGraphic.Style.Star,i<stars?settings.gold:new Color(.28f,.32f,.41f));
            Label(rating,stars+"/5",326,44,110,45,28,settings.cream);
        }
        if(state.retryCount>0 && (state.notice??"").StartsWith("Try again")){
            var token=card;
            feedback.color=settings.red;
            tween.Replace(token,(settings.shake,t=>{
                if(token)token.GetComponent<RawImage>().color=Color.Lerp(settings.red,Color.white,t);
            }));
            retryShakeUntil=Time.unscaledTime+settings.shake;
        }
        if(!learner){
            Label(wheel,Mine?"Waiting for your opponent to review":state.solo?"Listen to the computer’s attempt.":"Listening to the other player…",360,704,952,75,32,settings.gold);
            return;
        }
        const float row=694, height=102;
        hearBtn=Btn(wheel,"Hear example",65,row,348,height,()=>{if(!recording){StopExample();examplesRoutine=StartCoroutine(HearExample());}});
        deferPractice=null;
        if(state.guided){
            deferPractice=Btn(wheel,"Practice later · no grade",1285,578,325,69,()=>{if(!busy && !recording)Send("deferVoice");});
            deferPractice.gameObject.SetActive(!CanUseMicrophone);
        }
        if(!CanUseMicrophone){
            Label(wheel,WebMicrophoneNote,466,row,660,height,24,settings.gold);
            if(!required)Btn(wheel,state.guided?"End practice · 0 points":"Skip with penalty",1265,row,341,height,()=>Send("skipVoice"));
            return;
        }
        recordBtn=Btn(wheel,"Record",445,row,515,height,()=>StartCoroutine(BeginRecording()),primary:true);
        stopBtn=Btn(wheel,Coaching?"Stop & rate":"Stop & submit",445,row,515,height,StopAndSubmitRecording,primary:true);
        submitBtn=Btn(wheel,Coaching?(state.solo?(state.step+1<visibleSteps.Length?"Next · word":"Finish practice"):"Send for review"):"Submit recording",445,row,515,height,SubmitVoice,primary:true);
        saveTakeBtn=Btn(wheel,"Stop to preview",65,row,348,height,StopRecordingAtPosition);
        previewBtn=Btn(wheel,"Play my recording",979,row,300,height,PreviewCapture);
        redoBtn=Btn(wheel,"Re-record",65,row,348,height,()=>StartCoroutine(BeginRecording()));
        if(!required)skipBtn=Btn(wheel,state.guided?"End practice · 0 points":"Skip with penalty",1300,row,306,height,()=>{if(!busy)Send("skipVoice");});
        captureStatus=Label(wheel,"",180,799,1312,36,25,settings.cream);
        meters=new RectTransform[12];
        for(int i=0;i<meters.Length;i++){
            meters[i]=Box(wheel,"Mic level",730+18*i,649,12,34);
            Art(meters[i],null,settings.green);
        }
        countdown=Shape(wheel,"Countdown",1020,621,82,82,PhonicsGraphic.Style.Ring,settings.gold);
        clockLabel=Label(wheel,DuelVoicePcm.Seconds+"s",1020,622,82,80,22);
        if((state.solo || required || Coaching) && !scoring && draftWav=="" && (IsPerStep || Coaching && state.kind=="wordVoice") && promptedVoice!=voiceKey){
            promptedVoice=voiceKey;
            examplesRoutine=StartCoroutine(HearExample());
        }
        TickPhonics();
    }
    string RequiredPhonicsHint(bool learner,bool review){
        string sound=visibleSteps[state.step];
        if(review)return "Listen to the recording, then approve it or ask for another try.";
        if(!learner)return Mine?"Waiting for your opponent to review":"The other player is practicing the sound.";
        string notice=state.notice??"";
        if(notice.Contains("too quiet") || notice.Contains("Too quiet"))return "The recording was too quiet. Check the microphone level, then try again.";
        if(notice.Contains("vowel sounded different") || notice.Contains("Wrong vowel"))
            return Tr("That vowel sounded different. Listen and repeat {0}.",sound);
        if(notice.StartsWith("Try again",StringComparison.Ordinal))
            return Tr("Try this sound again: {0}.",sound);
        return Tr("Listen, then repeat {0}.",sound);
    }
    void BuildWheel(){
        Shape(wheel,"Orbit",608,105,456,456,PhonicsGraphic.Style.Ring,settings.dim);
        orbs=new RectTransform[visibleSteps.Length];
        for(int i=0;i<orbs.Length;i++){
            var orb=Box(wheel,"Vowel",0,0,79,79);orbs[i]=orb;
            Shape(orb,"Orb",0,0,79,79,PhonicsGraphic.Style.Disc,settings.dim);
            Label(orb,WordLesson && orbs.Length==5 && state.target!="Q"?"AEIOU"[i].ToString():Coaching || Learning?(i+1).ToString():orbs.Length==5?"AEIOU"[i].ToString():"W",0,0,79,79,38,settings.cream);
        }
        card=Box(wheel,"Lost letter",748,221,176,218);
        var tex=state.kind=="letterVoice"?Learning?LanguageFace(state.target)[0].GetTexture("_BaseMap"):cardMaterials[state.target[0]-'A'][0].GetTexture("_BaseMap"):null;
        Art(card,tex?tex:key);
        if(!tex)Label(card,state.target,4,16,168,186,52,settings.gold,true);
        if(Coaching){
            var stage=Box(wheel,"Listening stage",636,228,400,210);
            card.gameObject.SetActive(false);
            Surface(stage,DuelButtonFace.Style.Panel);
            listenTitle=Label(stage,"",6,8,388,50,30,settings.gold);
            listenText=Label(stage,"",6,55,388,138,88,settings.cream,true);
            listenText.enableAutoSizing=true;listenText.fontSizeMin=32;listenText.fontSizeMax=88;
            ShowRecordingTarget();
        }
        mouth=Shape(wheel,"Mouth shape",1140,285,116,65,PhonicsGraphic.Style.Mouth,settings.parchment);
        Label(wheel,"Mouth shape",1092,360,212,36,20,settings.dim);
        if(!HasExampleWords && !(state.guided && state.phase=="Play" && state.kind=="letterVoice")){
            Label(wheel,IsPerStep?Tr("Step {0} of {1} · listen, then repeat",state.step+1,visibleSteps.Length):visibleSteps.Length==5?"One recording for all five vowels":"Say the whole word",75,275,432,58,27,settings.cream);
            Label(wheel,Tr("Retries: {0}",state.retryCount),126,337,330,41,22,settings.gold);
        }
        syllable=Label(wheel,"",538,536,596,80,WordLesson?32:57,settings.cream);
        sweepMask=Box(wheel,"Karaoke highlight",538,536,596,80);
        sweepMask.pivot=Vector2.up;sweepMask.anchoredPosition=new Vector2(538,-536);
        sweepMask.gameObject.AddComponent<RectMask2D>();
        sung=Label(sweepMask,"",0,0,596,80,WordLesson?32:57,settings.gold);
        example=Label(wheel,"",506,609,660,38,22);
        karaoke=Box(wheel,"Syllable sweep",696,599,280,5);
        karaoke.pivot=Vector2.up;karaoke.anchoredPosition=new Vector2(696,-599);Art(karaoke,null,settings.gold);
    }
    void ReviewPanel(){
        Label(wheel,state.target,350,120,972,105,70,settings.gold);
        Label(wheel,HasExampleWords?Tr("Listen for “{0}”.",state.ownBook?visibleSteps[state.step]:ExampleWord):
            IsPerStep?visibleSteps[state.step]:string.Join("    ",visibleSteps),180,226,1312,65,38);
        if(string.IsNullOrEmpty(state.audio)){
            playhead=card=null;
            SetUiText(feedback,"Downloading this recording…");
            return;
        }
        if(!reviewClip){
            try{reviewClip=DecodeWav(state.audio,out _);}
            catch(Exception){playhead=card=null;SetUiText(feedback,"This recording could not be played.");return;}
        }
        float[] data=new float[reviewClip.samples];reviewClip.GetData(data,0);
        const int bars=96;
        for(int i=0;i<bars;i++){
            float peak=0;
            for(int n=i*data.Length/bars;n<(i+1)*data.Length/bars;n++)peak=Mathf.Max(peak,Mathf.Abs(data[n]));
            float h=Mathf.Clamp(peak*235,3,143);
            Art(Box(wheel,"Wave",260+i*12,398-h/2,8,h),null,settings.banishColor);
        }
        playhead=Box(wheel,"Play head",258,315,3,165);Art(playhead,null,settings.gold);
        Btn(wheel,"Play recording",614,494,444,66,Listen);
        var chips=new[]{"Too quiet",Coaching && state.kind=="letterVoice"?"Wrong vowel":HasExampleWords?"Different word":"Wrong vowel","Unclear"};
        for(int i=0;i<chips.Length;i++){
            string option=chips[i];
            Btn(wheel,option,371+315*i,586,300,55,()=>{reason=option;SetUiText(feedback,Tr("Reason: {0}",Tr(reason)));});
        }
        approve=Btn(wheel,"Correct",367,682,449,82,()=>Verdict(true));
        reject=Btn(wheel,"Wrong",856,682,449,82,()=>Verdict(false));
        approve.GetComponent<RawImage>().color=settings.green;
        reject.GetComponent<RawImage>().color=settings.red;
        approve.interactable=reject.interactable=peerJudge.Ready(state.audio);
        SetUiText(feedback,"Play the entire recording to unlock review.");
    }
    void Verdict(bool correct){
        if(busy || !peerJudge.Ready(state.audio))return;
        peerJudge.Decide(correct);
        bool accepted=peerJudge.Matches(state.target,state.audio,out _);
        Send(accepted?"approve":"reject",reason);
    }
    static string[] ArabicArticulation(string letter){
        return letter switch{
            "ب" or "م"=>new[]{"Close both lips, then open gently.","اقفلي الشفتين وافتحيهما بهدوء."},
            "ف"=>new[]{"Touch your lower lip with your upper teeth.","لمّسي الشفة السفلى بالأسنان العلوية."},
            "ث" or "ذ" or "ظ"=>new[]{"Let the tongue tip touch the upper front teeth.","قرّبي طرف لسانك من أطراف الأسنان العلوية."},
            "ق"=>new[]{"Raise the back of the tongue for a deep q sound.","ارفعي آخر اللسان للخلف وانطقي القاف بوضوح."},
            "ح" or "ع"=>new[]{"Start in the middle of the throat. Stay relaxed.","الصوت من وسط الحلق من غير ضغط."},
            "خ" or "غ"=>new[]{"Make a gentle sound at the top of your throat.","ابدئي الصوت من أعلى الحلق من غير ضغط."},
            "ص" or "ض" or "ط"=>new[]{"Raise the back of your tongue for a full sound.","ارفعي مؤخرة اللسان لتفخيم الحرف."},
            "س" or "ز"=>new[]{"Keep your teeth close and let the air flow.","قرّبي الأسنان وسيبي الهوا يمر."},
            "ر"=>new[]{"Tap just behind the upper teeth with your tongue.","المسي بطرف لسانك خلف الأسنان العلوية بخفة."},
            "و"=>new[]{"Round your lips at the start.","دوّري الشفتين في بداية الصوت."},
            "ش"=>new[]{"Round the lips slightly and let air out.","ضمّي الشفتين شوية وسيبي الهوا يمر."},
            "ل" or "ن" or "د" or "ت"=>new[]{"Touch just behind the upper teeth with your tongue.","المسي بطرف لسانك خلف الأسنان العلوية."},
            _=>new[]{"Listen for the first vowel. It can change in the word.","ركّزي في حركة أول حرف لأنها ممكن تختلف في الكلمة."}
        };
    }
    void ShowRecordingTarget(){
        if(!listenTitle || !listenText || state==null)return;
        SetUiText(listenTitle,!Mine?(Arabic?"دور المنافس":"Opponent’s turn"):
            WordLesson || state.kind=="wordVoice"?(Arabic?"سجّلي الكلمة":"Record the word"):(Arabic?"سجّلي الصوت":"Record the sound"));
        SetUiText(listenText,visibleSteps[state.step],true);
    }
    void ReleaseTeachingClip(){
        if(!teachingClip)return;
        if(speaker && speaker.clip==teachingClip)speaker.clip=null;
        Destroy(teachingClip);teachingClip=null;
    }
    IEnumerator PlayTeachingPart(string title,string value,AudioClip clip){
        if(!clip){Toast("Example unavailable.");yield break;}
        SetUiText(listenTitle,title);SetUiText(listenText,value,true);
        // Level quiet cues for playback only, keeping the reference WAV and microphone data intact.
        var data=new float[clip.samples*clip.channels];
        if(clip.GetData(data,0)){
            float peak=0;
            foreach(float sample in data)peak=Mathf.Max(peak,Mathf.Abs(sample));
            if(peak>.01f && peak<.78f){
                float gain=Mathf.Min(8,.82f/peak);
                for(int i=0;i<data.Length;i++)data[i]*=gain;
                teachingClip=AudioClip.Create("Listening example",clip.samples,clip.channels,clip.frequency,false);
                if(teachingClip.SetData(data,0))clip=teachingClip;
            }
        }
        yield return new WaitForSecondsRealtime(.18f);
        speaker.clip=clip;speaker.Play();
        yield return new WaitForSecondsRealtime(clip.length+.44f);
        ReleaseTeachingClip();
    }
    IEnumerator HearExample(){
        if((Coaching || Learning) && (state.kind!="wordVoice" || Learning || LessonSound(state.target))){
            demoStep=state.step;
            if(WordLesson){
                if(Course=="en" && state.step==0 && !"AEIOU".Contains(state.target))
                    yield return PlayTeachingPart(Arabic?"صوت الحرف":"Letter sound",state.target,Resources.Load<AudioClip>("CardSounds/initial_"+state.target));
                yield return PlayTeachingPart(Course=="ar"?(Arabic?"صوت الحرف":"Letter sound"):(Arabic?"اسمعي المقطع":"Listen to the sound"),lessonRow[2],Resources.Load<AudioClip>("CardSounds/"+lessonRow[3]));
                yield return PlayTeachingPart(Arabic?"اسمعي الكلمة":"Listen to the word",ExampleWord,LessonSound(ExampleWord));
                ShowRecordingTarget();
                demoStep=-1;examplesRoutine=null;yield break;
            }
            var clip=Coaching?CoachClip(state.step):LessonSound(HasExampleWords?ExampleWord:state.target);
            if(Coaching && clip)yield return PlayTeachingPart(state.kind=="wordVoice"?(Arabic?"اسمعي الكلمة":"Listen to the word"):(Arabic?"صوت الحرف":"Letter sound"),visibleSteps[state.step],clip);
            else if(clip){speaker.clip=clip;speaker.Play();yield return new WaitForSecondsRealtime(clip.length+.2f);}
            else Toast("Example unavailable.");
            if(state.ownBook && state.kind=="letterVoice" && HasExampleWords){
                var sample=LessonSound(ExampleWord);
                if(sample)yield return PlayTeachingPart(Arabic?"مثال للسماع":"Example word",ExampleWord,sample);
                if(clip)yield return PlayTeachingPart(Arabic?"صوت الحرف":"Letter sound",visibleSteps[state.step],clip);
            }
            ShowRecordingTarget();demoStep=-1;examplesRoutine=null;yield break;
        }
        if(state.kind=="wordVoice"){
            string original=voiceKey;
            IWordSpeech speech=exampleVoice;
            if(speech==null && (Application.platform==RuntimePlatform.WindowsEditor || Application.platform==RuntimePlatform.WindowsPlayer))
                speech=new WindowsSpeech(Path.Combine(Application.streamingAssetsPath,"WordDuel","Speech.ps1"));
            if(speech==null && (Application.platform==RuntimePlatform.OSXEditor || Application.platform==RuntimePlatform.OSXPlayer))
                speech=new MacWordSpeech(null);
            if(speech==null){Toast("Whole-word examples are unavailable on this platform.");yield break;}
            string word=visibleSteps[0].ToLowerInvariant();
            var work=Task.Run(()=>speech.Speak(word));
            while(!work.IsCompleted)yield return null;
            if(original!=voiceKey || !wheel)yield break;
            if(work.IsFaulted){Toast("Local example voice unavailable.");yield break;}
            AudioClip audio;
            try{audio=DecodeWav(work.Result,out _);}
            catch(Exception){Toast("Local example voice unavailable.");yield break;}
            speaker.clip=audio;speaker.Play();Destroy(audio,audio.length+.2f);
        }else{
            int first=IsPerStep?state.step:0,last=IsPerStep?first+1:5;
            for(int i=first;i<last;i++){
                demoStep=i;
                var clip=PhonicsWords.Sound(state.target,i,HasExampleWords?state.exampleWords[i]:"");
                if(clip){
                    speaker.clip=clip;speaker.Play();
                    yield return new WaitForSecondsRealtime(clip.length+.32f);
                }else if(!HasExampleWords){Toast("Example unavailable.");break;}
                if(HasExampleWords){
                    var word=Resources.Load<AudioClip>("PhonicsWords/"+state.exampleWords[i]);
                    if(!word){Toast("Example unavailable.");break;}
                    bool extra=state.retryCount>0 || profile.notebook.Contains("↻ "+state.exampleWords[i]) || (state.notice??"").StartsWith("Unsure") ||
                        PhonicsWords.Guide(state.exampleWords[i])?[3]=="2";
                    for(int play=0;play<(extra?2:1);play++){
                        speaker.clip=word;speaker.Play();
                        yield return new WaitForSecondsRealtime(word.length+.45f);
                    }
                }
            }
        }
        demoStep=-1;examplesRoutine=null;
    }
    void TickPhonics(){
        Meter();CheckPlayback();
        if(!wheel || !wheel.gameObject.activeInHierarchy)return;
        float now=Time.unscaledTime;
        float motionTime=Visuals.ReduceMotion?0:now;
        referee.localScale=Vector3.one*(1+.015f*Mathf.Sin(motionTime*2));
        if(!playhead && !card)return;
        if(playhead){
            float pos=reviewClip && speaker.clip==reviewClip && speaker.isPlaying?speaker.time/reviewClip.length:heard?1:0;
            playhead.anchoredPosition=new Vector2(259+1152*pos,-397.5f);
            if(heard && reason=="")SetUiText(feedback,"Choose Correct or Wrong.");
            return;
        }
        float elapsed=recording?(captureReady?Time.realtimeSinceStartup-recordingStart:0):now-wheelStart;
        float phase=elapsed/settings.syllableSeconds;
        int n=visibleSteps.Length;
        int iStep=demoStep>=0?demoStep:IsPerStep?state.step:recording?Mathf.Min(n-1,(int)phase):(int)phase%n;
        iStep=Mathf.Clamp(iStep,0,n-1);
        for(int i=0;i<n;i++){
            float a=Mathf.PI*.5f-i*2*Mathf.PI/n+Mathf.Sin(motionTime*settings.orbitSpeed)*.3f;
            var o=orbs[i];o.anchoredPosition=new Vector2(836+228*Mathf.Cos(a),-333+211*Mathf.Sin(a));
            o.localScale=Vector3.one*(i==iStep?1.22f:1);
            o.GetComponentInChildren<PhonicsGraphic>().color=i==iStep?settings.gold*.78f:settings.dim;
        }
        card.localRotation=Quaternion.Euler(0,Mathf.Sin(motionTime)*19,Mathf.Sin(motionTime*.8f)*4);
        card.anchoredPosition=new Vector2(836+(!Visuals.ReduceMotion && now<retryShakeUntil?14*Mathf.Sin(now*65):0),-328+Mathf.Sin(motionTime*1.5f)*8);
        if(Coaching){
            string caption=WordLesson?Tr(Mine?"Record only “{0}”.":"Listen for “{0}”.",visibleSteps[iStep]):visibleSteps[iStep];
            SetUiText(sung,caption,true);SetUiText(syllable,caption,true);
        }else if(Learning){
            string value=state.kind=="letterVoice"?DuelCourse.Reading(Course,state.target):"";
            if(value=="")value=visibleSteps[iStep];
            SetUiText(sung,value,true);SetUiText(syllable,value,true);
        }else sung.text=syllable.text=HasExampleWords?
            PhonicsWords.Guide(state.exampleWords[iStep])?[1]??visibleSteps[iStep].ToUpperInvariant():visibleSteps[iStep];
        float textWidth=Mathf.Min(596,syllable.preferredWidth);
        sweepMask.sizeDelta=new Vector2((596-textWidth)*.5f+textWidth*Mathf.Repeat(phase,1),80);
        SetUiText(example,WordLesson?"":state.ownBook && HasExampleWords?Tr("Listen only · {0}",ExampleWord):Coaching?(state.step==0 && visibleSteps.Length==2?Tr("Next word · {0}",visibleSteps[1]):DuelCourse.Reading(Course,state.target)):HasExampleWords?Tr("Example word: {0}",state.exampleWords[iStep]):n==5?Tr("Vowel as in {0}",vowelExamples[iStep]):"Listen, then say the word once.");
        mouth.transform.localScale=new Vector3(1f-.08f*iStep,.65f+.15f*iStep,1);
        karaoke.localScale=new Vector3(Mathf.Repeat(phase,1),1,1);
        if(!recordBtn)return;
        bool draft=draftWav.Length>0;
        if(Coaching && coachRating){
            bool sound=state.kind=="letterVoice" && !string.IsNullOrEmpty(state.soundId);
            string source=draft && lastTakeSource!=""?lastTakeSource:TrialAllowed(Course,sound)?TrialName:(Arabic?"تقييم محلي":"Offline scoring");
            if(!state.solo)source+=" · "+Tr("Opponent reviews your recording");
            if(source!=previousSource){previousSource=source;SetUiText(takeSourceLabel,source);}
        }
        bool sending=voiceQueued || voiceSubmitting;
        recordBtn.gameObject.SetActive(!recording && !draft);
        stopBtn.gameObject.SetActive(recording);
        saveTakeBtn.gameObject.SetActive(recording && !Coaching);
        submitBtn.gameObject.SetActive(!recording && draft && (!Coaching || practiceGrade>0 || unratedTake));
        redoBtn.gameObject.SetActive(!recording && draft);
        previewBtn.gameObject.SetActive(!recording && draft);
        hearBtn.gameObject.SetActive(!recording && !draft);
        if(Coaching && coachRating && renderedStars!=practiceGrade){
            renderedStars=practiceGrade;
            coachRating.gameObject.SetActive(practiceGrade>0);
            if(practiceGrade>0){
                for(int i=0;i<5;i++)gradeShapes[i].color=i<practiceGrade?settings.gold:new Color(.28f,.32f,.41f);
                SetUiText(coachStars,practiceGrade+"/5",true);SetUiText(coachFeedback,coachTip);
            }
        }
        if(compareBtn)compareBtn.gameObject.SetActive(draft && !recording && !sending && !askingPermission);
        hearBtn.interactable=!busy && !askingPermission;
        recordBtn.interactable=!busy && !askingPermission && demoStep<0;
        redoBtn.interactable=!busy && !askingPermission && !sending && !scoring && demoStep<0;
        previewBtn.interactable=!sending && !askingPermission;
        stopBtn.interactable=saveTakeBtn.interactable=captureReady;
        submitBtn.interactable=!sending && !askingPermission;
        if(deferPractice){
            string notice=state.notice??"";
            bool deviceIssue=captureMessage.StartsWith("Microphone") || captureMessage.StartsWith("No ") ||
                captureMessage.StartsWith("Sound distorted") || captureMessage.StartsWith("Could not read");
            bool unsure=notice.StartsWith("Unsure") || notice.StartsWith("Offline English") ||
                notice.Contains("No attempt used") || notice.StartsWith("No clear speech");
            deferPractice.gameObject.SetActive(!recording && !sending && !askingPermission && (!draft && (deviceIssue || unsure || captureMessage.StartsWith("That take")) || Coaching && draft && !scoring && practiceGrade==0 && !unratedTake || Coaching && state.retryCount>0 && !draft));
        }
        if(skipBtn)skipBtn.interactable=!busy && !recording && !sending && !askingPermission;
        string note=!string.IsNullOrEmpty(captureMessage)?captureMessage:demoStep>=0?
            "Listen to the example.":"When you’re ready, tap Record.";
        if(note!=displayedCaptureMessage){
            SetUiText(captureStatus,note);
            displayedCaptureMessage=note;
        }
        float left=recording?Mathf.Max(0,DuelVoicePcm.Seconds-elapsed):DuelVoicePcm.Seconds;
        countdown.Fraction=left/DuelVoicePcm.Seconds;clockLabel.text=Mathf.CeilToInt(left)+"s";
        for(int i=0;i<meters.Length;i++)meters[i].gameObject.SetActive(voiceLevel*meters.Length>i);
    }
}
