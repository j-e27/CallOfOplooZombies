using UnityEngine;

// First-person view-model motion and muzzle flash. Builds the flash quads and light, and poses
// the `blaster` rig each frame with springs: per-class recoil, breathing and stride, camera
// inertia, the line of sight when aiming, and the switch. GunAction adds the reload, and
// PlayerView.cs the gloved hands.
public sealed partial class WatchView
{
    const float SwitchTime=.24f,FlashTime=.055f;
    // Per-gun view-model data, indexed like NightWatch.Catalogue.
    // Recoil: peak travel (blaster units) and peak muzzle rise / yaw (degrees).
    static readonly float[] RecoilTravel={.048f,.030f,.115f,.030f,.036f,.055f,.040f,.060f,.040f,.105f,.085f,.120f,.034f,.050f,.130f,.052f,.034f,.034f,.075f,.085f,.090f,.036f,.125f,.034f,.026f,.120f,.036f,.055f,.030f,.034f,.100f,.050f,.042f,.036f,.026f,.058f,.100f,.095f,.035f};
    static readonly float[] RecoilRise={3.0f,2.0f,6.0f,2.0f,1.9f,3.2f,2.4f,2.8f,2.2f,6.0f,5.5f,8.0f,2.1f,3.4f,7.0f,3.0f,2.2f,2.1f,4.4f,4.8f,5.4f,1.9f,7.5f,2.2f,1.6f,7.0f,2.2f,3.4f,1.9f,1.8f,6.0f,3.0f,2.6f,2.2f,1.9f,3.4f,6.2f,7f,2f};
    static readonly float[] RecoilYaw={.9f,.6f,1.4f,.5f,.5f,.8f,.6f,.8f,.6f,1.3f,1.2f,1.6f,.64f,.7f,1.2f,.8f,.6f,.6f,1.0f,1.1f,1.2f,.5f,1.5f,.65f,.5f,1.5f,.6f,.8f,.6f,.6f,1.2f,.8f,.7f,.7f,.8f,.8f,1.2f,1.1f,.4f};
    internal static float Heft(int gun)=>RecoilRise[Mathf.Clamp(gun,0,RecoilRise.Length-1)];
    Camera lens;
    Vector3 springPos,springVel,springRot,springVelRot;
    Vector3 lagRot,lagVel,lagTarget;
    float lastYaw,lastPitch;
    int poseGear=-1,poseShots;
    float switchTimer,flashTimer,flashRoll,breath;
    // Sprint carry: runBlend eases 0 (hip/aim pose) -> 1 (running carry); runInput and
    // runSprint are fed each frame from VillageWalk.Walk via SetMoving.
    float runBlend,runInput;
    bool runSprint;
    float strafe,strafeTarget;
    internal void Strafe(float amount)=>strafeTarget=amount;
    // Current weapon cone (degrees) mirrored from NightWatch each frame; the view
    // model breathing sway and the crosshair both read the same spread value.
    public float CurrentSpread {get;private set;}
    static readonly Color FlashWarm=new(1f,.76f,.42f,1f),LampWarm=new(1f,.70f,.40f);
    Material flashInk;
    Transform flashVisual;
    Light muzzleLight;
    bool hasPose,loggedPose;
    static Mesh star;

    void BuildViewModel()
    {
        var shader=Resources.Load<Shader>("OplooGunFlash");
        if(shader!=null)
        {
            var mat=flashInk=new Material(shader){name="Oploo muzzle flash"};
            mat.SetColor("_Tint",FlashWarm);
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
        muzzleLight.color=LampWarm;
        muzzleLight.range=3.6f;
        muzzleLight.intensity=0f;
        muzzleLight.shadows=LightShadows.None;
        muzzleLight.enabled=false;
        // Reaches little more than the hands, so that a dark weapon keeps its shape at night.
        var hand=new GameObject("Hand light").AddComponent<Light>();
        hand.transform.SetParent(lens.transform,false);
        hand.transform.localPosition=new(-.10f,.14f,-.02f);
        hand.type=LightType.Point;
        hand.color=new Color(.93f,.96f,1f);
        hand.range=.7f;
        hand.intensity=.035f;
        hand.shadows=LightShadows.None;
    }

    void ResetViewModel()
    {
        springPos=springVel=springRot=springVelRot=lagRot=lagVel=lagTarget=Vector3.zero;
        switchTimer=flashTimer=breath=stowed=0f;
        foreach(var action in actions) action.Reset();
        pendingCase=-1;
        runBlend=runInput=strafe=strafeTarget=0f;runSprint=false;
        poseGear=-1;poseShots=0;hasPose=false;
        if(flash!=null) flash.SetActive(false);
        if(muzzleLight!=null) muzzleLight.enabled=false;
    }

    // A spring that overshoots a little and settles, for recoil: a weapon has weight.
    static void Bounce(ref Vector3 x,ref Vector3 v,float w,float damping,float dt)
    {
        for(int n=Mathf.CeilToInt(dt/.006f);n>0 && dt>0;n--)
        {
            float step=dt/Mathf.CeilToInt(dt/.006f);
            v+=(-w*w*x-2*damping*w*v)*step;
            x+=v*step;
        }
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

    void PoseViewModel(NightWatch state,float aim,float kick,float bob,float lowered,float dt)
    {
        int selected=System.Array.IndexOf(NightWatch.Catalogue,state.Current);
        if(selected<0) selected=0;
        CurrentSpread=state.CurrentSpread;
        if(selected!=poseGear)
        {
            if(poseGear>=0) switchTimer=SwitchTime;
            actions[selected].Reset();
            pendingCase=-1;
            poseGear=selected;
        }
        // Camera already supplies the eased ADS fraction.
        float eased=aim;

        // Weapon animation only. NightWatch owns the camera and bullet recoil.
        var action=actions[selected];
        PoseParts(state,selected,dt,state.Shots>poseShots,eased);
        FitHardware(state,selected);
        ChargeColour(moving[selected],state.Packed);
        if(state.Shots>poseShots)
        {
            int n=Mathf.Clamp(state.Shots-poseShots,1,4);
            float grip=state.Fitted==NightWatch.Mod.Grip?.68f:1f;
            if(state.Deadshot) grip*=.75f;
            for(int k=0;k<n;k++)
            {
                float w=22f*grip*(state.Current.Class==NightWatch.WeaponClass.Sniper?1.22f:1);
                float travel=RecoilTravel[selected],rise=RecoilRise[selected],yaw=RecoilYaw[selected];
                // Aimed fire stays on the line of sight and comes straight back.
                float loose=1f-.62f*eased;
                springVel+=new Vector3(0f,travel*w*.55f*loose,-travel*w*1.9f*(1f-.35f*eased));
                float sign=((poseGear+poseShots+k)&1)==0?1f:-1f;
                float jitter=.75f+.5f*Mathf.PerlinNoise(state.Shots*.73f,selected);
                springVelRot+=new Vector3(-rise*w*2.1f*loose,yaw*sign*w*1.3f*loose,(yaw*sign*2.4f+.5f)*w*jitter);
            }
            bool bolt=IsBoltGun(selected) || IsWindGun(selected);
            var glow=IsWindGun(selected)?WindTint(state.Packed):BoltTint(state.Packed);
            if(flashInk!=null) flashInk.SetColor("_Tint",bolt?glow:state.Packed?PackTint:FlashWarm);
            muzzleLight.color=bolt?glow:state.Packed?PackTint:LampWarm;
            flashTimer=state.Current.Class==NightWatch.WeaponClass.Crossbow?0:FlashTime;
            flashRoll=Random.value*90f;
        }
        poseShots=state.Shots;
        Bounce(ref springPos,ref springVel,22f,.74f,dt);
        // Quick shots add up. Keep the back of the weapon in front of the near plane.
        float closest=-.12f+.045f*eased;
        if(springPos.z<closest){springPos.z=closest;springVel.z=Mathf.Max(0f,springVel.z);}
        Bounce(ref springRot,ref springVelRot,20f,.62f,dt);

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

        // From the carry to the line of sight, dipping a little on the way.
        var aligned=state.Fitted switch{NightWatch.Mod.Reflex=>reflexTargets[selected],NightWatch.Mod.Scope=>scopeTargets[selected],_=>aimTargets[selected]};
        Vector3 target=Vector3.Lerp(Carry(selected)*GunScale-GunOffset,aligned,eased);
        target+=new Vector3(0,-.012f,0)*(4*eased*(1-eased));
        target.y-=lowered;
        // The stock would sit between the eye and the near plane. The hand of the pump gun and
        // of the M14 holds on to it, so that one stays and drops out of the view behind the wrist.
        if(moving[selected].TryGetValue("stock",out var stock))
        {
            if(actions[selected].wrist)
            {
                var wrist=new Vector3(0,-.02f,-.10f);
                var drop=Quaternion.Euler(-16*eased,0,0);
                stock.SetLocalPositionAndRotation(wrist-drop*wrist,drop);
            }
            else stock.gameObject.SetActive(eased<.4f);
        }

        // Ease the new weapon into view from a low carry.
        Vector3 switchPos=Vector3.zero,switchRot=Vector3.zero;
        if(switchTimer>0f)
        {
            switchTimer=Mathf.Max(0f,switchTimer-dt);
            float t=1f-switchTimer/SwitchTime;
            float down=1-Mathf.SmoothStep(0,1,t);
            switchPos=new Vector3(.05f,-.34f,-.10f)*down;
            switchRot=new Vector3(24f,8f,10f)*down;
        }

        // Running carry: while sprinting a pistol drops and rolls inward with the muzzle
        // down-left. A long gun is carried across the chest, muzzle up. Any aim, shot,
        // reload, melee or weapon switch quickly settles the carry.
        bool runBlocked=aim>.05f || kick>0f || flashTimer>0f || state.Reload>.02f || state.MeleeTime>0f || switchTimer>0f;
        if(runSprint && runInput>.05f && !runBlocked) runBlend=Mathf.MoveTowards(runBlend,1f,dt/.18f);
        else runBlend=Mathf.MoveTowards(runBlend,0f,dt/(runBlocked?.075f:.14f));
        float run=Mathf.SmoothStep(0f,1f,Mathf.Max(runBlend*(1-eased),runSprint || runBlocked?0:Mathf.Clamp01(state.ReadyIn*5)*(1-eased)));
        Vector3 runPos=(action.pistol?new Vector3(-.02f,-.035f,-.02f):new Vector3(-.045f,-.035f,.02f))*run;
        Vector3 runRot=(action.pistol?new Vector3(24f,-24f,16f):new Vector3(-22f,-30f,10f))*run;

        // Breathing idle + stride bob.
        breath+=dt*1.55f;
        float calm=1f-.85f*eased;
        float bobScale=1f-.75f*eased;
        Vector3 sway=new Vector3(.0024f*Mathf.Sin(breath),.0018f*Mathf.Sin(breath*.73f+1.1f),0f)*(state.Deadshot && state.Current.Class==NightWatch.WeaponClass.Sniper?0:calm)*(1f+.05f*CurrentSpread);
        sway+=new Vector3(.012f*Mathf.Sin(phase),.009f*Mathf.Sin(2f*phase),0f)*bob*bobScale;
        sway+=new Vector3(.018f*Mathf.Sin(phase+.35f),.013f*Mathf.Sin(2f*phase),0f)*run;

        strafe=Mathf.Lerp(strafe,strafeTarget,1-Mathf.Exp(-14*dt));
        float lean=strafe*(1-eased)*(1-run);
        sway.x-=lean*.014f;
        runRot.z-=lean*3.2f;
        // Keep iron sights registered during turns and strides. The reflex window
        // can float slightly around its dot. Preserve the kick back into the shoulder.
        float drift=1-eased*(state.Fitted==NightWatch.Mod.Reflex?.78f:1f);
        Vector3 kickOffset=new(springPos.x*drift,springPos.y*drift,springPos.z);
        Vector3 units=target+sway*drift+kickOffset+switchPos+runPos+action.shift*GunScale;
        Vector3 turn=new Vector3(0f,-5f*(1f-eased),0f)+(springRot+lagRot)*drift+switchRot+action.tilt+runRot;
        // Turn about the wrist.
        var spin=Quaternion.Euler(turn);
        blaster.localPosition=(units+GunOffset-spin*GunOffset)*.36f;
        blaster.localRotation=spin;
        // The elbows hang from the camera: bend the sleeves after the weapon has moved.
        PoseHands(action);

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
            if(muzzleLight!=null){ muzzleLight.enabled=true; muzzleLight.intensity=.13f*k+.35f*k*k; }
        }
        else if(muzzleLight!=null && muzzleLight.enabled) muzzleLight.enabled=false;
    }

    // Muzzle-flash star: three crossed quads. The shader draws the rays from the UV.
    static Mesh StarMesh()
    {
        if(star!=null) return star;
        var points=new Vector3[12];
        var uv=new Vector2[12];
        var index=new int[18];
        for(int i=0;i<3;i++)
        {
            var right=i==2?Vector3.forward:Vector3.right;
            var up=i==1?Vector3.forward:Vector3.up;
            for(int j=0;j<4;j++)
            {
                uv[i*4+j]=new(j==1 || j==2?1:0,j>1?1:0);
                // Keep both longitudinal planes entirely in front of the bore.
                points[i*4+j]=right*(uv[i*4+j].x-.5f)+up*(uv[i*4+j].y-.5f);
                if(i!=0) points[i*4+j].z+=.5f;
            }
            for(int j=0;j<6;j++) index[i*6+j]=i*4+(j<3?j:j==3?0:j-2);
        }
        star=new Mesh{name="Muzzle star",vertices=points,uv=uv,triangles=index};
        return star;
    }
}
