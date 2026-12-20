using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ScreenManager;

public sealed partial class OnlineDuel
{
    static readonly string[] LessonTitles={
        "Ask for a letter","Yes and No","Lost letters and phonics","The book: words",
        "Write a sentence","Build a story and check tenses","How to win"
    };
    static readonly string[] LessonHints={
        "Choose B, then ask the practice opponent for it.",
        "The opponent had B. You won B and got +1. Now it is their turn. Check your hand for C.",
        "Listen and choose. In a match, record just the sound. The word is a listening example.",
        "Use the practice tiles C, A and T to make an English word. These came from the winning zone.",
        "Choose the sentence with the right verb for yesterday.",
        "A story has three sentences and includes your saved sentence. Choose the version with consistent past tense.",
        "You cleared the lost letter. Submit the story to win. In a real game, points decide if all turns are used."
    };
    static readonly string[] RuleKeys={
        "Take turns. Share ten asks and up to twelve book turns. Each hand has four cards.",
        "Choose any letter A–Z. If they have it, you collect it and earn +1. If they don’t, pronounce it on this turn.",
        "After a miss, record just the sound. Listen to the example. Build and record your own lost words later.",
        "Build from won letters: a written word earns +4, a sentence using it earns +8, and a three-sentence story earns +16.",
        "Record a lost word if your tiles allow it. Save a sentence, then write a story using one winning word.",
        "When you give away a card, draw a replacement from the pile. In the book, choose one move or pass.",
        "Win early with an accepted story and no lost letters left. After all turns, the higher score wins. Equal scores draw."
    };
    int lesson, practiceVowel;
    string practiceSelection="",practiceWord="",practiceFeedback="";
    bool practicedPhonics, practiceWin, modelPlayed;
    RectTransform rulesOverlay;
    Button helpButton;

    void BuildHelp()
    {
        helpButton=Btn(overlay,"?",1574,96,68,57,ToggleRules);
        helpButton.gameObject.SetActive(false);
    }

    void UpdateHelp()
    {
        bool tablePage=state!=null && screens.Current==Page.Table;
        if(helpButton)helpButton.gameObject.SetActive(tablePage);
    }

    void ToggleRules()
    {
        if(rulesOverlay){CloseRules();return;}
        rulesOverlay=Box(overlay,"Rules overlay",0,0,1672,941);
        rulesOverlay.SetAsLastSibling();
        Art(Box(rulesOverlay,"Backdrop",-3000,-3000,7672,6941),null,new Color(0,0,0,.76f),true);
        var sheet=Box(rulesOverlay,"Rules",377,139,918,658);
        Art(sheet,null,settings.ink,true);
        DrawOwl(sheet,24,16,1.02f);
        Label(sheet,"Rules and keyboard help",106,15,693,55,38,settings.gold);
        var close=Btn(sheet,"Close",749,571,137,52,CloseRules);
        for(int i=0;i<RuleKeys.Length;i++){
            Label(sheet,(i+1).ToString(),31,88+i*58,47,52,25,settings.gold);
            var line=Label(sheet,!Learning && i==2?"After a miss, hear each sound and record its word. Build your own lost words later.":!Learning && i==1?"Ask for any letter. A match earns +1. A miss starts word practice.":Learning && i==1?"Ask for any card. A match wins +1. Otherwise record only the sound.":Learning && i==3?"Use won tiles for writing. Build and record lost words separately.":i==0 && (state?.keep??bonusTurn)?BonusRule:RuleKeys[i],90,88+i*58,794,52,24);
            line.alignment=Arabic?TextAlignmentOptions.MidlineRight:TextAlignmentOptions.MidlineLeft;
        }
        Label(sheet,"Tab or arrows to move. Enter to select. F2 opens rules.",31,517,855,46,22,settings.gold);
        Btn(sheet,"Replay tutorial",32,571,258,52,()=>{
            CloseRules();
            StartTutorial();
        });
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(close.gameObject);
    }

    void CloseRules()
    {
        if(!rulesOverlay)return;
        rulesOverlay.gameObject.SetActive(false);
        Destroy(rulesOverlay.gameObject);
        rulesOverlay=null;
        if(helpButton && helpButton.gameObject.activeInHierarchy)
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(helpButton.gameObject);
    }

    void StartTutorial()
    {
        lesson=practiceVowel=0;
        practiceSelection=practiceWord=practiceFeedback="";
        practicedPhonics=practiceWin=modelPlayed=false;
        CloseRules();
        Show(Page.Tutorial);
    }

    void ShowTutorial()
    {
        string win=Learning?Symbols[1].ToString():"B";
        string lost=Learning?Symbols[5].ToString():"G";
        string owned=Learning?Symbols[2].ToString():"C";
        string goal=Learning?DuelCourse.Words(Course,win)[0]:"cat";
        string sentence=DuelCourse.Sentence(Course,goal);
        string story=DuelCourse.Story(Course,sentence);
        string instruction=lesson==2 && !Learning?"Hear the short sound, then record the whole word. Try each example.":LessonHints[lesson];
        if(Learning)switch(lesson){
            case 0:instruction=Tr("Ask for Letter")+" · "+win;break;
            case 1:instruction=Tr("Won: {0}",win)+" +1\n"+Tr("Do you have {0}?",owned);break;
            case 3:instruction=Tr("Put the tiles in order")+" · "+goal+"\n"+Meaning(goal);break;
            case 4:instruction=Tr("Choose the sentence with your word.")+"\n"+goal;break;
            case 5:instruction=Tr("Find the story with your sentence.")+"\n"+sentence;break;
        }
        Title(practiceWin?"Practice complete":Learning && lesson==5?"Story":LessonTitles[lesson]);
        DrawOwl(panel,229,176,1.28f);
        if(!practiceWin)Btn(panel,"Settings",348,187,147,47,()=>Show(Page.Settings));
        Label(panel,practiceWin?"Your practice story was accepted. You won!":instruction,
            41,274,456,143,27,settings.cream);
        Label(panel,practiceFeedback,41,424,456,100,23,settings.gold);
        if(practiceWin){
            Row(state==null?"Return to menu":"Return to game",572,EndTutorial);
            return;
        }
        Label(panel,Tr("Lesson {0} of 7",lesson+1),50,538,432,38,20,settings.gold);
        Btn(panel,"Exit tutorial",39,595,213,56,EndTutorial);
        if(lesson>0)Btn(panel,"Previous lesson",273,595,227,56,()=>ChangeLesson(-1));

        var practice=Box(panel,"Scripted practice table",Arabic?-1018:558,10,1000,670);
        Art(practice,null,settings.ink,true);
        Label(practice,"Practice opponent",36,24,928,54,33,settings.gold);
        Label(practice,"Your practice hand",39,90,360,44,23);
        string[] hand=Learning?new[]{owned,Symbols[0].ToString(),Symbols[3].ToString(),Symbols[4].ToString()}:new[]{"C","A","T","P"};
        for(int i=0;i<hand.Length;i++){
            var card=Box(practice,"Practice hand card",54+i*86,141,74,97);
            Art(card,key);
            Label(card,hand[i],4,5,66,87,46,settings.gold,true);
        }
        if(lesson>0)Label(practice,Tr("Won: {0}",Learning?win:lesson<3?"B":"B C A T"),500,100,444,53,26,settings.gold);
        if(lesson==2 && !practicedPhonics)Label(practice,Tr("Lost: {0}",lost),500,161,444,53,26,settings.red);
        var activity=Box(practice,"Highlighted exercise",34,272,932,355);
        Art(activity,null,new Color(.16f,.12f,.24f,.98f));
        Art(Box(activity,"Gold outline",0,0,932,3),null,settings.gold);
        Label(activity,"↓",410,-54,109,56,44,settings.gold,true);
        if(Learning && lesson==3){
            Label(activity,practiceWord==""?"…":practiceWord,90,16,752,78,43,settings.gold,true);
            for(int i=0;i<goal.Length;i++){
                string tile=goal[goal.Length-i-1].ToString();
                Btn(activity,tile,466-goal.Length*54+i*108,132,101,90,()=>{
                    if(goal[practiceWord.Length].ToString()!=tile){TutorialHint("Check the order and try again.");return;}
                    practiceWord+=tile;
                    if(practiceWord==goal)ChangeLesson(1);else Show(Page.Tutorial);
                },content:true);
            }
            return;
        }
        if(Learning && (lesson==4 || lesson==5)){
            string wrong=DuelCourse.Sentence(Course,DuelCourse.Words(Course,lost)[0]);
            for(int i=0;i<2;i++){
                bool right=i==lesson%2;
                string line=right?sentence:wrong;
                Btn(activity,lesson==4?line:DuelCourse.Story(Course,line),52,23+i*155,820,139,()=>{
                    if(right)ChangeLesson(1);else TutorialHint("Check the order and try again.");
                },content:true);
            }
            return;
        }
        switch(lesson){
            case 0:
                for(int i=0;i<3;i++){
                    string letter=new[]{lost,win,hand[3]}[i];
                    Btn(activity,letter,214+i*172,46,150,92,()=>{
                        practiceSelection=letter;practiceFeedback=Tr("Selected: {0}",letter);Show(Page.Tutorial);
                    },practiceSelection==letter?lit:key);
                }
                Btn(activity,"Ask for Letter",200,183,532,66,()=>{
                    if(practiceSelection==win){Audio.Play(AudioManager.Cue.Ask);ChangeLesson(1);}
                    else TutorialHint(Learning?instruction:"Select B first.");
                });
                break;
            case 1:
                Label(activity,Tr("Do you have {0}?",owned),162,41,608,72,43,settings.gold);
                Btn(activity,"Yes",130,159,318,72,()=>{Audio.Play(AudioManager.Cue.Win);ChangeLesson(1);});
                Btn(activity,"No",484,159,318,72,()=>TutorialHint(Learning?Tr("Your practice hand")+" · "+owned:"Look at your four cards. C is in your hand."));
                break;
            case 2:
                PhonicsWords.Load();
                var examples=Learning?DuelCourse.Words(Course,lost):PhonicsWords.For("G");
                if(examples.Length!=5){Label(activity,"Example unavailable.",50,61,830,72);break;}
                string sound=examples[practiceVowel];
                string other=examples[(practiceVowel+1)%5];
                string logical=practiceVowel%2==0?sound:other;
                Btn(activity,"Hear example",181,29,570,58,()=>{
                    var clip=LessonSound(sound);
                    if(clip && speaker){speaker.Stop();speaker.clip=clip;speaker.Play();}
                    modelPlayed=clip!=null;
                });
                Btn(activity,logical,145,126,314,72,()=>TryTutorialSound(logical,sound));
                string right=logical==sound?other:sound;
                Btn(activity,right,485,126,314,72,()=>TryTutorialSound(right,sound));
                Label(activity,Tr("Sound {0} of 5",practiceVowel+1),221,244,490,56,25,settings.gold);
                break;
            case 3:
                Label(activity,practiceWord==""?"_ _ _":practiceWord,190,16,552,64,43,settings.gold,true);
                for(int i=0;i<3;i++){
                    string letter=new[]{"T","C","A"}[i];
                    Btn(activity,letter,214+i*169,97,150,70,()=>{
                        if(practiceWord.Length<3 && !practiceWord.Contains(letter))practiceWord+=letter;
                        Show(Page.Tutorial);
                    });
                }
                Btn(activity,"Reset",141,214,275,61,()=>{practiceWord="";Show(Page.Tutorial);});
                Btn(activity,"Save word",481,214,310,61,()=>{
                    if(practiceWord=="CAT"){Audio.Play(AudioManager.Cue.Accepted);ChangeLesson(1);}
                    else TutorialHint("Try the letters C, A and T in that order.");
                });
                break;
            case 4:
                Btn(activity,"Yesterday I see a cat.",65,51,802,66,()=>TutorialHint("Yesterday is in the past. Use saw."));
                Btn(activity,"Yesterday I saw a cat.",65,142,802,66,()=>{Audio.Play(AudioManager.Cue.Accepted);ChangeLesson(1);});
                break;
            case 5:
                Label(activity,"Yesterday I saw a cat.",55,27,822,63,36,settings.gold,true);
                Btn(activity,"It sat by the door. It looked at me.",65,124,802,66,()=>ChangeLesson(1));
                Btn(activity,"It sit by the door. It look at me.",65,211,802,66,()=>TutorialHint("Keep the story in the past. Try sat and looked."));
                break;
            case 6:
                Label(activity,Learning?story:"Yesterday I saw a cat. It sat by the door. It looked at me.",55,25,822,142,32,settings.gold,true);
                Btn(activity,"Submit practice story",121,213,690,68,()=>{
                    if(!practicedPhonics){TutorialHint("Go back and practice the lost letter first.");return;}
                    practiceWin=true;practiceFeedback="";
                    Audio.Play(AudioManager.Cue.Victory);
                    Show(Page.Tutorial);
                });
                break;
        }
    }

    void TryTutorialSound(string picked,string sound)
    {
        if(!modelPlayed || (speaker && speaker.isPlaying)){TutorialHint("Listen to the example first.");return;}
        if(picked!=sound){TutorialHint("Listen again and choose the matching word.");return;}
        Audio.Play(AudioManager.Cue.Accepted);
        modelPlayed=false;
        if(practiceVowel==4){practicedPhonics=true;ChangeLesson(1);}
        else{practiceVowel++;TutorialHint("Correct. Try the next sound.");}
    }

    void ChangeLesson(int delta)
    {
        lesson=Mathf.Clamp(lesson+delta,0,6);
        practiceFeedback="";
        if(lesson==2){practiceVowel=0;modelPlayed=false;}
        if(lesson==3)practiceWord="";
        Show(Page.Tutorial);
    }

    void TutorialHint(string key){practiceFeedback=Tr(key);Show(Page.Tutorial);}

    void EndTutorial()
    {
        PlayerPrefs.SetInt("DuelTutorialSeen",1);PlayerPrefs.Save();
        if(speaker && screens.Current==Page.Tutorial)speaker.Stop();
        Show(Destination());
    }
}

