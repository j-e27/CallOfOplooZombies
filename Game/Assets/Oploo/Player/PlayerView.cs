using UnityEngine;

// The first-person arms. GunAction works out where both hands are in weapon space, and the
// elbows hang from the camera, so the sleeves follow every lean of the weapon.
public sealed partial class WatchView
{
    // Elbows seen from the camera, in metres.
    static readonly Vector3 RightElbow=new(.27f,-.36f,.10f),LeftElbow=new(-.30f,-.40f,.16f);
    const float ViewScale=.36f*GunScale;   // metres of weapon space to metres of world
    Transform armsRoot,viewFrame;

    // The weapon keeps the size and shape of a 60 degree view at every field of view. A wider
    // camera would otherwise show the parts of it that reach behind the near plane.
    internal const float StandardFov=60;
    internal void FitView(float fov,float standard)
    {
        float fit=Mathf.Tan(fov*Mathf.Deg2Rad*.5f)/Mathf.Tan(standard*Mathf.Deg2Rad*.5f);
        viewFrame.localScale=new(fit,fit,1);
    }
    GloveRig rightGlove,leftGlove;

    void BuildViewmodel()
    {
        if(armsRoot!=null) return;
        armsRoot=Group(blaster,"Hands rig",GunOffset);
        armsRoot.localScale=Vector3.one*GunScale;
        rightGlove=new GloveRig(armsRoot,true);
        leftGlove=new GloveRig(armsRoot,false);
        BuildKnife();
        BuildNade();
    }

    void PoseHands(GunAction action)
    {
        rightGlove.Pose(action.right);
        leftGlove.Pose(action.left);
        rightGlove.Reach(viewFrame.TransformPoint(RightElbow*ViewScale));
        leftGlove.Reach(viewFrame.TransformPoint(LeftElbow*ViewScale));
    }

    // Melee: the left hand drives a combat knife across the view while the weapon dips.
    GloveRig knifeGlove;
    void BuildKnife()
    {
        slash.localScale=Vector3.one*ViewScale;
        var knife=GunMesh.Get("kit").Part(slash,"Knife");
        knifeGlove=new GloveRig(slash,false);
        // The fist that holds an upright foregrip fits the handle.
        var grip=new HandPose();
        grip.Set(HandPose.For("msmc")[1]);
        var pole=GunMesh.Get("msmc").At("fore");
        knife.localPosition=Vector3.zero;
        grip.at-=pole;
        knifeGlove.Pose(grip);
    }

    // Hand grenade: the left hand holds it up while the fuse burns and swings through with the throw.
    Transform nade;
    GloveRig nadeGlove;
    readonly Transform[] nadeParts=new Transform[3];
    readonly HandPose nadePose=new();
    float nadeUp,nadeThrown=1;
    bool nadeHeld;
    void BuildNade()
    {
        nade=Group(viewFrame,"Grenade in hand",Vector3.zero);
        nade.localScale=Vector3.one*ViewScale;
        var model=GunMesh.Get("frag");
        string[] names={"body","lever","ring"};
        for(int i=0;i<3;i++) nadeParts[i]=model.Part(nade,names[i]);
        nadeGlove=new GloveRig(nade,false);
        nade.gameObject.SetActive(false);
    }

    void DropNade()
    {
        nadeUp=0;nadeThrown=1;nadeHeld=false;
        nade.gameObject.SetActive(false);
    }

    // Returns how far the weapon is out of the way, from 0 to 1.
    float PoseNade(NightWatch state,bool scoped,float dt)
    {
        if(state.Cooking && !nadeHeld) nadeUp=0;
        // Only a grenade that left the hand is a throw. It can also go off in it.
        if(nadeHeld && !state.Cooking) nadeThrown=state.frag.active?0:1;
        nadeHeld=state.Cooking;
        if(nadeHeld) nadeThrown=0;
        else nadeThrown=Mathf.Min(1,nadeThrown+dt/.34f);
        bool shown=(nadeHeld || nadeThrown<1) && !state.Down && !scoped;
        nade.gameObject.SetActive(shown);
        if(!shown) return 0;
        nadeUp=Mathf.Min(1,nadeUp+dt/(nadeHeld?.2f:.08f));

        float raise=Mathf.SmoothStep(0,1,nadeUp);
        float fling=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.38f,nadeThrown));
        float leave=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.42f,1,nadeThrown));
        var at=Vector3.Lerp(new(-.30f,-.46f,.20f),new(-.115f,-.075f,.31f),raise);
        at=Vector3.Lerp(at,new(-.03f,-.02f,.54f),fling);
        at=Vector3.Lerp(at,new(-.06f,-.56f,.36f),leave);
        var turn=Quaternion.Slerp(Quaternion.Euler(30,60,20),Quaternion.Euler(-10,84,-8),raise);
        turn=Quaternion.Slerp(turn,Quaternion.Euler(24,66,-20),fling);
        nade.SetLocalPositionAndRotation(at*ViewScale,turn);
        for(int i=0;i<3;i++) nadeParts[i].gameObject.SetActive(nadeHeld && (i<2 || nadeUp<1));
        // The ring is pulled off to the side while the hand comes up.
        nadeParts[2].localPosition=Vector3.left*(.07f*Mathf.InverseLerp(.6f,1,nadeUp));
        nadePose.Set(HandPose.For("frag")[1]);
        nadePose.Open(.8f*fling);
        nadeGlove.Pose(nadePose);
        nadeGlove.Reach(viewFrame.TransformPoint(new Vector3(-.30f,-.44f,.14f)*ViewScale));
        return raise*(1-leave);
    }

    void PoseKnife(float t)
    {
        // Draw back, stab forward and across, withdraw.
        float raise=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.16f,t));
        float stab=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.14f,.34f,t));
        float leave=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.52f,1,t));
        var at=Vector3.Lerp(new(-.34f,-.46f,.22f),new(-.23f,-.16f,.34f),raise);
        at=Vector3.Lerp(at,new(.05f,-.10f,.60f),stab);
        float follow=Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.30f,.72f,t));
        at+=new Vector3(.10f,-.04f,-.065f)*follow;
        at=Vector3.Lerp(at,new(.02f,-.52f,.34f),leave);
        var turn=Quaternion.Slerp(Quaternion.Euler(20,10,40),Quaternion.Euler(74,-14,-38),stab);
        turn=Quaternion.Slerp(turn*Quaternion.Euler(0,18f*follow,-22f*follow),Quaternion.Euler(50,-20,-70),leave);
        slash.SetLocalPositionAndRotation(at*ViewScale,turn);
        knifeGlove.Reach(viewFrame.TransformPoint(new Vector3(-.34f,-.44f,.14f)*ViewScale));
    }
}
