using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Request=OnlineDuel.Request;
using State=OnlineDuel.State;

// One instance per Solo match. The UI receives copies, never the opponent's cards.
public sealed partial class LocalDuelServer : IDuelTransport
{
    const int HandLimit=4;
    string course="en";
    string Alphabet=>DuelCourse.Alphabet(course);
    static readonly string[] Examples="cat/cake bed cab/city dog bed/bee fish go/gem hat sit/site jam kite lip map net hot/home pen queen red sun/rose top cup/cube van wet box/xylophone yes/my zip".Split(' ');
    sealed class Player {
        public readonly List<string> hand=new List<string>(),won=new List<string>(),lost=new List<string>(),
            words=new List<string>(),practice=new List<string>(),sentences=new List<string>(),
            mastered=new List<string>(),retry=new List<string>();
        public string story="";
        public int hintLevel,score,storyScore,lossCount,phonicsStars;
        public string phonicsTarget="";
        public readonly List<string> practiceTiles=new List<string>();
        public readonly Dictionary<string,int> grammar=new Dictionary<string,int>(StringComparer.Ordinal);
        public readonly HashSet<string> grammarAttempts=new HashSet<string>(StringComparer.Ordinal);
        public bool done;
        public readonly Dictionary<string,int> lessons=new Dictionary<string,int>();
    }
    readonly Player[] players={new Player(),new Player()};
    readonly Stack<string> deck=new Stack<string>();
    readonly Random random=new Random();
    readonly IGrammarChecker grammar;
    readonly ISpellChecker spelling;
    readonly IWordSpeech reader;
    readonly IPronunciationJudge judge,phonics;
    readonly ExampleWordJudge wordJudge;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly double minDelay,maxDelay;
    double due=-1;
    readonly string sessionId=Guid.NewGuid().ToString("N");
    string phase="",kind="",target="",prompt="",audio="",notice="",difficulty;
    int combo,turn,minimum,points,accepted,rejected,deckSize=52;
    int winner=-1;
    string reason="";
    LanguageIssue[] issues=Array.Empty<LanguageIssue>();
    string issuesText="";
    bool weighted,keep,reviewing,perVowel,guided;
    const int AskTurns=10, BookTurns=6;
    int roundUsed, attempts, lastSeat=-1,lastPoints;
    string lastAction="",lastLetter="";
    int step;
    int emote,emoteId,botEmote,botEmoteId;
    double lastEmote=-4,lastBotEmote=-4;
    string voiceId="",botMove="";
    public readonly VoiceCoach Coach;
    bool coached,needsPractice,ownBook;
    string listeningExample="";
    int WritingTurns=>ownBook?12:BookTurns;
    string soundId="";
    string[] pair=Array.Empty<string>();
    string[] Steps()=>coached && kind=="letterVoice"?pair:kind=="letterVoice" && course!="en"?DuelCourse.Words(course,target):kind=="letterVoice"?"AEIOU"
        .Select(v=>"AEIOU".Contains(target)?v.ToString():target+char.ToLowerInvariant(v)).ToArray():Array.Empty<string>();
    string[] ExampleWords()=>ownBook && course!="en" && course!="ar" && kind=="letterVoice"?new[]{listeningExample}:kind=="letterVoice" && (coached || course!="en")?Steps():kind=="letterVoice" && guided && wordJudge!=null?PhonicsWords.For(target):Array.Empty<string>();
    Player Active=>players[turn];
    Player Other=>players[1-turn];
    public LocalDuelServer(IGrammarChecker grammar,ISpellChecker spelling,IWordSpeech reader,
        IPronunciationJudge judge,double minDelay,double maxDelay,IPronunciationJudge phonics=null,ExampleWordJudge wordJudge=null){
        this.grammar=grammar;this.spelling=spelling;this.reader=reader;this.judge=judge;this.phonics=phonics??judge;this.wordJudge=wordJudge;
        Coach=new VoiceCoach(this.phonics as LocalPhonicsJudge,wordJudge);
        this.minDelay=minDelay;this.maxDelay=maxDelay;
    }
    public IEnumerator Post(Request data,Action<State> receive){
#if UNITY_WEBGL && !UNITY_EDITOR
        State reply;
        try{reply=Handle(data);}catch(ArgumentException ex){reply=new State{error=ex.Message};}
        receive(reply);
        yield break;
#else
        var task=Task.Run(()=>Handle(data));
        while(!task.IsCompleted)yield return null;
        receive(task.IsFaulted?new State{error=task.Exception.GetBaseException().Message}:task.Result);
#endif
    }
    static void Need(bool ok,string message){if(!ok)throw new ArgumentException(message);}
    State Handle(Request d){
        if(d.action=="create"){
            Need(phase=="" && d.solo,"Solo only.");
            course=DuelCourse.Code(d.course);perVowel=true;guided=d.guided;coached=guided && d.coach;ownBook=coached && d.ownBook;keep=guided?d.bonusTurn:d.keep;minimum=d.hard?3:2;difficulty=(d.difficulty??"normal").ToLowerInvariant();
            if(difficulty!="hard" && difficulty!="easy")difficulty="normal";
            Need(d.deckSize==0 || d.deckSize==26 || d.deckSize==52,"Choose 26 or 52 cards.");
            deckSize=d.deckSize==26?26:52;
            weighted=course=="en" && deckSize==52 && d.weighted;
            var cards=Distribution().ToCharArray();
            for(int i=cards.Length-1;i>=0;i--){
                int j=random.Next(i+1);
                deck.Push(cards[j].ToString());cards[j]=cards[i];
            }
            foreach(var p in players)for(int i=0;i<HandLimit;i++)p.hand.Add(deck.Pop());
            phase="Play";notice="Computer opponent ready.";
        }else if(d.action=="state"){
            if(due>=0 && clock.Elapsed.TotalSeconds>=due){
                ComputerMove();due=-1;plan=default;
            }
        }else if(d.action=="emote"){
            Need(phase=="Play" || phase=="Final","Emotes are available during a match.");
            Need(d.emote>=0 && d.emote<6,"Choose a preset emote.");
            Need(clock.Elapsed.TotalSeconds-lastEmote>=4,"Wait before sending another emote.");
            emote=d.emote;emoteId++;lastEmote=clock.Elapsed.TotalSeconds;
        }else{
            Need(phase=="Play" || phase=="Final","Round is not active.");
            if(!string.IsNullOrEmpty(d.voiceId))Need(d.voiceId==voiceId,"This recording has already changed.");
            if(kind=="draw"){
                Need(d.action=="draw" && turn==1,"The player who gave the card draws next.");
                DrawReplacement();
            }else if(kind=="answerGuess" && turn==1){
                Need(d.action=="answerGuess","Answer the computer first.");
                Need(d.text=="yes" || d.text=="no","Choose Yes or No.");
                Need((d.text=="yes")==Other.hand.Contains(target),
                    d.text=="yes"?"Check your hand. You do not have "+target+".":"Check your hand. You have "+target+".");
                string letter=target;
                Clear();
                int captures=Active.won.Count;
                Guess(letter);
                botMove=players[1].won.Count>captures?"You gave the computer "+letter+".":
                    "You said No. The computer will practice "+letter+".";
            }else if(reviewing && turn==1){
                Need(d.action=="approve" || d.action=="reject","Review the submission first.");
                if(d.action=="approve")Accept("Opponent approved.");
                else{
                    rejected++;notice="Try again. "+d.text;
                    if(kind.EndsWith("Voice")){Active.retry.Add(target);audio="";reviewing=false;}
                    else{skipped.Add(kind+" "+target);Clear();if(guided)EndGuidedTurn("reject");else Advance();}
                }
            }else{
                Need(turn==0,"Wait for your turn.");
                if(d.action=="deferVoice"){
                    Need(guided && kind.EndsWith("Voice") && !reviewing,"No practice to defer.");
                    string missed=target;
                    if(!Active.retry.Contains(target))Active.retry.Add(target);
                    Clear();notice="Saved for practice. No recording grade.";
                    EndGuidedTurn("defer",missed);
                }else if(d.action=="skipVoice"){
                    Need(kind.EndsWith("Voice") && !reviewing,"No recording to skip.");
                    Need(!RequiredPronunciation,"Finish the five sounds to hand over your turn.");
                    Active.retry.Add(target);rejected++;
                    string missed=target;
                    if(!guided && kind=="letterVoice")turn=1-turn;
                    Clear();notice="Skipped. No points. Letters kept for practice.";
                    if(guided)EndGuidedTurn("skip",missed);else Advance();
                }else if(d.action=="voice")Voice(d.audio);
                else{
                    Need(kind=="","Complete the pending challenge first.");
                    var text=(d.text??"").Trim();
                    if(d.action=="guess")Guess(text.ToUpperInvariant());
                    else if(d.action=="hint"){
                        Need(!guided || phase=="Final","Open the book first.");
                        Need(Active.hintLevel<2 && text==(Active.hintLevel+1).ToString(),"Hint already unlocked.");
                        Need(Active.score>=(Active.hintLevel==0?1:3),"Not enough hint points.");
                        Active.hintLevel++;
                    }
                    else if(d.action=="finish")Finish();
                    else if(d.action=="passCraft")PassCraft();
                    else if(d.action=="practiceLetter")PracticeLetter(text.ToUpperInvariant());
                    else Submit(d.action,text);
                }
            }
        }
        if((kind=="draw"?turn==0:turn==1) && !reviewing && kind!="answerGuess" && phase!="Result" && due<0)
        {
            plan=PlanMove();
            due=clock.Elapsed.TotalSeconds+minDelay+random.NextDouble()*(maxDelay-minDelay);
        }
        return View();
    }
    string[] Report(List<string> items)=>items.GroupBy(x=>x).OrderByDescending(g=>g.Count())
        .Select(g=>g.Key+" ("+(g.Key.Length==1?course!="en"?DuelCourse.Words(course,g.Key)[0]:Examples[g.Key[0]-'A']:g.Key)+") x"+g.Count()).ToArray();
    OnlineDuel.ResultStats Stats(Player p)=>new OnlineDuel.ResultStats{
        won=p.won.Count,lost=p.lossCount,words=p.words.Count,sentences=p.sentences.Count,
        score=p.score,storyScore=p.storyScore,mastered=Report(p.mastered),practiceAgain=Report(p.retry)
    };
    string Distribution()=>deckSize==26?Alphabet:Alphabet+(weighted?
        new string(Alphabet.Where(c=>!"JQVXZ".Contains(c)).ToArray())+"AEIOU":Alphabet);
    State View(){
        var me=players[0];var bot=players[1];
        return new State{
            course=course,coach=coached,ownBook=ownBook,wordLessons=ownBook && (course=="en" || course=="ar"),soundId=soundId,guided=guided,weighted=weighted,deckSize=deckSize,roundUsed=roundUsed,roundLimit=phase=="Play"?AskTurns:WritingTurns,
            lastSeat=lastSeat,lastPoints=lastPoints,lastAction=lastAction,lastLetter=lastLetter,
            grammar=me.grammar.OrderBy(item=>item.Key).Select(item=>new LearningCount{type=item.Key,count=item.Value}).ToArray(),
            issues=issues,issuesText=issuesText,availableWon=Available(me).ToArray(),hintLevel=me.hintLevel,minimum=minimum,otherWords=bot.words.ToArray(),otherSentences=bot.sentences.ToArray(),otherStory=bot.story,
            steps=Steps(),exampleWords=ExampleWords(),step=step,voiceId=voiceId,perVowel=perVowel,retryCount=Active.retry.Count(t=>t==target),
            phonicsStars=me.phonicsStars,phonicsTarget=me.phonicsTarget,
            botPlan=plan.action??"",botMove=botMove,botSpoken=plan.action=="voice"?plan.text:"",botDelay=(float)Math.Max(0,due-clock.Elapsed.TotalSeconds),
            opponentWins=bot.won.ToArray(),opponentLosses=ownBook?bot.practiceTiles.Concat(bot.lost).ToArray():bot.lost.ToArray(),combo=combo,keep=keep,
            practicePool=ownBook?me.practiceTiles.ToArray():me.lost.Concat(me.practiceTiles).ToArray(),
            yourStats=phase=="Result"?Stats(me):null,opponentStats=phase=="Result"?Stats(bot):null,
            bestWord=me.words.Concat(bot.words).OrderByDescending(w=>w.Length).ThenBy(w=>w,StringComparer.OrdinalIgnoreCase).FirstOrDefault(),
            solo=true,room=sessionId.Substring(0,8).ToUpperInvariant(),token=sessionId,phase=phase,turn=turn,remaining=deck.Count,
            score=me.score,opponentScore=bot.score,opponentHand=bot.hand.Count,
            otherWins=bot.won.Count,otherLosses=bot.lost.Count+(ownBook?bot.practiceTiles.Count:0),opponentWon=bot.won.LastOrDefault()??"",
            opponentLost=bot.lost.LastOrDefault()??"",hand=me.hand.ToArray(),won=me.won.ToArray(),
            lost=me.lost.ToArray(),words=me.words.ToArray(),practice=me.practice.ToArray(),
            sentences=me.sentences.ToArray(),story=me.story,done=me.done,finished=me.done,
            lostCleared=me.lost.Count==0,storyAccepted=me.story!="",winner=winner,reason=reason,
            mastered=me.mastered.ToArray(),
            retry=me.retry.ToArray(),masteryReport=Report(me.mastered),practiceReport=Report(me.retry),
            notice=notice,kind=kind,target=target,prompt=prompt,audio=audio,reviewing=reviewing,
            accepted=accepted,rejected=rejected,emote=emote,emoteId=emoteId,otherEmote=botEmote,otherEmoteId=botEmoteId
        };
    }
    bool CanProgress(int seat){
        var player=players[seat];
        if(player.story!="")return true;
        if(seat==1)return WritingMove().action!=null;
        var pool=Available(player);
        return player.words.Count>0 || spelling.CanFormWord(pool,minimum,player.words);
    }
    bool RequiredPronunciation=>guided && phase=="Play" && kind=="letterVoice";

    void EndGuidedTurn(string action,string letter="",int earned=0){
        lastSeat=turn;lastAction=action;lastLetter=letter;lastPoints=earned;
        roundUsed++;
        // The ten asks are shared in bonus mode. The book always alternates.
        if(!(keep && action=="win" && roundUsed<AskTurns && Other.hand.Count>0))turn=1-turn;
        if(phase=="Play" && (roundUsed>=AskTurns || players.Any(p=>p.hand.Count==0))){
            phase="Final";roundUsed=0;
        }else if(phase=="Final" && roundUsed>=WritingTurns){
            int comparison=players[0].score.CompareTo(players[1].score);
            End(comparison==0?-1:comparison>0?0:1,"turn_limit");
        }
    }
    void Advance(){
        if(guided)return;
        if(phase=="Play"){
            if(players.All(p=>p.hand.Count==0) && deck.Count>0)
                foreach(var player in players)
                    if(deck.Count>0)player.hand.Add(deck.Pop());
            if(players.Any(p=>p.hand.Count>0)){
                // A player with no cards may ask, but cannot be asked.
                if(Other.hand.Count==0)turn=1-turn;
                return;
            }
            phase="Final";
        }
        if(phase!="Final" || kind!="")return;
        bool current=CanProgress(turn),other=CanProgress(1-turn);
        if(!current && !other){
            int comparison=players[0].score.CompareTo(players[1].score);
            End(comparison==0?-1:comparison>0?0:1,"stuck");
        }else if(!current){
            turn=1-turn;
        }
    }
    void End(int seat,string why){
        phase="Result";winner=seat;reason=why;due=-1;plan=default;Clear();
        notice=seat<0?"Draw":seat==0?"You won!":"Computer won";
    }
    bool Complete(int seat){
        var player=players[seat];
        if(player.lost.Count!=0 || player.story=="" || OwesPractice(player))return false;
        player.done=true;
        End(seat,"story_complete");
        return true;
    }
    void StartLetterPractice(string letter){
        kind="letterVoice";target=letter;points=2;attempts=step=0;
        Active.phonicsStars=0;Active.phonicsTarget="";
        voiceId=Guid.NewGuid().ToString("N");
        if(coached){
            needsPractice=false;
            Active.lessons.TryGetValue(letter,out int count);
            Active.lessons[letter]=count+1;
            int index=(count+(course=="en"?Math.Max(0,"AEIOU".IndexOf(letter)):0))%5;
            var words=course=="en"?PhonicsWords.For(letter):DuelCourse.Words(course,letter);
            var word=course=="en" && letter=="R" && index==0?"rabbit":words[index];
            soundId=course=="en"?PhonicsWords.Guide(word)?[2]??LocalPhonicsJudge.ClipId(letter,index):"";
            if(soundId=="-")soundId="";
            pair=soundId==""?new[]{word}:new[]{soundId.TrimStart('_').ToLowerInvariant(),word};
        }
        if(ownBook){
            listeningExample=pair.Last();
            if(course=="en"){
                soundId="";
                pair=PhonicsWords.Lesson(letter).Select(row=>row[1]).ToArray();
            }else{
                if(course=="ar"){soundId="";pair=new[]{listeningExample};}
                else{
                var info=DuelCourse.CardSound(course,letter);
                soundId=info[2];pair=new[]{info[3]};
                }
            }
        }
        prompt="Say "+(ownBook?Steps()[0]:string.Join("  ",Steps()));
        notice="Listen, then repeat "+Steps()[0]+".";
    }
    void PracticeLetter(string letter){
        Need(phase=="Final" && Active.lost.Contains(letter),"Choose a lost letter to practice in Final.");
        StartLetterPractice(letter);
    }
    void PassCraft(){
        Need(phase=="Final","Crafting turns can only pass in Final.");
        if(guided){EndGuidedTurn("pass");return;}
        turn=1-turn;
        Advance();
    }
    void Guess(string letter){
        Need(phase=="Play" && letter.Length==1 && Alphabet.Contains(letter),"Choose a card from this deck.");
        Need(Other.hand.Count>0,"The other player has no cards to ask for.");
        bool hit=Other.hand.Remove(letter);
        var drawer=hit?Other:Active;
        bool willDraw=deck.Count>0 && drawer.hand.Count<HandLimit;
        Observe(turn,letter,hit,willDraw && (hit?!guided && turn==1:turn==0));
        if(hit){
            Active.won.Add(letter);Active.score++;
            if(willDraw && !guided)Other.hand.Add(deck.Pop());
            combo=keep?combo+1:0;
            notice="Collected "+letter;
            if(guided && willDraw){
                lastSeat=turn;lastAction="win";lastLetter=letter;lastPoints=1;
                kind="draw";target=letter;
                notice="Take a replacement from the draw pile.";
            }else if(guided)EndGuidedTurn("win",letter,1);
            else{if(!keep)turn=1-turn;Advance();}
        }else{
            combo=0;
            if(willDraw)Active.hand.Add(deck.Pop());
            Active.lost.Add(letter);Active.lossCount++;
            if(guided){lastSeat=turn;lastAction="miss";lastLetter=letter;lastPoints=0;}
            StartLetterPractice(letter);
        }
    }
    void DrawReplacement(){
        string collected=target;
        Other.hand.Add(deck.Pop());
        if(turn==1)rivalDraws++;
        Clear();
        notice="Replacement card drawn.";
        EndGuidedTurn("win",collected,1);
    }
    void Finish(){
        Need(phase=="Final","Finish is available in Final.");
        Need(Complete(turn),"Clear every lost letter and save an accepted story first.");
    }
    void Clear(){soundId="";needsPractice=false;kind=target=prompt=audio=voiceId="";reviewing=false;step=0;}
    void Accept(string message){
        if(kind=="letterVoice" && perVowel && step+1<Steps().Length){
            step++;attempts=0;voiceId=Guid.NewGuid().ToString("N");audio="";reviewing=false;
            if(ownBook)prompt="Say "+Steps()[step];
            notice=message+" Next: "+Steps()[step]+".";return;
        }
        accepted++;
        int seat=turn;
        string action=kind,submittedTarget=target;
        var p=Active;
        switch(kind){
            case "practice":
                p.phonicsStars=0;p.phonicsTarget="";attempts=0;
                voiceId=Guid.NewGuid().ToString("N");kind="wordVoice";prompt="Say the whole word.";return;
            case "wordVoice":
                if(!ownBook && course=="en")foreach(char letter in target.ToUpperInvariant()){
                    string tile=letter.ToString();
                    if(!p.lost.Remove(tile))p.practiceTiles.Remove(tile);
                }
                p.practice.Add(target);if(!needsPractice)p.mastered.Add(target);break;
            case "letterVoice":
                if(p.lost.Remove(target))p.practiceTiles.Add(target);
                if(!needsPractice)p.mastered.Add(target);if(!guided)turn=1-turn;break;
            case "words":p.words.Add(target);break;
            case "sentences":p.sentences.Add(target);break;
            case "story":p.story=target;p.storyScore=points;break;
        }
        p.score+=points;Clear();notice=message;
        if(guided && p.lost.Count==0 && p.story!=""){
            lastSeat=seat;lastAction=action;lastLetter=action=="letterVoice"?submittedTarget:"";lastPoints=points;
        }
        if(Complete(seat))return;
        if(guided)EndGuidedTurn(action,action=="letterVoice"?submittedTarget:"",points);
        else Advance();
    }
    void Voice(string wav){
        Need(kind.EndsWith("Voice") && !reviewing,"No recording requested.");
        var bytes=Convert.FromBase64String(wav??"");
        Need(bytes.Length>=3244 && bytes.Length<=384044 && BitConverter.ToInt16(bytes,20)==1 &&
            BitConverter.ToInt16(bytes,22)==1 && BitConverter.ToInt32(bytes,24)==16000 &&
            BitConverter.ToInt16(bytes,34)==16 && BitConverter.ToInt32(bytes,40)==bytes.Length-44,
            "Record 0.1 to 12 seconds of mono PCM.");
        var learner=Active;
        if(coached && (kind=="letterVoice" || ownBook && kind=="wordVoice")){
            var item=kind=="wordVoice"?target:pair[step];
            var grade=Coach.Assess(wav,item,step==0?soundId:"");
            Need(grade.Status!="quiet" && grade.Status!="unavailable","No clear speech. Check your mic and say the word once.");
            learner.phonicsStars=grade.Status=="unclear"?0:grade.Stars;
            learner.phonicsTarget=item;
            if(!grade.Passed){
                if(!needsPractice)learner.retry.Add(target);
                needsPractice=true;
                points=0;
            }
            Accept(grade.Passed?"Good effort.":"Saved for more practice.");
            Coach.Forget();
            return;
        }
        string expected=course=="en" && kind=="letterVoice"?LocalPhonicsJudge.ClipId(target,step):target.ToLowerInvariant();
        string feedback;
        int stars;
        bool matches;
        var words=ExampleWords();
        if(words.Length>step){
            expected=words[step];
            matches=wordJudge.Rate(expected,wav,out feedback,out stars);
        }
        else if(kind=="letterVoice" && phonics is LocalPhonicsJudge acoustic)
            matches=acoustic.Rate(expected,wav,out feedback,out stars);
        else{
            matches=(kind=="letterVoice"?phonics:judge).Matches(expected,wav,out feedback);
            stars=matches?4:feedback.StartsWith("Try again. I heard")?2:0;
        }
        learner.phonicsStars=stars;
        learner.phonicsTarget=words.Length>step?expected:kind=="letterVoice"?Steps()[step]:target;
        if(matches)Accept(feedback);
        else{
            voiceId=Guid.NewGuid().ToString("N");notice=feedback;
            if(stars<=1)return;
            Active.retry.Add(target);rejected++;
            if(guided && !RequiredPronunciation && ++attempts>=2){
                string missed=target;Clear();EndGuidedTurn("skip",missed);
            }
        }
    }
}
