using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;

public sealed class OfflinePhones : IDisposable {
    readonly object gate=new object();
    Process worker;
    bool closed;
    static readonly Dictionary<string,string> lexicon=Words();
    static Dictionary<string,string> Words(){
        var words=new Dictionary<string,string>();
        foreach(var line in @"ant AE N T
egg EH G
ink IH NG K
ox AA K S
up AH P
bat B AE T
bed B EH D
bit B IH T
box B AA K S
bun B AH N
cat K AE T
cent S EH N T
city S IH T IY
cot K AA T
cup K AH P
dad D AE D
den D EH N
dip D IH P
dog D AO G
duck D AH K
fan F AE N
fed F EH D
fin F IH N
fox F AA K S
fun F AH N
gap G AE P
get G EH T
gift G IH F T
got G AA T
gum G AH M
hat HH AE T
hen HH EH N
hip HH IH P
hot HH AA T
hug HH AH G
jam JH AE M
jet JH EH T
jig JH IH G
jog JH AO G
jug JH AH G
kangaroo K AE NG G AH R UW
kelp K EH L P
kit K IH T
koala K OW AA L AH
kung K UH NG
lap L AE P
leg L EH G
lid L IH D
log L AO G
luck L AH K
mat M AE T
met M EH T
milk M IH L K
mop M AA P
mud M AH D
nap N AE P
net N EH T
nip N IH P
nod N AA D
nut N AH T
pan P AE N
pet P EH T
pig P IH G
pot P AA T
puff P AH F
quack K W AE K
quest K W EH S T
quick K W IH K
squash S K W AA SH
quilt K W IH L T
rabbit R AE B IH T
rat R AE T
red R EH D
rip R IH P
rock R AA K
rush R AH SH
sat S AE T
set S EH T
sit S IH T
sock S AA K
sun S AH N
tap T AE P
ten T EH N
tip T IH P
top T AA P
tub T AH B
van V AE N
vet V EH T
visit V IH Z IH T
volleyball V AA L IY B AO L
vulture V AH L CH ER
wag W AE G
wet W EH T
wig W IH G
wok W AA K
wonder W AH N D ER
wax W AE K S
next N EH K S T
mix M IH K S
tux T AH K S
yam Y AE M
yes Y EH S
yip Y IH P
yonder Y AA N D ER
yuck Y AH K
zap Z AE P
zest Z EH S T
zip Z IH P
zoo Z UW
zucchini Z UW K IY N IY".Split('\n')){
            int i=line.IndexOf(' ');
            words.Add(line.Substring(0,i),line.Substring(i+1).Trim());
        }
        return words;
    }
    void Stop(){
        var p=worker; worker=null;
        if(p==null)return;
        try{if(!p.HasExited)p.Kill();}catch(Exception){}
        p.Dispose();
    }
    public void Dispose(){
        lock(gate){closed=true; Stop();}
    }
    sealed class ReferenceSet {
        const int Width=1920;
        readonly float[] mean,scale;
        readonly Dictionary<string,float[]> examples=new Dictionary<string,float[]>();
        static float[] ReadVector(BinaryReader reader){
            var v=new float[Width];
            for(int i=0;i<v.Length;i++)v[i]=reader.ReadSingle();
            return v;
        }
        public ReferenceSet(string path){
            using(var reader=new BinaryReader(File.OpenRead(path))){
                int count=reader.ReadInt32();
                if(count<2 || count>500)throw new InvalidDataException();
                mean=ReadVector(reader);scale=ReadVector(reader);
                for(int k=0;k<count;k++){
                    int n=reader.ReadInt32();
                    if(n<1 || n>256)throw new InvalidDataException();
                    string word=System.Text.Encoding.UTF8.GetString(reader.ReadBytes(n));
                    examples.Add(word,ReadVector(reader));
                }
            }
        }
        public PhonicsAcoustics.Assessment Compare(string word,string encoded,bool isolated=false){
            if(encoded==null || !examples.ContainsKey(word))return null;
            var parts=encoded.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length!=Width)return null;
            var v=new float[Width];double norm=0;
            for(int i=0;i<Width;i++){
                float f=float.Parse(parts[i],System.Globalization.CultureInfo.InvariantCulture);
                v[i]=(f-mean[i])/scale[i];
                norm+=v[i]*v[i];
            }
            if(!(norm>0) || double.IsInfinity(norm))return null;
            norm=Math.Sqrt(norm);
            double target=-1,rival=-1;
            foreach(var pair in examples){
                if(isolated && !pair.Key.StartsWith(word.Substring(0,2),StringComparison.Ordinal))continue;
                // Homophones should not compete with the sound the player was asked for.
                string key=isolated && pair.Key.Length>4?pair.Key.Substring(0,4):pair.Key;
                double dot=0;
                for(int i=0;i<Width;i++)dot+=v[i]*pair.Value[i];
                if(key==word || isolated && PhonicsAcoustics.SameSound(word,key))target=Math.Max(target,dot/norm);
                else rival=Math.Max(rival,dot/norm);
            }
            double margin=target-rival;
            if(margin<-.15 && rival>.45)return new PhonicsAcoustics.Assessment("other",target<.12?1:2);
            if(margin<.025 || target<.28)return null;
            return new PhonicsAcoustics.Assessment(isolated?"syllable":"phones",target>.81 && margin>.1?5:target>.52 && margin>.065?4:3);
        }
    }
    readonly Dictionary<string,ReferenceSet> sets=new Dictionary<string,ReferenceSet>();
    string Recognize(string folder,float[] samples,bool multilingual){
        lock(gate){
            if(closed)return null;
            if(worker==null || worker.HasExited){
                Stop();
                worker=Process.Start(new ProcessStartInfo(Path.Combine(folder,"Coach.exe")){
                    WorkingDirectory=folder,UseShellExecute=false,CreateNoWindow=true,
                    RedirectStandardInput=true,RedirectStandardOutput=true});
            }
            var p=worker;
            var exchange=System.Threading.Tasks.Task.Run(()=>{
                var stream=p.StandardInput.BaseStream;
                var bytes=new byte[samples.Length*4+4];
                Buffer.BlockCopy(BitConverter.GetBytes(multilingual?-samples.Length:samples.Length),0,bytes,0,4);
                Buffer.BlockCopy(samples,0,bytes,4,bytes.Length-4);
                stream.Write(bytes,0,bytes.Length);stream.Flush();
                return p.StandardOutput.ReadLine();
            });
            try{
                if(exchange.Wait(8000) && exchange.Result!=null)return exchange.Result.Trim();
            }catch(Exception){}
            Stop();return null;
        }
    }
    Dictionary<string,string> pronunciations;
    public PhonicsAcoustics.Assessment Evaluate(string folder,string recording,string word,string clip,string course="en"){
        try{
            var samples=PhonicsAcoustics.ReadWave(Convert.FromBase64String(recording),out int hz);
            if(samples==null || hz!=16000 || samples.Length<1600)return null;
            if(!string.IsNullOrEmpty(clip) && clip.Length>2){
                string vector=Recognize(folder,samples,true);
                lock(sets){
                    if(!sets.TryGetValue("sounds",out var set))
                        sets["sounds"]=set=new ReferenceSet(Path.Combine(folder,"sounds.bin"));
                    return set.Compare(clip,vector,true);
                }
            }
            if(string.IsNullOrEmpty(clip) && (course=="ar" || course=="zh" || course=="es" || course=="en")){
                string vector=Recognize(folder,samples,true);
                lock(sets){
                    if(!sets.TryGetValue(course,out var set))
                        sets[course]=set=new ReferenceSet(Path.Combine(folder,course+".bin"));
                    var match=set.Compare(word,vector);
                    if(course!="en" || match!=null)return match;
                }
            }
            if(course!="en")return null;
            string heard=Recognize(folder,samples,false);
            if(heard==null)return null;
            string extra=null;
            if(string.IsNullOrEmpty(clip) && !lexicon.ContainsKey(word)){
                lock(sets){
                    if(pronunciations==null){
                        var loaded=new Dictionary<string,string>();
                        foreach(string line in File.ReadLines(Path.Combine(folder,"EnglishPhones.txt"))){
                            int split=line.IndexOf(' ');
                            if(split>0)loaded[line.Substring(0,split)]=line.Substring(split+1);
                        }
                        pronunciations=loaded;
                    }
                    pronunciations.TryGetValue(word,out extra);
                }
            }
            return Score(word,clip,heard,extra);
        }catch(Exception){return null;}
    }

    static float Cost(string target,string actual){
        string phone=actual.TrimEnd('*');
        if(phone==target)return actual==target?0:.25f;
        if((target=="AO" && phone=="AA") || (target=="AA" && phone=="AO"))return .1f;
        foreach(string family in new[]{" AE EH "," AH AA AO "," IH IY "," B V P "," G K "," D T "," F V "," S Z "," N NG "})
            if(family.Contains(" "+target+" ") && family.Contains(" "+phone+" "))return .55f;
        return 1;
    }
    // Weighted edit distance on decoded phones, not a clinical accuracy percentage.
    static float Distance(string[] wanted,string[] actual){
        var row=new float[actual.Length+1];
        for(int j=0;j<row.Length;j++)row[j]=j;
        for(int i=1;i<=wanted.Length;i++){
            float prev=row[0];row[0]=i;
            for(int j=1;j<row.Length;j++){
                var old=row[j];
                row[j]=Math.Min(Math.Min(old,row[j-1])+1,prev+Cost(wanted[i-1],actual[j-1]));
                prev=old;
            }
        }
        return row[actual.Length];
    }
    public static PhonicsAcoustics.Assessment Score(string word,string clip,string heard,string extra=null){
        if(string.IsNullOrWhiteSpace(heard) || heard=="?")return null;
        string target;
        bool sound=!string.IsNullOrEmpty(clip);
        if(sound){
            if(clip.Length!=2)return null;
            int vowel="AEIOU".IndexOf(clip[1]);
            if(vowel<0)return null;
            var onset=clip[0]=='_'?"":clip[0]=='C'?"K ":clip[0]=='H'?"HH ":clip[0]=='J'?"JH ":clip[0]+" ";
            target=onset+new[]{"AE","EH","IH","AA","AH"}[vowel];
        }else if(!lexicon.TryGetValue(word.ToLowerInvariant(),out target)){if(extra==null)return null;target=extra;}
        var wanted=target.Split(' ');
        var actual=heard.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
        var cost=Distance(wanted,actual);
        if(sound && cost>.3f)return null; // CTC often inserts consonants on short sounds.
        if(!sound && cost>.3f && lexicon.Values.Contains(heard))return new PhonicsAcoustics.Assessment("other",2);
        // One sustained vowel can decode to two adjacent vowel symbols.
        if(!sound && cost==1 && actual.Length==wanted.Length+1){
            const string vowels=" AA AE AH AO EH IH IY UH UW ";
            for(int k=0;k<actual.Length;k++){
                if(!vowels.Contains(" "+actual[k]+" "))continue;
                if(!(k>0 && vowels.Contains(" "+actual[k-1]+" ") ||
                     k+1<actual.Length && vowels.Contains(" "+actual[k+1]+" ")))continue;
                if(actual.Where((_,i)=>i!=k).SequenceEqual(wanted)){cost=.55f;break;}
            }
        }
        // A decoded sequence can be equally close to two lesson words.
        // In that case let the recording comparison decide, without boosting either.
        if(!sound && cost>.3f && lexicon.Values.Any(x=>x!=target && Distance(x.Split(' '),actual)<=cost))
            return null;
        float fraction=cost/wanted.Length;
        int stars=fraction<.06?5:fraction<=.2?4:fraction<=.34?3:fraction<=.58?2:1;
        return new PhonicsAcoustics.Assessment("phones",stars);
    }
    public static PhonicsAcoustics.Assessment Combine(PhonicsAcoustics.Assessment local,PhonicsAcoustics.Assessment ai){
        if(ai==null || local.Status=="quiet")return local;
        if(ai.Status=="syllable")return local.Stars>ai.Stars?local:ai;
        if(local.Stars>=4)return local;
        if(ai.Status=="other")return ai;
        // A borderline neural match alone cannot resolve an ambiguous local recording.
        if(local.Status=="unclear" && ai.Stars==3)return local;
        if(ai.Stars>=3){
            if(local.Status=="wrong" || local.Status=="vowel" || local.Status=="sound")
                return ai.Stars>=4?new PhonicsAcoustics.Assessment("phones",3):local;
            return ai;
        }
        if(local.Passed)return local;
        if(local.Status=="unclear" && ai.Stars==2)return local;
        return ai;
    }
}
