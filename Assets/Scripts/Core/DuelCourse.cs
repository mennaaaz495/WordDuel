using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Contents are loaded on the main thread before starting the solo worker.
public static class DuelCourse {
    public static readonly string[] Codes={"en","es","ar","zh"};
    static readonly Dictionary<string,string> decks=new Dictionary<string,string>{{"en","ABCDEFGHIJKLMNOPQRSTUVWXYZ"}};
    static readonly Dictionary<string,string[]> prompts=new Dictionary<string,string[]>();
    static readonly Dictionary<string,string> readings=new Dictionary<string,string>();
    static readonly Dictionary<string,List<string[]>> scenes=new Dictionary<string,List<string[]>>();
    public static void Load(){
        if(decks.Count>1)return;
        LoadBooks();
        foreach(var line in Resources.Load<TextAsset>("DuelScenes").text.Trim().Split('\n')){
            string[] fields=line.Trim().Split('|');
            if(!scenes.ContainsKey(fields[0]))scenes[fields[0]]=new List<string[]>();
            scenes[fields[0]].Add(fields);
        }
        foreach(var row in Resources.Load<TextAsset>("DuelCourses").text.Trim().Split('\n')){
            string[] cells=row.Trim().Split('|');
            var code=cells[0];var key=code+cells[1];
            decks[code]=(decks.TryGetValue(code,out var prior)?prior:"")+cells[1];
            readings.Add(key,cells[2]);prompts.Add(key,cells.Skip(3).ToArray());
        }
    }
    static readonly Dictionary<string,string[]> sounds=new Dictionary<string,string[]>();
    static readonly Dictionary<string,List<string[]>> builds=new Dictionary<string,List<string[]>>();
    static void LoadBooks(){
        foreach(var line in Resources.Load<TextAsset>("CardSounds").text.Trim().Split('\n')){
            var r=line.Trim().Split('|');sounds[r[0]+r[1]]=r;
        }
        foreach(var line in Resources.Load<TextAsset>("BuildWords").text.Trim().Split('\n')){
            var r=line.Trim().Split('|');
            if(!builds.ContainsKey(r[0]))builds[r[0]]=new List<string[]>();
            builds[r[0]].Add(r);
        }
    }
    public static string[] CardSound(string course,string letter)=>sounds[course+letter];
    public static string Fold(string value){
        const string marks="ÁÉÍÓÚÜأإآؤئىة";
        const string basic="AEIOUUاااوييه";
        return new string(value.ToUpperInvariant().Select(c=>marks.IndexOf(c)<0?c:basic[marks.IndexOf(c)]).ToArray());
    }
    public static IEnumerable<string> Buildable(string course,IEnumerable<string> pool,IEnumerable<string> saved,int minimum){
        var tiles=pool.ToArray();
        foreach(var entry in builds[course]){
            if(entry[2].Length<(course=="zh"?1:minimum) || entry[2].Length>tiles.Length || saved.Contains(entry[1]))continue;
            var left=tiles.ToList();
            if(entry[2].All(ch=>left.Remove(ch.ToString())))yield return entry[1];
        }
    }
    public static bool Uses(string code,string text,string word){
        if(code=="zh")return text.Contains(word);
        return System.Text.RegularExpressions.Regex.Split(text.ToLowerInvariant(),@"[^\p{L}]+").Contains(word.ToLowerInvariant());
    }
    public static bool Prose(string code,string text,bool story){
        string pattern=code=="en"?"[A-Za-z]":code=="ar"?"[ء-ي]":code=="zh"?"[一-鿿]":"[a-záéíóúñüA-ZÁÉÍÓÚÑÜ]";
        var lines=System.Text.RegularExpressions.Regex.Split(text.Trim(),@"[.!?؟。！？]+").Where(x=>x.Trim()!="").ToArray();
        return (story?lines.Length>=3:lines.Length==1) && lines.All(x=>
            System.Text.RegularExpressions.Regex.Matches(x,pattern+(code=="zh"?"":"+")).Count>=2);
    }
    public static string Code(string code)=>Array.IndexOf(Codes,code)>=0?code:"en";
    public static string Alphabet(string code)=>decks[Code(code)];
    public static string[] Words(string code,string card)=>prompts[code+card];
    public static string Reading(string code,string card)=>readings.TryGetValue(code+card,out var s)?s:"";
    public static string Name(string code)=>code=="ar"?"العربية":code=="zh"?"中文":code=="es"?"Español":"English";
    static string Frame(string code,string[] scene)=>code=="zh"?scene[1].Replace(" ",""):scene[1];
    public static string Sentence(string code,string word)=>code=="en"?"":Frame(code,scenes[code][0]).Replace("@",word);
    public static string Story(string code,string sentence){
        if(code=="en")return "";
        var scene=scenes[code].First(row=>sentence.StartsWith(Frame(code,row).Split('@')[0],StringComparison.Ordinal));
        return sentence+(code=="zh"?"":" ")+scene[2];
    }
    public static string[] SentenceTiles(string code,string answer){
        if(code!="zh")return answer.Split(' ');
        var frame=scenes[code].First(row=>answer.StartsWith(Frame(code,row).Split('@')[0],StringComparison.Ordinal));
        int from=answer.IndexOf('“')+1;
        return frame[1].Replace("@",answer.Substring(from,answer.IndexOf('”')-from)).Split(' ');
    }
    public static IEnumerable<string> Choices(string course,string action,IEnumerable<string> cards,IEnumerable<string> words,IEnumerable<string> sentences){
        if(action=="sentences")return words.SelectMany(w=>scenes[course].Select(row=>Frame(course,row).Replace("@",w)));
        if(action=="story")return sentences.Select(s=>Story(course,s));
        return cards.Distinct().SelectMany(card=>Words(course,card)).Distinct();
    }
}
