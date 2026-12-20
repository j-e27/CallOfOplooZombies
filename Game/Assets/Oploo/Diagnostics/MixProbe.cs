using UnityEngine;
using System.IO;

// Attached only for the opt-in -oplooSurvivalTest -oplooAudioPass run.
public sealed class MixProbe : MonoBehaviour
{
    volatile int count;
    float[] samples;
    int rate;

    public void Begin(int seconds)
    {
        rate=AudioSettings.outputSampleRate;
        samples=new float[seconds*rate];
    }

    void OnAudioFilterRead(float[] data,int channels)
    {
        if(samples==null) return;
        int n=count;
        for(int i=0;i<data.Length && n<samples.Length;i+=channels)
        {
            float sum=0;
            for(int j=0;j<channels;j++) sum+=data[i+j];
            samples[n++]=sum/channels;
        }
        count=n;
    }

    public bool Save()
    {
        int n=count;
        using var output=new BinaryWriter(File.Create(Path.Combine(Application.temporaryCachePath,"OplooMix.wav")));
        output.Write(0x46464952);output.Write(36+n*2);output.Write(0x45564157);
        output.Write(0x20746d66);output.Write(16);output.Write((short)1);output.Write((short)1);
        output.Write(rate);output.Write(rate*2);output.Write((short)2);output.Write((short)16);
        output.Write(0x61746164);output.Write(n*2);
        float peak=0;
        for(int i=0;i<n;i++)
        {
            peak=Mathf.Max(peak,Mathf.Abs(samples[i]));
            output.Write((short)(Mathf.Clamp(samples[i],-1,1)*32767));
        }
        Debug.Log($"Mix probe folder={Application.temporaryCachePath} samples={n} rate={rate} peak={peak}");
        return n>=rate*9 && peak>.001f;
    }
}
