using UnityEngine;

public sealed partial class WatchView
{
    readonly Transform[] tokens=new Transform[5];
    readonly TextMesh[] captions=new TextMesh[5];
    readonly Transform[] nameplates=new Transform[5],timers=new Transform[5],halos=new Transform[5];
    readonly Material[] accents=new Material[5];
    static readonly float[] PlateWidth={.69f,.99f,.4f,.69f,.76f};
    readonly Light[] dropLamps=new Light[5];
    readonly Transform[] dropBeams=new Transform[5];
    readonly Material[] dropBeamFaces=new Material[5];
    // Per-prize beacon/lamp colour, range and peak intensity (indexed like NightWatch.Prize).
    static readonly Color[] DropTint={
        new Color(1f,.38f,.18f),new Color(1f,.82f,.28f),new Color(.86f,1f,.34f),new Color(.32f,1f,.8f),new Color(.3f,.7f,1f)
    };
    static readonly float[] DropRange={3.1f,3.1f,3.2f,3.1f,3.1f};
    static readonly float[] DropPower={.19f,.17f,.19f,.17f,.18f};
    readonly GameObject[] sold=new GameObject[NightWatch.Brands.Length];
    Material archGlow,liveGlow;
    Color archBase,liveBase;
    Camera beaconCamera;
    Transform pillar;
    // TextMesh defaults to the GUI shader, which draws through walls. Dress every
    // world-space label with a depth-tested font shader so text is hidden by walls.
    static Material signFace;
    static void Drape(TextMesh label)
    {
        if(label==null) return;
        if(signFace==null)
        {
            var shader=Resources.Load<Shader>("OplooSign");
            if(shader==null) return;
            signFace=new Material(shader);
            signFace.SetFloat("_Boost",.84f);
            signFace.SetFloat("_Cutoff",.35f);
            signFace.SetFloat("_Outline",.19f);
            signFace.SetColor("_OutlineColor",new Color(.02f,.02f,.02f,.9f));
        }
        // The built-in font atlas can be rebuilt as glyphs are added, so refresh the shared
        // lookup texture on every dress call (build time only, never per frame).
        var face=label.font && label.font==NightOverlay.Lettering?LetterFace(label.font):signFace;
        if(label.font!=null && label.font.material!=null)
            face.SetTexture("_MainTex",label.font.material.mainTexture);
        var painter=label.GetComponent<MeshRenderer>();
        if(painter!=null)
        {
            painter.sharedMaterial=face;
            painter.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            painter.receiveShadows=true;
        }
    }
    // Baked scene labels (the churchyard inscriptions) carry a serialized material; dress
    // them at start-up too so every world text shares the live font atlas and depth test.
    static void DrapeAll()
    {
        foreach(var label in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            Drape(label);
    }
    static TextMesh Sign(Transform parent,Vector3 position,string text,float size,Color color,float emission=0)
    {
        var label=Group(parent,"Decal",position).gameObject.AddComponent<TextMesh>();
        label.anchor=TextAnchor.MiddleCenter;
        label.alignment=TextAlignment.Center;
        label.fontSize=64;
        label.characterSize=size;
        label.color=color;
        label.text=text;
        Drape(label);
        if(emission>0)
        {
            // Keep the shared font atlas when the dynamic font is refreshed.
            var properties=new MaterialPropertyBlock();
            properties.SetFloat("_Emission",emission);
            label.GetComponent<MeshRenderer>().SetPropertyBlock(properties);
        }
        return label;
    }
    Transform MountProp(Transform parent,string path,Material[] palette,float scale,float y=0,float z=0)
    {
        var root=Group(parent,path.Substring(path.LastIndexOf('/')+1),Vector3.zero);
        var asset=Resources.Load<GameObject>(path);
        if(asset==null) return root;
        var model=Object.Instantiate(asset,root,false);
        model.transform.localPosition=new Vector3(0,y,z);
        model.transform.localRotation=PropMount;
        model.transform.localScale=Vector3.one*scale;
        foreach(var filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            var painter=filter.GetComponent<MeshRenderer>();
            if(painter==null) continue;
            painter.sharedMaterials=palette;
            painter.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            painter.receiveShadows=false;
        }
        return root;
    }
    Material Tint(Material source,Color colour,float glow=0f)
    {
        var m=new Material(glow>0f?Resources.Load<Material>("Glow"):source){color=colour};
        if(glow>0f)
        {
            m.SetColor("_EmissionColor",colour*glow);
            m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
        }
        return m;
    }
    // Props are authored front +Z like the guns; the pickups keep the half turn.
    static readonly Quaternion PropMount=Quaternion.Euler(0,180,0);
    // A drink machine in the colour of its brand. Returns the lamp that burns while the drink is for sale.
    static GameObject DrinkMachine(Transform machine,string brand,Color colour,string price,Material lamp)
    {
        var model=GunMesh.Get("cola");
        colour=new Color(Mathf.Min(1,colour.r),Mathf.Min(1,colour.g),Mathf.Min(1,colour.b));
        model.Machine(machine,"body",null,false);
        model.Machine(machine,"paint",model.Dyed(colour));
        model.Machine(machine,"bottles",model.Dyed(Color.Lerp(colour,Color.white,.25f)));
        var window=Finish(new Color(1f,.80f,.52f),"Graphite",.5f);
        var board=Finish(Face(brand).board,"Graphite",.45f);
        machineLamps.Add((window,.5f));
        machineLamps.Add((board,.5f));
        model.Machine(machine,"glowback",window);
        model.Machine(machine,"glowsign",board);
        model.Machine(machine,"frontGlass");
        MachineFace(machine,brand);
        Sign(machine,new(.33f,.02f,.008f),price,.0115f,Color.white);
        return model.Machine(machine,"ready",lamp).gameObject;
    }

    void BuildRewards(Material iron,Material white,Material brass,Material[] tints)
    {
        machineLamps.RemoveAll(l=>!l.lamp);
        for(int i=0;i<NightWatch.Brands.Length;i++)
        {
            var p=NightWatch.Sites[(int)NightWatch.Site.Oranje+i];
            var machine=Group(root,NightWatch.Brands[i],p);
            machine.rotation=Quaternion.LookRotation(NightWatch.MachineBack(NightWatch.Site.Oranje+i));
            var col=machine.gameObject.AddComponent<BoxCollider>();
            col.center=new(0,-.17f,.39f);
            col.size=new(1.09f,2.1f,.68f);
            sold[i]=DrinkMachine(machine,NightWatch.Brands[i],tints[i].color,NightWatch.Prices[i].ToString(),white);
        }
        // Juggernog closes the narrow passage left of the house.
        var jug=Group(root,"Juggernog",NightWatch.Sites[(int)NightWatch.Site.Cabinet]);
        jug.rotation=Quaternion.LookRotation(NightWatch.MachineBack(NightWatch.Site.Cabinet));
        var jugCol=jug.gameObject.AddComponent<BoxCollider>();
        jugCol.center=new(0,-.17f,.34f);
        jugCol.size=new(1.09f,2.1f,.66f);
        // Metal infill closes the gaps to the house and the boundary fence.
        foreach(float side in new[]{-1f,1f})
        {
            var post=Group(jug,"Side passage post",new(side*.82f,-.15f,.4f));
            post.gameObject.AddComponent<BoxCollider>().size=new(.56f,2.2f,.32f);
            for(int j=0;j<4;j++)
                Shape(post,"Slat",new((j-1.5f)*.14f,0,0),new(.135f,2.2f,.28f),iron);
            foreach(float y in new[]{-.76f,.76f})
                Shape(post,"Rail",new(0,y,-.15f),new(.56f,.09f,.055f),brass);
        }
        DrinkMachine(Group(jug,"Machine",new(0,0,-.05f)),"JUGGERNOG",new Color(.72f,.11f,.10f),
            NightWatch.CabinetCost.ToString(),white);
        // Drops must read from across a dark yard: brighter base colours plus a modest
        // emission lift (kept under the 1.18 night bloom threshold) and a matching lamp.
        var dropPalettes=new[]{
            new[]{Tint(iron,new Color(.13f,.06f,.025f),.1f),Tint(white,new Color(.81f,.65f,.49f,1),.25f),Tint(white,new Color(1f,.89f,.7f,1),.35f),Tint(white,new Color(1f,.065f,.012f,1),1.25f)},
            new[]{Tint(iron,new Color(.10f,.047f,.023f),.12f),Tint(brass,new Color(1f,.88f,.36f,1),.5f),Tint(brass,new Color(.94f,.49f,.095f,1),.33f),Tint(white,new Color(1f,.94f,.48f,1),.6f)},
            new[]{Tint(iron,new Color(.13f,.15f,.12f),.12f),Tint(iron,new Color(.22f,.33f,.14f),.2f),Tint(white,new Color(.9f,1f,.44f,1),.55f),Tint(white,new Color(1f,.86f,.38f,1),.6f)},
            new[]{Tint(iron,new Color(.11f,.17f,.17f),.1f),Tint(white,new Color(.13f,.36f,.28f),.19f),Tint(brass,new Color(.99f,.61f,.19f,1),.27f),Tint(white,new Color(.42f,1f,.76f,1),.6f)}
        };
        string[] dropProps={"Items/instakill","Items/doublepoints","Items/nuke","Items/maxammo"};
        // Pack-a-Punch: the hall gantry runs on mill power.
        gantry=Group(root,"Pack-a-Punch",NightWatch.Sites[(int)NightWatch.Site.Pack]);
        gantry.rotation=NightWatch.PackRotation;
        archBase=new Color(.13f,.72f,.73f);
        liveBase=new Color(.96f,.63f,.2f);
        archGlow=Finish(archBase,"Graphite");
        liveGlow=Finish(liveBase,"Graphite");
        var press=GunMesh.Get("punch");
        press.Machine(gantry,"body",null,false);
        press.Machine(gantry,"glowbulbs",archGlow);
        press.Machine(gantry,"glowcoil",archGlow);
        press.Machine(gantry,"glowchamber",liveGlow);
        Lettered(gantry,new(0,.505f,-.378f),"PACK-A-PUNCH",.021f,new Color(1,.92f,.72f));
        BuildPress();
        pillar=Shape(root,"Weapon box • sky beam",Vector3.zero,Vector3.one,
            new Material(Resources.Load<Shader>("OplooBeacon")),PrimitiveType.Cylinder);
        var filter=pillar.GetComponent<MeshFilter>();
        filter.mesh.bounds=new Bounds(new(0,52,0),new(12,110,12));
        pillar.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        var backing=Tint(iron,new Color(.024f,.043f,.055f),.09f);
        var dial=new HouseMesh();
        for(int j=0;j<8;j++)
            dial.Ring(Vector3.zero,Vector3.back,.235f,.225f,45*j,45*j+37,.005f);
        for(int i=0;i<tokens.Length;i++)
        {
            var token=tokens[i]=Group(root,"Round drop",Vector3.zero);
            for(int k=0;k<4;k++)
                MountProp(token,dropProps[k],dropPalettes[k],.92f).gameObject.SetActive(false);
            var hammer=Group(token,"Carpenter",Vector3.zero);
            Shape(hammer,"Handle",Vector3.zero,new(.069f,.55f,.07f),brass);
            Shape(hammer,"Head",Vector3.up*.21f,new(.34f,.13f,.14f),white);
            Shape(hammer,"Rubber grip",new(0,-.17f,0),new(.082f,.16f,.083f),iron);
            for(int j=0;j<3;j++)
                Shape(hammer,"Grip inlay",new(0,-.225f+.05f*j,0),new(.085f,.009f,.087f),brass);
            Shape(hammer,"Poll",new(.18f,.21f,0),new(.046f,.144f,.15f),brass);
            var enamel=Tint(white,DropTint[4],.48f);
            Shape(hammer,"Steel collar",new(0,.122f,0),new(.091f,.052f,.094f),iron);
            Shape(hammer,"Blue wrap",new(0,.082f,0),new(.08f,.028f,.082f),enamel);
            for(int side=-1;side<=1;side+=2)
            {
                var claw=Shape(hammer,"Split claw",new(-.202f,.18f,side*.039f),new(.13f,.043f,.042f),iron);
                claw.localRotation=Quaternion.Euler(0,0,31);
                Shape(hammer,"Enamel inset",new(0,.21f,side*.072f),new(.19f,.044f,.008f),enamel);
            }
            hammer.localScale=Vector3.one*.86f;
            hammer.gameObject.SetActive(false);
            captions[i]=Sign(token,new(0,.36f,0),"",.016f,Color.white,.52f);
            var label=captions[i].transform;
            accents[i]=Tint(white,DropTint[i],.8f);
            nameplates[i]=Shape(label,"Enamel",new(0,0,.014f),Vector3.one,backing);
            timers[i]=Shape(label,"Time remaining",Vector3.zero,Vector3.one,accents[i]);
            halos[i]=Group(token,"Pickup marker",Vector3.zero);
            dial.Attach(halos[i],"Segments",accents[i],false);
            // A pocket lamp and a slim ground-to-head beacon per slot: created once, driven
            // from DrawRewards (never parented to the spinning pickup).
            var lamp=new GameObject("Drop light "+(i+1)).AddComponent<Light>();
            lamp.transform.SetParent(root,false);
            lamp.type=LightType.Point;
            lamp.shadows=LightShadows.None;
            lamp.range=DropRange[0];
            lamp.intensity=0f;
            lamp.enabled=false;
            dropLamps[i]=lamp;
            var beam=Shape(root,"Drop beacon "+(i+1),Vector3.zero,Vector3.one,
                new Material(Resources.Load<Shader>("OplooBeacon")),PrimitiveType.Cylinder);
            beam.GetComponent<MeshFilter>().mesh.bounds=new Bounds(new Vector3(0,2f,0),new Vector3(3f,6f,3f));
            var beamFace=beam.GetComponent<Renderer>();
            beamFace.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            beamFace.receiveShadows=false;
            dropBeamFaces[i]=beamFace.sharedMaterial;
            dropBeamFaces[i].SetFloat("_Height",3.4f);
            dropBeamFaces[i].SetFloat("_Width",.15f);
            dropBeamFaces[i].SetFloat("_Spread",.06f);
            dropBeamFaces[i].SetFloat("_Alpha",0f);
            dropBeams[i]=beam;
            beam.gameObject.SetActive(false);
        }
    }

    void DrawRewards(NightWatch state)
    {
        for(int i=0;i<sold.Length;i++) sold[i].SetActive(!state.Has(i));
        // The arch energises with the generator ramp (see MillPower.DrawMill) and turns gold once packed.
        float glow=powerLevel;
        DrawMachineLamps();
        float arc=.82f+.18f*Mathf.Sin(Time.time*7.3f)*Mathf.Sin(Time.time*2.1f+1.3f);
        void Drive(Material m,Color tint,float level)
        {
            m.SetColor("_Tint",tint);
            m.SetFloat("_Glow",Mathf.LerpUnclamped(.06f,1.7f,level));
        }
        DrawPress(state);
        float heat=1+1.1f*pressHeat*(.75f+.25f*Mathf.Sin(Time.time*31));
        Drive(archGlow,archBase,glow*arc*heat);
        Drive(liveGlow,pressHeat>0?Color.Lerp(archBase,PackTint,pressHeat):state.Packed?liveBase:archBase,glow*arc*heat);
        // The chest hangs .24 below its site and its lid tops out near -.11, so the
        // beam has to start at the lid instead of floating a metre above the box.
        // Project the entire beam inside the weather-dependent far plane without changing its angle.
        var eye=beaconCamera.transform.position;
        var delta=NightWatch.Sites[(int)state.ActiveBox]-Vector3.up*.10f-eye;
        float scale=Mathf.Min(1,beaconCamera.farClipPlane*.94f/(delta.magnitude+110));
        pillar.position=eye+delta*scale;
        pillar.localScale=Vector3.one*scale;
        // Over an open box it starts above the weapon, which would drown in it.
        var sky=pillar.GetComponent<Renderer>().sharedMaterial;
        sky.SetFloat("_Clear",.8f*boxOpen);
        sky.SetFloat("_Alpha",1-.18f*boxOpen);
        for(int i=0;i<tokens.Length;i++)
        {
            var token=tokens[i];
            bool live=i<state.Pickups.Count;
            token.gameObject.SetActive(live);
            if(!live)
            {
                dropLamps[i].enabled=false;
                if(dropBeams[i].gameObject.activeSelf) dropBeams[i].gameObject.SetActive(false);
                continue;
            }
            var pickup=state.Pickups[i];
            int kind=(int)pickup.kind;
            token.position=pickup.point+Vector3.up*(.64f+.06f*Mathf.Sin(pickup.life*4));
            var sight=Vector3.ProjectOnPlane(token.position-actor.position,Vector3.up);
            if(sight.sqrMagnitude>.001f) captions[i].transform.rotation=Quaternion.LookRotation(sight);
            for(int k=0;k<NightWatch.PrizeNames.Length;k++)
            {
                var child=token.GetChild(k);
                child.gameObject.SetActive(k==kind);
                if(k==kind)
                {
                    // Show the face of the medal and skull even as the player circles them.
                    float turn=16*Mathf.Sin(2*pickup.life)+captions[i].transform.eulerAngles.y;
                    child.localRotation=Quaternion.Euler(0,turn,kind==2 || kind==4?24:0);
                }
            }
            // Stack labels when consecutive drops land within a label width.
            float height=.54f;
            for(int j=0;j<i;j++)
                if((tokens[j].position-token.position).sqrMagnitude<1.3f)
                    height=Mathf.Max(height,captions[j].transform.position.y-token.position.y+.16f);
            captions[i].transform.localPosition=Vector3.up*height;
            captions[i].text=NightWatch.PrizeNames[kind];
            captions[i].color=Color.Lerp(DropTint[kind],Color.white,.76f);
            float width=PlateWidth[kind],remaining=Mathf.Clamp01(pickup.life/NightWatch.Pickup.Lifetime);
            nameplates[i].localScale=new(width,.143f,.012f);
            timers[i].localScale=new(width*remaining,.012f,.008f);
            timers[i].localPosition=new(width*(remaining-1)*.5f,-.065f,.003f);
            accents[i].color=DropTint[kind];
            accents[i].SetColor("_EmissionColor",DropTint[kind]*.65f);
            halos[i].localRotation=Quaternion.Euler(90,Time.time*26,0);
            halos[i].localPosition=Vector3.down*.42f;
            token.localScale=Vector3.one*(pickup.life<11.5f?.85f+.15f*Mathf.Sin(pickup.life*16):1);
            // Lamp and beacon breathe gently and fade out over the last four seconds.
            float fade=Mathf.Clamp01(pickup.life/4f);
            float beat=.82f+.18f*Mathf.Sin(Time.time*3.4f+i*1.7f);
            var lamp=dropLamps[i];
            lamp.enabled=fade>.01f;
            if(lamp.enabled)
            {
                lamp.transform.position=pickup.point+Vector3.up*.55f;
                lamp.color=DropTint[kind];
                lamp.range=DropRange[kind];
                lamp.intensity=DropPower[kind]*beat*fade;
            }
            bool show=fade>.01f;
            var beam=dropBeams[i];
            if(beam.gameObject.activeSelf!=show) beam.gameObject.SetActive(show);
            if(show)
            {
                beam.position=pickup.point+Vector3.up*1.31f;
                var tint=DropTint[kind];
                dropBeamFaces[i].SetColor("_Color",new Color(tint.r*1.1f,tint.g*1.1f,tint.b*1.1f,1f));
                dropBeamFaces[i].SetFloat("_Alpha",fade*(.5f+.12f*Mathf.Sin(Time.time*2.6f+i*1.3f)));
            }
        }
    }
}
