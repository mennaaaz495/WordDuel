using System;
using State=OnlineDuel.State;

public sealed class GameStateStore
{
    public State Current {get; private set;}
    public event Action<State,State> Changed;
    public event Action<int,string> LetterWon, LetterLost, LetterCleared;
    public event Action<int> CardDrawn, TurnChanged;
    public event Action<string> PhaseChanged, Notice;
    public event Action<State> PendingChallengeStarted, SubmissionAccepted, SubmissionRejected, GameOver;
    public void UnsubscribeAll(){
        Changed=null;LetterWon=LetterLost=LetterCleared=null;
        CardDrawn=TurnChanged=null;PhaseChanged=Notice=null;
        PendingChallengeStarted=SubmissionAccepted=SubmissionRejected=GameOver=null;
    }
    static string At(string[] list,int index,string fallback)=>
        list!=null && index<list.Length?list[index]:fallback;
    void Cleared(int seat,string[] before,string[] after){
        if(before==null || after==null || before.Length<=after.Length)return;
        var removed=new System.Collections.Generic.List<string>(before);
        foreach(string letter in after)removed.Remove(letter);
        foreach(string letter in removed)LetterCleared?.Invoke(seat,letter);
    }
    public void Apply(State s,bool repeatNotice=false){
        var old=Current;
        if(old!=null && s!=null){
            if(old.room!=s.room)old=null;
            else if(s.version>0 && s.version<=old.version)return;
        }
        Current=s;
        if(s!=null){
            if(old!=null){
                for(int i=old.won.Length;i<s.won.Length;i++) LetterWon?.Invoke(s.seat,s.won[i]);
                var prior=old.LossCards;var losses=s.LossCards;
                for(int i=prior.Length;i<losses.Length;i++) LetterLost?.Invoke(s.seat,losses[i]);
                for(int i=old.otherWins;i<s.otherWins;i++)LetterWon?.Invoke(1-s.seat,At(s.opponentWins,i,s.opponentWon));
                for(int i=old.otherLosses;i<s.otherLosses;i++)LetterLost?.Invoke(1-s.seat,At(s.opponentLosses,i,s.opponentLost));
                Cleared(s.seat,prior,losses);
                Cleared(1-s.seat,old.opponentLosses,s.opponentLosses);
                for(int i=s.remaining;i<old.remaining;i++) CardDrawn?.Invoke(s.remaining);
                if(s.accepted>old.accepted) SubmissionAccepted?.Invoke(s);
                if(s.rejected>old.rejected) SubmissionRejected?.Invoke(s);
            }
            if(old?.phase!=s.phase){
                PhaseChanged?.Invoke(s.phase);
                if(s.phase=="Result") GameOver?.Invoke(s);
            }
            if(old?.turn!=s.turn) TurnChanged?.Invoke(s.turn);
            if(!string.IsNullOrEmpty(s.kind) && (old?.kind!=s.kind || old.target!=s.target || old.reviewing!=s.reviewing || old.step!=s.step || old.voiceId!=s.voiceId))
                PendingChallengeStarted?.Invoke(s);
            if(repeatNotice || old?.notice!=s.notice) Notice?.Invoke(s.notice);
        }
        Changed?.Invoke(old,s);
    }
}
