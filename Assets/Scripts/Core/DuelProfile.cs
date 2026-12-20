using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

[Serializable]
public sealed class LearningCount
{
    public string type;
    public int count;
}

[Serializable]
public sealed class DuelLearningReport
{
    public string[] mastered=Array.Empty<string>();
    public string[] words=Array.Empty<string>();
    public LearningCount[] practice=Array.Empty<LearningCount>();
    public LearningCount[] grammar=Array.Empty<LearningCount>();
    public bool hasGrammar=true;

    public static DuelLearningReport From(OnlineDuel.State state)
    {
        return new DuelLearningReport{
            mastered=Unique((state.mastered??Array.Empty<string>()).Where(IsLetter).Select(letter=>letter.ToUpperInvariant())),
            words=Unique((state.words??Array.Empty<string>()).Concat(state.practice??Array.Empty<string>())
                .Where(word=>!string.IsNullOrWhiteSpace(word)).Select(word=>word.Trim().ToLowerInvariant())),
            practice=Tally((state.retry??Array.Empty<string>()).Where(IsLetter).GroupBy(letter=>letter.ToUpperInvariant())
                .Select(group=>new LearningCount{type=group.Key,count=group.Count()})),
            grammar=Tally(state.grammar),
            hasGrammar=state.grammar!=null
        };
    }

    public void Merge(DuelLearningReport match)
    {
        mastered=Unique((mastered??Array.Empty<string>()).Concat(match.mastered));
        words=Unique((words??Array.Empty<string>()).Concat(match.words));
        practice=Tally((practice??Array.Empty<LearningCount>()).Concat(match.practice));
        grammar=Tally((grammar??Array.Empty<LearningCount>()).Concat(match.grammar));
    }

    static bool IsLetter(string value)=>value?.Length==1 &&
        char.IsLetter(value[0]);

    static string[] Unique(IEnumerable<string> items)=>items.Where(item=>!string.IsNullOrEmpty(item))
        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(item=>item,StringComparer.OrdinalIgnoreCase).ToArray();

    static LearningCount[] Tally(IEnumerable<LearningCount> items)=>(items??Array.Empty<LearningCount>())
        .Where(item=>item!=null && !string.IsNullOrEmpty(item.type) && item.count>0)
        .GroupBy(item=>item.type,StringComparer.OrdinalIgnoreCase)
        .Select(group=>new LearningCount{type=group.Key,count=(int)Math.Min(int.MaxValue,group.Sum(item=>(long)item.count))})
        .OrderByDescending(item=>item.count).ThenBy(item=>item.type,StringComparer.OrdinalIgnoreCase).ToArray();
}

[Serializable]
public sealed class DuelProfile
{
    const string StorageKey="DuelLocalProfile";
    public const int AvatarCount=4;

    public string name="";
    public int avatar;
    public int games,wins,wordsBuilt,bestStoryScore;
    public int streak,lastPlayDay;
    static int Today=>(int)(DateTime.Today.Ticks/TimeSpan.TicksPerDay);
    public int CurrentStreak=>Today-lastPlayDay is 0 or 1?streak:0;
    public void CountDay(int day){
        if(day==lastPlayDay)return;
        streak=day==lastPlayDay+1?streak+1:1;
        lastPlayDay=day;
    }
    public DuelLearningReport learning=new();
    public List<string> completedMatches=new();
    public List<string> notebook=new();
    public void Remember(string entry){
        if(string.IsNullOrEmpty(entry) || entry.Length>180)return;
        notebook??=new List<string>();
        notebook.Remove(entry);notebook.Insert(0,entry);
        if(notebook.Count>40)notebook.RemoveRange(40,notebook.Count-40);
        Save();
    }

    public static DuelProfile Load()
    {
        string value=PlayerPrefs.GetString(StorageKey,"");
        DuelProfile profile=null;
        if(!string.IsNullOrEmpty(value)){
            try{profile=JsonUtility.FromJson<DuelProfile>(value);}
            catch(ArgumentException){}
        }
        profile??=new DuelProfile();
        profile.name=NormalizeName(profile.name);
        profile.avatar=Mathf.Clamp(profile.avatar,0,AvatarCount-1);
        profile.learning??=new DuelLearningReport();
        profile.notebook??=new List<string>();
        profile.completedMatches??=new List<string>();
        return profile;
    }

    public static string NormalizeName(string value)
    {
        string name=Regex.Replace(value??"",@"[\p{Cc}\r\n\t]+"," ");
        name=Regex.Replace(name,@"\s+"," ").Trim();
        if(name.Length<=32)return name;
        int length=char.IsHighSurrogate(name[31])?31:32;
        return name.Substring(0,length).TrimEnd();
    }

    public void SaveIdentity(string displayName,int avatarChoice)
    {
        name=NormalizeName(displayName);
        avatar=Mathf.Clamp(avatarChoice,0,AvatarCount-1);
        Save();
    }

    public bool RecordResult(OnlineDuel.State state)
    {
        if(state?.phase!="Result" || string.IsNullOrEmpty(state.room))return false;
        string match=state.room+":"+state.seat;
        if(completedMatches.Contains(match))return false;
        var report=DuelLearningReport.From(state);
        completedMatches.Add(match);
        CountDay(Today);
        games++;
        if(state.winner==state.seat)wins++;
        wordsBuilt+=(state.words?.Length??0)+(state.practice?.Length??0);
        bestStoryScore=Math.Max(bestStoryScore,state.yourStats?.storyScore??0);
        learning.Merge(report);
        Save();
        return true;
    }

    void Save()
    {
        PlayerPrefs.SetString(StorageKey,JsonUtility.ToJson(this));
        PlayerPrefs.Save();
    }
}

