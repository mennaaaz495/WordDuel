using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

public sealed class DuelLocale
{
    readonly Dictionary<string,string> arabic = new(StringComparer.Ordinal);
    readonly Dictionary<string,string[]> labels=new(StringComparer.Ordinal);
    public string Language {get;private set;}
    public bool Arabic=>Language=="ar";
    public int MeaningColumn=>Language switch{"ar"=>2,"es"=>3,"zh"=>4,_=>1};
    public TMP_FontAsset Font { get; }

    public DuelLocale()
    {
        string initial=PlayerPrefs.HasKey("DuelArabicUI")?(PlayerPrefs.GetInt("DuelArabicUI")==1?"ar":"en"):
            Application.systemLanguage switch{SystemLanguage.Arabic=>"ar",SystemLanguage.Spanish=>"es",
                SystemLanguage.ChineseSimplified or SystemLanguage.ChineseTraditional=>"zh",_=>"en"};
        Language=DuelCourse.Code(PlayerPrefs.GetString("DuelMenuLanguage",initial));
        foreach(var row in Resources.Load<TextAsset>("DuelLocale/UITranslations").text.Split('\n')){
            var parts=row.TrimEnd('\r').Replace("\\n","\n").Split('\t');
            if(parts.Length==3)labels[parts[0]]=parts;
        }
        var table = Resources.Load<TextAsset>("DuelLocale/Arabic");
        if(table){
            foreach(string row in table.text.Split('\n')){
                int field = row.IndexOf('\t');
                if(field<0)continue;
                arabic[row.Substring(0,field).Replace("\\n","\n")] =
                    row.Substring(field+1).TrimEnd('\r').Replace("\\n","\n");
            }
        }
        var font = Resources.Load<Font>("DuelLocale/NotoSansArabic-Regular");
        if(font)Font=TMP_FontAsset.CreateFontAsset(font,52,8,GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic,true);
    }

    public void Choose(string language){
        Language=DuelCourse.Code(language);
        if(Application.isBatchMode)return;
        PlayerPrefs.SetString("DuelMenuLanguage",Language);
        PlayerPrefs.SetInt("DuelArabicUI",Arabic?1:0);
        PlayerPrefs.Save();
    }
    public string Get(string key){
        if(string.IsNullOrEmpty(key))return key;
        if(Arabic)return arabic.TryGetValue(key,out var value)?value:key;
        if(Language=="en" || !labels.TryGetValue(key,out var parts))return key;
        return parts[Language=="es"?1:2];
    }
    public static bool HasArabic(string value) => !string.IsNullOrEmpty(value) && value.Any(c=>c>='\u0600' && c<='\u06ff');
    static bool IsArabicLetter(char c) => c>='\u0621' && c<='\u064a' && c!='\u0640';

    const string Letters="ءآأؤإئابتثجحخدذرزسشصضطظعغفقكلمنهوىي";
    static readonly string[] Forms={
        "ﺀ","ﺁﺂ","ﺃﺄ","ﺅﺆ","ﺇﺈ","ﺉﺊﺋﺌ","ﺍﺎ","ﺏﺐﺑﺒ","ﺕﺖﺗﺘ","ﺙﺚﺛﺜ",
        "ﺝﺞﺟﺠ","ﺡﺢﺣﺤ","ﺥﺦﺧﺨ","ﺩﺪ","ﺫﺬ","ﺭﺮ","ﺯﺰ","ﺱﺲﺳﺴ","ﺵﺶﺷﺸ","ﺹﺺﺻﺼ",
        "ﺽﺾﺿﻀ","ﻁﻂﻃﻄ","ﻅﻆﻇﻈ","ﻉﻊﻋﻌ","ﻍﻎﻏﻐ","ﻑﻒﻓﻔ","ﻕﻖﻗﻘ","ﻙﻚﻛﻜ","ﻝﻞﻟﻠ","ﻡﻢﻣﻤ",
        "ﻥﻦﻧﻨ","ﻩﻪﻫﻬ","ﻭﻮ","ﻯﻰ","ﻱﻲﻳﻴ"
    };
    // These are visual glyph forms for TMP. Keep Latin runs (letters, room codes and URLs) left-to-right.
    public static string ShapeLine(string line)
    {
        if(!HasArabic(line))return line;
        var glyph = line.ToCharArray();
        var direction = new int[line.Length];
        int last = 1;
        for(int i=0;i<line.Length;i++){
            char c=line[i];
            if(IsArabicLetter(c) || c=='ة')last=1;
            else if(char.IsLetterOrDigit(c))last=2;
            direction[i]=last;
            string current=FindForms(c);
            if(current==null)continue;
            int prior=i-1,next=i+1;
            while(prior>=0 && IsMark(line[prior]))prior--;
            while(next<line.Length && IsMark(line[next]))next++;
            bool joinsBefore=prior>=0 && FindForms(line[prior])?.Length==4 && current.Length>1;
            bool joinsAfter=current.Length==4 && next<line.Length && FindForms(line[next])?.Length>1;
            glyph[i]=current[joinsAfter?(joinsBefore?3:2):(joinsBefore?1:0)];
        }
        for(int i=0;i<line.Length;i++){
            if(!char.IsWhiteSpace(line[i]) && "()[]{}:.!?،؟".IndexOf(line[i])<0)continue;
            if(i==line.Length-1 || direction[i+1]!=direction[i])direction[i]=1;
        }
        var visual = new System.Text.StringBuilder(line.Length);
        for(int end=line.Length;end>0;){
            int start=end-1;
            while(start>0 && direction[start-1]==direction[end-1])start--;
            if(direction[end-1]==2)visual.Append(glyph,start,end-start);
            else for(int i=end-1;i>=start;){
                int baseIndex=i;
                while(baseIndex>start && IsMark(line[baseIndex]))baseIndex--;
                visual.Append(Mirror(glyph[baseIndex]));
                if(i>baseIndex)visual.Append(glyph,baseIndex+1,i-baseIndex);
                i=baseIndex-1;
            }
            end=start;
        }
        return visual.ToString();
    }

    static bool IsMark(char c)=>char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.NonSpacingMark;

    static string FindForms(char c)
    {
        if(c=='ة')return "ﺓﺔ";
        int i=Letters.IndexOf(c);
        return i<0?null:Forms[i];
    }

    static char Mirror(char c) => c switch {
        '('=>')', ')'=>'(', '['=>']', ']'=>'[', '{'=>'}', '}'=>'{', _=>c
    };
}

