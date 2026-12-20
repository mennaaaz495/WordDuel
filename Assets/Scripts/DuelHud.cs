#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ScreenManager;

public sealed partial class OnlineDuel
{
    RectTransform header,spinner,goals;
    TextMeshProUGUI lostGoal,storyGoal,roundHeading,moveSummary;
    TextMeshProUGUI code,player,opponent,score,otherScore,deck,turn,players,dot;
    string selectedLetter="",composing="";
    internal string SelectedTableLetter=>selectedLetter;
    bool practicePool,choosing;
    DuelPress[] keys=new DuelPress[26];
    Outline[] rings=new Outline[26];
    RawImage askFace;
    Button approve,reject,drawDeckButton;
    bool IsWaitingForDeckAnimation=>table && table.IsAnimatingCards;
    bool Mine=>state!=null && state.turn==state.seat;
    bool CanFinish=>state!=null && state.phase=="Final" && Mine && string.IsNullOrEmpty(state.kind) &&
        state.lostCleared && state.storyAccepted;

#if ENABLE_INPUT_SYSTEM
    UnityEngine.InputSystem.InputActionMap letterActions;
    int letterFrame=-1,letterIndex,confirmFrame=-1,cancelFrame=-1;
    void BindLetterActions(){
        letterActions=new UnityEngine.InputSystem.InputActionMap("WordDuel");
        var keysAction=letterActions.AddAction("Letter",UnityEngine.InputSystem.InputActionType.PassThrough);
        for(char c='a';c<='z';c++)keysAction.AddBinding("<Keyboard>/"+c);
        keysAction.performed+=context=>{
            if(!context.ReadValueAsButton() || context.control.name.Length!=1)return;
            letterIndex=char.ToUpperInvariant(context.control.name[0])-'A';
            if(letterIndex>=0 && letterIndex<26)letterFrame=Time.frameCount;
        };
        var confirm=letterActions.AddAction("Ask",UnityEngine.InputSystem.InputActionType.Button,"<Keyboard>/enter");
        confirm.AddBinding("<Keyboard>/numpadEnter");
        confirm.performed+=_=>confirmFrame=Time.frameCount;
        var cancel=letterActions.AddAction("Deselect",UnityEngine.InputSystem.InputActionType.Button,"<Keyboard>/escape");
        cancel.performed+=_=>cancelFrame=Time.frameCount;
        letterActions.Enable();
    }
#endif
    void LoadHud(){
#if ENABLE_INPUT_SYSTEM
        BindLetterActions();
#endif
        screens=new ScreenManager(transform,settings,tween,Audio,Visuals){RightToLeft=Arabic,InterfaceScale=interfaceScale};
        serif=TMP_FontAsset.CreateFontAsset("Georgia","Regular");
        if(!serif)serif=TMP_Settings.defaultFontAsset;
        hanzi=TMP_FontAsset.CreateFontAsset(Resources.Load<Font>("DuelLocale/DuelHanzi"));
        if(hanzi && serif){
            serif.fallbackFontAssetTable??=new System.Collections.Generic.List<TMP_FontAsset>();
            serif.fallbackFontAssetTable.Add(hanzi);
        }
        if(locale.Font && serif){
            locale.Font.fallbackFontAssetTable??=new System.Collections.Generic.List<TMP_FontAsset>();
            locale.Font.fallbackFontAssetTable.Add(serif);
        }
        Texture Load(string n)=>Resources.Load<Texture2D>("DuelHUD/"+n);
        key=Load("Key");lit=Load("KeyLit");
        header=Box(screens.root,"Status",0,0,1672,87);
        Art(header,Load("Status"));
        code=Label(header,"",293,11,184,55,21);
        Btn(header,"",477,7,51,63,CopyCode,null,true);
        player=Label(header,"",627,7,147,32,20);
        opponent=Label(header,"",939,7,149,32,20);
        score=Label(header,"",627,39,147,31,21,settings.gold);
        otherScore=Label(header,"",939,39,149,31,21,settings.gold);
        deck=Label(header,"",1164,11,110,56,21);
        turn=Label(header,"",1346,12,130,53,22);
        players=Label(header,"",1543,13,41,51,19);
        dot=Label(header,"•",1580,13,20,51,32);
        Btn(header,"",1602,4,68,70,()=>{if(!recording)Show(Page.Settings);},null,true);
        header.gameObject.SetActive(false);
        goals=Box(screens.root,"Match progress",1234,159,412,211);
        Art(goals,null,settings.ink);
        roundHeading=Label(goals,"",12,5,388,36,24,settings.gold);
        moveSummary=Label(goals,"",15,42,382,55,21,settings.cream);
        lostGoal=Label(goals,"",12,99,388,34,20,settings.cream);
        storyGoal=Label(goals,"",12,136,388,68,19,settings.cream);
        goals.gameObject.SetActive(false);
        overlay=Box(screens.root,"Notifications",0,0,1672,941);
        spinner=Box(overlay,"Loading",780,416,112,108);
        Art(spinner,null,settings.ink,true);
        Label(spinner,"*",0,0,112,108,58,settings.gold);
        spinner.gameObject.SetActive(false);
        if(PlayerPrefs.GetInt("DuelTutorialSeen",0)==0)StartTutorial();
        else Show(Page.MainMenu);
    }
    void CopyCode(){GUIUtility.systemCopyBuffer=state.room;Toast("Copied!");}
    void Count(TextMeshProUGUI label,int from,int to){
        tween.Replace(label,(settings.scoreTime,t=>{
            SetUiText(label,Tr("Score: {0}",Mathf.RoundToInt(Mathf.Lerp(from,to,DuelTween.EaseInOutCubic(t)))));
            label.transform.localScale=Vector3.one*(1+settings.pop*Mathf.Sin(t*Mathf.PI));
        }));
    }
    Page Destination()=>state==null?Page.MainMenu:state.phase=="Waiting"?Page.Lobby:
        state.phase=="Result"?Page.Result:Page.Table;
    void RefreshHud(State old,State s){
        header.gameObject.SetActive(s!=null);
        RefreshProgressVisibility(s);
        if(s==null){Show(Page.MainMenu);return;}
        if(old!=null && (old.kind??"").EndsWith("Voice") && old.turn==old.seat &&
            !(s.kind??"").EndsWith("Voice") && s.accepted>old.accepted && s.phonicsStars>0)
            Toast(Tr("{0} · {1}/5 stars",s.phonicsTarget,s.phonicsStars));
        RefreshHudStrings(s);
        if(old?.score!=s.score)Count(score,old?.score??0,s.score);
        if(old?.opponentScore!=s.opponentScore)Count(otherScore,old?.opponentScore??0,s.opponentScore);
        if(old!=null && old.phase==s.phase && old.turn==s.turn && old.kind==s.kind &&
            old.voiceId==s.voiceId && old.step==s.step && old.target==s.target && old.reviewing==s.reviewing && old.audio==s.audio &&
            old.accepted==s.accepted && old.rejected==s.rejected && old.remaining==s.remaining &&
            old.hintLevel==s.hintLevel && old.score==s.score && old.opponentScore==s.opponentScore && old.notice==s.notice &&
            old.rematchVote==s.rematchVote && old.opponentRematchVote==s.opponentRematchVote)return;
        if(!Mine)selectedLetter="";
        if((screens.Current!=Page.Settings && screens.Current!=Page.Tutorial && screens.Current!=Page.Profile) || old==null)Show(Destination());
    }
    void RefreshHudStrings(State s){
        int lost=s.LossCards?.Length??0;
        if(s.guided){
            SetUiText(roundHeading,Tr(s.phase=="Final"?"Book · Turn {0}/{1}":"Letters · Turn {0}/{1}",s.roundUsed+1,s.roundLimit));
            SetUiText(moveSummary,GuidedMoveSummary(s));
            SetUiText(lostGoal,Tr("Your letters · Won {0} · Lost {1}",s.won?.Length??0,lost));
            string nextGoal=s.phase=="Final" && !s.storyAccepted && (s.words?.Length??0)>0?BookTip(s):
                Discovery(s)!=null?Tr(s.phase=="Final"?"Open the book · a word is ready!":"Word ready for the book round!"):
                s.phase=="Final" && s.sentences?.Length>0 && !s.storyAccepted?Tr("Use your sentence in a story."):
                s.phase=="Final" && s.words?.Length>0 && !s.storyAccepted?Tr("Use a saved word in a sentence."):null;
            SetUiText(storyGoal,nextGoal??(s.phase=="Final"?Tr(s.storyAccepted?"Clear remaining lost letters to win early.":"Accepted story + no lost letters wins early.")+
                "\n"+Tr("High score wins when turns run out."):Tr(s.keep?"A hit keeps the turn.":"Every ask passes the turn.")));
        }else{
            SetUiText(roundHeading,"Win checklist");
            SetUiText(moveSummary,"");
            SetUiText(lostGoal,s.lostCleared?"Lost letters cleared":Tr("Lost letters cleared ({0} left)",lost));
            SetUiText(storyGoal,s.storyAccepted?"Story accepted":"Story pending");
        }
        lostGoal.color=s.lostCleared?settings.green:settings.cream;
        storyGoal.color=s.storyAccepted?settings.green:settings.cream;
        SetUiText(code,Tr("Room: {0}",s.room));
        ShowLocalName(player,s.seat);
        SetUiText(opponent,s.solo?"Computer":Tr("Player {0}",2-s.seat));
        SetUiText(score,Tr("Score: {0}",s.score));
        SetUiText(otherScore,Tr("Score: {0}",s.opponentScore));
        SetUiText(deck,Tr("Deck: {0}",s.remaining));
        players.text=s.phase=="Waiting"?"1/2":"2/2";
        SetUiText(turn,s.phase=="Waiting"?"Waiting":s.phase=="Result"?"Result":
            s.kind=="draw"?(Mine?"They draw":"Your draw"):s.kind=="answerGuess"?"Answer Yes/No":!s.solo && s.reviewing?(Mine?"Their Review":"Your Review"):
            Mine?"Your Turn":s.solo?"Computer":"Their Turn");
    }
    void RefreshProgressVisibility(State s){
        if(!goals)return;
        goals.anchoredPosition=new Vector2((Arabic?25:1234)+206,-264.5f);
        goals.gameObject.SetActive(s!=null && (s.phase=="Play" || s.phase=="Final") &&
            screens.Current==Page.Table && !(s.kind??"").EndsWith("Voice") && !board);
    }
    string GuidedMoveSummary(State s){
        string who=Tr(s.lastSeat==s.seat?"You":s.solo?"Computer":"Opponent");
        switch(s.lastAction){
            case "defer":return Tr("{0} · saved for practice · no grade",who);
            case "win":return Tr("{0} · won {1} · +1",who,s.lastLetter);
            case "miss":return Tr("{0} · missed {1} · pronounce now",who,s.lastLetter);
            case "letterVoice":return Tr("{0} · cleared {1} · +{2}",who,s.lastLetter,s.lastPoints);
            case "wordVoice":return Tr("{0} · practice word · +{1}",who,s.lastPoints);
            case "words":return Tr("{0} · saved a word · +{1}",who,s.lastPoints);
            case "sentences":return Tr("{0} · saved a sentence · +{1}",who,s.lastPoints);
            case "story":return Tr("{0} · saved a story · +{1}",who,s.lastPoints);
            case "skip":return Tr("{0} · ended practice · +0",who);
            case "reject":return Tr("{0} · submission declined · +0",who);
            case "pass":return Tr("{0} · passed · +0",who);
            case "timeout":return Tr("{0} · time ran out · +0",who);
            default:return Tr("Choose a letter your opponent might have.");
        }
    }
    void TickHud(){
        screens.Fit();
        PositionBookMarker();
        if(drawDeckButton && table){
            var screen=table.View.WorldToScreenPoint(table.DeckTop);
            if(RectTransformUtility.ScreenPointToLocalPointInRectangle(panel,screen,null,out var point)){
                var rect=(RectTransform)drawDeckButton.transform;
                rect.anchoredPosition=point+new Vector2(panel.rect.width*.5f,-panel.rect.height*.5f+40);
            }
            drawDeckButton.interactable=!busy && !IsWaitingForDeckAnimation && !rulesOverlay;
        }
        float time=Time.unscaledTime,pulse=Visuals.ReduceMotion?.25f:.5f+.5f*Mathf.Sin(time*settings.pulseSpeed);
        spinner.gameObject.SetActive(busy && time-started>settings.spinnerDelay);
        if(spinner.gameObject.activeSelf)spinner.GetChild(0).localRotation=Quaternion.Euler(0,0,Visuals.ReduceMotion?0:-time*settings.spinSpeed);
        if(state==null)return;
        dot.color=ping<settings.pingMilliseconds.x?settings.green:ping<settings.pingMilliseconds.y?settings.gold:settings.red;
        bool glow=Mine && (state.phase=="Play" || state.phase=="Final");
        turn.color=glow || IsComputerTurn(state)?Color.Lerp(settings.gold,Color.white,pulse):settings.cream;
        turn.transform.localScale=Vector3.one*(glow?1+.06f*pulse:1);
        if(approve && reject)approve.interactable=reject.interactable=heard && !speaker.isPlaying && !busy;
        if(!choosing || !Mine || screens.Current!=Page.Table || rulesOverlay || readingBook || IsEditingField || state.kind!="" && state.kind!=null)return;
        askFace.color=selectedLetter==""?new Color(.74f,.79f,.87f):Color.white;
        if(busy)return;
#if ENABLE_INPUT_SYSTEM
        if((Course=="en" || Course=="es") && letterFrame==Time.frameCount && keys[Symbols.IndexOf((char)(65+letterIndex))]){
            Audio.Play(AudioManager.Cue.KeyPress);SelectLetter(Symbols.IndexOf((char)(65+letterIndex)));
        }
        if(!keyboardSubmit && cancelFrame==Time.frameCount)SelectLetter(-1);
        if(!keyboardSubmit && confirmFrame==Time.frameCount)Ask();
#else
        for(int i=0;i<26;i++)if((Course=="en" || Course=="es") && keys[i] && Input.GetKeyDown((KeyCode)((int)KeyCode.A+i))){Audio.Play(AudioManager.Cue.KeyPress);SelectLetter(Symbols.IndexOf((char)(65+i)));}
        if(!keyboardSubmit && Input.GetKeyDown(KeyCode.Escape))SelectLetter(-1);
        if(!keyboardSubmit && (Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)))Ask();
#endif
    }
    void SelectLetter(int index,bool sound=true){
        string nextLetter=index<0?"":Symbols[index].ToString();
        if(sound && nextLetter!=selectedLetter)Audio.Play(AudioManager.Cue.KeySelect);
        selectedLetter=nextLetter;
        for(int i=0;i<keys.Length;i++){
            if(keys[i]){rings[i].enabled=keys[i].chosen=i==index;keys[i].Paint();}
        }
    }
    void Ask(){
        if(selectedLetter!=""){Send("guess",selectedLetter);return;}
        Toast("Choose a letter first");
        if(Visuals.ReduceMotion)return;
        var r=askFace.rectTransform;
        var home=r.anchoredPosition;
        tween.Replace(r,(settings.shake,t=>{if(r)r.anchoredPosition=home+Vector2.right*(10*(1-t)*Mathf.Sin(8*Mathf.PI*t));}));
    }
    public static Rect LetterRect(int i,bool touch){
        int row=i/7,columns=row==3?5:7;
        float pitch=touch?88:67,width=touch?82:63;
        float start=((touch?690:540)-(columns-1)*pitch-width)/2;
        return new Rect(start+(i%7)*pitch,touch?140+91*row:224+61*row,width,touch?82:53);
    }
    void Keyboard(){
        choosing=true;
        bool touch=screens.TouchLayout;
        keys=new DuelPress[Symbols.Length];rings=new Outline[Symbols.Length];
        var title=Label(panel,Learning?Tr("Your turn")+" · "+DuelCourse.Name(Course):state.guided?"Your turn · choose A–Z":"Ask your opponent\nfor a letter",32,touch?30:109,touch?626:476,82,35,settings.gold);
        title.fontStyle=FontStyles.Bold|FontStyles.Italic;
        Art(Box(panel,"Rule",86,touch?117:201,touch?518:368,2),null,settings.gold);
        for(int i=0;i<Symbols.Length;i++){
            int index=i;
            string letter=Symbols[i].ToString();
            Rect rect=LetterRect(i,touch);
            if(i>=21)rect.x-=(Symbols.Length-26)*(touch?44f:33.5f);
            if(Course=="ar")rect.x=(touch?690:540)-rect.xMax;
            var b=Btn(panel,letter,rect.x,rect.y,rect.width,rect.height,()=>SelectLetter(index));
            keys[i]=b.GetComponent<DuelPress>();
            rings[i]=b.gameObject.AddComponent<Outline>();rings[i].effectColor=settings.gold;
            rings[i].effectDistance=new Vector2(2,2);
            if(Array.IndexOf(state.LossCards,letter)>=0)Art(Box(b.transform,"Miss",15,touch?70:44,touch?52:33,3),null,settings.red*.75f);
        }
        SelectLetter(selectedLetter==""?-1:Symbols.IndexOf(selectedLetter[0]),false);
        askFace=Btn(panel,"Ask for Letter",61,touch?525:500.5f,touch?568:418,95,Ask,primary:true).GetComponent<RawImage>();
        if(state.ownBook)BookMarker();
        if(state.guided)
            Label(panel,Discovery(state)!=null?BookTip(state)+"\n"+Tr("Open the book after the letter round."):"Match a card for +1. Miss? Listen and repeat for up to +2.",touch?46:36,touch?640:607,touch?606:468,touch?88:63,23,settings.gold);
        else Btn(panel,"Open Crafting Board",touch?61:96,touch?640:607,touch?568:348,touch?97:54,OpenBook);
    }
}
