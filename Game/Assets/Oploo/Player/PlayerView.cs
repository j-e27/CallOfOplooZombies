using UnityEngine;

// WS-4 T4.4: first-person view model - two gloved hands and coat sleeves holding the
// weapon, built from rounded primitives and textured from the gun atlas (leather
// glove at tile 10, coat cloth at 11, cuffs, rubber folds) so they share the gun's
// material, normal map and smoothness response. Everything hangs under `armsRoot`,
// which is moved to the current gun's grip anchor and carries the gun's .88 model
// scale, so one set of hands fits all twelve guns. Methods keep their signatures:
// BuildViewmodel(sleeve, glove, trim) is idempotent, and DrawViewmodel(aim, phase,
// bob, kick, reloadDip) only layers hand-only lag on top of the blaster pose.
public sealed partial class WatchView
{
    Transform armsRoot,viewmodel,offHand;
    Vector3 offHandBase;
    // Left-hand palm target in gun-model coordinates, indexed like Catalogue. Long
    // guns support the fore-end; pistols and the revolver cup the grip below-left.
    static Vector3 PalmTarget(int index)=>NightWatch.Catalogue[index].Key switch
    {
        "op12"=>new(-.010f,-.080f,-.045f),
        "k12"=>new(-.010f,-.088f,-.055f),
        "wolf"=>new(-.010f,-.082f,-.055f),
        _=>ForePoints[index]
    };
    static readonly Vector3 PalmLocal=new(-.006f,-.046f,.108f);

    // The wrists follow the weapon. The elbows stay below the camera even
    // when the gun rolls sideways for a magazine swap.
    sealed class Sleeve
    {
        internal Transform parent,lower,upper,cuff,trim;
        internal Mesh standard;
        internal Vector3 wrist,anchor;

        internal void Pose(Transform camera)
        {
            var elbow=parent.InverseTransformPoint(camera.TransformPoint(anchor));
            var axis=(elbow-wrist).normalized;
            var rotation=Quaternion.FromToRotation(Vector3.up,axis);
            cuff.SetLocalPositionAndRotation(wrist+axis*.045f,rotation);
            trim.SetLocalPositionAndRotation(wrist+axis*.08f,rotation);
            var start=wrist+axis*.035f;
            var joint=Vector3.Lerp(start,elbow,.44f);
            Fit(lower,start,joint,rotation);
            Fit(upper,joint,elbow,rotation);
        }

        static void Fit(Transform part,Vector3 start,Vector3 end,Quaternion rotation)
        {
            part.SetLocalPositionAndRotation((start+end)*.5f,rotation);
            float width=part.localScale.x;
            part.localScale=new(width,(Vector3.Distance(start,end)+.03f)*.5f,width);
        }
    }
    readonly Sleeve leftSleeve=new(),rightSleeve=new();

    void BuildViewmodel(Material sleeve,Material glove,Material trim)
    {
        if(viewmodel!=null) return;
        var atlas=OplooGunAtlas.GunMaterial(sleeve);
        const int Cloth=OplooGunAtlas.Sleeve,Fold=OplooGunAtlas.Polymer,Cuff=OplooGunAtlas.Rubber,
            Leather=OplooGunAtlas.Leather,Worn=OplooGunAtlas.Rubber;

        armsRoot=new GameObject("Hands rig").transform;
        armsRoot.SetParent(blaster,false);
        armsRoot.localScale=Vector3.one*GunScale;
        viewmodel=new GameObject("Hands").transform;
        viewmodel.SetParent(armsRoot,false);

        Transform Part(Transform parent,string name,Vector3 position,Vector3 size,int tile,
            PrimitiveType type=PrimitiveType.Sphere,float pitch=0,float yaw=0,Material paint=null)
        {
            var part=Shape(parent,name,position,size,paint??atlas,type);
            part.localRotation=Quaternion.Euler(pitch,yaw,0);
            var skin=part.GetComponent<Renderer>();
            skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            skin.receiveShadows=false;
            if(paint==null) RemapUv(part.gameObject,tile);
            return part;
        }
        void Arm(Sleeve arm,Transform parent,string name,Vector3 wrist,float side,float shaft,float fold,float ring,float stripe)
        {
            arm.parent=parent;
            arm.wrist=wrist;
            arm.anchor=new Vector3(side*.115f,-.175f,.025f);
            arm.lower=Part(parent,name+" sleeve",wrist,new(shaft,.12f,shaft),Cloth,PrimitiveType.Capsule);
            arm.standard=arm.lower.GetComponent<MeshFilter>().sharedMesh;
            arm.upper=Part(parent,name+" elbow",wrist,new(fold,.14f,fold),Fold,PrimitiveType.Capsule);
            arm.cuff=Part(parent,name+" cuff",wrist,new(ring,.021f,ring),Cuff,PrimitiveType.Cylinder);
            arm.trim=Part(parent,name+" trim",wrist,new(stripe,.0045f,stripe),0,PrimitiveType.Cylinder,0,0,trim);
        }

        // Right hand wrapped around the pistol grip (+Z is the muzzle): back of the
        // hand to +X, fingers over the trigger side (+Z), fingertips stacked on the
        // visible left face, wrist and sleeve leaving down-right behind the grip.
        var grip=new GameObject("Grip hand").transform;
        grip.SetParent(viewmodel,false);
        standardGrip=grip;
        Part(grip,"Glove back",new(.044f,-.070f,-.060f),new(.058f,.086f,.086f),Leather,PrimitiveType.Sphere,-12,8);
        Part(grip,"Knuckles",new(.030f,-.064f,.004f),new(.030f,.086f,.034f),Worn);
        Part(grip,"Webbing",new(.010f,-.020f,-.060f),new(.046f,.036f,.048f),Leather);
        Part(grip,"Thumb",new(-.020f,-.010f,-.010f),new(.030f,.030f,.078f),Leather,PrimitiveType.Sphere,-8);
        Part(grip,"Wrist",new(.050f,-.094f,-.120f),new(.064f,.076f,.072f),Leather);
        for(int i=0;i<4;i++)
        {
            float y=-.035f-.0218f*i;
            Part(grip,"Finger",new(.004f,y,.028f),new(.064f,.024f,.032f),Leather);
            Part(grip,"Fingertip",new(-.023f,y,-.004f),new(.026f,.023f,.056f),Leather);
            Part(grip,"Finger pad",new(-.031f,y,-.002f),new(.016f,.019f,.044f),Worn);
        }
        Arm(rightSleeve,viewmodel,"Right",new(.060f,-.110f,-.128f),1,.106f,.134f,.118f,.116f);

        // Left hand cupping the gun from below, fingers curling up the far side; kept
        // on its own pivot so it can drift towards the magazine while reloading.
        offHand=new GameObject("Support hand").transform;
        offHand.SetParent(armsRoot,false);
        standardPalm=Group(offHand,"Standard palm",Vector3.zero);
        Part(standardPalm,"Palm",PalmLocal,new(.058f,.036f,.090f),Leather);
        Part(standardPalm,"Thumb",new(-.028f,-.020f,.112f),new(.026f,.026f,.070f),Leather,PrimitiveType.Sphere,-6);
        Part(standardPalm,"Thumb pad",new(-.036f,-.022f,.114f),new(.016f,.019f,.046f),Worn);
        Part(standardPalm,"Wrist",new(0,-.060f,.060f),new(.070f,.062f,.070f),Leather);
        for(int i=0;i<4;i++)
        {
            float z=.140f-.024f*i;
            Part(standardPalm,"Finger",new(.022f,-.026f,z),new(.026f,.056f,.026f),Leather);
            Part(standardPalm,"Fingertip",new(.012f,-.008f,z),new(.028f,.020f,.024f),Worn);
        }
        Arm(leftSleeve,offHand,"Left",new(0,-.066f,.048f),-1,.098f,.124f,.110f,.108f);
        BuildClassicHands(atlas);
        PlaceViewmodel(0);
    }

    // Compresses a primitive's UVs into one atlas tile so the primitive picks up the
    // glove / cloth texture, normal and smoothness instead of stretching the atlas.
    static void RemapUv(GameObject part,int tile)
    {
        var filter=part.GetComponent<MeshFilter>();
        if(filter==null || filter.sharedMesh==null) return;
        var mesh=Object.Instantiate(filter.sharedMesh);
        mesh.name="Oploo glove part";
        var uv=mesh.uv;
        if(uv!=null && uv.Length>0)
        {
            float tx=(tile&3)*.25f,ty=(tile>>2)*.25f;
            for(int i=0;i<uv.Length;i++)
                uv[i]=new Vector2(tx+.035f+uv[i].x*.18f,ty+.035f+uv[i].y*.18f);
            mesh.uv=uv;
        }
        filter.sharedMesh=mesh;
    }

    // Re-seats the hands on the current gun's grip anchor and moves the support hand
    // to that gun's palm target (both in gun-model coordinates, indexed like Catalogue).
    void PlaceViewmodel(int index)
    {
        if(armsRoot==null) return;
        index=Mathf.Clamp(index,0,GripPoints.Length-1);
        bool classic=index==0;
        standardGrip.gameObject.SetActive(!classic);
        standardPalm.gameObject.SetActive(!classic);
        classicGrip.gameObject.SetActive(classic);
        classicPalm.gameObject.SetActive(classic);
        leftSleeve.lower.GetComponent<MeshFilter>().sharedMesh=classic?gatheredSleeve:leftSleeve.standard;
        rightSleeve.lower.GetComponent<MeshFilter>().sharedMesh=classic?gatheredSleeve:rightSleeve.standard;
        rightSleeve.wrist=classic?new(.056f,-.061f,-.104f):new(.060f,-.110f,-.128f);
        leftSleeve.wrist=classic?new(-.086f,-.034f,-.075f):new(0,-.066f,.048f);
        armsRoot.localPosition=GunOffset+GunScale*GripPoints[index];
        offHandBase=GunScale*(PalmTarget(index)-GripPoints[index])-PalmLocal;
        if(offHand!=null) offHand.localPosition=offHandBase;
    }

    // aim 0..1 (hip to sights), bobPhase = WatchView.phase, bobAmount = WatchView bob
    // (0..1), kick 0..1 (state.Cooldown/FireDelay), reloadDip 0..1 (sin of reload progress).
    public void DrawViewmodel(float aim,float bobPhase,float bobAmount,float kick,float reloadDip)
    {
        if(viewmodel==null) return;
        float clock=Time.time;
        float recoil=kick*kick;
        float loose=1-.55f*aim;
        float sway=bobAmount*loose;
        // Running carry blend set by PoseViewModel: hands tighten on the gun and the
        // support hand tucks in closer.
        float run=Mathf.SmoothStep(0f,1f,runBlend);
        viewmodel.localPosition=new Vector3(
            .009f*Mathf.Sin(bobPhase+.7f)*sway+.003f*Mathf.Sin(clock*1.35f)+.005f*Mathf.Sin(bobPhase)*run,
            .006f*Mathf.Sin(bobPhase*2+.3f)*sway+.0025f*Mathf.Sin(clock*.92f)-.005f*recoil-.010f*reloadDip+.004f*Mathf.Sin(bobPhase*2f)*run,
            .010f*recoil+.012f*reloadDip);
        viewmodel.localRotation=Quaternion.Euler(2.2f*recoil-3f*reloadDip,
            1.4f*Mathf.Sin(bobPhase+.4f)*sway,
            1.8f*Mathf.Sin(bobPhase+1.5f)*sway+1.2f*Mathf.Sin(clock*1.1f)*loose-4f*reloadDip+3f*run);
        offHand.localPosition=offHandBase+magTravel*.88f+new Vector3(
            -.004f*Mathf.Sin(bobPhase+.9f)*sway+.014f*run,
            .003f*Mathf.Sin(bobPhase*2+.2f)*sway+.003f*recoil-.018f*reloadDip+.010f*run,
            .030f*reloadDip-.036f*run);
        offHand.localRotation=Quaternion.Euler(-6f*run,0f,8f*run);
        leftSleeve.Pose(lens.transform);
        rightSleeve.Pose(lens.transform);
    }
}
