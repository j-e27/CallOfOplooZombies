using UnityEngine;

// Arm anchors use the same local metres as the weapon meshes. A shared
// articulated grip and two support poses follow the selected weapon.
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

    // The wrists follow the weapon. The elbows stay below the camera even
    // when the gun rolls sideways for a magazine swap.
    sealed class Sleeve
    {
        internal Transform parent,lower,upper,cuff,trim;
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
        const int Cloth=OplooGunAtlas.Sleeve,Fold=OplooGunAtlas.Polymer,Cuff=OplooGunAtlas.Rubber;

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
            arm.upper=Part(parent,name+" elbow",wrist,new(fold,.14f,fold),Fold,PrimitiveType.Capsule);
            arm.cuff=Part(parent,name+" cuff",wrist,new(ring,.021f,ring),Cuff,PrimitiveType.Cylinder);
            arm.trim=Part(parent,name+" trim",wrist,new(stripe,.0045f,stripe),0,PrimitiveType.Cylinder,0,0,trim);
        }

        Arm(rightSleeve,viewmodel,"Right",new(.060f,-.110f,-.128f),1,.106f,.134f,.118f,.116f);

        // Left hand cupping the gun from below, fingers curling up the far side; kept
        // on its own pivot so it can drift towards the magazine while reloading.
        offHand=new GameObject("Support hand").transform;
        offHand.SetParent(armsRoot,false);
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
        bool pistol=index==0 || index==5 || index==6;
        foreGrip.gameObject.SetActive(!pistol);
        classicPalm.gameObject.SetActive(pistol);
        leftSleeve.lower.GetComponent<MeshFilter>().sharedMesh=gatheredSleeve;
        rightSleeve.lower.GetComponent<MeshFilter>().sharedMesh=gatheredSleeve;
        rightSleeve.wrist=new(.056f,-.061f,-.104f);
        leftSleeve.wrist=pistol?new(-.086f,-.034f,-.075f):new(-.034f,-.086f,-.074f);
        armsRoot.localPosition=GunOffset+GunScale*GripPoints[index];
        offHandBase=PalmTarget(index)-GripPoints[index];
        if(offHand!=null) offHand.localPosition=offHandBase;
    }

    void PoseLongGun(NightWatch state,int index,float kick)
    {
        float t=state.Reload>0?1-state.Reload/state.ReloadDuration:0;
        float hold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.15f,t))*
            (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.80f,1,t)));
        var feed=magazines[index];
        Vector3 target=feed?armsRoot.InverseTransformPoint(feed.TransformPoint(feedGrip[index])):
            new Vector3(-.018f,-.045f,.084f);
        if(state.Fitted==NightWatch.Mod.Drum)
            target=armsRoot.InverseTransformPoint(fittings[(int)NightWatch.Mod.Drum].position)+Vector3.down*.068f;
        float open=4*hold*(1-hold);
        viewmodel.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        triggerFinger.localRotation=Quaternion.Euler(0,hold*19-9*kick,0);
        offHand.localPosition=Vector3.Lerp(offHandBase,target,hold)+new Vector3(-.066f,-.045f,0)*open;
        offHand.localRotation=Quaternion.Slerp(Quaternion.identity,feed?feed.localRotation:Quaternion.Euler(15,0,-25),hold);
        for(int i=0;i<4;i++)
            foreFingers[i].localRotation=Quaternion.Euler(0,0,(18+i*4)*open);
        leftSleeve.Pose(lens.transform);
        rightSleeve.Pose(lens.transform);
    }
}
