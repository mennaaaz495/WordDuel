param([switch]$WindowsSpeech)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
$env:WORDDUEL_CHECK_WINDOWS=if($WindowsSpeech){'yes'}else{'no'}
$env:DOTNET_CLI_TELEMETRY_OPTOUT=1
$d=Join-Path $env:TEMP ("LearnCheck"+[guid]::NewGuid())
New-Item -ItemType Directory $d | Out-Null
Copy-Item Assets/Scripts/Core/BookEnglish.cs $d

'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType><NuGetAudit>false</NuGetAudit></PropertyGroup></Project>' | Set-Content "$d/check.csproj"
@'
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityEngine;
static void Test(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine(name);}
foreach(var rate in new[]{16000,44100,48000}){
float[] data=new float[rate*2];
Test(DuelVoicePcm.Prepare(DuelVoicePcm.Encode(data,2,rate,rate))!=null,"silence "+rate);
for(int i=0;i<rate;i++) data[i*2+1]=(float)(.018*Math.Sin(1000.0*i/rate));
var bytes=DuelVoicePcm.Encode(data,2,rate,rate);
Test(bytes.Length==32044 && DuelVoicePcm.Prepare(bytes)==null,"quiet second channel "+rate);
for(int i=0;i<rate;i++)data[i*2+1]=i%100<50?1:-1;
Test(DuelVoicePcm.Prepare(DuelVoicePcm.Encode(data,2,rate,rate))!=null,"clipped "+rate);}
var english=new BookEnglish(File.ReadAllText("Assets/Resources/Language/words.txt"),File.ReadAllText("Assets/Resources/DuelEnglish.txt"),File.ReadAllText("Assets/Resources/Language/grammar.json"));
PhonicsWords.Load();
new LocalDuelServer(english,english,null,null,1,1,null,new ExampleWordJudge(Environment.GetEnvironmentVariable("WORDDUEL_CHECK_WINDOWS")=="yes"?new WindowsSpeech(Path.GetFullPath("Assets/StreamingAssets/WordDuel/Speech.ps1"),english):null)).Test(english);
public sealed partial class LocalDuelServer {
void CheckVariants(){
    Handle(new OnlineDuel.Request{action="create",solo=true,guided=true,bonusTurn=true,weighted=true,deckSize=52});
    var all=string.Concat(deck.Concat(Active.hand).Concat(Other.hand));
    if(all.Length!=52 || all.Count(c=>c=='A')!=3 || all.Count(c=>c=='Q')!=1)throw new Exception("distribution");
    Guess(Other.hand[0]);DrawReplacement();
    if(turn!=0 || roundUsed!=1)throw new Exception("keep turn");
    phase="Final";roundUsed=0;Active.practiceTiles.AddRange(new[]{"C","A","T"});
    Submit("practice","cat");
    if(kind!="wordVoice" || turn!=0 || roundUsed!=0)throw new Exception("practice");
    Accept("test acceptance");
    if(turn!=1 || roundUsed!=1 || players[0].score!=5 || players[0].practice.Single()!="cat")throw new Exception("practice turn");
    Console.WriteLine("PASS weighted deck, bonus turn and practice handoff");
}
void CheckCourse(string c){
void Verify(bool ok){if(!ok)throw new Exception("Course: "+c+" "+notice);}
var s=Handle(new OnlineDuel.Request{action="create",course=c,solo=true,guided=true,deckSize=52});
Verify(s.hand.Length==4 && s.remaining==(c=="es"?46:48));
var tile=Alphabet.Last().ToString();
Other.hand.Clear();Other.hand.AddRange(Enumerable.Repeat(Alphabet[0].ToString(),4));
Guess(tile);
Verify(Steps().Length==5 && Steps()[0]==ExampleWords()[0]);
var word=Steps()[0];
foreach(string w in Steps()){
var clip=new AudioClip("Assets/Resources/CourseSpeech/"+c+"/"+(w=="con"?"con_":w)+".wav");
var normalized=Enumerable.Range(0,clip.samples*16000/clip.frequency).Select(i=>clip.values[i*clip.frequency/16000]).ToArray();
Voice(Convert.ToBase64String(DuelVoicePcm.Encode(normalized,1,16000,normalized.Length)));
}
Verify(turn==1 && players[0].score==2 && players[0].lost.Count==0);
Verify(Alphabet.Contains(Choose(Active.hand,Active.won,Other.won,deck.Count)));
phase="Final";turn=0;roundUsed=0;
bool blocked=false;
try{Submit("words",word);}catch(ArgumentException){blocked=true;}
Verify(blocked);
Active.won.Add(tile);
Submit("words",word);PassCraft();
string sentence=DuelCourse.Sentence(c,word);
Submit("sentences",sentence);PassCraft();
Submit("story",DuelCourse.Story(c,sentence));
Verify(winner==0 && players[0].score==30);
Console.WriteLine("PASS course "+c);
}
void CheckCoach(){
string Audio(string path,float gain=1){
var clip=new AudioClip("Assets/Resources/"+path+".wav");
var data=clip.values.Select(x=>x*gain).ToArray();
var wav=DuelVoicePcm.Encode(data,1,clip.frequency,data.Length);
string error=DuelVoicePcm.Prepare(wav);
if(error!=null)throw new Exception(path+" "+error);
return Convert.ToBase64String(wav);
}
Handle(new OnlineDuel.Request{action="create",solo=true,guided=true,coach=true});
Other.hand.Clear(); Other.hand.AddRange(new[]{"A","B","C","D"});
Guess("R");
if(Steps().Length!=2 || Steps()[0]!="ra" || Steps()[1]!="rabbit")throw new Exception("R targets");
var token=voiceId;
Voice(Audio("Phonics/RA",.25f));
if(step!=1 || turn!=0 || token==voiceId || Active.phonicsStars<3)throw new Exception("RA");
Console.WriteLine("PASS ra "+Active.phonicsStars+"/5");
Voice(Audio("PhonicsWords/rabbit"));
if(turn!=1 || roundUsed!=1 || players[0].score!=2 || players[0].mastered.Single()!="R")throw new Exception("rabbit");
Console.WriteLine("PASS rabbit "+players[0].phonicsStars+"/5 and handoff");
turn=0;
Guess("R");
if(Steps()[0]!="re" || Steps()[1]!="red")throw new Exception("rotate");
Voice(Audio("Phonics/BA"));
if(step!=1 || Active.phonicsStars>=3)throw new Exception("BA vs RE");
Voice(Audio("PhonicsWords/dog"));
if(turn!=1 || roundUsed!=2 || players[0].score!=2 || players[0].mastered.Count!=1 || !players[0].retry.Contains("R"))throw new Exception("retry");
Console.WriteLine("PASS weak attempt advances without mastery or extra points");
}
void CheckEveryLesson(string code){
    Handle(new OnlineDuel.Request{action="create",course=code,solo=true,guided=true,coach=true,ownBook=code=="ar"});
    int count=0;
    foreach(char symbol in Alphabet){
        string letter=symbol.ToString();
        var seen=new System.Collections.Generic.HashSet<string>();
        for(int k=0;k<5;k++){
            StartLetterPractice(letter);
            var targets=Steps();
            var word=targets.Last();
            if(!seen.Add(word) || targets.Length!=(soundId==""?1:2))throw new Exception("lesson rotation "+code+letter);
            if(soundId!="" && !File.Exists("Assets/Resources/Phonics/"+soundId+".wav"))throw new Exception(soundId);
            string prefix=code=="en"?"PhonicsWords/":"CourseSpeech/"+code+"/";
            if(!File.Exists("Assets/Resources/"+prefix+(word=="con"?"con_":word)+".wav"))throw new Exception(word);
            if(code=="ar"){
                if(soundId!="" || targets.Length!=1 || ExampleWords()[0]!=word)throw new Exception("Arabic word target");
                var clip=new AudioClip("Assets/Resources/"+prefix+(word=="con"?"con_":word)+".wav");
                var bytes=DuelVoicePcm.Encode(clip.values,1,clip.frequency,clip.samples);
                if(!Coach.Assess(Convert.ToBase64String(bytes),word,"").Passed)throw new Exception("Arabic reference "+word);
                Coach.Forget();
                if(word=="قمر" || word=="باب" || word=="سمكة"){
                    var wrong=word=="باب"?"قمر":"باب";
                    if(Coach.Assess(Convert.ToBase64String(bytes),wrong,"").Passed)throw new Exception("Arabic mismatch "+word+" vs "+wrong);
                    Coach.Forget();
                    Console.WriteLine("PASS Arabic mismatch "+word+" vs "+wrong);
                }
            }
            count++;
        }
    }
    Console.WriteLine("PASS "+code+" "+count+" coached lessons");
}
void OwnBookCheck(string row){
    var a=row.Split('|');
    var c=a[0];
    Handle(new OnlineDuel.Request{action="create",solo=true,course=c,guided=true,coach=true,ownBook=true});
    void Verify(bool ok,string stage){if(!ok)throw new Exception(c+" "+stage+" "+notice);}
    var p=Active;
    var letter=a[1];
    Other.hand.Clear();Other.hand.AddRange(Enumerable.Repeat(a[2].Substring(0,1),4));
    Guess(letter);
    Verify(kind=="letterVoice" && Steps().Length==(c=="en"?5:1) && ExampleWords().Length==Steps().Length && p.lost.Single()==letter,"miss");
    if(c=="en")Verify(Steps().SequenceEqual("rabbit red rip rock rush".Split(' ')) && soundId=="","word targets");
    string Take(string file){
        var clip=new AudioClip("Assets/Resources/"+file+".wav");
        var data=DuelVoicePcm.Encode(clip.values,1,clip.frequency,clip.samples);
        Verify(DuelVoicePcm.Prepare(data)==null,file);
        return Convert.ToBase64String(data);
    }
    if(c=="en")foreach(var w in Steps()){Verify(turn==0 && Steps()[step]==w,"word turn"); Voice(Take("PhonicsWords/"+w));}
    else if(c=="ar"){Verify(soundId=="" && Steps()[0]=="جمل","Arabic whole word");Voice(Take("CourseSpeech/ar/"+Steps()[0]));}
    else Voice(Take("CardSounds/"+soundId));
    Verify(turn==1 && p.practiceTiles.Single()==letter && p.words.Count==0 && p.practice.Count==0,"one recording");
    turn=0;phase="Final";roundUsed=0;
    p.won.AddRange(a[2].Select(x=>x.ToString()));p.practiceTiles.AddRange(a[5].Select(x=>x.ToString()));
    void Denied(string action,string text){
        try{Submit(action,text);}catch(ArgumentException){return;}
        throw new Exception("Allowed "+action+" "+text);
    }
    Denied("words",a[6]);Denied("practice",a[3]);
    Submit("words",a[3]);Verify(kind=="" && p.words.Count==1 && turn==1,"winning word without mic");
    turn=0;Submit("words",a[4]);Verify(kind=="" && p.words.Count==2 && Available(p).Count==a[2].Length,"reuse");
    turn=0;Denied("words",a[3]);Submit("sentences",a[7]);Verify(p.sentences.Count==1,"one word sentence");
    turn=0;Denied("story",a[8]);Submit("practice",a[6]);Verify(kind=="wordVoice" && !p.practice.Any(),"record first");
    Voice(Take(c=="en"?"PhonicsWords/"+a[6]:"CourseSpeech/"+c+"/"+a[6]));
    Verify(p.practice.Single()==a[6] && p.practiceTiles.Count==1+a[5].Length && p.words.Count==2,"kept tiles");
    turn=0;Submit("story",a[8]);Verify(phase=="Result" && p.story==a[8],"free story");
    Console.WriteLine("PASS self-built "+c+" sound, pools, second word, voice, prose and finish");
}
public void Test(BookEnglish book){
DuelCourse.Load();
foreach(var row in @"en|R|CATR|cat|rat|DOG|dog|The cat is happy.|The cat is happy. It runs home. It sleeps.
es|B|SOLA|sol|sal|PAN|pan|El sol brilla.|El sol brilla. Me gusta el verano. Voy al parque.
ar|ج|قمرل|قمر|قلم|باب|باب|رأيت قمر اليوم.|رأيت قمر اليوم. كان جميلا. عدت للبيت.
zh|书|山水火|山水|山火|小猫|小猫|我喜欢山水。|我喜欢山水。今天下雨了。我回家了。".Split('\n')){
    var lesson=row.Trim();
    new LocalDuelServer(book,book,null,null,0,0,new LocalPhonicsJudge(),new ExampleWordJudge(null,lesson.Split('|')[0])).OwnBookCheck(lesson);
}
foreach(string code in DuelCourse.Codes)new LocalDuelServer(book,book,null,null,0,0,null,code=="ar"?new ExampleWordJudge(null,code):null).CheckEveryLesson(code);
new LocalDuelServer(book,book,null,null,0,0,new LocalPhonicsJudge(),new ExampleWordJudge(null)).CheckCoach();
foreach(string c in new[]{"es","ar","zh"}){
var local=new LocalDuelServer(book,book,null,null,0,0,null,new ExampleWordJudge(null,c));
local.CheckCourse(c);
}
var variants=new LocalDuelServer(book,book,null,null,1,1);
variants.CheckVariants();
void Check(bool value,string label){if(!value)throw new Exception(label+" "+notice);Console.WriteLine("PASS "+label);}
OnlineDuel.State Move(string action,string text="",string audio="")=>Handle(new OnlineDuel.Request{solo=true,action=action,guided=true,text=text,audio=audio});
Move("create");Other.hand.Clear();Other.hand.AddRange(new[]{"C","A","T","B"});
var state=Move("guess","R");
Check(state.exampleWords.Length==5 && state.exampleWords[4]=="rush","R lesson");
string Take(string w){
var clip=new AudioClip("Assets/Resources/PhonicsWords/"+w+".wav");
var wav=DuelVoicePcm.Encode(clip.values,1,16000,clip.samples);
if(DuelVoicePcm.Prepare(wav)!=null)throw new Exception(w);return Convert.ToBase64String(wav);}
state=Move("voice","",Take("dog"));
Check(state.step==0 && (state.rejected==0 && state.retry.Length==0 || state.notice.Contains("I heard")),"different word: "+state.notice);
foreach(var word in state.exampleWords){
state=Move("voice","",Take(word));Check(state.phonicsStars>=3,word+" "+state.notice);}
Check(state.score==2 && state.turn==1 && state.lost.Length==0,"practice complete");
void Next(){turn=0;due=-1;plan=default;}
foreach(var tile in new[]{"C","A","T"}){Next();Move("guess",tile);DrawReplacement();}
Next();phase="Final";roundUsed=0;
foreach(var w in new[]{"cat","dog","book","sun"})Check(book.Discover(w.Reverse().Select(c=>c.ToString()),2,Array.Empty<string>(),false)==w,"discover "+w);
Check(book.Discover(new[]{"B","O","K"},3,Array.Empty<string>(),false)!="book","BOOK needs two O tiles");
Check(book.Discover(Available(Active),minimum,Active.words,false)=="cat","dictionary discovery");
Move("hint","1");state=Move("hint","2");Check(state.score==5 && state.hintLevel==2,"hint spending");
state=Move("words","cat");Check(state.words.Single()=="cat" && state.availableWon.Length==0,"word saved");
Next();state=Move("sentences","The cat happy is.");Check(state.issues[0].suggestion=="is happy" && state.sentences.Length==0,"retry word order");
state=Move("sentences","The cat is happy.");Check(state.sentences.Length==1,"correct sentence");
Next();state=Move("story","The cat is happy. It runs home. It sleeps.");
Check(state.phase=="Result" && state.winner==0,"story victory");
}}
public interface IDuelTransport{}
public class LearningCount{public string type;public int count;}
namespace UnityEngine{
public class TextAsset{public byte[] bytes;public string text="";public static implicit operator bool(TextAsset a)=>a!=null;}
public class AudioClip{
public int channels=1,frequency=16000;public string name;public float[] values;public int samples=>values.Length;
public void LoadAudioData(){}public bool GetData(float[] v,int i){values.CopyTo(v,0);return true;}
public AudioClip(string path){name=Path.GetFileNameWithoutExtension(path);var b=File.ReadAllBytes(path);frequency=BitConverter.ToInt32(b,24);
int n=System.Text.Encoding.ASCII.GetString(b,0,Math.Min(300,b.Length)).IndexOf("data")+8;
values=Enumerable.Range(0,(b.Length-n)/2).Select(i=>BitConverter.ToInt16(b,n+i*2)/32768f).ToArray();}}
public class Resources{
public static T Load<T>(string path)=>path=="AlternateSounds"?(T)(object)new TextAsset{bytes=File.ReadAllBytes("Assets/Resources/AlternateSounds.bytes")}:(T)(object)new TextAsset{text=File.ReadAllText((path=="EnglishLessons" || path=="DuelPhonicsWords" || path=="CardSounds" || path=="BuildWords" || path=="DuelCourses" || path=="DuelScenes"?"Assets/Scripts/Server/Resources/":"Assets/Resources/")+path+".txt")};
public static T[] LoadAll<T>(string path)=>Directory.GetFiles("Assets/Resources/"+path,"*.wav").Select(p=>(T)(object)new AudioClip(p)).ToArray();}
public class JsonUtility{public static T FromJson<T>(string s)=>JsonSerializer.Deserialize<T>(s,new JsonSerializerOptions{IncludeFields=true});}}
'@ | Set-Content "$d/Program.cs"
foreach($f in 'Core/DuelCourse','Net/LocalDuelServer','Net/LocalDuelRules','Core/PronunciationJudges','Core/OfflineEnglish','Core/PhonicsAcoustics','Audio/DuelVoicePcm'){Copy-Item "Assets/Scripts/$f.cs" $d}
$src=Get-Content Assets/Scripts/OnlineDuel.cs -Raw -Encoding utf8
('using System;public class OnlineDuel{'+$src.Substring($src.IndexOf('[Serializable]'),$src.IndexOf('readonly Material')-$src.IndexOf('[Serializable]'))+'}') | Set-Content "$d/Dto.cs"
dotnet run --project "$d/check.csproj" | Where-Object {$_ -notlike "*warning CS*"}
if($LASTEXITCODE -ne 0){throw "C# checks failed"}
$env:PYTHONDONTWRITEBYTECODE='1'
python -m unittest discover -s Assets/Scripts/Server -p 'test_*.py'
if($LASTEXITCODE -ne 0){throw "Python checks failed"}
} finally { Pop-Location }
