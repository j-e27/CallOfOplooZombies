using UnityEngine;

// A joint of a body, worked out without asking the engine. One pose reads and turns its joints some two
// hundred times, and through Transform every one of those walks the whole chain. Save writes the result once.
internal sealed class Joint
{
    readonly Joint up;
    readonly System.Collections.Generic.List<Joint> below=new();
    Vector3 place,at;
    Quaternion turn=Quaternion.identity,facing=Quaternion.identity;
    // For the body itself: how large it is. The joints follow.
    internal float size=1;
    // Whether at and facing still hold. If they do, they hold for everything above as well.
    bool known;

    internal Joint(Joint up)
    {
        this.up=up;
        up?.below.Add(this);
    }

    void Forget()
    {
        if(!known) return;
        known=false;
        foreach(var joint in below) joint.Forget();
    }
    void Find()
    {
        if(known) return;
        known=true;
        if(up==null){at=place;facing=turn;return;}
        up.Find();
        size=up.size;
        facing=up.facing*turn;
        at=up.at+up.facing*(place*size);
    }
    static Quaternion Back(Quaternion q)=>new(-q.x,-q.y,-q.z,q.w);

    internal Vector3 localPosition{get=>place;set{place=value;Forget();}}
    internal Quaternion localRotation{get=>turn;set{turn=value;Forget();}}
    internal Vector3 position{get{Find();return at;}}
    internal Quaternion rotation
    {
        get{Find();return facing;}
        set
        {
            if(up==null) turn=value;
            else{up.Find();turn=Back(up.facing)*value;}
            Forget();
        }
    }
    internal Vector3 right=>rotation*Vector3.right;
    internal Vector3 forward=>rotation*Vector3.forward;
    internal Vector3 TransformPoint(Vector3 p){Find();return at+facing*(p*size);}
    internal Vector3 TransformPoint(float x,float y,float z)=>TransformPoint(new Vector3(x,y,z));
    internal void Stand(Vector3 position,Quaternion rotation,float scale)
    {
        place=position;turn=rotation;size=scale;
        Forget();
    }
}
