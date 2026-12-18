using UnityEngine;

// WS-4: first-person view-model motion and muzzle flash. Builds the flash quads +
// light, and poses the `blaster` rig each frame with critically damped springs:
// per-class recoil, breathing + bob sway, camera inertia lag, per-gun ADS
// alignment, switch lower/raise and reload dip + roll. The gloved hands live in
// PlayerView.cs (re-seated per gun via PlaceViewmodel) and are layered on top with
// DrawViewmodel. WatchView.Draw calls PoseViewModel once per frame.
public sealed partial class WatchView
{
    const float SwitchTime=.18f,FlashTime=.055f;
    // Per-gun view-model data, indexed like NightWatch.Catalogue.
    // Recoil: peak travel (blaster units) and peak muzzle rise / yaw (degrees).
    static readonly float[] RecoilTravel={.048f,.030f,.115f,.030f,.036f,.055f,.040f,.060f,.040f,.105f,.085f,.160f};
    static readonly float[] RecoilRise={3.0f,2.0f,6.0f,2.0f,1.9f,3.2f,2.4f,2.8f,2.2f,6.0f,5.5f,8.0f};
    static readonly float[] RecoilYaw={.9f,.6f,1.4f,.5f,.5f,.8f,.6f,.8f,.6f,1.3f,1.2f,1.6f};
    // Camera recoil kick per class (degrees of pitch rise, yaw drift, and how fast the
    // kick is pulled back to the sight line: pistols snap, the sniper breathes back slowly).
    static readonly float[] CamRise={2.0f,1.15f,4.4f,2.3f,1.5f,1.35f,3.3f,1.05f,1.35f,2.5f,3.4f,6.0f};
    static readonly float[] CamDrift={.9f,.55f,1.5f,1.0f,.7f,.6f,1.35f,.5f,.65f,.9f,1.2f,.9f};
    static readonly float[] CamReturn={30f,38f,19f,26f,30f,34f,22f,40f,34f,28f,20f,15f};

    Camera lens;
    Vector3 springPos,springVel,springRot,springVelRot;
    Vector3 lagRot,lagVel,lagTarget;
    Vector3 camKick,camKickVel;
    // Additive camera rotation (x = pitch up, y = yaw right, degrees); the HUD applies it
    // after the look has been set each LateUpdate so it never touches the aim vector.
    public Vector3 CameraKick=>camKick;
    float lastYaw,lastPitch;
    int poseGear=-1,poseShots;
    float switchTimer,flashTimer,flashRoll,breath;
    // Sprint carry: runBlend eases 0 (hip/aim pose) -> 1 (running carry); runInput and
    // runSprint are fed each frame from VillageWalk.Walk via SetMoving.
    float runBlend,runInput;
    bool runSprint;
    // Current weapon cone (degrees) mirrored from NightWatch each frame; the view
    // model breathing sway and the crosshair both read the same spread value.
    public float CurrentSpread {get;private set;}
    Transform flashVisual;
    Light muzzleLight;
    bool hasPose,loggedPose;
    static Mesh star;

    void BuildViewModel()
    {
        var shader=Resources.Load<Shader>("OplooGunFlash");
        if(shader!=null)
        {
            var mat=new Material(shader){name="Oploo muzzle flash"};
            mat.SetColor("_Tint",new Color(1f,.76f,.42f,1f));
            flashVisual=new GameObject("Flash quads").transform;
            flashVisual.SetParent(flash.transform,false);
            flashVisual.localScale=Vector3.one*.17f;
            flashVisual.gameObject.AddComponent<MeshFilter>().sharedMesh=StarMesh();
            var glow=flashVisual.gameObject.AddComponent<MeshRenderer>();
            glow.sharedMaterial=mat;
            glow.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            glow.receiveShadows=false;
        }
        var lamp=new GameObject("Muzzle light");
        lamp.transform.SetParent(flash.transform,false);
        lamp.transform.localPosition=new Vector3(0,0,.02f);
        muzzleLight=lamp.AddComponent<Light>();
        muzzleLight.type=LightType.Point;
        muzzleLight.color=new Color(1f,.70f,.40f);
        muzzleLight.range=5.5f;
        muzzleLight.intensity=0f;
        muzzleLight.shadows=LightShadows.None;
        muzzleLight.enabled=false;
    }

    void ResetViewModel()
    {
        springPos=springVel=springRot=springVelRot=lagRot=lagVel=lagTarget=camKick=camKickVel=Vector3.zero;
        switchTimer=flashTimer=breath=0f;
        runBlend=runInput=0f;runSprint=false;
        poseGear=-1;poseShots=0;hasPose=false;
        if(flash!=null) flash.SetActive(false);
        if(muzzleLight!=null) muzzleLight.enabled=false;
    }

    // Critically damped spring (Game Programming Gems 4): x converges on target with
    // no overshoot, v is the velocity in units/second, w is the angular frequency.
    static void Spring(ref Vector3 x,ref Vector3 v,Vector3 target,float w,float dt)
    {
        if(dt<=0f) return;
        float e=Mathf.Exp(-w*dt);
        Vector3 d=x-target;
        Vector3 t=(v+d*w)*dt;
        x=target+(d+t)*e;
        v=(v-t*w)*e;
    }

    // Called from VillageWalk.Walk every frame: movementMagnitude is |input| (0 when
    // standing) and sprint is true only while sprinting on foot in Survive/Walk.
    public void SetMoving(float movementMagnitude,bool sprint)
    {
        runInput=Mathf.Clamp01(movementMagnitude);
        runSprint=sprint;
    }

    void PoseViewModel(NightWatch state,float aim,float kick,float dip,float bob,Vector3 resting,float dt)
    {
        int selected=System.Array.IndexOf(NightWatch.Catalogue,state.Current);
        if(selected<0) selected=0;
        CurrentSpread=state.CurrentSpread;
        if(selected!=poseGear)
        {
            if(poseGear>=0) switchTimer=SwitchTime;
            poseGear=selected;
            PlaceViewmodel(selected);
        }
        // Camera already supplies the eased ADS fraction.
        float eased=aim;

        // Recoil impulse per shot (blaster units / degrees per second). The same impulse
        // drives a small camera kick (see CameraKick) that settles back to the sight line.
        if(state.Shots>poseShots)
        {
            int n=Mathf.Clamp(state.Shots-poseShots,1,4);
            float settle=CamReturn[selected],steady=1f-.35f*eased;
            for(int k=0;k<n;k++)
            {
                const float w=24f;
                float travel=RecoilTravel[selected],rise=RecoilRise[selected],yaw=RecoilYaw[selected];
                springVel+=new Vector3(0f,travel*w*1.2f,-travel*w*2.6f);
                float sign=((poseGear+poseShots+k)&1)==0?1f:-1f;
                springVelRot+=new Vector3(-rise*w*2.6f,yaw*sign*w*1.5f,yaw*sign*w*1.3f);
                camKickVel+=new Vector3(CamRise[selected]*settle*2.4f,CamDrift[selected]*sign*settle*1.7f,0f)*steady;
            }
            flashTimer=FlashTime;
            flashRoll=Random.value*90f;
        }
        poseShots=state.Shots;
        Spring(ref springPos,ref springVel,Vector3.zero,24f,dt);
        Spring(ref springRot,ref springVelRot,Vector3.zero,22f,dt);
        Spring(ref camKick,ref camKickVel,Vector3.zero,CamReturn[selected],dt);
        if(camKick.sqrMagnitude>144f){ camKick=Vector3.ClampMagnitude(camKick,12f); camKickVel=Vector3.zero; }

        // Camera inertia: the gun trails a quick turn and settles back.
        if(hasPose && lens!=null)
        {
            float yaw=Mathf.DeltaAngle(lastYaw,lens.transform.eulerAngles.y);
            float pitch=Mathf.DeltaAngle(lastPitch,lens.transform.eulerAngles.x);
            lagTarget=new Vector3(Mathf.Clamp(pitch*1.6f,-3f,3f),Mathf.Clamp(-yaw*1.4f,-3f,3f),Mathf.Clamp(-yaw*1.8f,-5f,5f));
            lastYaw+=yaw;lastPitch+=pitch;
        }
        else
        {
            lagTarget=Vector3.zero;
            if(lens!=null){ lastYaw=lens.transform.eulerAngles.y;lastPitch=lens.transform.eulerAngles.x; }
            hasPose=true;
        }
        Spring(ref lagRot,ref lagVel,lagTarget,13f,dt);

        // ADS blend: hip pose (already carrying the melee slash dip) to the per-gun
        // sight-aligned pose.
        Vector3 target=Vector3.Lerp(resting,aimTargets[selected],eased);

        // Switch: drop out of frame in the first 40%, then snap back up over the rest.
        Vector3 switchPos=Vector3.zero,switchRot=Vector3.zero;
        if(switchTimer>0f)
        {
            switchTimer=Mathf.Max(0f,switchTimer-dt);
            float t=1f-switchTimer/SwitchTime;
            float down=t<.4f?Mathf.SmoothStep(0f,1f,t/.4f):Mathf.SmoothStep(0f,1f,(1f-t)/.6f);
            switchPos=new Vector3(.05f,-.34f,-.10f)*down;
            switchRot=new Vector3(24f,8f,10f)*down;
        }

        // Running carry: while sprinting with a free hand the gun drops and rolls inward
        // to the bottom-right with the muzzle down-left (BO2 run pose). Any aim, shot,
        // reload, melee or weapon switch cancels it on that frame.
        bool runBlocked=aim>.05f || kick>0f || flashTimer>0f || state.Reload>.02f || state.MeleeTime>0f || switchTimer>0f;
        if(runSprint && runInput>.05f && !runBlocked) runBlend=Mathf.MoveTowards(runBlend,1f,dt/.18f);
        else runBlend=runBlocked?0f:Mathf.MoveTowards(runBlend,0f,dt/.14f);
        float run=Mathf.SmoothStep(0f,1f,runBlend);
        Vector3 runPos=new Vector3(-.02f,-.10f,-.03f)*run;
        Vector3 runRot=new Vector3(27f,-21f,24f)*run;

        // Breathing idle + stride bob.
        breath+=dt*1.55f;
        float calm=1f-.85f*eased;
        float bobScale=1f-.75f*eased;
        Vector3 sway=new Vector3(.0024f*Mathf.Sin(breath),.0018f*Mathf.Sin(breath*.73f+1.1f),0f)*calm*(1f+.05f*CurrentSpread);
        sway+=new Vector3(.012f*Mathf.Sin(phase),.009f*Mathf.Sin(2f*phase),0f)*bob*bobScale;
        sway+=new Vector3(.018f*Mathf.Sin(phase+.35f),.013f*Mathf.Sin(2f*phase),0f)*run;

        // Reload: the gun jolts down quickly, holds the magazine dip, then whips back up
        // over the last fifth of the timer so the finish lands crisp.
        float reloadDip=dip;
        if(state.Reload>0f && state.ReloadDuration>0f)
        {
            float p=1f-state.Reload/state.ReloadDuration;
            reloadDip=Mathf.Min(Mathf.SmoothStep(0f,1f,Mathf.Clamp01(p/.09f)),
                Mathf.SmoothStep(0f,1f,Mathf.Clamp01((1f-p)/.15f)));
        }
        Vector3 reloadPos=new Vector3(-.05f,-.19f,-.02f)*reloadDip;
        Vector3 reloadRot=new Vector3(30f,10f,38f)*reloadDip;

        Vector3 units=target+sway+springPos+switchPos+reloadPos+runPos;
        Vector3 turn=new Vector3(0f,-10f*(1f-eased),0f)+Vector3.Lerp(Vector3.zero,AimRotations[selected],eased)
            +springRot+lagRot+switchRot+reloadRot+runRot;
        blaster.localPosition=units*.36f;
        blaster.localRotation=Quaternion.Euler(turn);
        DrawViewmodel(aim,phase,bob,kick,reloadDip);

        // Muzzle flash v1: HDR additive quads + light pulse on a short timer.
        flashTimer=Mathf.Max(0f,flashTimer-dt);
        bool lit=flashTimer>0f;
        if(flash.activeSelf!=lit) flash.SetActive(lit);
        if(lit)
        {
            float k=flashTimer/FlashTime;
            if(flashVisual!=null)
            {
                flashVisual.localScale=Vector3.one*(.13f+.06f*k);
                flashVisual.localRotation=Quaternion.Euler(0f,0f,flashRoll);
            }
            if(muzzleLight!=null){ muzzleLight.enabled=true; muzzleLight.intensity=1.2f*k+3.2f*k*k; }
        }
        else if(muzzleLight!=null && muzzleLight.enabled) muzzleLight.enabled=false;
    }

    // Muzzle-flash star: three crossed quads in the gun atlas glow tile.
    static Mesh StarMesh()
    {
        if(star!=null) return star;
        var limb=new GunLimb();
        limb.Quad(Vector3.zero,Vector3.right,Vector3.up,.5f,.5f,OplooGunAtlas.Glow);
        limb.Quad(Vector3.zero,Vector3.right,Vector3.forward,.5f,.5f,OplooGunAtlas.Glow);
        limb.Quad(Vector3.zero,Vector3.forward,Vector3.up,.5f,.5f,OplooGunAtlas.Glow);
        star=limb.Build("Muzzle star");
        return star;
    }
}
