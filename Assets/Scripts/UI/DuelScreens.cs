using System;
using UnityEngine;
using static ScreenManager;

public sealed partial class OnlineDuel
{
    void Title(string text)=>Label(panel,text,35,111,470,59,37,settings.gold);
    void Show(Page page){
        Page previous=screens.Current;
        var selected=UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
        DrawScreen(page);
        RefreshProgressVisibility(state);
        PreserveKeyboardFocus(previous,page,selected?selected.name:"");
    }
    void DrawScreen(Page page){
        if(page==Page.Settings && screens.Current!=Page.Settings)settingsFrom=screens.Current;
        if(page!=Page.Tutorial && screens.Current==Page.Tutorial && speaker)speaker.Stop();
        StopMicTest();
        CloseMicPicker();
        settingsMicMeter=null;settingsMicStatus=settingsMicButton=null;
        if(page==Page.Result && HasVictoryCamera)return;
        choosing=false;approve=reject=null;drawDeckButton=bookMarker=null;
        wheel=null;recordBtn=null;playhead=null;
        bool voice=page==Page.Table && (state?.kind??"").EndsWith("Voice");
        panel=screens.Show(page,voice);
        bool reading=page==Page.Table && board && !voice && state!=null && (Mine || Preparing || (!state.guided && string.IsNullOrEmpty(state.kind)));
        SetBookView(reading);
        if(reading){panel.gameObject.SetActive(false);CraftEditor();return;}
        if(!voice)Surface(panel,DuelButtonFace.Style.Panel);
        overlay.SetAsLastSibling();
        if(voice){VoiceScreen();return;}
        switch(page){
            case Page.MainMenu: Menu();break;
            case Page.Languages: LanguageMenu();break;
            case Page.Settings: SettingsPage();break;
            case Page.Profile: DrawProfile();break;
            case Page.Tutorial: ShowTutorial();break;
            case Page.Lobby: LobbyPanel();break;
            case Page.Result:
                ShowResults();break;
            case Page.Table:
                if(state.kind=="draw")DrawReplacementScreen();
                else if(state.kind=="answerGuess")ComputerQuestion();
                else if(!string.IsNullOrEmpty(state.kind))Challenge();
                else if(!Mine){
                    Title(state.solo?"Computer’s turn":"Opponent’s turn");
                    if(!state.solo && state.ownBook && (state.phase=="Final" || state.phase=="Play")){WaitingPractice();break;}
                    if(state.guided){Readable(state.phase=="Play"?state.keep?"They are choosing a letter. A hit keeps their turn.":"They are choosing a letter. You go next.":"They can write, practice, or pass. You go next.",222,150);break;}
                    Readable(Tr(state.notice??"")+"\n\n"+Tr("Won letters")+"\n"+string.Join("  ",state.won)+"\n\n"+Tr("Lost letters")+"\n"+string.Join("  ",state.lost),221,360);
                }
                else if(state.phase=="Final" && state.guided)GuidedBookTurn();
                else if(state.phase=="Final"){
                    Title("Final crafting");
                    Readable("Clear every lost letter and save an accepted story.",193,92);
                    Row("Open the book",305,OpenBook);
                    if(state.lost.Length>0)
                        Row(Tr("Practice lost letter: {0}",state.lost[0]),373,()=>Send("practiceLetter",state.lost[0]));
                    if(CanFinish)Row("Finish",440,()=>Send("finish"));
                    else Row("Pass crafting turn",440,()=>Send("passCraft"));
                }
                else Keyboard();
                break;
        }
    }
    void GuidedBookTurn(){
        Title("Your book turn");
        if(state.ownBook){OwnedBookTurn();BookMarker();return;}
        string letters=state.won.Length==0?Tr("None"):string.Join(" · ",state.won);
        Label(panel,BookTip(state),31,171,478,57,24,settings.gold);
        Label(panel,Tr("Your won letters: {0}",letters),32,228,476,43,21);
        Btn(panel,BookAction(state),39,274,462,65,OpenBook,primary:true);
        if(state.lost.Length>0){
            Label(panel,"Practice one lost letter · up to +2",35,346,470,37,20,settings.gold);
            int columns=state.lost.Length>4?5:4;
            for(int i=0;i<state.lost.Length;i++){
                string letter=state.lost[i];
                Btn(panel,letter,40+(i%columns)*91,393+(i/columns)*64,80,56,()=>Send("practiceLetter",letter));
            }
        }
        Row("Pass · 0 points",545,()=>Send("passCraft"));
    }
    void ShowResults(){
        Title(string.IsNullOrEmpty(state.reason)?state.notice:state.winner<0?"Draw":
            state.winner==state.seat?"You won!":state.solo?"Computer won":"Opponent won");
        string outcome=state.reason=="story_complete"?"All lost letters cleared and story accepted.":
            state.reason=="stuck"?"Neither player could finish. Scores decide the result.":
            state.reason=="turn_limit"?"All turns played. The higher score wins. Equal scores draw.":
            state.reason=="forfeit"?"The opponent left or stopped responding.":"";
        Readable(Tr(outcome)+"\n\n"+Tr("Your score: {0} · Opponent: {1}",state.score,state.opponentScore)+
            "\n\n"+Tr("Best won word")+"\n"+(string.IsNullOrWhiteSpace(state.bestWord)?Tr("No words saved"):state.bestWord),188,255);
        string story=VictoryStory(state);
        if(!string.IsNullOrWhiteSpace(story)){
            Btn(panel,"Replay story",43,452,221,54,()=>StartVictory(state,false));
            Btn(panel,"Share story",275,452,222,54,()=>{
                GUIUtility.systemCopyBuffer=story;
                Toast("Story copied.");
            });
        }
        bool declined=state.rematchVote<0 || state.opponentRematchVote<0;
        bool waiting=!state.solo && state.rematchVote==1 && !declined;
        if(declined)Label(panel,"Rematch declined",49,530,442,54,23);
        else if(waiting){
            Btn(panel,"Waiting for opponent · Decline",52,530,436,52,()=>Send("declineRematch"));
        }else if(!state.solo && state.opponentRematchVote==1){
            Btn(panel,"Accept rematch",52,530,273,52,Rematch);
            Btn(panel,"Decline",335,530,153,52,()=>Send("declineRematch"));
        }else Row("Rematch",530,Rematch);
        Btn(panel,"Back to lobby",45,592,218,52,Leave);
        Btn(panel,"Profile",275,592,220,52,OpenProfile);

        var detail=Box(panel,"Match results",(Arabic?-1004:565),24,970,645);
        Art(detail,null,settings.ink);
        Btn(detail,"Match summary",34,13,437,53,()=>{
            resultLearning=false;Show(Page.Result);
        },resultLearning?key:lit);
        Btn(detail,"Learning report",493,13,437,53,()=>{
            resultLearning=true;Show(Page.Result);
        },resultLearning?lit:key);
        if(resultLearning){
            var report=DuelLearningReport.From(state);
            Label(detail,Tr("Letters mastered: {0}",report.mastered.Length),37,86,896,57,31,settings.gold);
            DrawLearningReport(detail,156,451,report);
            return;
        }
        var summary=Box(detail,"Summary content",0,69,970,576);
        DrawResultStats(summary,18,"Your book",state.yourStats,state.masteryReport,state.practiceReport);
        DrawResultStats(summary,489,state.solo?"Computer’s book":"Opponent’s book",state.opponentStats,null,null);
        if(!string.IsNullOrWhiteSpace(story)){
            Label(summary,"Winning story",24,398,922,38,27,settings.gold);
            var excerpt=Label(summary,story,34,438,902,138,23,null,true);
            excerpt.overflowMode=TMPro.TextOverflowModes.Ellipsis;
        }
    }
    void DrawResultStats(RectTransform root,int x,string name,ResultStats stats,string[] mastered,string[] retry){
        Label(root,name,x,18,454,49,35,settings.gold);
        string numbers=stats==null?"":Tr("Letters won: {0} · Lost: {1}\nWords: {2} · Sentences: {3}\nStory score: {4} · Total: {5}",
            stats.won,stats.lost,stats.words,stats.sentences,stats.storyScore,stats.score);
        Label(root,numbers,x+17,68,420,100,22);
        var viewport=Box(root,"Learning report",x+15,172,424,216);
        Art(viewport,null,new Color(.12f,.09f,.16f,.95f),true);
        viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
        var scroll=viewport.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
        FocusableScroll(scroll);
        string Group(string[] items)=>items==null || items.Length==0?Tr("None"):string.Join("\n",items);
        var text=Label(viewport,Tr("Mastered")+"\n"+Group(stats?.mastered??mastered)+"\n\n"+Tr("Practice again")+"\n"+Group(stats?.practiceAgain??retry),9,0,406,214,21);
        text.enableAutoSizing=false;
        text.alignment=Arabic?TMPro.TextAlignmentOptions.TopRight:TMPro.TextAlignmentOptions.TopLeft;
        text.overflowMode=TMPro.TextOverflowModes.Overflow;
        text.rectTransform.pivot=Vector2.up;text.rectTransform.anchoredPosition=new Vector2(9,0);
        text.rectTransform.sizeDelta=new Vector2(406,Mathf.Max(214,text.GetPreferredValues(text.text,406,Mathf.Infinity).y+10));
        scroll.horizontal=false;scroll.viewport=viewport;scroll.content=text.rectTransform;scroll.scrollSensitivity=26;
        scroll.movementType=UnityEngine.UI.ScrollRect.MovementType.Clamped;
    }
    void JoinByCode(){
        if(!System.Text.RegularExpressions.Regex.IsMatch(room??"","^[A-F0-9]{8}$")){
            Toast("Enter the 8-character room code (0–9, A–F).");return;
        }
        Send("join");
    }
    void Menu(){
        if(screens.TouchLayout){TouchMenu();return;}
        LanguageMenuButton(52,111,436,57);
        string[] levels={"Easy","Normal","Hard"};
        for(int i=0;i<3;i++){
            var level=levels[i];
            Btn(panel,level,48+149*i,176,140,48,()=>{difficulty=level;SaveRules();MenuAgain();},difficulty==level?lit:key);
        }
        Btn(panel,"Play vs Computer",52,230,436,52,()=>Send("solo"),primary:true);
        Row("Create Online Room",289,()=>Send("create"));
        var input=Field(room,"Room code",54,350,295,47,v=>room=v.Trim().ToUpperInvariant());
        Btn(panel,"Paste",356,348,132,51,()=>input.text=GUIUtility.systemCopyBuffer.Trim());
        Row("Join Room",405,()=>{JoinByCode();});
        Row("Quick match rules",461,ToggleRules);
        DeckOptions(52,517,211,53,14);
        if(!CanUseMicrophone)Label(panel,WebMicrophoneNote,42,650,456,36,19,settings.gold);
        Btn(panel,"Settings",39,588,109,55,()=>Show(Page.Settings));
        Btn(panel,"Profile",156,588,109,55,OpenProfile);
        Btn(panel,"Tutorial",273,588,109,55,StartTutorial);
        Btn(panel,"Quit",390,588,109,55,()=>Application.Quit());
    }
    void TouchMenu(){
        LanguageMenuButton(180,20,760,80);
        Btn(panel,"Play vs Computer",47,115,498,113,()=>Send("solo"),primary:true);
        Btn(panel,"Create Online Room",575,115,498,113,()=>Send("create"));
        var codeField=Field(room,"Room code",47,254,480,107,value=>room=value.Trim().ToUpperInvariant());
        Btn(panel,"Paste",545,254,163,107,()=>codeField.text=GUIUtility.systemCopyBuffer.Trim());
        Btn(panel,"Join Room",725,254,348,107,()=>{JoinByCode();},primary:true);
        string[] levels={"Easy","Normal","Hard"};
        for(int i=0;i<levels.Length;i++){
            string level=levels[i];
            Btn(panel,level,47+i*345,389,336,91,()=>{difficulty=level;SaveRules();MenuAgain();},level==difficulty?lit:key);
        }
        DeckOptions(47,511,498,89,30);
        Btn(panel,"Settings",47,640,244,94,()=>Show(Page.Settings));
        Btn(panel,"Profile",307,640,244,94,OpenProfile);
        Btn(panel,"Tutorial",568,640,244,94,StartTutorial);
        Btn(panel,"Quit",829,640,244,94,()=>Application.Quit());
    }
    void DeckOptions(float x,float y,float width,float height,float gap){
        foreach(int size in new[]{26,52}){
            int picked=size;
            Btn(panel,Learning?DeckName(size):size==26?"26 cards · one A–Z":weighted?"52 cards · vowel boost":"52 cards · two A–Z sets",x,y,width,height,()=>{
                selectedDeckSize=picked;PlayerPrefs.SetInt("DuelDeckSize",picked);PlayerPrefs.Save();MenuAgain();
            },selectedDeckSize==size?lit:key);
            x+=width+gap;
        }
    }
    void MenuAgain()=>Show(Page.MainMenu);
    void Rematch(){
        if(busy)return;
        if(!state.solo){Send("rematch");return;}
        replayRules=state;
        string size=state.deckSize.ToString();
        Leave();Send("solo",size);
    }
    void Leave(){
        if(busy){Toast("Please wait for the server.");return;}
        if(transport is NetClient client && state!=null)
            StartCoroutine(client.Post(new Request{action="leave",room=state.room,token=state.token},_=>{}));
        StopOnlineUpdates();
        ResetMatch();transport=null;voiceCoach=null;
    }
    void ResetMatch(){
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        CloseDebug();debugSession=false;
#endif
        StopVictory();
        CloseRules();
        ResetBook();ClearVoice();voiceKey="";
        board=practicePool=heard=recording=false;
        composing=entry=selectedLetter=room=reviewedAudio="";
        if(audioFetch!=null){StopCoroutine(audioFetch);audioFetch=null;}
        nextAudioFetch=0;
        lastError=null;ping=0;next=0;
        foreach(var r in toasts)if(r)Destroy(r.gameObject);
        toasts.Clear();
        store.Apply(null);
    }
    void DrawReplacementScreen(){
        bool myDraw=!Mine;
        Title(myDraw?"Draw a replacement":"Waiting for the replacement");
        string text=myDraw?"You gave away a card. Tap the marked draw pile to refill your hand.":
            state.solo?"The computer gave you the letter. Watch it draw a card from the pile.":
            "The other player gave you the letter. They draw a replacement next.";
        Label(panel,text,40,202,460,157,27);
        Label(panel,Tr("{0} cards left in the pile",state.remaining),40,370,460,56,24,settings.gold);
        if(myDraw)
            drawDeckButton=Btn(panel,"Draw card ↓",0,0,213,63,()=>{
                if(!busy && !IsWaitingForDeckAnimation)Send("draw");
            },primary:true);
    }
    void ComputerQuestion(){
        Title("Computer asks you");
        Label(panel,"Do you have this letter?",45,196,450,54,30);
        Label(panel,state.target,86,248,366,149,104,settings.gold);
        Label(panel,state.guided?"Check your four cards. Your reply is part of the computer’s turn.":"Check the four card slots in your hand.",54,415,432,54);
        bool touch=screens.TouchLayout;
        Btn(panel,"Yes · give the letter",44,493,touch?602:451,touch?96:63,()=>Send("answerGuess","yes"),primary:true);
        Btn(panel,"No · I don’t have it",44,touch?611:573,touch?602:451,touch?96:63,()=>Send("answerGuess","no"));
    }
    void Challenge(){
        Title(Mine?"Awaiting review":"Review submission");
        if(state.issuesText==state.target)
            ShowReport(Box(panel,"Writing review",35,175,470,270),state.target,state.issues??Array.Empty<LanguageIssue>(),470,270,false);
        else Readable(state.target+"\n\n"+state.prompt+"\n\n"+state.notice,183,265);
        if(!Mine && state.reviewing){
            var comment=Field("","Optional comment",45,456,450,58,v=>{});
            Row("Approve",532,()=>Send("approve",""));
            Row("Request correction",591,()=>Send("reject",comment.text));
        }
    }
}
