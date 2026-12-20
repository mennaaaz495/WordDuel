using System;
using System.Collections.Generic;
using UnityEngine;

public static class PronunciationJudges
{
    public static IPronunciationJudge Solo(bool cloudEnabled,WindowsSpeech speech){
        if(cloudEnabled)return new CloudAIJudge();
        return speech;
    }
}
public sealed class CloudAIJudge : IPronunciationJudge
{
    public bool Matches(string expected,string wav,out string feedback){
        throw new NotImplementedException("Cloud pronunciation review is disabled.");
    }
}
public sealed class PeerJudge : IPronunciationJudge
{
    string completed;
    bool correct;
    public void Listened(string recording){completed=recording;}
    public bool Ready(string recording)=>!string.IsNullOrEmpty(recording) && recording==completed;
    public void Decide(bool value){correct=value;}
    public bool Matches(string expected,string wav,out string feedback){
        if(!Ready(wav))throw new InvalidOperationException("Listen to the complete recording first.");
        feedback=correct?"Correct":"Try again";
        return correct;
    }
}


// Read Unity audio on the main thread. Feature extraction runs with the match request.
public sealed class LocalPhonicsJudge : IPronunciationJudge
{
    static Lazy<PhonicsAcoustics> shared;
    static Lazy<Dictionary<string,PhonicsAcoustics>> cards;

    public static string ClipId(string letter,int step)=>
        ("AEIOU".Contains(letter)?"_":letter)+"AEIOU"[step];

    public LocalPhonicsJudge(){
        if(shared!=null)return;
        var isolated=new List<(string id,float[] samples,int rate)>();
        foreach(var clip in Resources.LoadAll<AudioClip>("CardSounds")){
            if(clip.channels!=1)continue;
            clip.LoadAudioData();
            var buffer=new float[clip.samples];
            if(clip.GetData(buffer,0))isolated.Add((clip.name,buffer,clip.frequency));
        }
        var extra=Resources.Load<TextAsset>("AlternateSounds")?.bytes;
        cards=new Lazy<Dictionary<string,PhonicsAcoustics>>(()=>{
            var banks=new Dictionary<string,PhonicsAcoustics>();
            foreach(var item in isolated){
                string code=item.id.Substring(0,2);
                if(!banks.TryGetValue(code,out var bank))banks[code]=bank=new PhonicsAcoustics();
                bank.Add(item.id,item.samples,item.rate);
            }
            if(extra!=null && banks.TryGetValue("en",out var english))english.LoadAlternate(extra);
            extra=null;
            isolated.Clear();return banks;
        });
        var clips=new List<(string id,float[] samples,int rate)>();
        foreach(var clip in Resources.LoadAll<AudioClip>("Phonics")){
            if(clip.name.Length!=2 || clip.channels!=1)continue;
            clip.LoadAudioData();
            var samples=new float[clip.samples];
            if(clip.GetData(samples,0))clips.Add((clip.name,samples,clip.frequency));
        }
        shared=new Lazy<PhonicsAcoustics>(()=>{
            var matcher=new PhonicsAcoustics();
            foreach(var clip in clips)matcher.Add(clip.id,clip.samples,clip.rate);
            clips.Clear();
            return matcher;
        });
    }

    public bool Matches(string expected,string wav,out string feedback){
        return Rate(expected,wav,out feedback,out _);
    }

    public PhonicsAcoustics.Assessment Compare(byte[] audio,string sound)=>
        sound.Length>2 && cards.Value.TryGetValue(sound.Substring(0,2),out var bank)?
            bank.GradeWord(audio,sound):shared.Value.Grade(audio,sound);
    public bool Rate(string expected,string wav,out string feedback,out int stars){
        var assessment=shared.Value.Grade(Convert.FromBase64String(wav),expected);
        string result=assessment.Status;
        stars=assessment.Stars;
        string sound=expected.TrimStart('_');
        feedback=result=="correct"?"Correct. "+sound+" matched the example.":
            result=="close"?"Close enough. Next time, try to match the vowel in "+sound+" a little more clearly.":
            result=="vowel"?"Try again. The vowel sounded different. Listen to "+sound+" and repeat it.":
            result=="sound"?"Try again. Match the first sound in "+sound+".":
            result=="unavailable"?"This pronunciation example is unavailable. Try again later.":
            result=="quiet"?"The recording was too quiet. Check the microphone level, then try again.":
            "Try again. I couldn't confirm "+sound+". Listen and say only that sound.";
        return assessment.Passed;
    }
}

public static class PhonicsWords
{
    // Card, recording target, listening cue, clip id, English and Arabic tips.
    static readonly Dictionary<string,List<string[]>> lessons=new();
    public static List<string[]> Lesson(string letter){
        Load();
        return lessons[letter];
    }
    static Dictionary<string,string[]> examples;
    static readonly Dictionary<string,string[]> guide=new();
    public static string[] Guide(string word){
        Load();
        return guide.TryGetValue(word,out var info)?info:null;
    }
    public static AudioClip Sound(string letter,int step,string word){
        string id=Guide(word)?[2]??LocalPhonicsJudge.ClipId(letter,step);
        return id=="-"?null:Resources.Load<AudioClip>("Phonics/"+id);
    }
    public static void Load(){
        if(examples!=null)return;
        examples=new Dictionary<string,string[]>(StringComparer.Ordinal);
        foreach(var line in Resources.Load<TextAsset>("EnglishLessons").text.Split('\n')){
            var fields=line.Trim().Split('|');
            if(fields.Length!=6)continue;
            if(!lessons.TryGetValue(fields[0],out var rows))lessons[fields[0]]=rows=new List<string[]>();
            rows.Add(fields);
        }
        var tips=Resources.Load<TextAsset>("PhonicsGuide");
        if(tips)foreach(string line in tips.text.Split('\n')){
            var row=line.Trim().Split('|');
            if(row.Length==5 && !row[0].StartsWith("#"))guide[row[0]]=row;
        }
        var asset=Resources.Load<TextAsset>("DuelPhonicsWords");
        if(!asset)return;
        foreach(string line in asset.text.Split('\n')){
            string[] row=line.Trim().Split(' ');
            if(row.Length==6)examples[row[0]]=new[]{row[1],row[2],row[3],row[4],row[5]};
        }
    }
    public static string[] For(string letter)=>
        examples!=null && examples.TryGetValue(letter,out var row)?row:Array.Empty<string>();
}

public sealed class ExampleWordJudge
{
    static Lazy<PhonicsAcoustics> englishCache;
    readonly Lazy<PhonicsAcoustics> shared;
    readonly IPronunciationJudge recognition;
    public ExampleWordJudge(IPronunciationJudge recognition,string course="en"){
        bool english=DuelCourse.Code(course)=="en";
        this.recognition=english?recognition:null;
        if(english && englishCache!=null){shared=englishCache;return;}
        var clips=new List<(string word,float[] samples,int rate)>();
        foreach(var clip in Resources.LoadAll<AudioClip>(english?"PhonicsWords":"CourseSpeech/"+course)){
            if(clip.channels!=1)continue;
            clip.LoadAudioData();
            var samples=new float[clip.samples];
            if(clip.GetData(samples,0))clips.Add((clip.name=="con_"?"con":clip.name,samples,clip.frequency));
        }
        shared=new Lazy<PhonicsAcoustics>(()=>{
            var matcher=new PhonicsAcoustics();
            foreach(var item in clips)matcher.Add(item.word,item.samples,item.rate);
            clips.Clear();
            return matcher;
        });
        if(english)englishCache=shared;
    }

    public PhonicsAcoustics.Assessment Compare(byte[] audio,string word){
        var grade=shared.Value.GradeWord(audio,word);
        // A different accent may be far from the recorded speaker. A confident
        // offline word match can add credit, never veto the acoustic grade.
        if(grade.Stars>0 && !grade.Passed && recognition is WindowsSpeech windows &&
           windows.Recognize(word,Convert.ToBase64String(audio),out _,out _,3000))
            return new PhonicsAcoustics.Assessment("close",3);
        return grade;
    }
    public bool Rate(string word,string wav,out string feedback,out int stars){
        string uncertain=null;
        if(recognition is WindowsSpeech windows){
            if(windows.Recognize(word,wav,out feedback,out bool certain)){stars=5;return true;}
            if(certain){stars=2;return false;}
            uncertain=feedback;
        }
        var result=shared.Value.GradeWord(Convert.FromBase64String(wav),word);
        stars=result.Passed?result.Stars:0;
        feedback=result.Passed?"Sound matches the example: "+word+".":
            result.Status=="quiet"?"No clear speech. Check your mic and say the word once.":
            uncertain??"Unsure. Listen, then repeat just the word: "+word+".";
        if(result.Passed && uncertain!=null && uncertain.StartsWith("Unsure. Maybe")){
            int end=uncertain.IndexOf(". Listen",StringComparison.Ordinal);
            if(end>0)feedback=uncertain.Substring(0,end)+". "+feedback;
        }
        return result.Passed;
    }
}

// Preview and solo scoring share one assessment. A weak attempt can advance
// the lesson without marking the letter mastered.
public sealed class VoiceCoach {
    readonly LocalPhonicsJudge sounds;
    readonly ExampleWordJudge words;
    string previous,model;
    PhonicsAcoustics.Assessment result;
    public VoiceCoach(LocalPhonicsJudge sounds,ExampleWordJudge words){
        this.sounds=sounds;this.words=words;
    }
    public PhonicsAcoustics.Assessment Assess(string wav,string item,string clip){
        lock(this){
            string key=string.IsNullOrEmpty(clip)?"word:"+item:"sound:"+clip;
            if(wav==previous && model==key)return result;
            var bytes=Convert.FromBase64String(wav);
            var grade=string.IsNullOrEmpty(clip)?words.Compare(bytes,item):sounds.Compare(bytes,clip);
            previous=wav;model=key;result=grade;
            return result;
        }
    }
    public void Remember(string wav,string word,string clip,PhonicsAcoustics.Assessment grade){
        lock(this){previous=wav;model=string.IsNullOrEmpty(clip)?"word:"+word:"sound:"+clip;result=grade;}
    }
    public void Forget(){lock(this){previous=null;result=null;}}
}
