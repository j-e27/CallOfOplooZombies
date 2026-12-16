using UnityEngine;

// A breadth-first field shared by every walker. Only rebuild when the target changes cells.
public sealed class HousePaths
{
    const int Width=133, Height=67, Count=Width*Height;
    const float Step=.4f;
    static readonly Vector3 Origin=new(-5,.08f,-38);
    readonly bool[] open=new bool[Count];
    readonly int[] next=new int[Count], queue=new int[Count];
    readonly int[] offsets={1,-1,Width,-Width};
    int target=-1;

    public HousePaths()
    {
        Physics.SyncTransforms();
        for(int i=Width;i<Count-Width;i++)
        {
            if(i%Width==0 || i%Width==Width-1) continue;
            var p=Centre(i);
            open[i]=!Physics.CheckCapsule(p+Vector3.up*.39f,p+Vector3.up*1.39f,.31f,1);
        }
    }

    static Vector3 Centre(int cell)=>Origin+new Vector3(cell%Width*Step,0,cell/Width*Step);
    int Closest(Vector3 p)
    {
        int x=Mathf.Clamp(Mathf.RoundToInt((p.x-Origin.x)/Step),1,Width-2);
        int z=Mathf.Clamp(Mathf.RoundToInt((p.z-Origin.z)/Step),1,Height-2);
        int index=x+Width*z;
        if(open[index]) return index;
        float best=float.MaxValue;
        int choice=-1;
        for(int j=Mathf.Max(1,z-3);j<=Mathf.Min(Height-2,z+3);j++)
        for(int i=Mathf.Max(1,x-3);i<=Mathf.Min(Width-2,x+3);i++)
        {
            int k=j*Width+i;
            float d=(Centre(k)-p).sqrMagnitude;
            if(open[k] && d<best){best=d;choice=k;}
        }
        return choice;
    }

    public void Track(Vector3 p)
    {
        int goal=Closest(p);
        if(goal<0 || goal==target) return;
        target=goal;
        System.Array.Fill(next,-1);
        next[goal]=goal;
        queue[0]=goal;
        int end=1;
        for(int head=0;head<end;head++)
        foreach(int delta in offsets)
        {
            int cell=queue[head]+delta;
            if(!open[cell] || next[cell]>=0) continue;
            next[cell]=queue[head];
            queue[end++]=cell;
        }
    }

    public bool Connected(Vector3 p)
    {
        int k=Closest(p);
        return target>=0 && k>=0 && next[k]>=0;
    }

    public Vector3 Aim(Vector3 from,Vector3 player)
    {
        Vector3 flat=new(player.x,.08f,player.z);
        int k=Closest(from);
        if(k<0 || next[k]<0) return from;
        if(k==target || Clear(from,flat)) return flat;
        int goal=next[k];
        for(int i=0;i<5 && goal!=target;i++)
        {
            int ahead=next[goal];
            if(!Clear(from,Centre(ahead))) break;
            goal=ahead;
        }
        return Centre(goal);
    }

    public static bool Clear(Vector3 a,Vector3 b)
    {
        var d=b-a;
        return d.sqrMagnitude<.001f || !Physics.CapsuleCast(a+Vector3.up*.39f,a+Vector3.up*1.39f,.3f,d.normalized,d.magnitude,1);
    }
}
