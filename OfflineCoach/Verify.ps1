Set-Location (Join-Path $PSScriptRoot "..")
$d="$env:TEMP\WordDuelLocalChecks15"
New-Item -ItemType Directory -Force "$d\app"|Out-Null
@'
Add-Type -AssemblyName System.Speech
$v=New-Object System.Speech.Synthesis.SpeechSynthesizer
foreach($voice in $v.GetInstalledVoices()){
$v.SelectVoice($voice.VoiceInfo.Name)
$v.Rate=0
foreach($w in 'rabbit','dog','red','rush','cat','bed','hello','sun','rock','apple','duck','rat','mat','fish','rip'){
$v.SetOutputToWaveFile("$PSScriptRoot\$($voice.VoiceInfo.Name.Split(' ')[1])-$w.wav")
$v.Speak($w)
$v.SetOutputToNull()
}}
$v.Dispose()

'@ | Set-Content "$d/samples.ps1"
powershell.exe -NoProfile -File "$d/samples.ps1"
Copy-Item Assets/Scripts/Core/OfflinePhones.cs,Assets/Scripts/Core/PhonicsAcoustics.cs,Assets/Scripts/Audio/DuelVoicePcm.cs "$d\app"
'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType><NuGetAudit>false</NuGetAudit></PropertyGroup></Project>'|Set-Content "$d/app/coach.csproj"
@'
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
var folder=Path.GetFullPath("OfflineCoach/win");
using var coach=new OfflinePhones();
var words=new PhonicsAcoustics();
foreach(var file in Directory.GetFiles("Assets/Resources/PhonicsWords","*.wav")){
    var x=PhonicsAcoustics.ReadWave(File.ReadAllBytes(file),out var rate);
    words.Add(Path.GetFileNameWithoutExtension(file),x,rate);
}
var watch=Stopwatch.StartNew();
int positives=0,passed=0,falseMatches=0;
foreach(var sound in new[]{"RA","RE","BA","RU"}){
    var path="Assets/Resources/Phonics/"+sound+".wav";
    var samples=PhonicsAcoustics.ReadWave(File.ReadAllBytes(path),out var sr);
    var audio=DuelVoicePcm.Encode(samples,1,sr,samples.Length);
    DuelVoicePcm.Prepare(audio);
    var original=PhonicsAcoustics.GradeFiles(path,"RA","Assets/Resources/Phonics");
    var grade=OfflinePhones.Combine(original,coach.Evaluate(folder,Convert.ToBase64String(audio),"ra","RA"));
    Console.WriteLine(sound+" as RA "+grade.Stars);
    if((sound=="RA")!=grade.Passed)throw new Exception("RA score");
}
foreach(var f in Directory.GetFiles(args[0],"*.wav")){
    string name=Path.GetFileNameWithoutExtension(f);
    string word=name.Split('-')[1];
    var x=PhonicsAcoustics.ReadWave(File.ReadAllBytes(f),out var rate);
    var bytes=DuelVoicePcm.Encode(x,1,rate,x.Length);
    DuelVoicePcm.Prepare(bytes);
    var wav=Convert.ToBase64String(bytes);
    foreach(var key in new[]{word,"rabbit",word=="cat"?"mat":word=="mat"?"cat":word=="red"?"bed":word=="bed"?"red":word=="rat"?"red":"rabbit"}.Distinct()){
        if(key=="fish" || key=="hello" || key=="apple")continue;
        var grade=words.GradeWord(bytes,key);
        var ai=coach.Evaluate(folder,wav,key,"");
        var final=OfflinePhones.Combine(grade,ai);
        Console.WriteLine(name+" as "+key+" "+grade.Stars+" "+ai?.Stars+" "+final.Stars+" "+final.Status);
        if(word==key){positives++; if(final.Passed)passed++;}
        else if(final.Passed){falseMatches++;Console.WriteLine("FALSE MATCH");}
    }
}
Console.WriteLine($"positive {passed}/{positives}, false {falseMatches}, time {watch.Elapsed}");
if(positives==0 || falseMatches>0 || passed<18)throw new Exception("Unexpected results");
'@|Set-Content "$d/app/Program.cs"
dotnet run --project "$d/app/coach.csproj" -- "$d"
