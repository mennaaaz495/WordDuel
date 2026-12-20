using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
var folder=Path.GetFullPath("OfflineCoach/win");
using var coach=new OfflinePhones();
var watch=Stopwatch.StartNew();
int errors=0;
foreach(var course in new[]{"es","ar","zh","en"}){
    var path=course=="en"?"Assets/Resources/PhonicsWords":"Assets/Resources/CourseSpeech/"+course;
    var files=Directory.GetFiles(path,"*.wav").OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    var local=new PhonicsAcoustics();
    foreach(var file in files){
        var data=PhonicsAcoustics.ReadWave(File.ReadAllBytes(file),out var sr);
        local.Add(Path.GetFileNameWithoutExtension(file).TrimEnd('_'),data,sr);
    }
    int matches=0, wrong=0,recognized=0;
    for(int i=0;i<files.Length;i++){
        var word=Path.GetFileNameWithoutExtension(files[i]).TrimEnd('_');
        var rival=Path.GetFileNameWithoutExtension(files[(i+files.Length/2)%files.Length]).TrimEnd('_');
        var x=PhonicsAcoustics.ReadWave(File.ReadAllBytes(files[i]),out int rate);
        var bytes=DuelVoicePcm.Encode(x,1,rate,x.Length);
        DuelVoicePcm.Prepare(bytes);
        var wav=Convert.ToBase64String(bytes);
        var ai=coach.Evaluate(folder,wav,word,"",course);
        if(ai?.Passed==true)recognized++;
        var grade=OfflinePhones.Combine(local.GradeWord(bytes,word),ai);
        if(grade.Passed)matches++;else Console.WriteLine("Miss "+course+" "+word);
        var alt=local.GradeWord(bytes,rival);
        var other=OfflinePhones.Combine(alt,coach.Evaluate(folder,wav,rival,"",course));
        if(other.Passed){wrong++;Console.WriteLine("Mismatch "+course+" "+word+" as "+rival);}
    }
    Console.WriteLine($"{course} reference matches {matches}/{files.Length}, AI alone {recognized}, false accepts {wrong}, elapsed {watch.Elapsed}");
    errors+=files.Length-matches+wrong;
}
if(errors!=0)Environment.ExitCode=1;
