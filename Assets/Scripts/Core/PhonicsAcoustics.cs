using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// Speaker-independent grading is not assumed. Compare an isolated attempt with
// the same reference clips the learner hears, including competing vowel sounds.
public sealed class PhonicsAcoustics
{
    public const int Rate = 16000;
    const int Window = 400, Hop = 160, FftSize = 512, Bands = 24, Coefficients = 12;
    const double ClearDistance = 3.8, CloseDistance = 5.4, DistinctiveDistance = 6.25;
    public sealed class Assessment {
        public readonly string Status;
        public readonly int Stars;
        public bool Passed { get { return Stars>=3; } }
        public Assessment(string status,int stars){Status=status;Stars=stars;}
    }
    readonly Dictionary<string,double[][]> templates = new Dictionary<string,double[][]>(StringComparer.Ordinal);
    static readonly int[] Edges = MakeEdges();
    static readonly double[][] Cosines = Enumerable.Range(1,Coefficients)
        .Select(c=>Enumerable.Range(0,Bands).Select(b=>Math.Cos(Math.PI*c*(b+.5)/Bands)).ToArray()).ToArray();

    public void Add(string id,float[] samples,int rate){
        if(samples==null || rate<=0)return;
        var features=Features(Resample(samples,rate));
        if(features!=null)templates[id]=features;
    }

    public string Check(byte[] wav,string target){return Grade(wav,target).Status;}

    public Assessment Grade(byte[] wav,string target){
        double[][] reference;
        if(!templates.TryGetValue(target,out reference))return new Assessment("unavailable",0);
        int rate;
        var samples=ReadWave(wav,out rate);
        if(samples==null)return new Assessment("unclear",1);
        if(samples.All(sample=>Math.Abs(sample)<.006f))return new Assessment("quiet",1);
        var normal=Features(Resample(samples,rate));
        if(normal==null)return new Assessment("unclear",1);
        // A small frequency shift lets different voices approach the same template.
        // Compare competing sounds with the same shifts so a loud wrong vowel cannot pass.
        var attempts=new[]{normal,Features(Resample(samples,(int)(rate*.93))),Features(Resample(samples,(int)(rate*1.07)))}
            .Where(features=>features!=null).ToArray();
        double expected=BestDistance(attempts,reference);
        string nearest=target;
        double best=expected, otherVowel=double.PositiveInfinity, competing=double.PositiveInfinity;
        foreach(var entry in templates){
            if(entry.Key==target)continue;
            double distance=BestDistance(attempts,entry.Value);
            if(!Equivalent(entry.Key,target))competing=Math.Min(competing,distance);
            if(distance<best){best=distance;nearest=entry.Key;}
            if(entry.Key[0]==target[0] && entry.Key[1]!=target[1])
                otherVowel=Math.Min(otherVowel,distance);
        }
        if(expected>CloseDistance){
            // Allow an unfamiliar accent or mic only if the target still clearly beats the other sounds.
            if(expected<=DistinctiveDistance && competing>=expected*1.24)
                return new Assessment("close",3);
            return new Assessment("unclear",1);
        }
        if(otherVowel<expected*.91 || (nearest[1]!=target[1] && best<expected*.75))
            return new Assessment("vowel",2);
        if(nearest[0]!=target[0] && best<expected*.58 && !Equivalent(nearest,target))
            return new Assessment("sound",2);
        if(expected>ClearDistance || otherVowel<=expected*1.13)
            return new Assessment("close",3);
        return new Assessment("correct",expected<=1.6?5:4);
    }

    public static bool SameSound(string a,string b){
        if(a==b)return true;
        if(a.Length==4 && b.Length==4 && a.StartsWith("en") && b.StartsWith("en"))
            return Equivalent(a.Substring(2),b.Substring(2));
        return a=="es1" && b=="es22" || a=="es22" && b=="es1" ||
               a=="es2" && b=="es10" || a=="es10" && b=="es2";
    }
    PhonicsAcoustics alternate;
    public void LoadAlternate(byte[] bytes){
        using(var reader=new BinaryReader(new MemoryStream(bytes))){
            var bank=new PhonicsAcoustics();
            while(reader.BaseStream.Position<bytes.Length){
                string id=System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4));
                int length=reader.ReadInt32();
                if(length<44 || length>bytes.Length-reader.BaseStream.Position)return;
                var data=ReadWave(reader.ReadBytes(length),out var rate);
                bank.Add(id,data,rate);
            }
            alternate=bank;
        }
    }
    public Assessment GradeWord(byte[] wav,string expected){
        var first=MatchWord(wav,expected);
        if(alternate==null || first.Stars>=4 || first.Status=="quiet")return first;
        var second=alternate.MatchWord(wav,expected);
        return second.Passed && second.Stars>first.Stars?second:first;
    }
    Assessment MatchWord(byte[] wav,string expected){
        if(!templates.TryGetValue(expected,out var reference))return new Assessment("unavailable",0);
        float[] input=ReadWave(wav,out int rate);
        if(input==null)return new Assessment("unclear",1);
        if(input.All(value=>Math.Abs(value)<.006f))return new Assessment("quiet",1);
        var attempts=new[]{Features(Resample(input,rate)),Features(Resample(input,(int)(rate*.94))),
            Features(Resample(input,(int)(rate*1.06)))}.Where(value=>value!=null).ToArray();
        if(attempts.Length==0)return new Assessment("unclear",1);
        double distance=BestDistance(attempts,reference),competing=double.PositiveInfinity;
        foreach(var pair in templates){
            if(pair.Key==expected)continue;
            double score=BestDistance(attempts,pair.Value);
            if(SameSound(expected,pair.Key))distance=Math.Min(distance,score);
            else competing=Math.Min(competing,score);
        }
        if(distance<=2.55 && distance<competing*.9)return new Assessment("correct",distance<=1?5:4);
        if(distance<=5.6 && distance<competing*.91)return new Assessment("close",3);
        if(distance<=4.6 && distance<=competing*1.02)return new Assessment("close",3);
        return new Assessment(competing<distance*.76?"wrong":"unclear",distance>6?1:2);
    }

    public static double WordDistance(byte[] recording,byte[] model){
        float[] input=ReadWave(recording,out int inputRate);
        float[] reference=ReadWave(model,out int referenceRate);
        if(input==null || reference==null)return double.PositiveInfinity;
        var expected=Features(Resample(reference,referenceRate));
        if(expected==null)return double.PositiveInfinity;
        var attempts=new[]{Features(Resample(input,inputRate)),
            Features(Resample(input,(int)(inputRate*.95))),Features(Resample(input,(int)(inputRate*1.05)))}
            .Where(features=>features!=null).ToArray();
        return BestDistance(attempts,expected);
    }

    static double BestDistance(double[][][] attempts,double[][] reference){
        double best=double.PositiveInfinity;
        for(int i=0;i<attempts.Length;i++){
            // A different pitch may help, but prefer the actual recording if both fit.
            best=Math.Min(best,Distance(attempts[i],reference)+(i==0?0:.035));
        }
        return best;
    }

    static bool Equivalent(string a,string b){
        if(a[1]!=b[1])return false;
        return (a[0]=='C' && b[0]=='K') || (a[0]=='K' && b[0]=='C');
    }

    public static float[] ReadWave(byte[] wav,out int rate){
        rate=0;
        if(wav==null || wav.Length<44)return null;
        int data=0,size=0,channels=0,bits=0,format=0;
        using(var stream=new MemoryStream(wav))
        using(var input=new BinaryReader(stream)){
            if(input.ReadUInt32()!=0x46464952)return null; // RIFF
            input.ReadUInt32();
            if(input.ReadUInt32()!=0x45564157)return null; // WAVE
            while(stream.Position+8<=stream.Length){
                uint id=input.ReadUInt32();
                int bytes=input.ReadInt32();
                long start=stream.Position;
                if(bytes<0 || start+bytes>stream.Length)return null;
                if(id==0x20746d66 && bytes>=16){
                    format=input.ReadUInt16();channels=input.ReadUInt16();rate=input.ReadInt32();
                    input.ReadInt32();input.ReadUInt16();bits=input.ReadUInt16();
                }else if(id==0x61746164){
                    data=(int)start;size=bytes;
                }
                stream.Position=start+bytes+(bytes&1);
            }
        }
        if(data==0 || size==0 || channels!=1 || format!=1 || bits!=16 || rate<8000 || rate>48000)return null;
        if(size/2>12*rate)return null;
        var samples=new float[size/2];
        for(int i=0;i<samples.Length;i++)samples[i]=BitConverter.ToInt16(wav,data+i*2)/32768f;
        return samples;
    }

    public static Assessment GradeFiles(string recording,string target,string referenceFolder){
        var matcher=new PhonicsAcoustics();
        foreach(string path in Directory.GetFiles(referenceFolder,"*.wav")){
            string id=Path.GetFileNameWithoutExtension(path).ToUpperInvariant();
            if(id.Length!=2 || !"AEIOU".Contains(id[1]))continue;
            int rate;
            var wave=ReadWave(File.ReadAllBytes(path),out rate);
            matcher.Add(id,wave,rate);
        }
        return matcher.Grade(File.ReadAllBytes(recording),target);
    }

    static float[] Resample(float[] samples,int sourceRate){
        if(sourceRate==Rate || samples.Length==0)return samples;
        var output=new float[(int)((long)samples.Length*Rate/sourceRate)];
        for(int i=0;i<output.Length;i++){
            double source=(double)i*sourceRate/Rate;
            int index=(int)source;
            output[i]=(float)(samples[index]+(samples[Math.Min(index+1,samples.Length-1)]-samples[index])*(source-index));
        }
        return output;
    }

    static double[][] Features(float[] input){
        const int quantum=320;
        var energy=new double[input.Length/quantum];
        for(int frame=0;frame<energy.Length;frame++){
            double sum=0;
            for(int j=0;j<quantum;j++){double x=input[frame*quantum+j];sum+=x*x;}
            energy[frame]=Math.Sqrt(sum/quantum);
        }
        if(energy.Length<5)return null;
        double peakEnergy=energy.Max();
        var ordered=(double[])energy.Clone();
        Array.Sort(ordered);
        double noiseFloor=Math.Min(ordered[ordered.Length/5],peakEnergy*.12);
        double limit=Math.Max(.004,Math.Max(peakEnergy*.085,noiseFloor*2.4));
        int first=Array.FindIndex(energy,e=>e>=limit);
        int last=Array.FindLastIndex(energy,e=>e>=limit);
        if(first<0 || last-first<3)return null;
        // An early tap or a late stop should not discard an otherwise good take.
        // Keep the strongest speech window instead of scoring the entire 12 seconds.
        if(last-first>112){
            int center=Array.IndexOf(energy,peakEnergy);
            first=Math.Max(first,center-54);last=Math.Min(last,center+54);
        }
        // Keep a little audio before the vowel so quiet consonants are represented.
        int offset=Math.Max(0,first-2)*quantum;
        int end=Math.Min(input.Length,(last+2)*quantum);
        var frames=new List<double[]>();
        int voiceFrames=0;
        var real=new double[FftSize];var imag=new double[FftSize];
        for(int at=offset;at+Window<=end;at+=Hop){
            Array.Clear(real,0,FftSize);Array.Clear(imag,0,FftSize);
            for(int j=0;j<Window;j++){
                int i=at+j;
                double emphasis=input[i]-(i==0?0:.94*input[i-1]);
                real[j]=emphasis*(.54-.46*Math.Cos(2*Math.PI*j/(Window-1)));
            }
            Transform(real,imag);
            var logBands=new double[Bands];
            for(int band=0;band<Bands;band++){
                int lo=Edges[band],mid=Edges[band+1],hi=Edges[band+2];
                double sum=0;
                for(int bin=lo;bin<hi;bin++){
                    double weight=bin<=mid?(double)(bin-lo)/(mid-lo):(double)(hi-bin)/(hi-mid);
                    sum+=weight*(real[bin]*real[bin]+imag[bin]*imag[bin]);
                }
                logBands[band]=Math.Log(sum+1e-7);
            }
            double peak=logBands.Max();
            if(peak>-8 && logBands.Count(band=>band>=peak-4.6)>=5)voiceFrames++;
            var cepstrum=new double[Coefficients];
            for(int c=0;c<Coefficients;c++)
                for(int band=0;band<Bands;band++)
                    cepstrum[c]+=logBands[band]*Cosines[c][band]/Bands;
            frames.Add(cepstrum);
        }
        if(frames.Count<5 || voiceFrames<.18*frames.Count)return null;
        // Reduce persistent mic coloration without erasing a sustained vowel.
        for(int c=0;c<Coefficients;c++){
            double mean=0;
            foreach(var frame in frames)mean+=frame[c];
            double correction=mean/frames.Count*(c<2?.32:.14);
            foreach(var frame in frames)frame[c]-=correction;
        }
        return frames.ToArray();
    }

    static int[] MakeEdges(){
        double low=2595*Math.Log10(1+110/700.0),high=2595*Math.Log10(1+5400/700.0);
        var edges=new int[Bands+2];
        for(int i=0;i<edges.Length;i++){
            double frequency=700*(Math.Pow(10,(low+(high-low)*i/(Bands+1))/2595)-1);
            edges[i]=(int)Math.Round(frequency*FftSize/Rate);
            if(i>0)edges[i]=Math.Max(edges[i],edges[i-1]+1);
        }
        return edges;
    }

    static void Transform(double[] real,double[] imag){
        for(int i=1,j=0;i<FftSize;i++){
            int bit=FftSize>>1;
            for(; (j&bit)!=0;bit>>=1)j^=bit;
            j^=bit;
            if(i<j){double swap=real[i];real[i]=real[j];real[j]=swap;}
        }
        for(int width=2;width<=FftSize;width*=2){
            double stepReal=Math.Cos(-2*Math.PI/width),stepImag=Math.Sin(-2*Math.PI/width);
            for(int start=0;start<FftSize;start+=width){
                double wr=1,wi=0;
                for(int i=start;i<start+width/2;i++){
                    int j=i+width/2;
                    double xr=wr*real[j]-wi*imag[j],xi=wr*imag[j]+wi*real[j];
                    real[j]=real[i]-xr;imag[j]=imag[i]-xi;
                    real[i]+=xr;imag[i]+=xi;
                    double next=wr*stepReal-wi*stepImag;
                    wi=wr*stepImag+wi*stepReal;wr=next;
                }
            }
        }
    }

    static double Distance(double[][] attempt,double[][] reference){
        var previous=new double[reference.Length+1];
        var current=new double[reference.Length+1];
        for(int j=1;j<previous.Length;j++)previous[j]=double.PositiveInfinity;
        for(int i=1;i<=attempt.Length;i++){
            current[0]=double.PositiveInfinity;
            for(int j=1;j<=reference.Length;j++){
                double local=0;
                for(int c=0;c<Coefficients;c++){
                    double delta=attempt[i-1][c]-reference[j-1][c];
                    local+=delta*delta;
                }
                // Weight a diagonal step twice to normalize by total path length.
                current[j]=Math.Min(previous[j-1]+2*local,Math.Min(previous[j],current[j-1])+local);
            }
            var swap=previous;previous=current;current=swap;
        }
        return previous[reference.Length]/(attempt.Length+reference.Length);
    }
}
