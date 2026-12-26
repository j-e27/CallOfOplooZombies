using UnityEngine;

// The Pack-a-Punch at work: it takes the gun out of your hands, shakes and hammers, and holds up the result.
public sealed partial class WatchView
{
    // The light of an upgraded gun, on its muzzle flash and its trails.
    internal static readonly Color PackTint=new(.42f,.46f,1f,1f);
    // Seconds into the work: the gun is swallowed, three blows fall, and it comes out again.
    const float Swallowed=.75f,Emerges=3.2f,SoundPitch=.8f;
    static readonly float[] Blows={Swallowed+.35f/SoundPitch,Swallowed+.72f/SoundPitch,Swallowed+1.09f/SoundPitch};
    Transform gantry,pressed,pressedMod;
    Light pressLamp;
    NightWatch.Gear pressedGun;
    bool pressedPacked;
    NightWatch.Mod pressedFitting;
    float pressDone;       // how far the work was in the previous frame
    float pressHeat;       // how hard the machine glows, 0 to 1
    float stowed;          // how far empty hands are out of view, 0 to 1

    void BuildPress()
    {
        // The hull stays put while the machine shakes.
        var site=NightWatch.Sites[(int)NightWatch.Site.Pack];
        var hull=Group(root,"Pack-a-Punch hull",site);
        hull.rotation=NightWatch.PackRotation;
        foreach(var (centre,size) in NightWatch.PressHull)
        {
            var box=hull.gameObject.AddComponent<BoxCollider>();
            box.center=centre;box.size=size;
        }
        pressLamp=new GameObject("Pack-a-Punch light").AddComponent<Light>();
        pressLamp.transform.SetParent(hull,false);
        pressLamp.transform.localPosition=new(0,.08f,-.55f);
        pressLamp.type=LightType.Point;
        pressLamp.range=2.6f;
        pressLamp.shadows=LightShadows.None;
        pressLamp.intensity=0;
        pressed=Group(hull,"Gun in the machine",Vector3.zero);
        pressed.gameObject.SetActive(false);
    }

    void ShowPressed(NightWatch.Gear gun,bool packed,NightWatch.Mod mod)
    {
        if(pressedGun==gun && pressedPacked==packed && pressedFitting==mod) return;
        for(int i=pressed.childCount-1;i>=0;i--) Object.Destroy(pressed.GetChild(i).gameObject);
        pressedGun=gun;pressedPacked=packed;pressedFitting=mod;
        if(gun==null) return;
        int index=System.Array.IndexOf(NightWatch.Catalogue,gun);
        var mesh=guns[index];
        var model=mesh.Build(pressed,"Gun");
        model.localPosition=-mesh.bounds.center;
        mesh.Dress(model,packed,gun.Wonder);
        if(mod==NightWatch.Mod.None) return;
        var fitting=BuildFitting(model,mod);
        fitting.gameObject.SetActive(Attach(fitting,model,mesh,index,mod));
    }

    void DrawPress(NightWatch state)
    {
        var owner=state.PressOwner;
        var gun=owner.InPress;
        float done=gun==null?0:NightWatch.PackWork+NightWatch.PackWait-owner.PressTime;
        bool works=gun!=null && done<NightWatch.PackWork;
        pressHeat=Mathf.MoveTowards(pressHeat,works && done>Swallowed?1:gun!=null?.45f:0,Time.deltaTime*2.5f);
        pressed.gameObject.SetActive(gun!=null && (done<Swallowed || done>Emerges));
        float shake=0;
        if(gun!=null)
        {
            bool after=done>Emerges;
            ShowPressed(gun,after || owner.PressWas,after?owner.PressAfter:owner.PressBefore);
            // Long guns are drawn a little smaller, so that they fit between the cheeks.
            var size=guns[System.Array.IndexOf(NightWatch.Catalogue,gun)].bounds.size;
            pressed.localScale=Vector3.one*Mathf.Min(1.15f,1.18f/size.z);
            var side=Quaternion.Euler(0,90,0);
            if(!after)
            {
                // Out of the hands, over the rollers and through the leather strips.
                float t=Mathf.Clamp01(done/Swallowed);
                float lay=Mathf.SmoothStep(0,1,t/.45f),slide=Mathf.SmoothStep(0,1,(t-.4f)/.6f);
                pressed.localPosition=Vector3.Lerp(new(.15f,.06f,-1.05f),new(0,-.13f,-.42f),lay)+Vector3.forward*(.67f*slide);
                pressed.localRotation=Quaternion.Slerp(Quaternion.identity,side,lay);
            }
            else
            {
                float t=Mathf.SmoothStep(0,1,(done-Emerges)/(NightWatch.PackWork-Emerges));
                // It sinks back slowly while nobody takes it.
                float left=Mathf.Clamp01(owner.PressTime/NightWatch.PackWait);
                float depth=Mathf.Lerp(.25f,Mathf.Lerp(-.06f,-.34f,left),t);
                pressed.localPosition=new(0,-.05f+.018f*Mathf.Sin(done*2.6f)*t,depth);
                pressed.localRotation=side*Quaternion.Euler(0,5*Mathf.Sin(done*1.7f)*t,0);
            }
            bool runs=pressDone>0 && done>pressDone;
            var bay=pressed.parent.TransformPoint(new(0,-.05f,-.30f));
            var front=pressed.parent.rotation*Vector3.back;
            if(runs && pressDone<Swallowed && done>=Swallowed && bank!=null) Near("pack",bay,.9f,SoundPitch);
            foreach(float blow in Blows)
            {
                if(works && done>=blow) shake=Mathf.Max(shake,Mathf.Exp(-(done-blow)*9));
                if(runs && pressDone<blow && done>=blow) fx?.BoltFlash(bay,front,PackTint);
            }
            if(runs && pressDone<NightWatch.PackWork && done>=NightWatch.PackWork) fx?.BoltFlash(bay,front,PackTint);
            if(works && done>Swallowed) shake=Mathf.Max(shake,.22f);
        }
        else ShowPressed(null,false,NightWatch.Mod.None);
        pressDone=done;
        // Fast and small: the legs stay on the floor.
        float now=Time.time;
        gantry.localPosition=NightWatch.Sites[(int)NightWatch.Site.Pack]+
            gantry.rotation*new Vector3(Mathf.Sin(now*71),0,Mathf.Sin(now*57))*(.007f*shake);
        gantry.localRotation=NightWatch.PackRotation*Quaternion.Euler(0,0,.35f*shake*Mathf.Sin(now*63));
        pressLamp.color=PackTint;
        pressLamp.intensity=(1.1f+.5f*Mathf.Sin(now*23)*(works?1:.1f))*pressHeat+2*shake;
    }

    // Empty hands drop out of view, and come back up with the gun.
    float Stow(NightWatch state,float dt)
    {
        stowed=Mathf.MoveTowards(stowed,state.HandsEmpty?1:0,dt/.22f);
        return Mathf.SmoothStep(0,1,stowed);
    }
}
