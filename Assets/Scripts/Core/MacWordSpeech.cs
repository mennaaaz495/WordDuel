using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// The built-in macOS voice produces local word references. Matching stays on the device.
public sealed class MacWordSpeech : IPronunciationJudge,IWordSpeech
{
    readonly ISpellChecker spelling;
    readonly Dictionary<string,byte[]> samples=new Dictionary<string,byte[]>();
    public MacWordSpeech(ISpellChecker spelling){this.spelling=spelling;}
    public string Speak(string word)=>Convert.ToBase64String(Reference(word));

    public bool Matches(string expected,string wav,out string feedback){
        try{
            byte[] attempt=Convert.FromBase64String(wav);
            double distance=PhonicsAcoustics.WordDistance(attempt,Reference(expected));
            if(distance<=4.4){
                bool competing=(spelling?.Suggest(expected)??Array.Empty<string>())
                    .Where(word=>word!=expected).Take(3)
                    .Any(word=>PhonicsAcoustics.WordDistance(attempt,Reference(word))<distance*.77);
                if(!competing){
                    feedback="Correct. Your recording matched the word example.";
                    return true;
                }
            }
            feedback="Try again. Listen to the word and say it once.";
            return false;
        }catch(InvalidOperationException){
            feedback="Offline English speech is unavailable. Enable the Samantha voice in macOS and try again.";
            return false;
        }
    }

    byte[] Reference(string word){
        if(!Regex.IsMatch(word??"",@"\A[a-z]{1,26}\z"))throw new InvalidOperationException("Invalid word example.");
        lock(samples){
            if(samples.TryGetValue(word,out var cached))return cached;
            string path=Path.Combine(Path.GetTempPath(),"word-duel-"+Guid.NewGuid().ToString("N")+".wav");
            try{
                string quoted=path.Replace("\\","\\\\").Replace("\"","\\\"");
                using(var voice=Process.Start(new ProcessStartInfo{
                    FileName="/usr/bin/say",UseShellExecute=false,CreateNoWindow=true,
                    Arguments="-v Samantha -o \""+quoted+"\" --file-format=WAVE --data-format=LEI16@16000 "+word
                })){
                    if(voice==null)throw new InvalidOperationException();
                    if(!voice.WaitForExit(5000)){voice.Kill();throw new InvalidOperationException();}
                    if(voice.ExitCode!=0)throw new InvalidOperationException();
                }
                byte[] bytes=File.ReadAllBytes(path);
                if(PhonicsAcoustics.ReadWave(bytes,out _)==null)throw new InvalidOperationException();
                if(samples.Count>=24)samples.Clear();
                return samples[word]=bytes;
            }catch(Exception error){
                throw new InvalidOperationException("The macOS offline voice is unavailable.",error);
            }finally{
                if(File.Exists(path))File.Delete(path);
            }
        }
    }
}

public sealed class UnavailableWordSpeech : IPronunciationJudge
{
    public bool Matches(string expected,string wav,out string feedback){
        feedback="Offline English whole-word grading is unavailable on this device. Letter practice still works where microphone recording is supported.";
        return false;
    }
}
