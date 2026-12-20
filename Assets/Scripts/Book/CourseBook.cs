using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class OnlineDuel {
    // Each winning card unlocks its own lesson. Practice never unlocks prose.
    void CourseBook(){
        status=BookLabel(bookContent,"",30,654,550,66,22);
        waitingPen=null;
        if(!string.IsNullOrEmpty(state.kind)){
            BookLabel(bookContent,"Waiting for opponent to review…",42,190,523,116,29);
            BookLabel(bookContent,state.target,670,176,530,358,30,true);
            return;
        }
        var pool=practicePool?state.practicePool:state.won;
        pool??=Array.Empty<string>();
        var choices=DuelCourse.Choices(Course,ActionName,pool,state.words,state.sentences)
            .Where(x=>chapter=="story"?string.IsNullOrEmpty(state.story):
            chapter=="sentences"?!state.sentences.Contains(x):!(practicePool?state.practice:state.words).Contains(x)).ToArray();
        if(chapter=="words"){
            BookButton("Won",35,95,254,60,()=>Tab("words")).targetGraphic.color=practicePool?Color.gray:Color.white;
            BookButton("Practice words",298,95,268,60,()=>Tab("words",true)).targetGraphic.color=practicePool?Color.white:Color.gray;
        }
        BookLabel(bookContent,DuelCourse.Name(Course)+" · "+Tr(practicePool?"Practice words":"Won letters"),687,110,510,57,27);
        BookLabel(bookContent,string.Join("  ·  ",pool),676,172,537,78,31,true);
        BookLabel(bookContent,string.Join(" · ",practicePool?state.practice:state.words)+"\n\n"+
            (practicePool?"":string.Join("\n",state.sentences)+"\n"+state.story),665,250,555,309,29,true);
        if(choices.Length==0){
            BookLabel(bookContent,chapter=="story"?"Save a sentence first.":chapter=="sentences"?"Save a won word first.":
                practicePool?"No practice words available.":"No more words from won cards. Try practice or pass.",42,216,523,195,29);
            return;
        }
        chipOffset=(chipOffset+choices.Length)%choices.Length;
        string answer=choices[chipOffset];
        if(chapter=="words"){
            string source=pool.First(card=>DuelCourse.Words(Course,card).Contains(answer));
            BookLabel(bookContent,source+"   ·   "+Meaning(answer),670,561,532,77,32,true);
        }
        BookButton("‹",40,172,85,65,()=>{chipOffset--;CraftEditor();});
        BookButton("›",482,172,85,65,()=>{chipOffset++;CraftEditor();});
        BookLabel(bookContent,Tr("Put the tiles in order")+"  "+(chipOffset+1)+"/"+choices.Length,128,163,350,81,22);
        var previewText=BookLabel(bookContent,"",39,252,529,112,29,true);
        string separator=Course=="zh" || chapter=="words"?"":" ";
        string[] pieces=chapter=="story"?answer.Split(Course=="zh"?'。':'.').Where(t=>t.Trim().Length>0).Select(t=>t.Trim()+(Course=="zh"?"。":".")).ToArray():
            chapter=="sentences"?DuelCourse.SentenceTiles(Course,answer):
            answer.Select(c=>c.ToString()).ToArray();
        var played=new List<int>();
        var controls=new List<UnityEngine.UI.Button>();
        int[] order=Enumerable.Range(0,pieces.Length).OrderBy(x=>UnityEngine.Random.value).ToArray();
        void Refresh(){
            SetUiText(previewText,played.Count==0?"…":string.Join(separator,played.Select(i=>pieces[order[i]])),true);
            for(int i=0;i<controls.Count;i++)controls[i].interactable=!played.Contains(i) && !busy;
        }
        int cols=chapter=="story"?1:chapter=="sentences"?2:5;
        int width=528/cols;
        if(order.SequenceEqual(Enumerable.Range(0,pieces.Length)))Array.Reverse(order);
        foreach(int index in order){
            int id=controls.Count;
            int col=Course=="ar"?cols-1-id%cols:id%cols;
            controls.Add(Btn(bookContent,pieces[index],39+col*width,372+id/cols*71,width-5,64,()=>{
                played.Add(id);Audio.Play(AudioManager.Cue.KeySelect);Refresh();
            },content:true));
        }
        Refresh();
        BookButton("Undo",39,593,162,56,()=>{if(played.Count>0)played.RemoveAt(played.Count-1);Refresh();});
        BookButton("Hint",211,593,143,56,()=>{
            SetUiText(status,answer,true);
            if(chapter=="words"){var sample=LessonSound(answer);if(sample)speaker.PlayOneShot(sample);}
        });
        BookButton("Submit",364,593,204,56,()=>{
            if(busy)return;
            var attempt=string.Join(separator,played.Select(i=>pieces[order[i]]));
            if(attempt!=answer){SetUiText(status,"Check the order and try again.");Audio.Play(AudioManager.Cue.Rejected);played.Clear();Refresh();return;}
            Send(ActionName,answer);
        });
    }
}
