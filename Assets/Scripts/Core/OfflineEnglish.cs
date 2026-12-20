using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

public interface IGrammarChecker { string CheckSentence(string text); LanguageIssue[] Inspect(string text,string kind); }
public interface ISpellChecker { string CheckWords(string[] words); bool Check(string word); string[] Suggest(string word); bool CanFormWord(IEnumerable<string> letters,int minimum,IEnumerable<string> excluded); }
public interface IPronunciationJudge { bool Matches(string expected,string wav,out string feedback); }
public interface IWordSpeech { string Speak(string text); }

public sealed class WindowsSpeech : IPronunciationJudge,IWordSpeech
{
    readonly string script;
    readonly ISpellChecker spelling;
    [Serializable] sealed class Recognition { public string text; public bool confident; }
    public WindowsSpeech(string script,ISpellChecker spelling=null){this.script=script;this.spelling=spelling;}
    public string Speak(string text){
        // System.Speech writes an 18-byte PCM format chunk. The duel wire format uses 16.
        byte[] wav=Convert.FromBase64String(Run(text,null));
        if(BitConverter.ToInt32(wav,16)==18){
            Buffer.BlockCopy(wav,38,wav,36,wav.Length-38);
            Array.Resize(ref wav,wav.Length-2);
            BitConverter.GetBytes(wav.Length-8).CopyTo(wav,4);
            BitConverter.GetBytes(16).CopyTo(wav,16);
        }
        return Convert.ToBase64String(wav);
    }
    public bool Matches(string expected,string wav,out string feedback)=>Recognize(expected,wav,out feedback,out _);
    public bool Recognize(string expected,string wav,out string feedback,out bool certain,int timeoutMs=30000){
        certain=false;
        Recognition result;
        expected=expected.ToLowerInvariant();
        try{
            result=UnityEngine.JsonUtility.FromJson<Recognition>(Run(expected,wav,timeoutMs));
        }catch(InvalidOperationException){
            feedback="Offline English speech recognition is unavailable. Check that English (United States) speech is installed.";
            return false;
        }
        certain=result!=null && result.confident && !string.IsNullOrEmpty(result.text);
        if(certain && result.text==expected){
            feedback="Correct. I heard \""+expected+"\".";
            return true;
        }
        feedback=result!=null && result.confident && !string.IsNullOrEmpty(result.text)
            ?"Try again. I heard \""+result.text+"\". Say \""+expected+"\"."
            :result!=null && !string.IsNullOrEmpty(result.text)
                ?"Unsure. Maybe \""+result.text+"\". Listen and repeat \""+expected+"\"."
                :"Unsure. No clear word detected. Say \""+expected+"\" once.";
        return false;
    }
    string Run(string text,string wav,int timeoutMs=30000){
        if(!Regex.IsMatch(text,@"\A[a-z ]+\z")) throw new ArgumentException("Invalid speech prompt.");
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".wav");
        try{
            if(wav!=null) File.WriteAllBytes(path,Convert.FromBase64String(wav));
            var mode=wav==null?"speak":"recognize";
            string alternatives=wav==null || spelling==null?"":string.Join(" ",spelling.Suggest(text)
                .Where(word=>Regex.IsMatch(word,@"\A[a-z]+\z")));
            var shell=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),@"WindowsPowerShell\v1.0\powershell.exe");
            using(var p=Process.Start(new ProcessStartInfo{
                FileName=shell,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,
                Arguments=$"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{script}\" {mode} \"{path}\" \"{text}\" \"{alternatives}\""
            })){
                var stdout=p.StandardOutput.ReadToEndAsync();
                if(!p.WaitForExit(timeoutMs)){p.Kill();p.WaitForExit(500);throw new TimeoutException();}
                if(p.ExitCode!=0) throw new InvalidOperationException();
                return wav==null?Convert.ToBase64String(File.ReadAllBytes(path)):stdout.Result.Trim();
            }
        }catch(Exception ex){throw new InvalidOperationException("Windows English speech unavailable. Check installed voices and recognition.",ex);}
        finally{if(File.Exists(path))File.Delete(path);}
    }
}
