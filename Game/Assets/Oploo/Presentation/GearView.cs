using UnityEngine;

public sealed partial class WatchView
{
    readonly Transform[] lids=new Transform[4],reveals=new Transform[4];
    readonly GameObject[] skins=new GameObject[NightWatch.Catalogue.Length];
    readonly AudioClip[] voices=new AudioClip[NightWatch.Catalogue.Length];
    readonly Vector3[] muzzles=new Vector3[NightWatch.Catalogue.Length];
    // Bore centre sampled from the forward ring of each imported OBJ.
    static readonly float[] Bore={.0446f,.0264f,.0328f,.0322f,.0306f,.0496f,.0421f,.0251f,.0339f,.0222f,.0373f,.0335f,.0325f};
    readonly float[] rears=new float[NightWatch.Catalogue.Length];
    readonly Vector3[] aimTargets=new Vector3[NightWatch.Catalogue.Length];
    readonly GameObject[,] previews=new GameObject[4,NightWatch.Catalogue.Length];
    readonly int[] displayed=new int[4];
    int gearIndex;
    static bool loggedAxis;
    // The OBJ files carry the muzzle on +Z and up on +Y (make_guns.py). Unity's OBJ import
    // mirrors X only and keeps +Z, so the model's forward already matches the camera's
    // forward: no rotation here. (Turning the models 180 degrees pointed every gun at the
    // player, with the muzzle flash behind the camera.)
    static readonly Quaternion GunMount=Quaternion.identity;
    const float GunScale=.88f;
    static readonly Vector3 GunOffset=new(0,-.004f,.07f);

    // View-model rig data indexed like NightWatch.Catalogue, in gun-model coordinates
    // (printed by tools/make_guns.py as `RIG <key>: sight=… grip=… fore=…`): front sight
    // post top, right-hand grip anchor and left-hand fore-end anchor.
    static readonly Vector3[] SightPoints=RigPoints(0);
    static readonly Vector3[] GripPoints=RigPoints(1);
    static readonly Vector3[] ForePoints=RigPoints(2);

    // Keep Blender anchors keyed by asset name, independent of catalogue order.
    static Vector3[] RigPoints(int anchor)
    {
        var points=new Vector3[NightWatch.Catalogue.Length];
        for(int i=0;i<points.Length;i++)
        {
            (Vector3 sight,Vector3 grip,Vector3 fore) rig=NightWatch.Catalogue[i].Key switch
            {
                "op12"=>(new Vector3(0,0.1008f,0.2188f),new Vector3(0,-0.0691f,-0.0288f),new Vector3(0,-0.1180f,-0.0086f)),
                "spark"=>(new Vector3(0,0.0831f,0.1417f),new Vector3(0,-0.0378f,-0.0057f),new Vector3(0,0.0038f,0.1700f)),
                "cinder"=>(new Vector3(0,0.0637f,0.4056f),new Vector3(0,0.0019f,-0.0212f),new Vector3(0,-0.0058f,0.1980f)),
                "vespers"=>(new Vector3(0,0.0711f,0.3272f),new Vector3(0,-0.0474f,-0.0114f),new Vector3(0,-0.0038f,0.1944f)),
                "eclipse"=>(new Vector3(0,0.0748f,0.3655f),new Vector3(0,-0.0425f,-0.0170f),new Vector3(0,0.0051f,0.2125f)),
                "k12"=>(new Vector3(0,0.1085f,0.2402f),new Vector3(0,-0.0775f,-0.0403f),new Vector3(0,-0.1302f,-0.0186f)),
                "wolf"=>(new Vector3(0,0.0962f,0.3119f),new Vector3(0,-0.0702f,-0.0421f),new Vector3(0,-0.1180f,-0.0253f)),
                "duin"=>(new Vector3(0,0.0714f,0.1592f),new Vector3(0,-0.0434f,-0.0019f),new Vector3(0,-0.0724f,0.0724f)),
                "brak"=>(new Vector3(0,0.0815f,0.3380f),new Vector3(0,-0.0457f,-0.0060f),new Vector3(0,-0.0020f,0.2137f)),
                "peel"=>(new Vector3(0,0.0829f,0.2764f),new Vector3(0,-0.0461f,-0.0074f),new Vector3(0,-0.0037f,0.1889f)),
                "donder"=>(new Vector3(0,0.0850f,0.3109f),new Vector3(0,-0.0466f,-0.0352f),new Vector3(0,-0.0705f,0.2228f)),
                "reiger"=>(new Vector3(0,0.0680f,0.4729f),new Vector3(0,-0.0493f,0.0217f),new Vector3(0,0.0000f,0.1970f)),
                "msmc"=>(new Vector3(0,0.0850f,0.1732f),new Vector3(0,-0.0472f,0.0000f),new Vector3(0,-0.0441f,0.1428f)),
                _=>throw new System.InvalidOperationException("Missing gun anchors")
            };
            points[i]=anchor==0?rig.sight:anchor==1?rig.grip:rig.fore;
        }
        return points;
    }
    // Atlas tile for the Metal and Wood submeshes (OplooGunAtlas.cs tile numbers).
    static readonly int[] MetalTiles={
        OplooGunAtlas.Blued,OplooGunAtlas.Parked,OplooGunAtlas.Blued,OplooGunAtlas.Parked,
        OplooGunAtlas.Parked,OplooGunAtlas.Blued,OplooGunAtlas.Parked,OplooGunAtlas.Parked,
        OplooGunAtlas.Blued,OplooGunAtlas.Blued,OplooGunAtlas.Parked,OplooGunAtlas.Parked,OplooGunAtlas.Parked};
    static readonly int[] WoodTiles={
        OplooGunAtlas.Checkered,OplooGunAtlas.Walnut,OplooGunAtlas.Walnut,OplooGunAtlas.Walnut,
        OplooGunAtlas.Walnut,OplooGunAtlas.Walnut,OplooGunAtlas.Walnut,OplooGunAtlas.Walnut,
        OplooGunAtlas.Walnut,OplooGunAtlas.Walnut,OplooGunAtlas.Checkered,OplooGunAtlas.Walnut,OplooGunAtlas.Polymer};
    // Optional per-gun ADS rotation (degrees); the ADS position itself is solved from
    // SightPoints so the front post sits just under the screen centre.
    static readonly Vector3[] AimRotations=new Vector3[NightWatch.Catalogue.Length];
    const float AimSightUnits=.56f, AimClearUnits=.19f, AimHeightUnits=-.011f;

    static Transform Group(Transform parent,string name,Vector3 position)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false);
        t.localPosition=position;
        return t;
    }

    // Loads Resources/Weapons/<key>.obj, a mesh with four material slots (metal,
    // wood, accent, glow), projects its UVs onto the gun atlas and dresses it with
    // the view's own materials. `muzzle` and `rear` come back in blaster units.
    Transform Mount(Transform parent,string key,Material[] palette,int metalTile,int woodTile,out Vector3 muzzle,out float rear)
    {
        var root=Group(parent,key,Vector3.zero);
        muzzle=new Vector3(0,.03f,.30f);
        rear=-.05f;
        var asset=Resources.Load<GameObject>("Weapons/"+key);
        if(asset==null) return root;
        var model=Object.Instantiate(asset,root,false);
        model.name=key;
        model.transform.localPosition=GunOffset;
        model.transform.localRotation=GunMount;
        model.transform.localScale=Vector3.one*GunScale;
        var tiles=new[]{metalTile,woodTile,OplooGunAtlas.Brass,OplooGunAtlas.Glow};
        foreach(var filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            var painter=filter.GetComponent<MeshRenderer>();
            if(painter==null) continue;
            painter.sharedMaterials=palette;
            painter.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            painter.receiveShadows=false;
            var mesh=filter.sharedMesh;
            if(mesh==null) continue;
            var copy=Object.Instantiate(mesh);
            copy.name=key+" view";
            OplooGunAtlas.RewriteUv(copy,tiles);
            filter.sharedMesh=copy;
            var box=copy.bounds;
            if(!loggedAxis && key=="op12")
            {
                loggedAxis=true;
                Debug.Log($"Weapon axis {key}: bounds min={box.min} max={box.max}");
            }
            var tip=new Vector3(box.center.x,box.max.y,box.max.z+.03f);
            muzzle=GunOffset+GunMount*Vector3.Scale(model.transform.localScale,tip);
            rear=GunOffset.z+GunScale*box.min.z;
        }
        return root;
    }

    // ADS target in blaster units: put the front sight post on the camera axis just
    // below centre and keep the back of the gun clear of the near plane.
    void SolveAim(int i)
    {
        var rot=Quaternion.Euler(AimRotations[i]);
        var q=rot*(GunOffset+Vector3.Scale(Vector3.one*GunScale,SightPoints[i]));
        float z=Mathf.Max(AimSightUnits-q.z,AimClearUnits-rears[i]);
        aimTargets[i]=new Vector3(-q.x,AimHeightUnits-q.y,z);
    }

    void BuildGear(Material iron,Material wood,Material brass,Material[] light)
    {

        var timber=new Material(GameObject.Find("Village street detail/Deck").GetComponent<Renderer>().sharedMaterial);
        timber.color=new Color(.64f,.38f,.19f);
        timber.mainTextureScale=new Vector2(1.7f,.18f);
        var gun=OplooGunAtlas.GunMaterial(iron);
        BuildHardware(iron,brass,light[0]);
        voices[0]=zap;
        for(int i=0;i<NightWatch.Catalogue.Length;i++)
        {
            var item=NightWatch.Catalogue[i];
            if(i>0)
                voices[i]=Tone(item.Name,new[]{0,325,76,185,470,235,150,262,196,392,110,494,346}[i],item.Interval+.1f,.42f);
            var accent=i==0?light[0]:light[1+(i-1)%(light.Length-1)];
            skins[i]=Mount(blaster,item.Key,new[]{gun,gun,gun,accent},MetalTiles[i],WoodTiles[i],out muzzles[i],out rears[i]).gameObject;
            SeparateFeed(i,skins[i].transform,iron);
            muzzles[i].y=GunOffset.y+GunScale*Bore[i];
            if(i>0) skins[i].SetActive(false);
        }
        for(int i=0;i<NightWatch.Catalogue.Length;i++) SolveAim(i);
        for(int i=0;i<3;i++)
        {
            var p=NightWatch.Sites[(int)NightWatch.Site.HouseWall+i];
            Vector3 n=i==0?Vector3.right:i==1?NightWatch.MillRotation*Vector3.right:NightWatch.Aisle;
            var board=Group(root,"Wall • "+NightWatch.Catalogue[1+i].Name,p);
            board.rotation=Quaternion.LookRotation(n);
            Shape(board,"Panel",new(0,0,.064f),new(1.63f,.73f,.088f),iron);
            foreach(int s in new[]{-1,1})
            {
                Shape(board,"Edge",new(0,.326f*s,0),new(1.57f,.017f,.02f),brass);
                Shape(board,"Clip",new(s*.75f,0,0),new(.022f,.59f,.025f),light[i+1]);
            }
            var tint=light[i+1];
            // Use the actual wall weapon, including the detached magazine mesh.
            var display=Object.Instantiate(skins[1+i],board,false);
            var bounds=display.GetComponentInChildren<MeshFilter>(true).sharedMesh.bounds;
            float scale=1.28f/(GunScale*bounds.size.z);
            var facing=Quaternion.Euler(0,90,0);
            display.transform.localScale=Vector3.one*scale;
            display.transform.localRotation=facing;
            display.transform.localPosition=new Vector3(0,.045f,-.062f)-facing*(GunOffset+GunScale*bounds.center)*scale;
            display.SetActive(true);
            Shape(board,"Backlight",new(0,.263f,.012f),new(1.37f,.022f,.018f),tint);
            for(int j=0;j<=i;j++) Shape(board,"Pip",new(.15f+.09f*j,-.18f,0),new(.05f,.05f,.04f),tint);
        }
        for(int i=0;i<4;i++)
        {
            var chest=Group(root,"Random box",NightWatch.Sites[(int)NightWatch.Site.GardenBox+i]-Vector3.up*.24f);
            chest.rotation=Quaternion.Euler(0,i==1?90:0,0);
            var block=chest.gameObject.AddComponent<BoxCollider>();
            block.center=new(0,-.42f,0);block.size=new(1.59f,1,.76f);
            Shape(chest,"Recess",new(0,-.5f,0),new(1.48f,.78f,.63f),iron);
            for(int j=0;j<5;j++)
                Shape(chest,"Oak stave",new(0,-.769f+j*.153f,0),new(1.54f,.145f,.69f),timber);
            Shape(chest,"Base",new(0,-.853f,0),new(1.59f,.103f,.75f),iron);
            Shape(chest,"Rim",new(0,-.109f,0),new(1.59f,.073f,.75f),iron);
            Shape(chest,"Luminous seam",new(0,-.056f,0),new(1.55f,.032f,.707f),light[1]);
            lids[i]=Group(chest,"Hinge",new(0,0,.37f));
            var lid=lids[i];
            Shape(lid,"Lid frame",new(0,.026f,-.37f),new(1.61f,.134f,.76f),iron);
            for(int j=0;j<4;j++)
                Shape(lid,"Lid stave",new(0,.102f,-.094f-j*.183f),new(1.53f,.04f,.174f),timber);
            Shape(lid,"Inset",new(0,-.048f,-.37f),new(1.42f,.021f,.564f),timber);
            for(int s=-1;s<=1;s+=2)
            {
                Shape(chest,"Corner iron",new(.691f*s,-.467f,0),new(.114f,.799f,.742f),iron);
                Shape(lid,"Lid strap",new(.691f*s,.049f,-.37f),new(.116f,.177f,.77f),brass);
                Shape(chest,"Grip",new(.8f*s,-.41f,0),new(.07f,.07f,.39f),brass);
                foreach(float z in new[]{-.16f,.16f})
                    Shape(chest,"Bracket",new(.78f*s,-.41f,z),new(.09f,.162f,.071f),iron);
                foreach(float y in new[]{-.747f,-.47f,-.18f})
                    Shape(chest,"Rivet",new(.69f*s,y,-.374f),new(.047f,.047f,.023f),brass,PrimitiveType.Sphere);
                Shape(chest,"Runner",new(.56f*s,-.909f,0),new(.17f,.067f,.69f),wood);
                Shape(lid,"Inlay",new(0,.126f,-.37f+.245f*s),new(1.26f,.014f,.017f),brass);
                var sign=Group(chest,"Enamel",new(.354f*s,-.455f,-.356f));
                Shape(sign,"Bezel",Vector3.zero,new(.368f,.368f,.018f),brass).localRotation=Quaternion.Euler(0,0,45);
                Shape(sign,"Enamel",new(0,0,-.012f),new(.338f,.338f,.018f),iron).localRotation=Quaternion.Euler(0,0,45);
                void Mark(float x,float y,float a)=>Shape(sign,"Neon",new(x,y,-.032f),new(.033f,.045f,.017f),light[1]).localRotation=Quaternion.Euler(0,0,a);
                for(int j=0;j<=10;j++)
                {
                    float a=(170-23*j)*Mathf.Deg2Rad;
                    Mark(.084f*Mathf.Cos(a),.059f+.081f*Mathf.Sin(a),a*Mathf.Rad2Deg);
                }
                Mark(.017f,-.029f,-40);
                Mark(0,-.058f,0);
                Shape(sign,"Dot",new(0,-.123f,-.032f),new(.045f,.045f,.02f),light[1],PrimitiveType.Sphere);
            }
            Shape(chest,"Lock plate",new(0,-.241f,-.385f),new(.155f,.29f,.03f),iron);
            Shape(lid,"Hasp",new(0,-.067f,-.787f),new(.095f,.241f,.036f),brass);
            Shape(chest,"Lamp",new(0,-.253f,-.411f),new(.06f,.06f,.024f),light[0],PrimitiveType.Sphere);
            reveals[i]=Group(chest,"Prize",new(0,.35f,0));
            for(int j=1;j<skins.Length;j++)
            {
                var preview=Object.Instantiate(skins[j],reveals[i],false);
                preview.transform.localScale=Vector3.one*1.95f;
                previews[i,j]=preview;
            }
        }
    }

    readonly Transform[] fittings=new Transform[7];
    Transform actionHandle,slideSleeve;
    float cycleLeft;
    const float DotHeight=.033f;

    void BuildHardware(Material steel,Material brass,Material glow)
    {
        Transform Rig(NightWatch.Mod mod)
        {
            var t=Group(blaster,mod.ToString(),Vector3.zero);
            fittings[(int)mod]=t;
            t.gameObject.SetActive(false);
            return t;
        }
        var grip=Rig(NightWatch.Mod.Grip);
        Shape(grip,"Clamp",Vector3.zero,new(.062f,.034f,.07f),steel);
        for(int i=0;i<6;i++)
            Shape(grip,"Rib",new(0,-.015f*i,-.003f*i),new(.046f,.008f,.041f),i==0?brass:steel,PrimitiveType.Cylinder);
        var optic=Rig(NightWatch.Mod.Reflex);
        Shape(optic,"Rail",new(0,-.011f,0),new(.059f,.041f,.076f),steel);
        foreach(int s in new[]{-1,1})
            Shape(optic,"Hood",new(s*.026f,.033f,0),new(.006f,.049f,.026f),steel);
        Shape(optic,"Bridge",new(0,.058f,0),new(.058f,.006f,.026f),steel);
        Shape(optic,"Dot",new(0,DotHeight,0),Vector3.one*.0038f,glow,PrimitiveType.Sphere);
        var barrel=Rig(NightWatch.Mod.Barrel);
        Shape(barrel,"Extension",new(0,0,.048f),new(.038f,.074f,.038f),steel,PrimitiveType.Cylinder).localRotation=Quaternion.Euler(90,0,0);
        for(int j=0;j<3;j++)
            Shape(barrel,"Collar",new(0,0,.09f+j*.013f),new(.046f,.003f,.046f),brass,PrimitiveType.Cylinder).localRotation=Quaternion.Euler(90,0,0);
        var stock=Rig(NightWatch.Mod.Stock);
        foreach(int s in new[]{-1,1})
            Shape(stock,"Strut",new(.031f*s,0,-.046f),new(.012f,.02f,.21f),steel);
        Shape(stock,"Pad",new(0,-.026f,-.15f),new(.075f,.103f,.028f),steel);
        Shape(stock,"Cheek rest",new(0,.019f,-.058f),new(.079f,.022f,.138f),brass);
        var draw=Rig(NightWatch.Mod.Quickdraw);
        Shape(draw,"Latch",Vector3.zero,new(.074f,.021f,.064f),steel);
        foreach(int s in new[]{-1,1})
            Shape(draw,"Pull tab",new(.042f*s,0,-.029f),new(.02f,.025f,.055f),brass);
        var drum=Rig(NightWatch.Mod.Drum);
        Shape(drum,"Feed",new(0,.046f,0),new(.044f,.1f,.062f),steel);
        Shape(drum,"Housing",Vector3.zero,new(.171f,.048f,.171f),steel,PrimitiveType.Cylinder).localRotation=Quaternion.Euler(0,0,90);
        Shape(drum,"Hub",Vector3.zero,new(.091f,.052f,.091f),brass,PrimitiveType.Cylinder).localRotation=Quaternion.Euler(0,0,90);
        actionHandle=Group(blaster,"Reciprocating action",Vector3.zero);
        Shape(actionHandle,"Carrier",Vector3.zero,new(.072f,.016f,.034f),steel);
        Shape(actionHandle,"Knob",new(-.043f,0,0),new(.025f,.022f,.026f),brass);
        slideSleeve=Shape(actionHandle,"Slide cover",new(0,.004f,.035f),new(.041f,.036f,.128f),steel);
    }

    void PoseHardware(NightWatch state,int gun,float dt,bool fired)
    {
        ReloadMotion(state,gun);
        var mod=state.Fitted;
        for(int i=1;i<fittings.Length;i++)
            if(fittings[i].gameObject.activeSelf!=(i==(int)mod)) fittings[i].gameObject.SetActive(i==(int)mod);
        var sight=GunOffset+SightPoints[gun]*GunScale;
        var breech=new Vector3(0,sight.y-.041f,.108f);
        bool pistol=gun==0 || gun==5;
        if(fired) cycleLeft=gun==2 || gun==11?.40f:.105f;
        else cycleLeft=Mathf.Max(0,cycleLeft-dt);
        float stroke=Mathf.Sin(Mathf.PI*cycleLeft/(gun==2 || gun==11?.40f:.105f));
        if(state.Reload>0 && state.Reload<.32f) stroke=Mathf.Sin(Mathf.PI*state.Reload/.32f);
        if(pistol && state.Ammo==0 && (state.Reload<=0 || state.Reload>.32f)) stroke=1;
        actionHandle.gameObject.SetActive(gun!=0);
        if(gun==0)
        {
            // A partial reload never racks the slide. On empty, release only
            // after the magazine seats, including with the faster reload perk.
            float progress=state.Reload>0?1-state.Reload/state.ReloadDuration:0;
            float travel=state.Ammo==0
                ?1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.83f,.93f,progress))
                :Mathf.Sin(Mathf.PI*Mathf.Clamp01(cycleLeft/.105f));
            classicSlide.localPosition=Vector3.back*(.046f*travel);
        }
        slideSleeve.gameObject.SetActive(gun==5);
        actionHandle.localPosition=breech-Vector3.forward*(stroke*(gun==2?.09f:.046f));
        if(mod==NightWatch.Mod.None) return;
        var mount=fittings[(int)mod];
        mount.localPosition=AttachmentPosition(gun,mod);
        if(mod==NightWatch.Mod.Drum && state.Reload>0)
            mount.localPosition+=Vector3.down*(.17f*Mathf.Sin(Mathf.PI*state.Reload/state.ReloadDuration));
    }

    Vector3 MuzzleLocal(NightWatch state,int selected)=>muzzles[selected]+
        (state.Fitted==NightWatch.Mod.Barrel?Vector3.forward*.12f:Vector3.zero);

    internal void SettlePreview()
    {
        switchTimer=0;
        lagRot=lagVel=lagTarget=Vector3.zero;
        hasPose=false;
    }

    void DrawGear(NightWatch state)
    {
        int selected=System.Array.IndexOf(NightWatch.Catalogue,state.Current);
        flash.transform.localPosition=MuzzleLocal(state,selected);
        if(gearIndex!=selected)
        {
            skins[gearIndex].SetActive(false);
            gearIndex=selected;
            skins[selected].SetActive(true);
        }
        for(int i=0;i<4;i++)
        {
            var chest=lids[i].parent.gameObject;
            bool live=(int)state.ActiveBox==(int)NightWatch.Site.GardenBox+i;
            chest.SetActive(live);
            if(!live) continue;
            var owner=state.RollOwner;
            float left=(int)owner.Box==(int)NightWatch.Site.GardenBox+i?owner.OfferTime:0;
            float open=left<=0?0:Mathf.Clamp01((11.2f-left)*3);
            lids[i].localRotation=Quaternion.Euler(81*open,0,0);
            var prize=reveals[i];
            prize.gameObject.SetActive(open>0);
            if(open==0) continue;
            prize.localPosition=Vector3.up*(.45f*open+.04f*Mathf.Sin(left*5));
            prize.localRotation=Quaternion.Euler(-9,90+32*Mathf.Sin(left*1.8f),14);
            int next=left>10?1+(int)(left*12)%(NightWatch.Catalogue.Length-1):System.Array.IndexOf(NightWatch.Catalogue,owner.Offer);
            if(displayed[i]==next) continue;
            if(displayed[i]!=0) previews[i,displayed[i]].SetActive(false);
            previews[i,next].SetActive(true);
            displayed[i]=next;
        }
    }
    Vector3 AttachmentPosition(int gun,NightWatch.Mod mod)
    {
        var sight=GunOffset+SightPoints[gun]*GunScale;
        var breech=new Vector3(0,sight.y-.041f,.108f);
        return mod switch
        {
            NightWatch.Mod.Grip=>new Vector3(0,.002f,sight.z*.78f),
            NightWatch.Mod.Reflex=>new Vector3(0,sight.y,.147f),
            NightWatch.Mod.Barrel=>muzzles[gun]-Vector3.forward*.028f,
            NightWatch.Mod.Stock=>breech-new Vector3(0,.027f,.036f),
            NightWatch.Mod.Quickdraw=>breech-new Vector3(0,.018f,.06f),
            _=>new Vector3(0,-.089f,.147f)
        };
    }
}
