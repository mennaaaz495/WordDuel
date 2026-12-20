using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
var folder=Path.GetFullPath("OfflineCoach/win");
using var coach=new OfflinePhones();
var watch=Stopwatch.StartNew();
int errors=0;
foreach(var course in new[]{"en"}){
    var path="Assets/Resources/CardSounds";
    var files=Directory.GetFiles(path,course+"*.wav").OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    var local=new PhonicsAcoustics();
    foreach(var file in files){
        var data=PhonicsAcoustics.ReadWave(File.ReadAllBytes(file),out var sr);
        local.Add(Path.GetFileNameWithoutExtension(file),data,sr);
    }
    if(course=="en")local.LoadAlternate(File.ReadAllBytes("Assets/Resources/AlternateSounds.bytes"));
    var rng=new Random(15);int matches=0, wrong=0,recognized=0;
    for(int i=0;i<files.Length;i++){
        var word=Path.GetFileNameWithoutExtension(files[i]);
        var rival=word.Substring(0,word.Length-1)+"AEIOU"[("AEIOU".IndexOf(word.Last())+1)%5];
        var x=PhonicsAcoustics.ReadWave(File.ReadAllBytes(Path.Combine(Environment.GetEnvironmentVariable("PYTHONPATH"),"other",word+".wav")),out int rate);
        for(int j=0;j<x.Length;j++)x[j]=.36f*x[j]+.0015f*(float)(rng.NextDouble()*2-1);
        var bytes=DuelVoicePcm.Encode(x,1,(int)(rate*(i%2==0?1.075:.93)),x.Length);
        DuelVoicePcm.Prepare(bytes);
        var wav=Convert.ToBase64String(bytes);
        var ai=coach.Evaluate(folder,wav,word,word,course);
        if(ai?.Passed==true)recognized++;
        var grade=OfflinePhones.Combine(local.GradeWord(bytes,word),ai);
        if(word.StartsWith("enR"))Console.WriteLine(word+" "+grade.Stars+" "+grade.Status); if(grade.Passed)matches++;else Console.WriteLine("Miss "+course+" "+word);
        if(PhonicsAcoustics.SameSound(word,rival))rival=Path.GetFileNameWithoutExtension(files[(i+1)%files.Length]);
        var alt=local.GradeWord(bytes,rival);
        var other=OfflinePhones.Combine(alt,coach.Evaluate(folder,wav,rival,rival,course));
        if(other.Passed){wrong++;Console.WriteLine("Mismatch "+course+" "+word+" as "+rival);}
    }
    Console.WriteLine($"{course} altered matches {matches}/{files.Length}, AI alone {recognized}, false accepts {wrong}, elapsed {watch.Elapsed}");
    errors+=files.Length-matches+wrong;
}
if(errors!=0)Environment.ExitCode=1;
