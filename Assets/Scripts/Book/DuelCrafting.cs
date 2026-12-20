using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ScreenManager;

public sealed partial class OnlineDuel
{
    readonly Dictionary<string,string> drafts=new Dictionary<string,string>();
    string chapter="words",bookMessage="",inscribed="";
    RectTransform slots,tiles,rail;
    TMP_InputField manuscript;
    TextMeshProUGUI preview,counter,status,archive,waitingPen;
    float writtenAt,rejectedAt=-100;
    readonly RectTransform[] chapterMarks=new RectTransform[3];
    int chipOffset;
    string ActionName=>chapter=="words" && practicePool?"practice":chapter;
    string Draft=>drafts.TryGetValue(ActionName,out var value)?value:"";
    bool Editable=>(Mine || Preparing) && string.IsNullOrEmpty(state.kind) && !(chapter=="story" && !string.IsNullOrEmpty(state.story));
    string[] Pool=>practicePool?(state.practicePool??state.lost):state.availableWon??state.won;
    Color Ink=>new Color(.14f,.085f,.045f);
    void ResetBook(){hintSet=quizWord=null;drafts.Clear();chapter="words";bookMessage=inscribed="";rejectedAt=-100;chipOffset=0;SetBookView(false);}
    void TrackBookReply(State before,State after){
        if(before==null)return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if(debugSession)return;
#endif
        if(before.room==after.room && before.turn==before.seat && before.kind=="letterVoice" &&
            after.rejected>before.rejected && before.exampleWords!=null && before.step<before.exampleWords.Length)
            profile.Remember("↻ "+before.exampleWords[before.step]);
        if(before.room==after.room && before.turn==before.seat && before.kind=="letterVoice" &&
            before.exampleWords!=null && before.step<before.exampleWords.Length &&
            (after.step>before.step || after.accepted>before.accepted) && (!before.coach || (!before.solo || after.phonicsStars>=3) && (before.ownBook && before.course=="en" || before.step==before.steps.Length-1))){
            string word=before.exampleWords[before.step];
            profile.notebook.Remove("↻ "+word);
            profile.Remember((PhonicsWords.Guide(word)?[1]??before.steps[before.step].ToUpperInvariant())+" · "+word);
        }
        string saved=null,kind=null;
        if(after.words.Length>before.words.Length){saved=after.words.Last();kind="words";}
        if(after.practice.Length>before.practice.Length){saved=after.practice.Last();kind="practice";}
        if(after.sentences.Length>before.sentences.Length){saved=after.sentences.Last();kind="sentences";}
        if(!string.IsNullOrEmpty(after.story) && after.story!=before.story){saved=after.story;kind="story";}
        if(saved!=null){
            if(kind!="story")profile.Remember(saved);
            drafts.Remove(kind);inscribed=saved;writtenAt=Time.unscaledTime;
            bookMessage="Saved in your book";
            if(board){
                Audio.Play(AudioManager.Cue.Quill,settings.magicVolume);
                Audio.Play(AudioManager.Cue.Ink,.68f);
            }
        }else if(after.rejected>before.rejected && board)BookFailure(after.notice);
    }
    void BookFailure(string why){
        bookMessage=why;if(status)status.text=why;
        rejectedAt=Time.unscaledTime;FlashPage();
    }
    void FlashPage(){
        if(!readingBook || !bookContent || Visuals.ReduceMotion)return;
        var paper=bookContent.GetChild(0).GetComponent<RawImage>();
        var p=bookContent;var home=p.anchoredPosition;
        tween.Replace(p,(settings.shake,t=>{
            if(!p)return;
            p.anchoredPosition=home+Vector2.right*(1-t)*9*Mathf.Sin(24*t);
            paper.color=Color.Lerp(settings.red,Color.white,t);
        }));
    }
    void Tab(string tab,bool lost=false){
        chapter=tab;practicePool=lost;chipOffset=0;bookMessage="";PageFlip();CraftEditor();
    }
    TextMeshProUGUI BookLabel(Transform root,string text,int x,int y,int w,int h,int size=24,bool content=false){
        return Label(root,text,x,y,w,h,size,Ink,content);
    }
    void CraftEditor(){
        if(bookContent){bookContent.gameObject.SetActive(false);Destroy(bookContent.gameObject);}
        bookContent=Box(spread,"Manuscript",0,0,1280,740);
        Art(bookContent,null,Color.clear,true);
        Art(Box(bookContent,"Leather and parchment",-105,-30,1490,862),BookArt("Spread"));
        rail=Box(bookContent,"Binding",610,0,52,730);
        string[] tabs={"words","sentences","story"};
        string[] ribbons=state.guided?new[]{"Words · +4","Sentences · +8","Story · +16"}:new[]{"Words","Sentences","Story"};
        for(int i=0;i<3;i++){
            string tab=tabs[i];
            var ribbon=BookButton(ribbons[i],55+i*176,8,174,76,()=>Tab(tab));
            if(state.ownBook && i>0)ribbon.interactable=i==1?state.words.Length>0:state.sentences.Length>0;
            ribbon.targetGraphic.color=chapter==tab?Color.white:new Color(.84f,.84f,.88f);
            bool complete=i==0?state.words.Length>0:i==1?state.sentences.Length>0:!string.IsNullOrEmpty(state.story);
            var mark=Box(rail,tab,9,98+184*i,36,36);chapterMarks[i]=complete?mark:null;
            var rune=mark.gameObject.AddComponent<PhonicsGraphic>();rune.style=PhonicsGraphic.Style.Ring;
            rune.color=complete?settings.gold:settings.dim;rune.raycastTarget=false;
            if(complete){
                void Stroke(int x,int y,int w,int angle){
                    var line=Box(mark,"Check",x,y,w,4);line.localRotation=Quaternion.Euler(0,0,angle);Art(line,null,settings.gold);
                }
                Stroke(6,21,12,-40);Stroke(13,16,19,52);
            }
            var spineLabel=Label(rail,tab.ToUpperInvariant(),-18,142+184*i,90,25,16,settings.gold);
            spineLabel.rectTransform.localRotation=Quaternion.Euler(0,0,90);
        }
        BookButton("Back",979,18,230,60,BackFromBook);
        if(CanFinish && !state.guided)Btn(bookContent,"Finish",785,12,205,55,()=>Send("finish"));
        nextTileNote=null;hintTarget=null;manuscript=null;preview=null;slots=null;tiles=null;
        if(Learning && !state.ownBook){CourseBook();return;}
        if(chapter=="words")WordPage();else ProsePage();
        status=BookLabel(bookContent,Preparing?"Private draft · submit on your turn":bookMessage,24,682,575,43,21);
        if(!string.IsNullOrEmpty(state.kind) && Mine){
            SetUiText(status,"Waiting for opponent to review…");
            waitingPen=BookLabel(bookContent,"",540,644,62,69,37);
            var feather=Box(waitingPen.transform,"Feather",22,10,13,36).gameObject.AddComponent<PhonicsGraphic>();
            feather.color=settings.gold;feather.raycastTarget=false;
            Art(Box(waitingPen.transform,"Nib",26,38,3,18),null,Ink);
        }else waitingPen=null;
        ArchivePage();RefreshDraft();ShowLanguageNotes();
        if(Time.unscaledTime-rejectedAt<settings.shake)FlashPage();
    }
    void WordPage(){
        if(Arabic)BookLabel(bookContent,"Craft a word",111,96,415,74,32);
        else Art(Box(bookContent,"Craft a word",111,96,415,74),BookArt("Heading"));
        BookButton("Won",46,176,253,61,()=>Tab("words")).targetGraphic.color=practicePool?Color.gray:Color.white;
        BookButton(state.guided?"Practice words":"Lost",310,176,253,61,()=>Tab("words",true)).targetGraphic.color=practicePool?Color.white:new Color(.85f,.85f,.85f);
        counter=BookLabel(bookContent,"",30,245,544,48,28);
        slots=Box(bookContent,"Letter slots",32,296,550,140);
        tiles=Box(bookContent,"Tray",35,486,545,122);
        MakeInput("Type a word",95,439,430,41,false);
        manuscript.targetGraphic.color=new Color(.26f,.14f,.065f,.76f);
        BookButton("Clear",32,615,143,55,()=>ChangeDraft(""));
        BookButton("Undo",178,615,138,55,RemoveLast);
        BookButton(state.ownBook && practicePool?"Record this word":"Submit",324,605,263,74,SubmitDraft).interactable=CanSubmitBook;
    }
    Texture BookArt(string name)=>Resources.Load<Texture2D>("MagicBook/"+name);
    Button BookButton(string name,int x,int y,int width,int height,Action click){
        var button=Btn(bookContent,name,x,y,width,height,click,primary:name=="Submit");
        button.name=name;
        return button;
    }
    void MakeInput(string hint,int x,int y,int w,int h,bool multi){
        manuscript=Field(Draft,hint,x,y,w,h,InputDraft,multi,bookContent);
        manuscript.interactable=Editable;
        manuscript.onValidateInput+=(string text,int index,char c)=>{
            if(chapter!="words")return char.IsLetter(c) || char.IsWhiteSpace(c) || char.IsPunctuation(c)?c:'\0';
            string letter=DuelCourse.Fold(c.ToString());
            if(CanAdd(text,letter))return letter[0];
            BookFailure("Choose a letter from the tray.");return '\0';
        };
    }
    bool CanAdd(string text,string letter)=>Editable &&
        text.ToUpperInvariant().Count(c=>c.ToString()==letter)<Pool.Count(c=>c==letter);
    void InputDraft(string value){
        if(!Editable)return;
        string previous=Draft;
        if(chapter=="words"){
            string valid="";
            foreach(char c in DuelCourse.Fold(value))if(CanAdd(valid,c.ToString()))valid+=c;
            if(valid.Length!=value.Length)BookFailure("That tile is unavailable.");
            value=valid;manuscript.SetTextWithoutNotify(value);
        }
        drafts[ActionName]=value;RefreshDraft();ShowLanguageNotes();
        if(chapter=="words" && previous.Length==value.Length+1 && manuscript.isFocused){
            int index=0;while(index<value.Length && value[index]==previous[index])index++;
            ReturnTile(previous[index].ToString());
        }
    }
    void ChangeDraft(string value){
        if(!Editable)return;
        manuscript.SetTextWithoutNotify(value);InputDraft(value);
    }
    void InsertTile(string letter,int index){
        if(!CanAdd(Draft,letter)){BookFailure("That tile is unavailable.");return;}
        ChangeDraft(Draft.Insert(Math.Min(index,Draft.Length),letter));
        Audio.Play(AudioManager.Cue.KeySelect,settings.cardVolume);
    }
    void RemoveLast(){
        if(!Editable || Draft.Length==0)return;
        string ch=Draft.Substring(Draft.Length-1);bool focused=manuscript.isFocused;ChangeDraft(Draft.Substring(0,Draft.Length-1));
        if(!focused)ReturnTile(ch);
    }
    void ReturnTile(string ch){
        var flying=BookLabel(bookContent,ch,210,250,60,54,32);
        Vector3 a=flying.rectTransform.localPosition,b=a+new Vector3(90,-208,0);
        tween.Replace(flying,(settings.reflow,t=>{
            if(!flying)return;
            flying.rectTransform.localPosition=DuelTween.Arc(a,a+new Vector3(85,92,0),b,t);
            if(t>=1)Destroy(flying.gameObject);
        }));
    }
    static void ClearChildren(Transform parent){
        for(int i=parent.childCount-1;i>=0;i--){
            var child=parent.GetChild(i).gameObject;child.SetActive(false);Destroy(child);
        }
    }
    void RefreshDraft(){
        string value=chapter=="story" && !string.IsNullOrEmpty(state.story)?state.story:Draft;
        if(chapter=="words"){
            SetUiText(counter,Tr("{0} letters · {1}",value.Length,Tr(practicePool?
                "Lost-letter practice · record the word":"One tile per letter")));
            RefreshTileNote();
            ClearChildren(slots);ClearChildren(tiles);
            int count=Mathf.Max(3,value.Length);
            int cols=Mathf.Min(count,12),rows=Mathf.CeilToInt(count/(float)cols);
            int size=Mathf.Min(116,540/cols,136/rows);
            int leftEdge=(550-cols*size)/2,top=(140-rows*size)/2;
            for(int i=0;i<count;i++){
                var slot=Box(slots,"Slot",leftEdge+(i%cols)*size,top+(i/cols)*size,size,size);
                Art(slot,BookArt("Tile"),i<value.Length?Color.white:new Color(1,1,1,.6f));
                if(i<value.Length)BookLabel(slot,value[i].ToString(),0,0,size,size,size/2);
            }
            int k=0;
            var groups=Pool.GroupBy(c=>c).OrderBy(g=>g.Key).ToArray();
            int across=Mathf.Clamp(groups.Length,1,9),lines=Mathf.Max(1,Mathf.CeilToInt(groups.Length/(float)across));
            int side=Mathf.Min(86,540/across,120/lines);
            foreach(var group in groups){
                string ch=group.Key;int left=group.Count()-value.Count(c=>c.ToString()==ch);
                var b=Btn(tiles,"",(545-side*across)/2+k%across*side,k/across*side,side,side,()=>InsertTile(ch,Draft.Length),BookArt("Tile"));
                BookLabel(b.transform,ch,0,0,side,side,side/2);
                var badge=Box(b.transform,"Count",side*.56f,0,side*.41f,side*.26f);
                Art(badge,key);Label(badge,"x"+left,0,0,side*.41f,side*.26f,18,Color.white);
                bool enabled=CanAdd(value,ch);b.interactable=enabled;
                if(enabled){
                    var tile=b.gameObject.AddComponent<BookTile>();tile.page=bookContent;tile.slots=slots;
                    tile.slotIndex=p=>Mathf.Clamp(Mathf.FloorToInt((p.x-leftEdge)/size)+cols*Mathf.FloorToInt((p.y-top)/size),0,value.Length);
                    tile.view=bookCamera;tile.drop=index=>InsertTile(ch,index);
                }
                k++;
            }
        }else{
            var words=Regex.Matches(value,Course=="zh"?"[一-鿿]":@"\p{L}+");
            int sentences=Regex.Matches(value,@"[^.!?\s][^.!?]*[.!?]").Count;
            SetUiText(counter,Tr("{0} words · {1} sentences",words.Count,sentences));
            SetPreview(value);
        }
    }
    void ProsePage(){
        bool story=chapter=="story";
        BookLabel(bookContent,state.ownBook?(story?"Story · use one winning word":"Sentence · use one winning word"):story?"Weave a story":"Compose a sentence",26,80,574,55,34);
        MakeInput(story?"Write three sentences…":"Use a saved word…",34,148,560,story?200:120,true);
        if(story && !string.IsNullOrEmpty(state.story))manuscript.SetTextWithoutNotify(state.story);
        preview=BookLabel(bookContent,"",35,story?354:280,558,130,23);
        preview.richText=true;preview.alignment=TextAlignmentOptions.TopLeft;
        counter=BookLabel(bookContent,"",36,488,552,39);
        var choices=story?state.sentences:state.words;
        if(choices.Length>0){
            int offset=chipOffset%choices.Length;
            for(int i=0;i<Math.Min(3,choices.Length);i++){
                string chip=choices[(offset+i)%choices.Length];
                Btn(bookContent,chip,28+i*156,531,148,50,()=>ChangeDraft((Draft.TrimEnd()+" "+chip+" ").TrimStart()),content:true);
            }
            if(choices.Length>3)Btn(bookContent,"›",501,531,84,50,()=>{chipOffset+=3;CraftEditor();});
        }
        Btn(bookContent,"Submit "+(story?"story":"sentence"),85,597,460,56,SubmitDraft).interactable=CanSubmitBook;
    }
    static string EscapeBook(string s)=>s.Replace("<","‹").Replace(">","›");
    void SetPreview(string text){
        string result=EscapeBook(text);
        var phrases=chapter=="story"?state.sentences:state.words;
        if(Learning){SetUiText(preview,text,true);return;}
        string pattern=string.Join("|",phrases.Where(x=>!string.IsNullOrWhiteSpace(x)).OrderByDescending(x=>x.Length).Select(Regex.Escape));
        if(pattern.Length>0)result=Regex.Replace(result,@"(?<!\w)(?:"+pattern+@")(?!\w)",m=>"<color=#815100><u>"+m.Value+"</u></color>",RegexOptions.IgnoreCase);
        preview.text=result;
    }
    void SubmitDraft(){
        if(!CanSubmitBook || busy)return;
        composing=ActionName;
        string value=Draft;
        if(chapter=="words" && state.ownBook){
            value=DuelCourse.Fold(Draft).ToLowerInvariant();
            if(hintTarget!=null && DuelCourse.Fold(hintTarget)==DuelCourse.Fold(Draft))value=hintTarget;
        }
        Send(composing,value);
    }
    void ArchivePage(){
        string label=chapter=="words"?"Saved words":chapter=="story"?"Saved story":"Saved sentences";
        BookLabel(bookContent,label,670,80,575,55,34);
        string saved=chapter=="words"?string.Join("\n",practicePool?state.practice:state.words):
            chapter=="story"?state.story:string.Join("\n",state.sentences);
        for(int j=0;j<9;j++)Art(Box(bookContent,"Page ruling",704,184+54*j,483,1),null,new Color(.41f,.23f,.09f,.4f));
        string writing=saved??"";
        bool full=chapter=="words";
        discoveryPanel=null;
        if(full && state.ownBook){
            BeginnerWord();
        }else if(!full && state.ownBook){
            WritingHelp();
        }else if(full && !practicePool){
            string written=saved;
            saved=string.Join("\n",profile.notebook??new List<string>())+
                "\n"+string.Join(", ",profile.learning.words??Array.Empty<string>());
            saved=written+"\n— "+Tr("My learning notes")+" —\n"+saved;
            DiscoveryPage();
        }
        int height=full && practicePool && !state.ownBook?466:172;
        var viewport=Box(bookContent,"Saved writing",708,145,480,height);
        viewport.gameObject.AddComponent<RectMask2D>();Art(viewport,null,Color.clear,true);
        var scroll=viewport.gameObject.AddComponent<ScrollRect>();
        FocusableScroll(scroll);
        archive=BookLabel(viewport,saved??"",0,0,474,height,32,true);
        archive.richText=false;
        archive.enableAutoSizing=false;archive.overflowMode=TextOverflowModes.Overflow;
        var r=archive.rectTransform;r.pivot=Vector2.up;r.anchoredPosition=Vector2.zero;
        r.sizeDelta=new Vector2(474,Mathf.Max(height,archive.GetPreferredValues(saved??"",474,Mathf.Infinity).y+5));
        scroll.content=r;scroll.viewport=viewport;scroll.horizontal=false;scroll.scrollSensitivity=30;
        scroll.movementType=ScrollRect.MovementType.Clamped;
        archive.alignment=TextAlignmentOptions.TopLeft;
        if(!Visuals.ReduceMotion && inscribed!="" && writing.EndsWith(inscribed,StringComparison.Ordinal) && Time.unscaledTime-writtenAt<settings.inkTime){
            var labelText=archive;
            RawImage inkWave=null;
            if(inkRevealMaterial){
                inkWave=Art(Box(bookContent,"Ink on the page",716,154,450,102),null,new Color(.35f,.18f,.045f,.46f));
                inkWave.material=inkRevealMaterial;
            }
            tween.Replace(labelText,(settings.inkTime,t=>{
                if(!labelText)return;
                if(inkWave){
                    inkRevealMaterial.SetFloat("_Progress",t);
                    inkWave.SetMaterialDirty();
                    if(t>=1)Destroy(inkWave.gameObject);
                }
                labelText.maxVisibleCharacters=Mathf.CeilToInt((writing.Length-inscribed.Length)+inscribed.Length*t);
                int offset=writing.Length-inscribed.Length;
                if(t>=1)labelText.maxVisibleCharacters=int.MaxValue;
                string tint=ColorUtility.ToHtmlStringRGB(Color.Lerp(settings.gold,Ink,t));
                labelText.richText=true;
                labelText.text=EscapeBook(saved.Substring(0,offset))+Regex.Replace(EscapeBook(inscribed),@"[A-Za-z]+",m=>
                    state.issuesText==inscribed && (state.issues??Array.Empty<LanguageIssue>()).Any(i=>m.Index<i.end && m.Index+m.Length>i.start)?
                    m.Value:"<color=#"+tint+">"+m.Value+"</color>")+EscapeBook(saved.Substring(writing.Length));
            }));
            table.BookSpark(spread.position);
        }
    }
    RectTransform discoveryPanel;
    string discoveryKey,discoveryWord;
    string OwnHint(State s,bool lost){
        var pool=lost?s.practicePool:s.won;
        var saved=lost?s.practice:s.words;
        if(pool==null || pool.Length==0)return null;
        if(s.course!="en")return DuelCourse.Buildable(s.course,pool,saved,s.minimum).FirstOrDefault();
        return BookEnglish.Load().Discover(pool,s.minimum,saved,false);
    }
    string OwnClue(State s,bool lost){
        string w=OwnHint(s,lost);
        if(w==null)return Tr("No new word from these tiles yet.");
        if(s.course=="en")return Clue(w,0);
        string meaning=Meaning(w);
        return meaning.Length>0?Tr("Meaning · {0}",meaning):Tr("Find a word with {0} letters.",w.Length);
    }
    void OpenChapter(string tab,bool lost=false){
        chapter=tab;practicePool=lost;chipOffset=0;bookMessage="";
        board=true;Show(Page.Table);
    }
    void OwnedBookTurn(){
        string Tiles(string[] tiles)=>tiles.Length==0?Tr("None"):string.Join("  ",tiles);
        Label(panel,"Winning letters · write only",30,172,480,33,22,settings.gold);
        Label(panel,Tiles(state.won),30,207,480,38,26,settings.cream,true);
        Btn(panel,Tr("Build winning word · {0} saved",state.words.Length),39,246,462,51,()=>OpenChapter("words"),primary:true);
        Label(panel,"Lost letters · build and record",30,303,480,32,22,settings.gold);
        Label(panel,Tiles(state.practicePool),30,336,480,36,26,settings.cream,true);
        Btn(panel,Tr("Build lost word · {0} recorded",state.practice.Length),39,374,462,52,()=>OpenChapter("words",true));
        Btn(panel,"Sentences",39,437,226,51,()=>OpenChapter("sentences")).interactable=state.words.Length>0;
        Btn(panel,"Story",275,437,226,51,()=>OpenChapter("story")).interactable=state.sentences.Length>0;
        string guide=state.practice.Length==0 && OwnHint(state,true)!=null?"Build and record a lost word first.":
            state.words.Length==0?"Save a winning word to unlock sentences.":state.sentences.Length==0?
            "Build another word or write a sentence with one saved word.":"Write your story or keep building words.";
        Label(panel,guide,37,490,466,65,21,settings.gold);
        if(state.lost.Length>0)
            Btn(panel,Tr("Practice lost letter: {0}",state.lost[0]),39,558,462,46,()=>Send("practiceLetter",state.lost[0]));
        Row("Pass · 0 points",614,()=>Send("passCraft"));
    }
    string BookStep(State s)=>!string.IsNullOrEmpty(s.story)?"words":
        (s.sentences?.Length??0)>0?"story":(s.words?.Length??0)>0?"sentences":"words";
    string BookTip(State s){
        if(s.ownBook){
            if(OwnHint(s,false)!=null)return Tr("New word hint · {0}",OwnClue(s,false));
            if(s.words.Length>0)return Tr("Choose any saved winning word for your sentence.");
            return Tr("Keep winning letters.");
        }
        string next=BookStep(s);
        if(next=="story")return Tr("Turn your saved sentence into a story.");
        if(next=="sentences")return Tr("Build a sentence with {0}.",s.words[s.words.Length-1]);
        string word=Discovery(s);
        if(word==null)return Tr("No new word yet. Try practice or pass.");
        return Tr("Word ready · {0}",Learning?Meaning(word):Clue(word,0));
    }
    string BookAction(State s)=>BookStep(s)=="story"?"Open book · Write a story":
        BookStep(s)=="sentences"?"Open book · Make a sentence":
        Discovery(s)!=null?"Open book · Build a word":"Open the book";
    void BookNudge(State before,State after){
        if(before==null || before.room!=after.room || !after.guided || after.phase=="Result")return;
        if(after.ownBook){
            if(after.practice.Length>before.practice.Length){Toast(Tr("Lost word saved · {0}",OwnClue(after,true)));return;}
            if(after.sentences.Length>before.sentences.Length){Toast("Sentence saved. Story is unlocked.");return;}
            if(after.words.Length>before.words.Length){
                string saved=after.words[after.words.Length-1];
                string meaning=Meaning(saved);
                Toast(saved+"  ·  "+(string.IsNullOrEmpty(meaning)?Tr("Saved in your book"):meaning)+"\n"+
                    (Arabic?"افتحي الكتاب لكلمة جديدة أو جملة":Tr("Tap the book for another word or a sentence")));return;
            }
            if(after.phase=="Play" && after.won.Length>before.won.Length && OwnHint(after,false)!=null){Toast((Arabic?"كلمة جاهزة · اضغطي على الكتاب":Tr("Word ready · tap your book"))+"\n"+BookTip(after));return;}
        }
        if(after.sentences.Length>before.sentences.Length || after.words.Length>before.words.Length){
            Toast(BookTip(after));return;
        }
        if(after.phase=="Play" && after.won.Length>before.won.Length && Discovery(after)!=null)
            Toast("Word unlocked! Open the book after the letter round.");
    }
    string Discovery(State s){
        if(s.ownBook)return OwnHint(s,false);
        string course=DuelCourse.Code(s.course);
        if(course!="en"){
            var saved=s.words??Array.Empty<string>();
            return (s.won??Array.Empty<string>()).Distinct().SelectMany(tile=>DuelCourse.Words(course,tile))
                .FirstOrDefault(word=>!saved.Contains(word));
        }
        var pool=s.availableWon??s.won??Array.Empty<string>();
        var used=s.words??Array.Empty<string>();
        int min=Math.Max(2,s.minimum);
        bool advanced=profile.wordsBuilt>=10;
        string key=string.Concat(pool)+"|"+string.Join(",",used)+"|"+min+advanced;
        if(key!=discoveryKey){
            discoveryKey=key;
            discoveryWord=pool.Length<min?null:BookEnglish.Load().Discover(pool,min,used,advanced);
        }
        return discoveryWord;
    }
    string Clue(string word,int level){
        if(level>=2)return string.Join(" – ",word.ToUpperInvariant().ToCharArray());
        string[] pair=word switch{
            "cat"=>new[]{"An animal","It says meow."},
            "dog"=>new[]{"An animal","It barks."},
            "sun"=>new[]{"Look up outdoors.","It lights the day."},
            "book"=>new[]{"Look around the library.","It has pages and a cover."},
            "owl"=>new[]{"A library friend","A bird that hoots."},
            "pen"=>new[]{"On the desk","You write with it."},
            "ink"=>new[]{"On the desk","Liquid in a pen."},
            "page"=>new[]{"Look inside a book.","Turn it to read more."},
            _=>null
        };
        if(pair!=null)return Tr(pair[level]);
        return level==0?Tr("Find a word with {0} letters.",word.Length):
            Tr("Starts with {0} · {1} letters",char.ToUpperInvariant(word[0]),word.Length);
    }
    void DiscoveryPage(){
        discoveryPanel=Box(bookContent,"Discovery",668,328,570,391);
        var root=discoveryPanel;
        int level=Mathf.Clamp(state.hintLevel,0,2),cost=level+1;
        int balance=Math.Max(0,state.score-level*(level+1)/2);
        string word=Discovery(state);
        BookLabel(root,Tr("Hint points {0} · Pages {1}/3",balance,level+1),8,0,551,56,26);
        BookLabel(root,"1 score = 1 hint point. Unlocks last this match. Your score stays.",12,59,540,73,21);
        BookLabel(root,word!=null?Clue(word,level):state.words.Length>0?"Use a saved word in a sentence.":"Collect more won letters.",10,141,546,92,27);
        if(word!=null && level<2){
            var b=Btn(root,level==0?"Unlock clue · 1 point":"Reveal spelling · 2 points",58,250,445,70,
                ()=>{if(!busy)Send("hint",cost.ToString());});
            b.interactable=Editable && balance>=cost;
            if(balance<cost)BookLabel(root,"Keep playing to earn points.",8,325,550,48,22);
        }
    }
    void BookKeys(){
        TickProof();
        if(waitingPen && !Visuals.ReduceMotion)waitingPen.rectTransform.localRotation=Quaternion.Euler(0,0,16*Mathf.Sin(Time.unscaledTime*8));
        foreach(var mark in chapterMarks)if(mark)mark.localScale=Vector3.one*(Visuals.ReduceMotion?1:1+.12f*Mathf.Sin(Time.unscaledTime*4));
        if(chapter!="words" || !Editable || !manuscript || manuscript.isFocused)return;
        foreach(char c in Input.inputString){
            if(c=='\b'){Audio.Play(AudioManager.Cue.KeyPress);RemoveLast();}
            else if(char.IsLetter(c)){Audio.Play(AudioManager.Cue.KeyPress);InsertTile(char.ToUpperInvariant(c).ToString(),Draft.Length);}
        }
    }
    partial void ShowLanguageNotes();
}
