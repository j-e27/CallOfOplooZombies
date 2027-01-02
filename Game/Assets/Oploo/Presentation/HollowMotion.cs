using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Motion capture clips. Positions are in leg lengths, rotations are local to the parent joint.
internal sealed class HollowMotion
{
    // The order of KINDS in build_motion.py. Swipes are made with the right hand, mirrored with the left.
    internal enum Kind { Walk,Jog,Sprint,Fall,Idle,Swipe,Grab,Lunge,Hit,Reload }
    const int Kinds=10;
    // The first falls go over backwards, the others forwards.
    internal const int Backwards=3;
    const int Tracks=20,Stride=9+Tracks*4;
    static readonly int[] joint=new int[Tracks];
    // The same track on the other side of the body, for playing a clip mirrored.
    static readonly int[] mirror=new int[Tracks];

    internal readonly Kind kind;
    internal readonly float length; // metres per leg length for a gait, seconds for the rest
    readonly int frames;
    readonly float[] data;

    static List<HollowMotion>[] library;
    internal static List<HollowMotion> Of(Kind kind)
    {
        if(library==null) Load();
        return library[(int)kind];
    }
    static void Load()
    {
        using var file=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Hollow/motion").bytes));
        if(new string(file.ReadChars(4))!="OPM1" || file.ReadInt32()!=Tracks) throw new InvalidDataException("motion");
        int clips=file.ReadInt32();
        for(int i=0;i<Tracks;i++) joint[i]=file.ReadInt32();
        for(int i=0;i<Tracks;i++)
        {
            int j=joint[i];
            int other=j<HollowMesh.Collar?j:j<HollowMesh.Collar+HollowMesh.Side?j+HollowMesh.Side:j-HollowMesh.Side;
            mirror[i]=System.Array.IndexOf(joint,other);
        }
        library=new List<HollowMotion>[Kinds];
        for(int i=0;i<library.Length;i++) library[i]=new List<HollowMotion>();
        for(int i=0;i<clips;i++)
        {
            var clip=new HollowMotion(file);
            library[(int)clip.kind].Add(clip);
        }
    }
    HollowMotion(BinaryReader file)
    {
        kind=(Kind)file.ReadInt32();
        length=file.ReadSingle();
        frames=file.ReadInt32();
        data=new float[frames*Stride];
        for(int i=0;i<data.Length;i++) data[i]=file.ReadSingle();
    }

    bool Loops=>kind<=Kind.Sprint || kind==Kind.Idle;
    // time runs 0..1. A gait and a standing body go round, the rest stops at its last frame.
    internal void Sample(float time,bool mirrored,HollowPose pose)
    {
        float f=Loops?(time-Mathf.Floor(time))*frames:Mathf.Clamp01(time)*(frames-1);
        int a=Mathf.Min((int)f,frames-1);
        int b=Loops?(a+1)%frames:Mathf.Min(a+1,frames-1);
        f-=a;
        a*=Stride;b*=Stride;
        Vector3 Point(int k)
        {
            var p=new Vector3(Mathf.Lerp(data[a+k],data[b+k],f),Mathf.Lerp(data[a+k+1],data[b+k+1],f),Mathf.Lerp(data[a+k+2],data[b+k+2],f));
            if(mirrored) p.x=-p.x;
            return p;
        }
        pose.hips=Point(0);
        pose.foot[0]=Point(mirrored?6:3);
        pose.foot[1]=Point(mirrored?3:6);
        for(int i=0;i<Tracks;i++)
        {
            int k=9+(mirrored?mirror[i]:i)*4;
            float dot=0;
            for(int c=0;c<4;c++) dot+=data[a+k+c]*data[b+k+c];
            float g=dot<0?-f:f,h=1-f;
            var q=new Quaternion(data[a+k]*h+data[b+k]*g,data[a+k+1]*h+data[b+k+1]*g,
                data[a+k+2]*h+data[b+k+2]*g,data[a+k+3]*h+data[b+k+3]*g).normalized;
            if(mirrored){q.y=-q.y;q.z=-q.z;}
            pose.turn[joint[i]]=q;
        }
    }
}

internal sealed class HollowPose
{
    internal Vector3 hips;
    internal readonly Vector3[] foot=new Vector3[2];
    internal readonly Quaternion[] turn=new Quaternion[HollowMesh.Count];
    internal HollowPose(){for(int i=0;i<turn.Length;i++) turn[i]=Quaternion.identity;}
    internal void Toward(HollowPose other,float amount)
    {
        if(amount<=0) return;
        hips=Vector3.Lerp(hips,other.hips,amount);
        for(int i=0;i<2;i++) foot[i]=Vector3.Lerp(foot[i],other.foot[i],amount);
        // Straight through instead of along the arc: no difference to see, and far quicker.
        for(int i=0;i<turn.Length;i++)
        {
            Quaternion a=turn[i],b=other.turn[i];
            float u=1-amount,v=a.x*b.x+a.y*b.y+a.z*b.z+a.w*b.w<0?-amount:amount;
            turn[i]=new Quaternion(a.x*u+b.x*v,a.y*u+b.y*v,a.z*u+b.z*v,a.w*u+b.w*v).normalized;
        }
    }
}
