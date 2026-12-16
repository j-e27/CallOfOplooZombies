using UnityEngine;

// A breadth-first field shared by every walker. Only rebuild when the target changes cells.
public sealed class HousePaths
{
    const int Width=278, Height=173, Count=Width*Height;
    const float Step=.4f;
    static readonly Vector3 Origin=new(-65,.08f,-81);
    readonly bool[] open=new bool[Count];
    readonly int[] next=new int[Count], queue=new int[Count];
    readonly int[] offsets={1,-1,Width,-Width};
    int target=-1;
    bool mill;
    public void SetMill(bool enabled)
    {
        if(enabled==mill) return;
        mill=enabled;
        target=-1;
    }
    static bool Beyond(Vector3 p)=>p.z< -37.4f;
    bool Available(int i)=>open[i] && (mill || !Beyond(Centre(i)));
    public static bool InBounds(Vector3 p)
    {
        if(Mathf.Abs(p.z+37.4f)<.4f) return p.x>-.65f && p.x<2.65f;
        return Beyond(p)?p.x> -63.6f && p.x<5.6f && p.z> -79.6f:
            p.x> -3.6f && p.x<45.6f && p.z< -13;
    }

    public HousePaths()
    {
        Physics.SyncTransforms();
        for(int i=Width;i<Count-Width;i++)
        {
            if(i%Width==0 || i%Width==Width-1) continue;
            var p=Centre(i);
            open[i]=InBounds(p) && !Physics.CheckCapsule(p+Vector3.up*.39f,p+Vector3.up*1.39f,.31f,1);
        }
    }

    static Vector3 Centre(int cell)=>Origin+new Vector3(cell%Width*Step,0,cell/Width*Step);
    int Closest(Vector3 p)
    {
        int x=Mathf.Clamp(Mathf.RoundToInt((p.x-Origin.x)/Step),1,Width-2);
        int z=Mathf.Clamp(Mathf.RoundToInt((p.z-Origin.z)/Step),1,Height-2);
        int index=x+Width*z;
        if(Available(index)) return index;
        float best=float.MaxValue;
        int choice=-1;
        for(int j=Mathf.Max(1,z-3);j<=Mathf.Min(Height-2,z+3);j++)
        for(int i=Mathf.Max(1,x-3);i<=Mathf.Min(Width-2,x+3);i++)
        {
            int k=j*Width+i;
            float d=(Centre(k)-p).sqrMagnitude;
            if(Available(k) && d<best){best=d;choice=k;}
        }
        return choice;
    }

    // The upper gallery shares its XZ footprint with the ground. Route ground
    // traffic to the stair foot before following the actual incline in 3D.
    static readonly Vector3 Foot=NightWatch.MillPoint(-10.83f,.08f,0);
    static readonly Vector3 Top=NightWatch.MillPoint(-4.9f,5.91f,0);
    static readonly Vector3 Landing=NightWatch.MillPoint(-4.15f,5.91f,0);
    public void Track(Vector3 p)
    {
        if(p.y>.3f) p=Foot;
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
            if(!Available(cell) || next[cell]>=0) continue;
            next[cell]=queue[head];
            queue[end++]=cell;
        }
    }

    public bool Connected(Vector3 p)
    {
        int k=Closest(p);
        return target>=0 && k>=0 && next[k]>=0 && (Centre(k)-p).sqrMagnitude<.24f;
    }

    public Vector3 Aim(Vector3 from,Vector3 player)
    {
        if(from.y>.09f || (player.y>.3f && (from-Foot).sqrMagnitude<.045f))
        {
            if(player.y<=.3f)
            {
                if(from.y>5.85f && (from-Top).sqrMagnitude>.02f) return Top;
                return Foot;
            }
            if(player.y<5.8f)
            {
                if(from.y>5.85f && (from-Top).sqrMagnitude>.02f) return Top;
                return Vector3.Lerp(Foot,Top,Mathf.InverseLerp(Foot.y,Top.y,player.y));
            }
            if(from.y<5.85f) return Top;
            if((from-Landing).sqrMagnitude>.04f && (from-Top).sqrMagnitude<.52f) return Landing;
            return player;
        }
        Vector3 flat=player.y>.3f?Foot:new Vector3(player.x,.08f,player.z);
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
        if(!InBounds(b)) return false;
        if(Beyond(a)!=Beyond(b))
        {
            float x=a.x+d.x*(-37.4f-a.z)/d.z;
            if(x<-.65f || x>2.65f) return false;
        }
        return d.sqrMagnitude<.001f || !Physics.CapsuleCast(a+Vector3.up*.39f,a+Vector3.up*1.39f,.3f,d.normalized,d.magnitude,1);
    }
}
