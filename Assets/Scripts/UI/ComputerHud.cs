using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using State=OnlineDuel.State;
using static ScreenManager;

public sealed partial class OnlineDuel
{
    bool showEmotes;
    RectTransform portrait,thought;
    TextMeshProUGUI mood,computerDetail;
    AudioSource computerSpeaker;
    readonly RectTransform[] levels=new RectTransform[7];
    float planStart,expressionUntil;
    string plan="",planKey="",lastMove="";
    bool spoke;

    void BuildComputerHud(){
        showEmotes=PlayerPrefs.GetInt("DuelEmotes",settings.computerEmotes?1:0)!=0;
        portrait=Box(header,"Computer portrait",864,8,66,66);
        var face=Art(portrait,header.GetComponent<RawImage>().texture);
        face.uvRect=new Rect(864f/1672,13f/87,66f/1672,66f/87);
        thought=Box(overlay,"Computer turn",565,94,550,101);
        Art(thought,null,settings.ink);
        Art(Box(thought,"Gold rule",18,7,514,2),null,settings.gold);
        mood=Label(thought,"",15,10,520,41,28,settings.gold);
        computerDetail=Label(thought,"",15,48,520,47,20,settings.cream);
        computerSpeaker=Audio.Source(AudioManager.Bus.Voice);
        computerSpeaker.spatialBlend=0;
        for(int i=0;i<levels.Length;i++){
            var bar=levels[i]=Box(header,"Voice level",872+i*7,57,5,14);
            Art(bar,null,settings.green);bar.gameObject.SetActive(false);
        }
        thought.gameObject.SetActive(false);portrait.gameObject.SetActive(false);
        store.Changed+=ComputerChanged;
    }

    bool IsComputerTurn(State s)=>s!=null && s.solo && (s.phase=="Play" || s.phase=="Final") && (s.kind=="draw"?s.turn==s.seat:s.turn!=s.seat);

    void ComputerChanged(State before,State after){
        bool solo=after!=null && after.solo && after.phase!="Result";
        portrait.gameObject.SetActive(solo);
        bool active=IsComputerTurn(after);
        string action=active?after.botPlan??"":"";
        string upcoming=active?string.Join("|",after.turn,action,after.voiceId,after.step,after.reviewing,after.rejected):"";
        if(upcoming!=planKey){
            float lead=0;
            if(solo && before!=null){
                bool won=after.otherWins>before.otherWins,miss=after.otherLosses>before.otherLosses;
                if(won || miss)lead=Visuals.ReduceMotion?.65f:settings.askPop+settings.capture+settings.reflow+(miss?settings.dissolve:0)
                    +(after.remaining<before.remaining?settings.draw:0);
                else if(after.kind=="draw")lead=settings.askPop+settings.capture+settings.reflow;
                else if(before.kind=="draw")lead=settings.draw;
                else if(after.guided && before.turn==before.seat)lead=.65f;
            }
            planKey=upcoming;plan=action;spoke=false;
            planStart=Time.unscaledTime+lead;
            if(plan!="")next=planStart+Mathf.Max(settings.botSpacing,after.botDelay);
            if(!active && computerSpeaker.isPlaying)computerSpeaker.Stop();
        }
        string move=solo?after.botMove??"":"";
        if(move!=lastMove){
            lastMove=move;
            expressionUntil=move==""?0:Time.unscaledTime+settings.computerActionTime;
        }
        TickComputer();
    }

    string ComputerAction(State s){
        if(Time.unscaledTime<planStart && s.kind=="letterVoice")return Tr("The computer missed {0}. Listen to its practice.",s.target);
        if(s.kind=="answerGuess")return Tr("Waiting for your Yes or No about {0}",s.target);
        if(s.reviewing)return "Waiting for you to review its submission";
        switch(plan){
            case "draw":return "Drawing a card from the pile";
            case "guess":return "Choosing a letter to ask for";
            case "voice":
                if(s.steps==null || s.step>=s.steps.Length)return Tr("Practicing {0}",s.target);
                string speaking=string.IsNullOrEmpty(s.botSpoken)?s.steps[s.step]:s.botSpoken;
                if(!s.coach && s.exampleWords!=null && s.step<s.exampleWords.Length){
                    int model=System.Array.IndexOf(s.steps,speaking);
                    if(model>=0 && model<s.exampleWords.Length)
                        return Tr("Computer says {0}, then “{1}”.",speaking,s.exampleWords[model]);
                }
                return Tr(spoke && !computerSpeaker.isPlaying?"Submitting {0} · target {1} ({2}/{3})":
                    "Recording {0} · target {1} ({2}/{3})",speaking,s.steps[s.step],s.step+1,s.steps.Length);
            case "practiceLetter":return "Choosing a lost letter to practice";
            case "words":return "Building a word in the book";
            case "sentences":return "Writing a sentence in the book";
            case "story":return "Writing its story";
            case "passCraft":return "Passing the crafting turn";
            default:return "Getting ready";
        }
    }

    IEnumerator ComputerWordAfterSound(AudioClip word,float delay,string attempt){
        yield return new WaitForSecondsRealtime(delay);
        if(attempt==planKey && IsComputerTurn(state))
            computerSpeaker.PlayOneShot(word,settings.computerVoiceVolume);
    }

    void TickComputer(){
        float now=Time.unscaledTime,elapsed=now-planStart;
        bool active=IsComputerTurn(state);
        bool thinking=active && plan!="" && elapsed>=0;
        bool speaking=thinking && plan=="voice";
        bool latest=state!=null && state.solo && state.phase!="Result" && lastMove!="" && now<expressionUntil;
        thought.gameObject.SetActive(active || latest);
        if(active || latest){
            SetUiText(mood,active?"COMPUTER'S TURN":"COMPUTER'S LAST MOVE");
            SetUiText(computerDetail,active?ComputerAction(state)+(latest?"\n"+Tr(lastMove):""):Tr(lastMove));
        }
        portrait.localRotation=Quaternion.Euler(0,0,showEmotes && thinking?settings.headTilt*Mathf.Sin(elapsed*settings.pulseSpeed*.6f):0);
        for(int i=0;i<levels.Length;i++){
            var bar=levels[i];bar.gameObject.SetActive(speaking);
            if(speaking)bar.localScale=new Vector3(1,.35f+Mathf.Abs(Mathf.Sin(elapsed*settings.writingSpeed+i*1.9f)),1);
        }
        if(speaking && !spoke){
            spoke=true;
            int heardAt=state.steps==null?-1:System.Array.IndexOf(state.steps,state.botSpoken);
            if(heardAt<0)heardAt=state.step;
            if(Coaching){
                var modelClip=CoachClip(heardAt);
                if(listenText && listenTitle && state.kind=="letterVoice"){
                    SetUiText(listenTitle,Arabic?"الكمبيوتر بيقول":"Computer says");
                    SetUiText(listenText,state.steps[heardAt],true);
                }
                if(modelClip){
                    computerSpeaker.PlayOneShot(modelClip,settings.computerVoiceVolume);
                    next=Mathf.Max(next,now+modelClip.length+settings.botSpacing);
                }
                return;
            }
            var clip=!Learning && state.kind=="letterVoice" && heardAt>=0 && heardAt<5
                ?PhonicsWords.Sound(state.target,heardAt,state.exampleWords!=null && heardAt<state.exampleWords.Length?state.exampleWords[heardAt]:""):null;
            if(clip){
                computerSpeaker.PlayOneShot(clip,settings.computerVoiceVolume);
                var examples=state.exampleWords;
                var word=examples!=null && heardAt<examples.Length?
                    Resources.Load<AudioClip>("PhonicsWords/"+examples[heardAt]):null;
                if(word)StartCoroutine(ComputerWordAfterSound(word,clip.length+.18f,planKey));
                next=Mathf.Max(next,now+clip.length+(word?word.length+.18f:0)+settings.botSpacing);
            }else if(heardAt>=0 && state.exampleWords!=null && heardAt<state.exampleWords.Length){
                var sample=LessonSound(state.exampleWords[heardAt]);
                if(sample){computerSpeaker.PlayOneShot(sample,settings.computerVoiceVolume);next=Mathf.Max(next,now+sample.length+settings.botSpacing);}
            }else table.VoiceBlip();
        }
        table.ComputerPose(thinking?plan:"",Mathf.Max(0,elapsed));
    }
}
