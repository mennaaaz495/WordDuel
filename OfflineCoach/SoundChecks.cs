using System;
using System.IO;
using System.Linq;
var path="Assets/Resources/Phonics";
var files=Directory.GetFiles(path,"*.wav");
var local=new PhonicsAcoustics();
foreach(var f in files){
    var x=PhonicsAcoustics.ReadWave(File.ReadAllBytes(f),out var rate);
    local.Add(Path.GetFileNameWithoutExtension(f),x,rate);
}
int correct=0,wrong=0;
foreach(var f in files){
    string id=Path.GetFileNameWithoutExtension(f);
    var x=PhonicsAcoustics.ReadWave(File.ReadAllBytes(f),out var rate);
    var b=DuelVoicePcm.Encode(x,1,rate,x.Length);
    DuelVoicePcm.Prepare(b);
    string rival=id.Substring(0,1)+"AEIOU"[("AEIOU".IndexOf(id[1])+1)%5];
    if(local.Grade(b,id).Passed)correct++;else Console.WriteLine("Miss "+id);
    if(local.Grade(b,rival).Passed){wrong++;Console.WriteLine("Confused "+id+" and "+rival);}
}
Console.WriteLine($"Isolated clips matched {correct}/{files.Length}, false accepts {wrong}");
