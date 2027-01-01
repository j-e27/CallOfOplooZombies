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

    const float DrinkDuration=NightWatch.DrinkSeconds;
    internal bool Drinking=>drinkTime>0;
    Transform bottle;
    GloveRig bottleHand;
    Material label;
    NightWatch drinkOwner;
    float drinkTime;
    int lastPerks,drinkPoints;
    // Juggernog, Quick Revive, meal, Tombstone, then Brands in machine order.
    static readonly string[] DrinkColours={"BC2823","2188B8","53A448","764DA1","E67814","477146","C29326","465770"};

    void BuildDrink(Material glass,Material paper,Material dark)
    {
        bottle=Group(viewFrame,"Perk bottle",Vector3.zero);
        bottle.localScale=Vector3.one*ViewScale;
        glass.SetFloat("_Smoothness",.82f);
        var shell=new HouseMesh();
        void Ring(float a,float b,float r,float end)=>shell.Tube(Vector3.up*a,Vector3.up*b,r,end,48);
        Ring(-.077f,-.07f,.028f,.034f);
        Ring(-.07f,.055f,.034f,.034f);
        Ring(.055f,.069f,.034f,.030f);
        Ring(.069f,.09f,.030f,.017f);
        Ring(.09f,.154f,.017f,.012f);
        Ring(.154f,.156f,.012f,.015f);
        Ring(.156f,.161f,.015f,.015f);
        Ring(.161f,.163f,.015f,.013f);
        shell.Attach(bottle,"Glass",glass,false);
        var baseMesh=new HouseMesh();
        baseMesh.Tube(Vector3.down*.075f,Vector3.down*.0775f,.028f,.028f,24);
        baseMesh.Tube(Vector3.up*.163f,Vector3.up*.1635f,.010f,.010f,24);
        baseMesh.Attach(bottle,"Punt and mouth",dark,false);

        label=new Material(paper);
        var wrap=new HouseMesh();
        wrap.Tube(Vector3.down*.047f,Vector3.up*.052f,.0345f,.0345f,24);
        wrap.Tube(Vector3.up*.098f,Vector3.up*.137f,.017f,.014f,24);
        wrap.Attach(bottle,"Perk label",label,false);
        var ink=new HouseMesh();
        foreach(float y in new[]{-.044f,.046f,.101f,.131f})
            ink.Tube(Vector3.up*y,Vector3.up*(y+.003f),y>.09f?.0172f:.035f,y>.09f?.0172f:.035f,24);
        ink.Box(new(0,.117f,-.016f),new(.016f,.005f,.001f));
        ink.Box(new(0,.117f,-.016f),new(.005f,.016f,.001f));
        ink.Attach(bottle,"Cream pinstripes",paper,false);
        var grip=Group(bottle,"Bottle grip",Vector3.down*.023f);
        grip.localRotation=Quaternion.Euler(0,84,0);
        bottleHand=new GloveRig(grip,false);
        var fingers=new HandPose();
        fingers.Set(HandPose.For("frag")[1]);
        bottleHand.Pose(fingers);
        StopDrink();
    }

    void StopDrink()
    {
        drinkTime=0;
        bottle.gameObject.SetActive(false);
    }

    // Use the same ownership changes for hosts and guests. Restoring equipment
    // after a death costs no points and should not replay a purchase.
    void CheckDrink(NightWatch state,bool watching)
    {
        int mask=(state.MaxHealth>NightWatch.PlayerHealth?1:0)|(state.Ward?2:0)|
            (state.MealPerk?4:0)|(state.Tombstone?8:0);
        for(int i=0;i<NightWatch.Brands.Length;i++) if(state.Has(i)) mask|=16<<i;
        int added=mask & ~lastPerks;
        bool bought=state==drinkOwner && !watching && !state.Versus && added!=0 &&
            (state.Points<drinkPoints || state.UnlimitedMoney);
        drinkOwner=watching?null:state;
        lastPerks=mask;
        drinkPoints=state.Points;
        if(!bought) return;
        int index=0;
        while(index<DrinkColours.Length-1 && (added & (1<<index))==0) index++;
        ColorUtility.TryParseHtmlString("#"+DrinkColours[index],out var colour);
        label.color=colour;
        drinkTime=DrinkDuration;
        if(bank!=null){Flat("drink",.55f);Flat("mus_perk",.42f);}
    }

    float PoseDrink(float t)
    {
        float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        float lift=Ease(.08f,.34f)*(1-Ease(.78f,.98f));
        float sip=Ease(.31f,.52f)*(1-Ease(.67f,.83f));
        float swallow=Mathf.Sin(t*54)*sip;
        var at=Vector3.Lerp(new(-.24f,-.46f,.29f),new(-.145f,-.075f,.365f),lift);
        at=Vector3.Lerp(at,new(-.048f,-.065f+.004f*swallow,.273f),sip);
        var turn=Quaternion.Euler(-12-91*sip+2*swallow,-12*sip,-14+6*lift);
        bottle.gameObject.SetActive(lift>0);
        bottle.SetLocalPositionAndRotation(at*ViewScale,turn);
        bottleHand.Reach(viewFrame.TransformPoint(LeftElbow*ViewScale));
        return Ease(0,.16f)*(1-Ease(.86f,1));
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
        turn=Quaternion.Slerp(turn,Quaternion.Euler(6,83,-4),fling);
        nade.SetLocalPositionAndRotation(at*ViewScale,turn);
        for(int i=0;i<3;i++) nadeParts[i].gameObject.SetActive(nadeHeld && (i<2 || nadeUp<1));
        // The ring is pulled off to the side while the hand comes up.
        nadeParts[2].localPosition=Vector3.left*(.07f*Mathf.InverseLerp(.6f,1,nadeUp));
        nadePose.Set(HandPose.For("frag")[1]);
        nadePose.Open(.58f*fling);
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
