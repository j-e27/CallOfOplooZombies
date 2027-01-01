using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

// The film build has no sound card. Every sound the game starts is written down instead, and mixed later.
public static class FilmSound
{
    public static StreamWriter Log;
    public static int Frame;
    public static Transform Ear;
    static readonly Dictionary<AudioSource,float> until=new();
    public static bool Busy(AudioSource s)=>until.TryGetValue(s,out float t) && Time.time<t;
    public static void Cue(this AudioSource s,AudioClip clip,float volume)
    {
        if(clip==null) return;
        until[s]=Time.time+clip.length/Mathf.Max(.1f,s.pitch);
        if(Log==null) return;
        var ear=Ear;
        var p=ear?ear.InverseTransformPoint(s.transform.position):Vector3.zero;
        var low=s.GetComponent<AudioLowPassFilter>();
        Log.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0}\t{1}\t{2:F4}\t{3:F4}\t{4:F2}\t{5:F2}\t{6:F2}\t{7:F2}\t{8:F0}",
            Frame,clip.name,volume*s.volume,s.pitch,s.spatialBlend,p.x,p.y,p.z,low?low.cutoffFrequency:22000));
    }
}
