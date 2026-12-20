using System;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ScreenManager;

public sealed partial class OnlineDuel
{
    RectTransform notes;
    Task<LanguageIssue[]> proofTask;
    readonly System.Collections.Generic.Dictionary<string,LanguageIssue[]> checkedDrafts=new();
    string checkedText,checkedKind;
    bool proofQueued;
    float proofAt;
    string ProofText=>(chapter=="story" && !string.IsNullOrEmpty(state.story)?state.story:Draft).Trim();
    void RemoveNotes(){
        if(notes){notes.gameObject.SetActive(false);Destroy(notes.gameObject);notes=null;}
    }
    partial void ShowLanguageNotes(){
        RemoveNotes();proofQueued=false;
        if(Learning)return;
        if(discoveryPanel)discoveryPanel.gameObject.SetActive(true);
        string value=ProofText;
        if(value.Length==0)return;
        if(string.Equals(value,state.issuesText,StringComparison.Ordinal)){
            DrawBookReport(value,state.issues??Array.Empty<LanguageIssue>());return;
        }
        proofAt=Time.unscaledTime+.65f;proofQueued=true;
    }
    void TickProof(){
        if(Learning)return;
        if(proofTask!=null){
            if(!proofTask.IsCompleted)return;
            var task=proofTask;proofTask=null;
            if(task.IsFaulted){Debug.LogException(task.Exception.GetBaseException());return;}
            if(checkedDrafts.Count>=32)checkedDrafts.Clear();
            checkedDrafts[checkedKind+"|"+checkedText]=task.Result;
            if(checkedText==ProofText && checkedKind==ActionName && !notes){
                DrawBookReport(checkedText,task.Result);proofQueued=false;
            }
        }
        if(!proofQueued || Time.unscaledTime<proofAt)return;
        proofQueued=false;
        string value=checkedText=ProofText,kind=checkedKind=ActionName;
        if(checkedDrafts.TryGetValue(kind+"|"+value,out var previous)){DrawBookReport(value,previous);return;}
        var checker=BookEnglish.Load();
        proofTask=Task.Run(()=>checker.Inspect(value,kind));
    }
    void DrawBookReport(string value,LanguageIssue[] issues){
        if(chapter=="words" && (issues.Length==0 || state.ownBook && hintTarget!=null && DuelCourse.Fold(hintTarget).StartsWith(DuelCourse.Fold(value),StringComparison.Ordinal)))return;
        if(discoveryPanel)discoveryPanel.gameObject.SetActive(false);
        notes=Box(bookContent,"Owl's notes",667,324,584,398);
        ShowReport(notes,value,issues,584,398,Editable);
    }
    static string StyleCode(string type){
        switch(type){case "word order":return "WO";case "incomplete":return "S";case "meaning":return "?";case "spelling":return "Sp";case "tense":return "T";case "agreement":return "V";case "article":return "A";case "capitalization":return "Aa";default:return ".";}
    }
    static string Tint(string type){
        switch(type){case "spelling":return "#982A38";case "tense":return "#944600";case "agreement":return "#204D96";default:return "#692D7F";}
    }
    RectTransform DrawOwl(Transform root,float x,float y,float scale){
        var owl=Box(root,"Teacher owl",x,y,65,56);
        void Disc(string name,int x,int y,int w,int h,Color color){
            var shape=Box(owl,name,x,y,w,h).gameObject.AddComponent<PhonicsGraphic>();
            shape.color=color;shape.raycastTarget=false;
        }
        Disc("Feathers",2,6,60,48,new Color(.42f,.26f,.17f));Disc("Left eye",9,12,20,22,Color.white);Disc("Right eye",33,12,20,22,Color.white);
        Disc("Pupil",16,17,9,12,Ink);Disc("Pupil",40,17,9,12,Ink);Disc("Beak",26,30,9,12,settings.gold);
        owl.gameObject.AddComponent<BookOwlBlink>();
        owl.localScale=Vector3.one*scale;
        return owl;
    }
    void ShowReport(RectTransform root,string value,LanguageIssue[] list,int width,int height,bool edit){
        Art(root,null,settings.parchment,true);
        var owl=DrawOwl(root,8,4,1);
        var title=BookLabel(root,"Teacher owl",80,3,width-155,52,25);
        var clip=Box(root,"Annotated passage",8,61,width-16,height-178);
        Art(clip,null,new Color(1,1,1,.24f),true);clip.gameObject.AddComponent<RectMask2D>();
        var scroller=clip.gameObject.AddComponent<ScrollRect>();
        FocusableScroll(scroller);
        var passage=BookLabel(clip,"",0,0,width-34,height-178,22);
        passage.richText=true;passage.enableAutoSizing=false;passage.raycastTarget=true;
        passage.alignment=TextAlignmentOptions.TopLeft;passage.overflowMode=TextOverflowModes.Overflow;
        var runs=new System.Text.StringBuilder();
        for(int at=0;at<value.Length;){
            int index=Array.FindIndex(list,i=>i.start<=at && at<i.end);
            int end=index<0?value.Length:Math.Min(value.Length,list[index].end);
            foreach(var issue in list)if(issue.start>at)end=Math.Min(end,issue.start);
            string part=EscapeBook(value.Substring(at,end-at));
            runs.Append(index<0?part:"<link=\""+index+"\"><color="+Tint(list[index].type)+">"+part+"</color></link>");
            at=end;
        }
        passage.text=runs.ToString();
        var rect=passage.rectTransform;rect.pivot=Vector2.up;rect.anchoredPosition=new Vector2(5,-3);
        rect.sizeDelta=new Vector2(width-34,Mathf.Max(height-178,passage.GetPreferredValues(passage.text,width-34,Mathf.Infinity).y+8));
        scroller.content=rect;scroller.viewport=clip;scroller.horizontal=false;scroller.scrollSensitivity=30;
        var interaction=passage.gameObject.AddComponent<BookMarks>();interaction.label=passage;interaction.issues=list;
        var hint=BookLabel(root,"",8,height-112,width-16,55,21);int current=0;
        var fix=Btn(root,"Fix it",width-132,height-53,124,48,()=>{
            var i=list[current];
            string changed=value.Remove(i.start,i.end-i.start).Insert(i.start,i.suggestion);
            if(chapter=="words"){
                string check="";foreach(char c in changed.ToUpperInvariant()){if(!CanAdd(check,c.ToString())){BookFailure("That correction needs a tile outside your tray.");return;}check+=c;}
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(!debugSession)
#endif
                profile.Remember(i.word+" → "+i.suggestion);
            ChangeDraft(changed);
        });
        void Select(int index){
            current=index;
            LanguageIssue issue=list.Length==0?null:list[current];
            SetUiText(title,issue==null?"Teacher owl · All clear":Tr("Teacher owl")+" · "+StyleCode(issue.type)+" · "+issue.type+"  "+(index+1)+"/"+list.Length);
            SetUiText(hint,issue==null?"Your writing passed the local checks.":(issue.type=="Gemini"?"":issue.word+" · ")+issue.hint+
                (string.IsNullOrEmpty(issue.suggestion)?"":" → "+issue.suggestion),issue!=null);
            if(issue?.choices?.Length>1)hint.text+=" ("+string.Join(", ",issue.choices)+")";
            fix.gameObject.SetActive(edit && issue!=null && !string.IsNullOrEmpty(issue.suggestion));
            tween.Replace(hint,(.4f,t=>{if(hint)hint.maxVisibleCharacters=Mathf.CeilToInt(hint.text.Length*t);if(owl)owl.localScale=Vector3.one*(1+.12f*Mathf.Sin(Mathf.PI*t));}));
        }
        if(list.Length>1){
            Btn(root,"‹",10,height-53,70,48,()=>Select((current+list.Length-1)%list.Length));
            Btn(root,"›",85,height-53,70,48,()=>Select((current+1)%list.Length));
        }
        if(edit && chapter=="sentences" && state.teacherEnabled && !state.solo && state.phase=="Final" &&
            transport is NetClient net && value.Length<=240 && Uri.TryCreate(host,UriKind.Absolute,out var endpoint) &&
            (endpoint.IsLoopback || endpoint.Scheme=="https")){
            bool confirmed=false;
            Button ask=null;
            ask=Btn(root,"Ask Gemini",160,height-53,270,48,()=>{
                if(!confirmed){
                    confirmed=true;
                    SetUiText(hint,"Send this sentence to Google? Free-tier text may be used for training. Avoid personal details.");
                    SetUiText(ask.GetComponentInChildren<TextMeshProUGUI>(),"Send sentence");
                    return;
                }
                if(value==ProofText){
                    ask.interactable=false;
                    StartCoroutine(TeacherNote(net,root,value,list));
                }
            });
        }
        interaction.selected=Select;Select(0);
    }
    System.Collections.IEnumerator TeacherNote(NetClient net,RectTransform root,string value,LanguageIssue[] local){
        State reply=null;
        var snapshot=state;
        yield return net.Post(new Request{action="teach",room=snapshot.room,token=snapshot.token,text=value,consent=true},r=>reply=r);
        if(!root || state?.room!=snapshot.room || root!=notes || chapter!="sentences" || ProofText!=value)yield break;
        if(string.IsNullOrEmpty(reply?.teacherExplanation)){Toast("Teacher unavailable. Local checks still work.");yield break;}
        string fix=reply.teacherSuggestion??"";
        if(fix.Length>240 || fix.Contains("<") || fix.Contains(">") || reply.teacherExplanation.Length>150)yield break;
        var note=new LanguageIssue{start=0,end=value.Length,word=value,type="Gemini",soft=true,
            hint=EscapeBook(reply.teacherExplanation),suggestion=fix==value?"":fix};
        RemoveNotes();DrawBookReport(value,new[]{note}.Concat(local).ToArray());
    }
}
