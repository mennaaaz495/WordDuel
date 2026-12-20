using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ScreenManager;

public sealed partial class OnlineDuel
{
    static readonly string[] AvatarNames={"Blue hood","Crimson hood","Teacher owl","Golden book"};
    DuelProfile profile;
    RectTransform portraitSlot;
    bool resultLearning;
    int draftAvatar;
    string draftName;
    TMP_Text chosenAvatar;
    readonly Button[] avatarOptions=new Button[DuelProfile.AvatarCount];

    void OpenProfile()
    {
        draftAvatar=profile.avatar;
        draftName=profile.name;
        Show(Page.Profile);
    }

    void DrawProfile()
    {
        Title("Profile");
        Label(panel,"Display name",40,181,461,38,23,settings.gold);
        var displayName=Field(draftName??profile.name,"Display name",40,225,460,49,value=>draftName=value);
        displayName.characterLimit=32;
        if(locale.Font)displayName.textComponent.font=locale.Font;
        Label(panel,"Choose an avatar",40,286,461,43,24,settings.gold);
        int width=112;
        for(int i=0;i<DuelProfile.AvatarCount;i++){
            int choice=i, position=Arabic?DuelProfile.AvatarCount-1-i:i;
            var option=avatarOptions[i]=Btn(panel,"",38+position*117,337,width,136,()=>{
                draftAvatar=choice;PaintAvatarSelection();
            });
            option.name=AvatarNames[i];
            DrawAvatar(Box(option.transform,"Portrait",19,12,74,74),choice);
            Label(option.transform,AvatarNames[i],3,91,width-6,37,20,settings.gold);
        }
        chosenAvatar=Label(panel,"",43,480,454,41,21,settings.cream);
        PaintAvatarSelection();
        Btn(panel,"Save profile",40,535,459,56,()=>{
            profile.SaveIdentity(draftName,draftAvatar);
            if(state!=null)RefreshHudStrings(state);
            UpdateProfileAvatar();
            Toast("Profile saved.");
        });
        Btn(panel,"Back",40,603,221,53,()=>Show(Destination()));
        Btn(panel,"Settings",277,603,221,53,()=>Show(Page.Settings));

        var reportPanel=Box(panel,"Profile progress",(Arabic?-1004:565),24,970,640);
        Art(reportPanel,null,settings.ink);
        Label(reportPanel,"Your progress",28,19,555,54,34,settings.gold);
        var badge=Box(reportPanel,"Daily streak",600,19,340,54);
        Art(badge,key);
        Label(badge,Tr("Daily streak: {0}",profile.CurrentStreak),8,2,324,50,24,settings.gold);
        if(profile.CurrentStreak>0 && !Visuals.ReduceMotion)
            tween.Replace(badge,(.54f,t=>{if(badge)badge.localScale=Vector3.one*(1+.09f*Mathf.Sin(t*Mathf.PI));}));
        string summary=Tr("Games: {0} · Wins: {1} · Letters mastered: {2}",profile.games,profile.wins,profile.learning.mastered?.Length??0);
        Label(reportPanel,summary,30,82,910,54,27);
        Label(reportPanel,Tr("Words built: {0} · Best story score: {1}",profile.wordsBuilt,profile.bestStoryScore),30,138,910,52,27);
        Label(reportPanel,"Learning report",28,203,914,46,31,settings.gold);
        DrawLearningReport(reportPanel,258,352,profile.learning);
    }

    void PaintAvatarSelection()
    {
        for(int i=0;i<avatarOptions.Length;i++)
            avatarOptions[i].targetGraphic.color=i==draftAvatar?new Color(1,.81f,.49f):Color.white;
        SetUiText(chosenAvatar,Tr("Selected avatar: {0}",Tr(AvatarNames[draftAvatar])));
    }

    void DrawAvatar(RectTransform holder,int index)
    {
        float width=holder.sizeDelta.x,height=holder.sizeDelta.y;
        if(index==2){
            DrawOwl(holder,(width-65)/2,(height-56)/2,Mathf.Min(width,height)/66);
            return;
        }
        var sheet=header.GetComponent<RawImage>().texture;
        var view=Art(Box(holder,"Avatar art",0,0,width,height),sheet);
        Rect crop=index==0?new Rect(552,5,72,73):index==1?new Rect(860,5,72,73):new Rect(15,6,78,73);
        view.uvRect=new Rect(crop.x/1672,1-(crop.y+crop.height)/87,crop.width/1672,crop.height/87);
    }

    void UpdateProfileAvatar()
    {
        if(!portraitSlot)return;
        ClearChildren(portraitSlot);
        portraitSlot.GetComponent<RawImage>().color=profile.avatar>=2?settings.ink:Color.clear;
        DrawAvatar(portraitSlot,profile.avatar);
    }

    void ShowLocalName(TMP_Text label,int seat)
    {
        if(string.IsNullOrEmpty(profile?.name)){
            SetUiText(label,Tr("Player {0} (You)",seat+1));
            return;
        }
        bool rtl=DuelLocale.HasArabic(profile.name) && locale.Font;
        label.font=rtl?locale.Font:serif;
        label.text=rtl?DuelLocale.ShapeLine(profile.name):profile.name;
    }

    void DrawLearningReport(RectTransform root,int y,int height,DuelLearningReport report)
    {
        string CountLine(LearningCount item,string label)=>label+"  ×"+item.count;
        string[] practice=(report.practice??Array.Empty<LearningCount>())
            .Select(item=>CountLine(item,item.type)).ToArray();
        string[] grammar=(report.grammar??Array.Empty<LearningCount>())
            .Select(item=>CountLine(item,Tr(GrammarLabel(item.type)))).ToArray();
        DrawReportColumn(root,0,y,height,"Letters to practice",practice);
        DrawReportColumn(root,1,y,height,"Words learned",report.words??Array.Empty<string>());
        DrawReportColumn(root,2,y,height,"Grammar mistakes by type",grammar,
            report.hasGrammar?"No grammar mistakes recorded.":"Grammar report unavailable on this server.");
    }

    void DrawReportColumn(RectTransform root,int slot,int y,int height,string title,string[] lines,string empty="None")
    {
        int x=23+(Arabic?2-slot:slot)*311;
        Label(root,title,x,y,302,55,24,settings.gold);
        var viewport=Box(root,title+" list",x,y+60,302,height-60);
        Art(viewport,null,new Color(.14f,.11f,.19f,.96f),true);
        viewport.gameObject.AddComponent<RectMask2D>();
        var scroller=viewport.gameObject.AddComponent<ScrollRect>();
        FocusableScroll(scroller);
        var content=Box(viewport,"Report entries",8,0,286,height-60);
        var text=Label(content,"",0,0,286,height-60,22);
        text.enableAutoSizing=false;
        text.alignment=Arabic?TextAlignmentOptions.TopRight:TextAlignmentOptions.TopLeft;
        text.overflowMode=TextOverflowModes.Overflow;
        SetUiText(text,lines.Length==0?empty:string.Join("\n",lines),slot==1 && lines.Length>0);
        var rect=text.rectTransform;
        rect.anchorMin=rect.anchorMax=Vector2.up;
        rect.pivot=Vector2.up;rect.anchoredPosition=new Vector2(4,-8);
        float textHeight=Mathf.Max(height-68,text.GetPreferredValues(text.text,278,Mathf.Infinity).y+5);
        rect.sizeDelta=new Vector2(278,textHeight);
        content.anchorMin=content.anchorMax=Vector2.up;
        content.pivot=Vector2.up;content.anchoredPosition=new Vector2(8,0);
        content.sizeDelta=new Vector2(286,textHeight+16);
        scroller.content=content;scroller.viewport=viewport;scroller.horizontal=false;
        scroller.movementType=ScrollRect.MovementType.Clamped;scroller.scrollSensitivity=30;
    }

    static string GrammarLabel(string type)=>type switch {
        "spelling"=>"Spelling",
        "tense"=>"Verb tense",
        "agreement"=>"Subject–verb agreement",
        "article"=>"Articles",
        "capitalization"=>"Capitalization",
        "punctuation"=>"Punctuation",
        "duplicate"=>"Repeated words",
        "word order"=>"Word order",
        "incomplete"=>"Incomplete sentences",
        "meaning"=>"Meaning checks",
        "fragment"=>"Sentence fragments",
        "structure"=>"Sentence structure",
        _=>type
    };
}

