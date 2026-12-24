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

    void PoseKnife(float t)
    {
        // Draw back, stab forward and across, withdraw.
        float raise=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.16f,t));
        float stab=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.14f,.34f,t));
        float leave=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.52f,1,t));
        var at=Vector3.Lerp(new(-.34f,-.46f,.22f),new(-.23f,-.16f,.34f),raise);
        at=Vector3.Lerp(at,new(.05f,-.10f,.60f),stab);
        at=Vector3.Lerp(at,new(.02f,-.52f,.34f),leave);
        var turn=Quaternion.Slerp(Quaternion.Euler(20,10,40),Quaternion.Euler(74,-14,-38),stab);
        turn=Quaternion.Slerp(turn,Quaternion.Euler(50,-20,-70),leave);
        slash.SetLocalPositionAndRotation(at*ViewScale,turn);
        knifeGlove.Reach(viewFrame.TransformPoint(new Vector3(-.34f,-.44f,.14f)*ViewScale));
    }
}
