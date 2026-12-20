using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

public sealed partial class LocalDuelServer
{
    readonly HashSet<string> skipped=new HashSet<string>();
    static string Clean(string value)=>Regex.Replace(value.ToLowerInvariant(),"[^a-z]+"," ").Trim();
    List<string> Available(Player player){
        if(ownBook)return player.won.ToList();
        var pool=new List<string>(player.won);
        foreach(char c in string.Concat(player.words).ToUpperInvariant())pool.Remove(c.ToString());
        return pool;
    }
    static bool Fits(string word,List<string> pool){
        var available=new List<string>(pool);
        return word.ToUpperInvariant().All(c=>available.Remove(c.ToString()));
    }
    string NextWord(Player p,bool lost){
        var tiles=lost?p.practiceTiles:p.won;
        var used=lost?p.practice:p.words;
        if(course!="en")return DuelCourse.Buildable(course,tiles,used,minimum).FirstOrDefault();
        return (spelling as BookEnglish)?.Discover(tiles,minimum,used,false);
    }
    bool OwesPractice(Player p)=>ownBook && p.practice.Count==0 && NextWord(p,true)!=null;
    void SubmitOwned(string action,string text){
        var p=Active;
        bool lost=action=="practice",story=action=="story";
        bool building=lost || action=="words";
        Need(building || story || action=="sentences","Unknown chapter.");
        Need(text.Length>0,"Write something first.");
        if(building){
            var pool=lost?p.practiceTiles:p.won;
            var used=lost?p.practice:p.words;
            if(course=="en"){
                text=text.ToLowerInvariant();
                Need(text.Length>=minimum && Regex.IsMatch(text,"^[a-z]+$"),"Check the word length and spelling.");
                Need(!used.Contains(text),"Already saved.");
                Need(Fits(text,pool),"Use letters from this pool only, within their counts.");
                Need(spelling.Check(text),"Check this spelling.");
            }else{
                string folded=DuelCourse.Fold(text);
                var options=DuelCourse.Buildable(course,pool,used,minimum);
                text=options.FirstOrDefault(x=>x==text)??options.FirstOrDefault(x=>DuelCourse.Fold(x)==folded);
                Need(text!=null,"Use your own tiles to make a new word from this course.");
            }
        }else{
            Need(p.words.Any(w=>DuelCourse.Uses(course,text,w)),"Include one saved winning word.");
            if(story){
                Need(p.story=="" && p.sentences.Count>0,"Save a sentence first.");
                Need(!OwesPractice(p),"Build and record a lost word first.");
            }else Need(!p.sentences.Any(x=>string.Equals(x,text,StringComparison.OrdinalIgnoreCase)),"Already saved.");
            Need(DuelCourse.Prose(course,text,story),story?"Write at least three sentences.":"Write one sentence.");
        }
        if(course=="en"){
            issuesText=text;issues=grammar.Inspect(text,action);
            if(issues.Length>0 && p.grammarAttempts.Add(action+"\n"+text))
                foreach(var issue in issues)if(!string.IsNullOrEmpty(issue.type)){
                    p.grammar.TryGetValue(issue.type,out int n);p.grammar[issue.type]=n+1;
                }
            var problem=issues.FirstOrDefault(x=>!x.soft);
            if(problem!=null){
                rejected++;notice=problem.hint;
                if(turn==1){skipped.Add(action+" "+text);EndGuidedTurn("reject");}
                return;
            }
        }
        points=story?16:building?4:8;kind=action;target=text;
        if(turn==0 || lost)Accept("Saved in your book.");
        else{reviewing=true;notice="Opponent: review this submission.";}
    }
    void Submit(string action,string text){
        Need(text.Length<=3000,"Text too long.");
        Need(!guided || phase=="Final","The book opens after the letter round.");
        if(ownBook){SubmitOwned(action,text);return;}
        if(course!="en"){
            var player=Active;
            Need(action=="words" || action=="practice" || action=="sentences" || action=="story","Unknown chapter.");
            var saved=action=="practice"?player.practice:action=="words"?player.words:player.sentences;
            Need(action=="story"?player.story=="":!saved.Contains(text),"Already saved.");
            var pool=action=="practice"?player.lost.Concat(player.practiceTiles):player.won;
            Need(DuelCourse.Choices(course,action,pool,player.words,player.sentences).Contains(text),"Check the order and try again.");
            points=action=="story"?16:action=="sentences"?8:4;
            kind=action;target=text;
            if(turn==0)Accept("Saved in your book.");
            else {reviewing=true;notice="Opponent: review this submission.";}
            return;
        }
        string norm=Clean(text);
        Need(norm!="","Enter English text.");
        var words=norm.Split(' ');
        var p=Active;
        if(action=="words" || action=="practice"){
            Need(text.Length>=minimum,"Too short. Use at least "+minimum+" letters.");
            Need(Regex.IsMatch(text,"^[A-Za-z]+$"),"Use English letters only.");
            Need(!(action=="words"?p.words:p.practice).Select(Clean).Contains(norm),"Already submitted in this practice path.");
            Need(Fits(text,action=="words"?Available(p):p.lost.Concat(p.practiceTiles).ToList()),"Use letters from this pool only, within their counts.");
        }else{
            Need(action=="sentences" || action=="story","Unknown action.");
            Need(words.Intersect(p.words.Select(Clean)).Any(),"Include a won word.");
            if(action=="sentences")
                Need(words.Length>=4 && !p.sentences.Select(Clean).Contains(norm),"Need four words and a new sentence.");
            else {
                Need(p.story=="","Your story is already saved.");
                var parts=Regex.Split(text,@"[.!?]+").Select(Clean).Where(v=>v!="").ToArray();
                Need(parts.Length>=3 && p.sentences.Any(s=>parts.Contains(Clean(s))),"Use a saved sentence in a story of three sentences.");
            }
        }
        points=action=="story"?16:action=="sentences"?8:4;
        issuesText=text;
        issues=grammar.Inspect(text,action);
        if(issues.Length>0 && p.grammarAttempts.Add(action+"\n"+text)){
            foreach(var issue in issues){
                if(string.IsNullOrEmpty(issue.type))continue;
                p.grammar.TryGetValue(issue.type,out int count);
                p.grammar[issue.type]=count+1;
            }
        }
        var hardIssue=issues.FirstOrDefault(issue=>!issue.soft);
        if(hardIssue!=null){
            rejected++;notice=hardIssue.hint;
            if(turn==1){
                skipped.Add(action+" "+text);
                if(guided){EndGuidedTurn("reject");return;}
            }
            Advance();
            return;
        }
        if(!guided && issues.Length==0)points+=2;
        if(turn==0){
            kind=action;target=text;Accept("Local English checks passed.");
        }else{
            kind=action;target=text;reviewing=true;notice="Opponent: review this submission.";
        }
    }
    static readonly string[] Nouns="cat dog fox bat ant owl bee bird rat fish duck frog goat lamb bear wolf cow seal lion tiger deer mole horse yak hare newt ape hen mouse ox pig".Split(' ');
    (string action,string text) plan;
    int lastWrite;
    (string action,string text) PlanMove(){
        if(kind=="draw")return ("draw","");
        if(kind.EndsWith("Voice")){
            var sounds=kind=="letterVoice"?Steps():new[]{target};
            double chance=difficulty=="easy"?.55:difficulty=="hard"?.9:.75;
            if((RequiredPronunciation && attempts>0) || random.NextDouble()<Math.Pow(chance,1.0/sounds.Length))
                return ("voice",sounds[step]);
            return ("voice",sounds.Length>1?sounds[(step+random.Next(1,sounds.Length))%sounds.Length]:"");
        }
        var bot=players[1];
        if(guided && phase=="Play")return ("guess","");
        if(phase=="Final" && bot.story!="" && bot.lost.Count>0)
            return ("practiceLetter",bot.lost[0]);
        var writing=WritingMove();
        if(writing.action!=null)return writing;
        if(guided && bot.lost.Count>0)return ("practiceLetter",bot.lost[0]);
        return (phase=="Final"?"passCraft":"guess","");
    }
    (string action,string text) WritingMove(){
        var bot=players[1];
        if(ownBook){
            string word=NextWord(bot,false);
            if(word!=null && bot.words.Count<2 && !skipped.Contains("words "+word))return ("words",word);
            if(OwesPractice(bot)){
                string practice=NextWord(bot,true);
                if(!skipped.Contains("practice "+practice))return ("practice",practice);
            }
            if(bot.words.Count==0)return default;
            string sentence=course=="en"?"I wrote the word "+bot.words[0]+" today.":DuelCourse.Sentence(course,bot.words[0]);
            if(bot.sentences.Count==0)return skipped.Contains("sentences "+sentence)?default:("sentences",sentence);
            string ending=course=="en"?bot.sentences[0]+" I read it aloud. I smiled at my friend.":DuelCourse.Story(course,bot.sentences[0]);
            if(bot.story=="" && !OwesPractice(bot) && !skipped.Contains("story "+ending))return ("story",ending);
            return default;
        }
        if(course!="en"){
            foreach(var action in new[]{"story","sentences","words"}){
                if(action=="story" && bot.story!="")continue;
                foreach(string entry in DuelCourse.Choices(course,action,bot.won,bot.words,bot.sentences))
                    if(!bot.words.Contains(entry) && !bot.sentences.Contains(entry) && !skipped.Contains(action+" "+entry))return (action,entry);
            }
            return default;
        }
        bool final=phase=="Final";
        if(!final && bot.won.Count<=lastWrite)return default;
        if(bot.words.Count>0){
            string first="I like the "+bot.words[0]+" today.";
            if(bot.sentences.Count==0 && !skipped.Contains("sentences "+first) && (final || bot.won.Count>=5))
                return ("sentences",first);
            string story=(bot.sentences.FirstOrDefault()??first).TrimEnd('.','!','?')+". It likes the sun. It lives by a tree.";
            if(bot.sentences.Count>0 && bot.story=="" && !skipped.Contains("story "+story) && (final || bot.won.Count>=8))
                return ("story",story);
        }
        foreach(string word in Nouns)
            if(word.Length>=minimum && !bot.words.Contains(word) &&
                !skipped.Contains("words "+word) && Fits(word,Available(bot)))return ("words",word);
        return default;
    }
    void ComputerMove(){
        if(clock.Elapsed.TotalSeconds-lastBotEmote>=4){
            botEmote=plan.action=="voice"?1:plan.action=="guess"?5:2;
            botEmoteId++;lastBotEmote=clock.Elapsed.TotalSeconds;
        }
        switch(plan.action){
            case "draw": botMove="Computer drew a replacement card.";DrawReplacement();break;
            case "voice":
                string sound=kind=="letterVoice"?Steps()[step]:target;
                bool passed=plan.text==sound;
                botMove=passed?"Computer matched "+sound+".":plan.text==""
                    ?"Computer missed "+sound+".":"Computer said "+plan.text+" instead of "+sound+".";
                if(passed)Accept(botMove);
                else{
                    rejected++;Active.retry.Add(target);
                    if(RequiredPronunciation){attempts++;notice=botMove;break;}
                    string missed=target;Clear();notice=botMove+" No points.";
                    if(guided)EndGuidedTurn("skip",missed);
                    else{turn=0;Advance();}
                }
                break;
            case "passCraft":botMove="Computer passed its crafting turn.";PassCraft();break;
            case "practiceLetter":botMove="Computer is practicing "+plan.text+".";PracticeLetter(plan.text);break;
            case "guess":
                string letter=Choose(players[1].hand,players[1].won,players[0].won,deck.Count);
                lastGuess=letter;
                kind="answerGuess";target=letter;prompt="Do you have "+letter+"?";
                botMove=notice="Computer asks: Do you have "+letter+"?";
                break;
            default:
                botMove=plan.action=="words"?"Computer submitted "+plan.text+".":"Computer submitted a "+(plan.action=="story"?"story.":"sentence.");
                lastWrite=players[1].won.Count;Submit(plan.action,plan.text);
                break;
        }
    }

    readonly Dictionary<string,int> absent=new Dictionary<string,int>();
    readonly int[] asks=new int[28];
    int rivalDraws;
    string lastGuess="";
    void Observe(int seat,string letter,bool hit,bool rivalDrew){
        if(rivalDrew)rivalDraws++;
        if(seat==0){
            if(difficulty!="easy" || random.NextDouble()>=.6)asks[Alphabet.IndexOf(letter)]++;
        }
        else if(hit)absent.Remove(letter);
        else absent[letter]=rivalDraws;
    }
    // Never pass the rival hand or deck contents into the strategy.
    string Choose(List<string> own,List<string> captures,List<string> rivalCaptures,int remaining){
        var seen=own.Concat(captures).Concat(rivalCaptures).ToLookup(c=>c);
        string distribution=Distribution();
        int Copies(string c)=>distribution.Count(x=>x==c[0]);
        var unknown=Alphabet.Select(c=>c.ToString()).Where(c=>seen[c].Count()<Copies(c)).ToList();
        var possible=unknown.Where(c=>!absent.TryGetValue(c,out int draw) || draw!=rivalDraws).ToList();
        if(possible.Count==0)possible=unknown.Count>0?unknown:Alphabet.Select(c=>c.ToString()).ToList();
        if(possible.Count>1)possible.Remove(lastGuess);
        if(difficulty=="easy")return possible[random.Next(possible.Count)];
        int size=distribution.Length-own.Count-captures.Count-rivalCaptures.Count-remaining;
        (double,int) Rank(string c){
            int count=Copies(c)-seen[c].Count(),interest=asks[Alphabet.IndexOf(c)];
            if(difficulty=="normal")return (interest,count);
            int slots=absent.TryGetValue(c,out int draw)?Math.Min(size,rivalDraws-draw):size;
            int pool=slots+remaining;
            double miss=1;
            for(int i=0;i<Math.Min(count,pool);i++)miss*=(double)(remaining-i)/(pool-i);
            return (1-miss,interest);
        }
        var best=possible.Max(Rank);
        var tied=possible.Where(c=>Rank(c)==best).ToList();
        return tied[random.Next(tied.Count)];
    }
}
