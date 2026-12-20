using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using static ScreenManager;

public sealed partial class OnlineDuel {
    bool Preparing=>state!=null && !state.solo && state.ownBook && !Mine &&
        state.phase=="Final" && string.IsNullOrEmpty(state.kind);
    bool CanSubmitBook=>Mine && Editable;
    readonly List<string> skippedHints=new List<string>();
    string hintTarget,hintSet;
    int hintDepth;
    TextMeshProUGUI nextTileNote;
    string WordMeaning(string word){
        var value=Meaning(word);
        return string.IsNullOrEmpty(value)?Clue(word,0):value;
    }
    void PlayStudy(AudioClip clip){
        if(!clip || !speaker || recording || !string.IsNullOrEmpty(state.kind))return;
        speaker.Stop();speaker.clip=clip;speaker.Play();
    }
    void BeginnerWord(){
        discoveryPanel=Box(bookContent,"My word hint",668,328,570,391);
        var root=discoveryPanel;
        BookLabel(root,practicePool?"Lost letters · build and record":"Winning letters · write only",6,0,552,46,24);
        var saved=practicePool?state.practice:state.words;
        string key=Course+"|"+ActionName+"|"+string.Concat(Pool)+"|"+string.Join(",",saved);
        if(key!=hintSet){hintSet=key;skippedHints.Clear();hintDepth=0;}
        string FindWord(){
            var used=saved.Concat(skippedHints).ToArray();
            if(Learning)return DuelCourse.Buildable(Course,Pool,used,state.minimum).FirstOrDefault();
            return BookEnglish.Load().Discover(Pool,state.minimum,used,false);
        }
        hintTarget=FindWord();
        if(hintTarget==null && skippedHints.Count>0){skippedHints.Clear();hintTarget=FindWord();}
        if(hintTarget==null){
            BookLabel(root,"No new word from these tiles yet.",10,55,550,84,24);
            BookLabel(root,"Try the other tray or review a saved word.",10,148,550,82,23);
            if(saved.Length>0){
                string w=saved.Last();
                BookLabel(root,w+"  ·  "+WordMeaning(w),10,239,550,68,25,true);
                var sample=LessonSound(w);
                if(sample)BookButton("Listen",800,640,300,56,()=>PlayStudy(sample));
            }
            return;
        }
        var clip=LessonSound(hintTarget);
        BookLabel(root,Tr("Meaning · {0}",WordMeaning(hintTarget)),9,47,550,68,27);
        nextTileNote=BookLabel(root,"",8,117,550,98,26,true);
        BookButton("Hint",688,550,162,60,()=>{hintDepth=Math.Min(2,hintDepth+1);RefreshTileNote();});
        BookButton("Listen",858,550,162,60,()=>PlayStudy(clip)).interactable=clip;
        var next=BookButton("Next clue",1028,550,187,60,()=>{
            skippedHints.Add(hintTarget);hintDepth=0;CraftEditor();
        });
        if(skippedHints.Count==0){
            skippedHints.Add(hintTarget);
            next.interactable=FindWord()!=null;
            skippedHints.Clear();
        }
        BookLabel(root,"Hint once for the next tile, twice for spelling. Build it yourself.",9,291,550,80,21);
    }
    void RefreshTileNote(){
        if(!nextTileNote || hintTarget==null)return;
        var spelling=DuelCourse.Fold(hintTarget);
        string value=DuelCourse.Fold(Draft);
        string line=Tr("Find a word with {0} letters.",spelling.Length);
        if(value==spelling)line=Tr("Match! Read it aloud to yourself · {0}",hintTarget);
        else if(hintDepth>=2)line=hintTarget+"\n"+string.Join("  ·  ",spelling.ToCharArray());
        else if(hintDepth==1)line=spelling.StartsWith(value,StringComparison.Ordinal)?
            Tr("Next tile · {0}   ({1}/{2})",spelling[value.Length],value.Length+1,spelling.Length):
            Tr("Different start. Try Undo or make your own word.");
        SetUiText(nextTileNote,line,true);
    }
    void WritingHelp(){
        bool story=chapter=="story";
        discoveryPanel=Box(bookContent,"Writing guide",668,328,570,391);
        var root=discoveryPanel;
        BookLabel(root,story?"Plan three sentences":"Try a sentence frame",0,0,566,60,27);
        string model=Course=="en"?"I learned the word “___” today.":DuelCourse.Sentence(Course,"___");
        BookLabel(root,story?Tr("Who or what?")+"\n"+Tr("What happened next?")+"\n"+Tr("How did it end?"):model,8,63,550,130,26,!story);
        BookLabel(root,story?"Use one winning word anywhere in your story.":"Replace the blank with a saved winning word. You can also write your own sentence.",9,200,548,90,22);
        if(state.words.Length>0){
            var w=state.words.Last();
            BookLabel(root,w+"  ·  "+WordMeaning(w),8,296,550,80,24,true);
        }
    }
    // Practice is local to this device. It never calls Send or changes the room timer.
    readonly System.Random quizRandom=new System.Random();
    string quizCourse,quizWord,reviewWord;
    int reviewDelay;
    string SelectPracticeWord(List<string> choices,string previous){
        if(reviewWord!=null && reviewDelay<=0 && previous!=reviewWord && choices.Contains(reviewWord)){
            var retry=reviewWord;reviewWord=null;return retry;
        }
        if(reviewDelay>0)reviewDelay--;
        return choices.First(w=>w!=previous && w!=reviewWord);
    }
    void WaitingPractice(){
        Label(panel,"Your friend is playing. Practice here for free.",28,176,484,65,23,settings.cream);
        if(Preparing)Btn(panel,"Prepare my next move",38,245,464,58,OpenBook,primary:true).name="Prepare draft";
        var root=Box(panel,"Quick practice",24,Preparing?311:254,492,367);
        LoadGlossary();
        var choices=meanings.Keys.Where(k=>k.StartsWith(Course,StringComparison.Ordinal))
            .Select(k=>k.Substring(2)).Where(w=>!string.IsNullOrEmpty(w) && (Course!=locale.Language || meanings[Course+w][1]!=w))
            .OrderBy(w=>quizRandom.Next()).ToList();
        if(choices.Count<3)return;
        if(quizCourse!=Course || !choices.Contains(quizWord)){
            quizCourse=Course;reviewWord=null;reviewDelay=0;
            quizWord=state.words.LastOrDefault(w=>choices.Contains(w))??choices[0];
        }
        string answer=quizWord;
        string Definition(string w)=>meanings[Course+w][Course==locale.Language?1:locale.MeaningColumn];
        var options=choices.Where(w=>Definition(w)!=Definition(answer)).Select(Definition)
            .Distinct().Take(2).Append(Definition(answer)).OrderBy(_=>quizRandom.Next()).ToArray();
        Label(root,"What does this mean?",0,0,491,42,22,settings.gold);
        var clip=LessonSound(answer);
        Label(root,answer,4,42,clip?305:484,59,33,settings.cream,true);
        if(clip)Btn(root,"Listen",317,44,168,51,()=>PlayStudy(clip));
        var feedback=Label(root,"Practice only · no points",0,282,491,62,22,settings.gold);
        var buttons=new List<UnityEngine.UI.Button>();
        foreach(string option in options){
            int y=105+buttons.Count*56;
            var button=Btn(root,option,9,y,474,51,()=>{
                if(Mine || !string.IsNullOrEmpty(state.kind))return;
                if(option!=Definition(answer)){
                    if(reviewWord==null){reviewWord=answer;reviewDelay=2;}
                    SetUiText(feedback,Tr("Try another meaning."));
                    if(clip)PlayStudy(clip);
                    return;
                }
                foreach(var b in buttons)b.interactable=false;
                SetUiText(feedback,"");
                Btn(root,"Correct! Next word",9,283,474,55,()=>{
                    quizWord=SelectPracticeWord(choices,answer);
                    Show(Page.Table);
                }).name="Next practice";
            },content:true);
            button.name=option==Definition(answer)?"Practice match":"Practice choice";
            buttons.Add(button);
        }
    }
}
