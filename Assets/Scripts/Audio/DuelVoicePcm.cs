using System;
using System.IO;
using System.Text;

public static class DuelVoicePcm
{
    public const int Rate=16000;
    public const int Seconds=12;
    public const int MinimumFrames=1600;

    // The first-party game transports use 16 kHz, signed 16-bit mono WAV.
    public static byte[] Encode(float[] captured,int channels,int frequency,int frames)
    {
        if(captured==null || channels<1 || frequency<8000 || frequency>192000 || frames<=0)return null;
        frames=Math.Min(Math.Min(frames,captured.Length/channels),frequency*Seconds);
        int outputCount=(int)((long)frames*Rate/frequency);
        if(outputCount<MinimumFrames)return null;
        int selectedChannel=0;
        double loudest=-1;
        for(int channel=0;channel<channels;channel++){
            double energy=0;
            for(int i=0;i<frames;i+=4){
                double sample=Clean(captured[i*channels+channel]);
                energy+=sample*sample;
            }
            if(energy>loudest){loudest=energy;selectedChannel=channel;}
        }
        // Use a real mic channel. Summing both can cancel speech on devices with inverted channels.
        using var stream=new MemoryStream(44+outputCount*2);
        using var writer=new BinaryWriter(stream);
        void Tag(string text)=>writer.Write(Encoding.ASCII.GetBytes(text));
        Tag("RIFF");writer.Write(36+outputCount*2);Tag("WAVEfmt ");writer.Write(16);
        writer.Write((short)1);writer.Write((short)1);writer.Write(Rate);writer.Write(Rate*2);
        writer.Write((short)2);writer.Write((short)16);Tag("data");writer.Write(outputCount*2);
        double ratio=(double)frequency/Rate;
        for(int i=0;i<outputCount;i++){
            double source=i*ratio;
            int left=(int)source;
            double value;
            if(ratio>1){
                double end=(i+1)*ratio, sum=0;
                for(int j=left;j<frames && j<end;j++){
                    double weight=Math.Min(end,j+1)-Math.Max(source,j);
                    sum+=Clean(captured[j*channels+selectedChannel])*weight;
                }
                value=sum/ratio;
            }else{
                double a=Clean(captured[left*channels+selectedChannel]);
                double b=Clean(captured[Math.Min(left+1,frames-1)*channels+selectedChannel]);
                value=a+(b-a)*(source-left);
            }
            writer.Write((short)(Math.Clamp(value,-1,1)*32767));
        }
        return stream.ToArray();
    }

    // Inspect the canonical WAV produced by Encode. Energy is a capture check,
    // never evidence that the requested word was spoken.
    public static string Prepare(byte[] wav){
        int n=(wav.Length-44)/2;
        double mean=0,peak=0;
        int clipped=0;
        for(int i=0;i<n;i++){
            double v=BitConverter.ToInt16(wav,44+i*2)/32768.0;
            mean+=v;
            if(Math.Abs(v)>.995)clipped++;
        }
        mean/=n;
        int active=0;
        for(int start=0;start<n;start+=320){
            double energy=0;
            int end=Math.Min(start+320,n);
            for(int i=start;i<end;i++){
                double v=BitConverter.ToInt16(wav,44+i*2)/32768.0-mean;
                peak=Math.Max(peak,Math.Abs(v));energy+=v*v;
            }
            if(energy>0.0018*0.0018*(end-start)){
                active+=end-start;
            }
        }
        if(active<1280)return "No clear speech. Check your mic and say the word once.";
        if(clipped>active*.025)return "Sound distorted. Move a little farther from the mic.";
        double gain=Math.Min(14,.85/peak);
        for(int i=0;i<n;i++){
            int offset=44+2*i;
            double v=BitConverter.ToInt16(wav,offset)/32768.0-mean;
            short sample=(short)(32767*v*gain);
            wav[offset]=(byte)sample;wav[offset+1]=(byte)(sample>>8);
        }
        return null;
    }

    static float Clean(float value)=>float.IsNaN(value) || float.IsInfinity(value)?0:value;
}

