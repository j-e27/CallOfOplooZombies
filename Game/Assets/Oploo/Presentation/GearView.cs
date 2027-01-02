using UnityEngine;

public sealed partial class WatchView
{
    const int BoxPlaces=NightWatch.LastBox-NightWatch.Site.GardenBox+1;
    readonly Transform[] lids=new Transform[BoxPlaces],reveals=new Transform[BoxPlaces];
    readonly GameObject[] skins=new GameObject[NightWatch.Catalogue.Length];
    readonly AudioClip[] voices=new AudioClip[NightWatch.Catalogue.Length];
    readonly Vector3[] muzzles=new Vector3[NightWatch.Catalogue.Length];
    readonly GunMesh[] guns=new GunMesh[NightWatch.Catalogue.Length];
    readonly GunAction[] actions=new GunAction[NightWatch.Catalogue.Length];
    readonly Transform[] models=new Transform[NightWatch.Catalogue.Length];
    readonly System.Collections.Generic.Dictionary<string,Transform>[] moving=
        new System.Collections.Generic.Dictionary<string,Transform>[NightWatch.Catalogue.Length];
    readonly Vector3[] aimTargets=new Vector3[NightWatch.Catalogue.Length],reflexTargets=new Vector3[NightWatch.Catalogue.Length],scopeTargets=new Vector3[NightWatch.Catalogue.Length];
    readonly GameObject[,] previews=new GameObject[BoxPlaces,NightWatch.Catalogue.Length];
    readonly int[] displayed=new int[BoxPlaces];
    readonly Light[] prizeLamps=new Light[BoxPlaces];
    float boxOpen;          // how far the lid of the live box is up, 0 to 1
    int gearIndex;
    // Weapons are modelled at true scale: muzzle +Z, up +Y, origin on the bore above the trigger.
    // The whole view model is drawn at about a third of that size, a third of the distance away,
    // so that it stays inside the player's own capsule.
    const float GunScale=.88f;
    static readonly Vector3 GunOffset=new(0,-.004f,.07f);
    static Vector3 Units(Vector3 metres)=>GunOffset+metres*GunScale;
    // Where a weapon is carried, metres from the eye to the trigger.
    static readonly Vector3 PistolCarry=new(.078f,-.083f,.32f),SmallCarry=new(.100f,-.113f,.36f),LongCarry=new(.105f,-.120f,.38f),SniperCarry=new(.112f,-.128f,.48f),StaffCarry=new(.125f,-.135f,.47f),HeavyCarry=new(.112f,-.128f,.50f),
        // Their thick butts would otherwise reach the near plane in full view.
        BullpupCarry=new(.112f,-.142f,.46f);
    static Vector3 Carry(int gun)=>IsWindGun(gun)?StaffCarry:gun switch
    {
        0 or 5 or 6 or 13 or 15 or 31 or 32=>PistolCarry,
        1 or 7 or 12 or 16 or 23 or 33 or 34=>SmallCarry,
        11=>SniperCarry,
        22 or 30=>HeavyCarry,
        24 or 28=>BullpupCarry,
        _=>LongCarry
    };
    const float DotHeight=.0274f,ScopeHeight=.034f;      // line of sight above the rail, as modelled
    static bool IsPistol(int gun)=>gun is 0 or 5 or 6 or 13 or 15 or 31 or 32;
    // Sights are drawn larger than life, so that you see more than a frame through them.
    static float SightSize(int gun,NightWatch.Mod mod)=>mod==NightWatch.Mod.Scope?1.2f:IsPistol(gun)?1.25f:1.5f;
    // A tall rear sight would stand in the window, so a block lifts the attachment over it.
    static float SightLift(GunMesh gun,int index)=>IsPistol(index)?0:Mathf.Max(0,gun.At("rear").y-.016f-gun.At("optic").y);

    static Transform Group(Transform parent,string name,Vector3 position)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false);
        t.localPosition=position;
        return t;
    }

    void Mount(int i)
    {
        string key=NightWatch.Catalogue[i].Key;
        var gun=guns[i]=GunMesh.Get(key);
        actions[i]=new GunAction(key,gun.anchors);
        var root=Group(blaster,key,Vector3.zero);
        var model=models[i]=gun.Build(root,"Model");
        model.localPosition=GunOffset;
        model.localScale=Vector3.one*GunScale;
        moving[i]=new System.Collections.Generic.Dictionary<string,Transform>();
        foreach(Transform part in model) moving[i][part.name]=part;
        skins[i]=root.gameObject;
        muzzles[i]=Units(gun.At("muzzle")+Vector3.forward*.02f);
        SolveAim(i);
    }

    // Puts the line of sight on the camera axis. The back of the weapon and the wrist behind
    // the grip stay far enough away that neither fills the view nor meets the near plane.
    void SolveAim(int i)
    {
        var gun=guns[i];
        bool pistol=actions[i].pistol;
        Vector3 Place(float height,float rear,float relief)
        {
            float z=Mathf.Max((pistol?.40f:relief)-rear,.25f-gun.At("back").z);
            if(!pistol) z=Mathf.Max(z,.30f-HandPose.For(NightWatch.Catalogue[i].Key)[0].at.z);
            return new Vector3(0,-height,z)*GunScale-GunOffset;
        }
        var notch=gun.At("rear");
        // Hold the tip just below the shot, even on guns with a taller rear leaf.
        var post=gun.At("front",notch);
        aimTargets[i]=Place(post.y+.0005f,notch.z,.27f);
        // These look over the gun from close by: its back and the wrist drop out below the view.
        Vector3 Over(float height,float relief,NightWatch.Mod mod)
        {
            var rail=gun.At("optic");
            return new Vector3(0,-rail.y-SightLift(gun,i)-height*SightSize(i,mod),Mathf.Max(relief-rail.z,.20f))*GunScale-GunOffset;
        }
        reflexTargets[i]=Over(DotHeight,pistol?.33f:.27f,NightWatch.Mod.Reflex);
        scopeTargets[i]=Over(ScopeHeight,.30f,NightWatch.Mod.Scope);
    }

    void BuildGear(Material iron,Material wood,Material brass,Material[] light)
    {

        BuildHardware();
        voices[0]=zap;
        for(int i=0;i<NightWatch.Catalogue.Length;i++)
        {
            var item=NightWatch.Catalogue[i];
            if(i>0)
                voices[i]=Tone(item.Name,new[]{0,325,76,185,470,235,150,262,196,392,110,494,346,620,130,250,290,180,140,155,84,440,520,300,360,120,210,230,410,100,480,285,365,200,315,210,125,72,270}[i],item.Interval+.1f,.42f);
            Mount(i);
            if(i>0) skins[i].SetActive(false);
        }
        for(int i=0;i<NightWatch.WallGuns.Length;i++)
        {
            int gun=NightWatch.WallGuns[i];
            var p=NightWatch.Sites[(int)NightWatch.Site.HouseWall+i];
            Vector3 n=(NightWatch.Site.HouseWall+i) switch {
                NightWatch.Site.HouseWall=>Vector3.right,
                NightWatch.Site.MillWall=>NightWatch.MillRotation*Vector3.right,
                NightWatch.Site.ChoirWall=>NightWatch.Aisle,
                NightWatch.Site.BikeShopWall=>new Vector3(-.8f,0,-.6f),
                NightWatch.Site.HallWall=>-NightWatch.HallFront,
                _=>Vector3.forward
            };
            var board=Group(root,"Wall • "+NightWatch.Catalogue[gun].Name,p);
            board.rotation=Quaternion.LookRotation(n);
            // Old planks against the wall, with the gun drawn around in chalk.
            var planks=new HouseMesh();
            for(int j=0;j<4;j++)
            {
                float width=1.58f+.05f*((i*3+j*5)%4),lean=.5f*((i+j*2)%3-1);
                var turn=Quaternion.Euler(0,0,lean);
                planks.Box(new(.02f*((i+j)%3-1),-.285f+.19f*j,.082f-.004f*(j%2)),turn*Vector3.right*width,turn*Vector3.up*.182f,Vector3.forward*.03f);
            }
            foreach(int s in new[]{-1,1}) planks.Box(new(s*.62f,0,.103f),new(.09f,.74f,.03f));
            planks.Attach(board,"Planks",Finish(new Color(.42f,.33f,.24f),"Timber"));
            var spot=new GameObject("Display light").AddComponent<Light>();
            spot.transform.SetParent(board,false);
            spot.transform.localPosition=new(0,.5f,-.62f);
            spot.type=LightType.Point;
            spot.color=new Color(1f,.93f,.82f);
            spot.range=1.7f;
            spot.intensity=.85f;
            spot.shadows=LightShadows.None;
            // The weapon itself at a little over life size, on two brackets.
            var bounds=guns[gun].bounds;
            float size=1.24f/bounds.size.z;
            var facing=Quaternion.Euler(0,90,0);
            var display=guns[gun].Build(board,"Display");
            display.localScale=Vector3.one*size;
            display.localRotation=facing;
            display.localPosition=new Vector3(0,.045f,-.062f)-facing*bounds.center*size;
            // Two nails carry it. The price stands below.
            foreach(int s in new[]{-1,1}) Shape(board,"Nail",new(s*.24f,.045f+bounds.size.y*size*.1f,.02f),new(.012f,.012f,.11f),iron);
            Chalk(board,NightWatch.Catalogue[gun].Key,bounds,size,new(0,.045f,.061f));
            Sign(board,new(0,-.30f,.058f),NightWatch.Catalogue[gun].Price.ToString(),.0155f,ChalkWhite);
        }
        var crate=GunMesh.Get("crate");
        for(int i=0;i<BoxPlaces;i++)
        {
            var chest=Group(root,"Random box",NightWatch.Sites[(int)NightWatch.Site.GardenBox+i]-Vector3.up*.24f);
            chest.rotation=Quaternion.Euler(0,NightWatch.BoxYaw(NightWatch.Site.GardenBox+i),0);
            var block=chest.gameObject.AddComponent<BoxCollider>();
            block.center=new(0,-.42f,0);block.size=new(1.59f,1,.76f);
            // Modelled at a quarter of its size, front at +X.
            Transform Crate(Transform parent,string part)
            {
                var piece=crate.Part(parent,part);
                piece.localScale=Vector3.one*4;
                piece.localRotation=Quaternion.Euler(0,90,0);
                var skin=piece.GetComponent<MeshRenderer>();
                skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
                if(part=="glow") skin.sharedMaterial=light[1];
                return piece;
            }
            foreach(string part in new[]{"body","glow"}) Crate(chest,part).localPosition=new(0,-.018f,0);
            lids[i]=Group(chest,"Hinge",new(0,-.018f,.368f));
            Crate(lids[i],"lid");
            reveals[i]=Group(chest,"Prize",new(0,.35f,0));
            // Shows the weapon off from the side of the player.
            var lamp=prizeLamps[i]=new GameObject("Prize light").AddComponent<Light>();
            lamp.transform.SetParent(chest,false);
            lamp.transform.localPosition=new(0,1.05f,-.75f);
            lamp.type=LightType.Point;
            lamp.color=new Color(.93f,.96f,1f);
            lamp.range=1.9f;
            lamp.shadows=LightShadows.None;
            for(int j=1;j<skins.Length;j++)
            {
                var preview=Object.Instantiate(skins[j],reveals[i],false);
                // Small arms are shown a little larger, so that each reads at a glance.
                float length=guns[j].bounds.size.z;
                float size=(.42f+.72f*length)/(GunScale*length);
                preview.transform.localScale=Vector3.one*size;
                preview.transform.localPosition=-Units(guns[j].bounds.center)*size;
                previews[i,j]=preview;
            }
        }
    }

    static readonly Color ChalkWhite=new(.70f,.69f,.64f);
    Material chalk;
    // A crumbly line around the side view of a gun, which looks to the right like the gun in front of it.
    void Chalk(Transform board,string key,Bounds bounds,float size,Vector3 centre)
    {
        const float Step=.0085f;
        const int Inner=2,Outer=4,Margin=Outer+1;
        var metal=GunMesh.Side(key,bounds,Step/size,Margin);
        int wide=metal.GetLength(0),high=metal.GetLength(1);
        var random=new System.Random(key.Length*31+key[0]);
        var line=new HouseMesh();
        for(int y=0;y<high;y++)
        {
            int start=-1;
            for(int x=0;x<=wide;x++)
            {
                bool drawn=false;
                if(x<wide && !metal[x,y] && random.Next(9)>0)
                {
                    int nearest=99;
                    for(int a=-Outer;a<=Outer;a++) for(int b=-Outer;b<=Outer;b++)
                        if(x+a>=0 && x+a<wide && y+b>=0 && y+b<high && metal[x+a,y+b]) nearest=Mathf.Min(nearest,a*a+b*b);
                    drawn=nearest>Inner*Inner && nearest<=Outer*Outer;
                }
                if(drawn && start<0) start=x;
                if(drawn || start<0) continue;
                float x0=(start-wide*.5f)*Step,x1=(x-wide*.5f)*Step,y0=(y-high*.5f)*Step;
                line.Face(centre+new Vector3(x0,y0,0),centre+new Vector3(x1,y0,0),centre+new Vector3(x1,y0+Step,0),centre+new Vector3(x0,y0+Step,0),Vector3.back);
                start=-1;
            }
        }
        if(!chalk) chalk=Finish(ChalkWhite,"Render");
        line.Attach(board,"Chalk",chalk,false);
    }

    readonly Transform[] fittings=new Transform[(int)NightWatch.LastMod+1];
    int fittedGun=-1;
    NightWatch.Mod fittedMod;

    // One attachment, not yet on a gun.
    internal static Transform BuildFitting(Transform parent,NightWatch.Mod mod)
    {
        var kit=GunMesh.Get("kit");
        string name=mod.ToString();
        var t=Group(parent,name+" fitting",Vector3.zero);
        // A sniper rifle already carries its scope, so the variable one shows nothing new.
        if(kit.parts.ContainsKey(name)) kit.Part(t,name);
        if(kit.parts.ContainsKey(name+"Glass")) kit.Part(t,name+"Glass");
        if(mod is NightWatch.Mod.Reflex or NightWatch.Mod.Scope) kit.Part(t,"Riser");
        return t;
    }
    void BuildHardware()
    {
        for(int i=1;i<fittings.Length;i++)
        {
            var t=fittings[i]=BuildFitting(blaster,(NightWatch.Mod)i);
            t.gameObject.SetActive(false);
        }
    }

    // Where a foregrip fits under each handguard: height and distance ahead of the trigger.
    static readonly Vector2[] GripMount={new(-.024f,.062f),new(-.033f,.222f),new(-.055f,.285f),new(-.031f,.255f),new(-.038f,.285f),
        new(-.024f,.062f),new(-.024f,.062f),new(-.021f,.200f),new(-.035f,.285f),new(-.029f,.300f),new(-.057f,.222f),new(-.045f,.265f),new(-.018f,.235f),new(-.024f,.062f),new(-.045f,.200f),
        new(-.029f,.062f),new(-.017f,.215f),new(-.031f,.250f),new(-.027f,.285f),new(-.027f,.270f),new(-.032f,.255f),new(-.026f,.290f),new(-.043f,.275f),new(-.052f,.092f),new(-.054f,.104f),new(-.049f,.215f),
        new(-.025f,.210f),new(-.026f,.222f),new(-.043f,.180f),new(-.045f,.215f),new(-.021f,.215f),new(-.0095f,.062f),new(-.0205f,.050f),
        new(-.020f,.134f),new(-.033f,.048f),new(-.0285f,.180f),new(-.031f,.210f)};

    // Hangs an attachment on a weapon. It goes on the part that carries it, so a sight rides the
    // slide of a pistol and a drum leaves with the magazine. Returns false where nothing shows.
    internal static bool Attach(Transform fitting,Transform model,GunMesh gun,int index,NightWatch.Mod mod)
    {
        bool pistol=IsPistol(index),sight=mod is NightWatch.Mod.Reflex or NightWatch.Mod.Scope;
        bool inGrip=index==12 || index==23;       // the magazine goes in through the grip
        var mag=model.Find("mag");
        var carrier=sight && model.Find("slide")?model.Find("slide"):
            (mod==NightWatch.Mod.Drum || mod==NightWatch.Mod.Quickdraw) && mag?mag:
            mod==NightWatch.Mod.Grip && model.Find("pump")?model.Find("pump"):
            (mod==NightWatch.Mod.Grip || mod==NightWatch.Mod.Barrel) && model.Find("barrel")?model.Find("barrel"):
            mod==NightWatch.Mod.Stock && model.Find("stock")?model.Find("stock"):model;
        fitting.SetParent(carrier,false);
        var way=gun.At("magdir",Vector3.down).normalized;
        var down=Quaternion.FromToRotation(Vector3.down,way);
        var at=mod switch
        {
            NightWatch.Mod.Grip=>new Vector3(0,GripMount[index].x,GripMount[index].y),
            NightWatch.Mod.Reflex or NightWatch.Mod.Scope=>gun.At("optic")+Vector3.up*SightLift(gun,index),
            NightWatch.Mod.Zoom=>Vector3.zero,
            NightWatch.Mod.Barrel=>gun.At("muzzle"),
            NightWatch.Mod.Stock=>gun.At("comb"),
            NightWatch.Mod.Quickdraw=>gun.At("magend"),
            _=>pistol || inGrip?gun.At("magend")-way*(pistol?.018f:.030f):gun.At("magtop")-way*.004f
        };
        bool along=mod==NightWatch.Mod.Quickdraw || mod==NightWatch.Mod.Drum && (pistol || inGrip);
        fitting.SetLocalPositionAndRotation(at,along?down:Quaternion.identity);
        fitting.localScale=mod==NightWatch.Mod.Grip && (pistol || index==7 || inGrip || index==24) || mod==NightWatch.Mod.Drum && pistol?Vector3.one*.62f:Vector3.one;
        if(sight)
        {
            float size=SightSize(index,mod),lift=SightLift(gun,index);
            fitting.localScale=Vector3.one*size;
            var riser=fitting.Find("Riser");
            riser.gameObject.SetActive(lift>0);
            // Modelled 10 mm deep. It reaches a little into the gun, so no gap shows.
            riser.localScale=new Vector3(1/size,(lift+.003f)/.010f/size,1/size);
        }
        // A revolver, a pump gun and a double barrel have no magazine to change, that of the P90 lies on top
        // and that of the Sten sticks out sideways.
        // A pistol has no stock.
        bool shows=!(index is 2 or 6 or 24 or 25 && (mod==NightWatch.Mod.Drum || mod==NightWatch.Mod.Quickdraw)) &&
            !(index==33 && mod==NightWatch.Mod.Drum) && !(pistol && mod==NightWatch.Mod.Stock) && mod!=NightWatch.Mod.Zoom;
        bool drum=mod==NightWatch.Mod.Drum && shows;
        // The drum takes the place of the box magazine. In a pistol grip it hangs from the magazine.
        if(mag && mag.TryGetComponent<MeshRenderer>(out var box)) box.enabled=!drum || pistol || inGrip;
        return shows;
    }

    int chargePainted=-1;
    readonly int[] dressed=new int[NightWatch.Catalogue.Length];
    // The gun in the hand after the Pack-a-Punch: new steel, or another charge in a wonder weapon.
    void ChargeColour(System.Collections.Generic.Dictionary<string,Transform> parts,bool packed)
    {
        int finish=packed?-2:OplooSave.Current.FinishFor(poseGear);
        if(dressed[poseGear]!=finish)
        {
            dressed[poseGear]=finish;
            guns[poseGear].Dress(models[poseGear],packed,NightWatch.Catalogue[poseGear].Wonder,finish);
        }
        if(!parts.ContainsKey("charge") && !parts.ContainsKey("chargewind")) return;
        int wanted=poseGear*2+(packed?1:0);
        if(chargePainted==wanted) return;
        chargePainted=wanted;
        foreach(var part in parts)
            if(GunMesh.Glows(part.Key)) part.Value.GetComponent<MeshRenderer>().sharedMaterial=GunMesh.Charge(part.Key,packed);
    }

    // Project the firing ray onto the moving glass in the fitting's local space.
    // Fade at the rounded rim so the dot cannot hang in midair during a switch.
    internal float ReflexAlpha(float aim)
    {
        if(aim<=.5f || fittedMod!=NightWatch.Mod.Reflex) return 0;
        var sight=fittings[(int)NightWatch.Mod.Reflex];
        if(!sight.gameObject.activeInHierarchy) return 0;
        var eye=sight.InverseTransformPoint(lens.transform.position);
        var ray=sight.InverseTransformVector(lens.transform.forward);
        if(ray.z<=0 || eye.z>=.0099f) return 0;
        var hit=eye+ray*((.0099f-eye.z)/ray.z);
        // kit.py models a 35.6 x 26.8 mm window with 6.6 mm corner radii.
        var corner=new Vector2(Mathf.Max(0,Mathf.Abs(hit.x)-.0112f),
                               Mathf.Max(0,Mathf.Abs(hit.y-DotHeight)-.0068f));
        return Mathf.SmoothStep(0,1,Mathf.InverseLerp(.0066f,.004f,corner.magnitude));
    }

    void FitHardware(NightWatch state,int gun)
    {
        var mod=state.Fitted;
        if(fittedGun==gun && fittedMod==mod) return;
        if(fittedGun>=0 && fittedMod!=NightWatch.Mod.None)
        {
            fittings[(int)fittedMod].gameObject.SetActive(false);
            if(moving[fittedGun].TryGetValue("mag",out var mag)) mag.GetComponent<MeshRenderer>().enabled=true;
        }
        fittedGun=gun;fittedMod=mod;
        if(mod==NightWatch.Mod.None) return;
        var fitting=fittings[(int)mod];
        fitting.gameObject.SetActive(Attach(fitting,models[gun],guns[gun],gun,mod));
    }

    Vector3 MuzzleLocal(NightWatch state,int selected)=>muzzles[selected]+
        (state.Fitted==NightWatch.Mod.Barrel?Vector3.forward*(.094f*GunScale):Vector3.zero);

    internal void SettlePreview()
    {
        switchTimer=0;
        lagRot=lagVel=lagTarget=Vector3.zero;
        hasPose=false;
        foreach(var action in actions) action.StopSails();
    }

    // The weapon that shows in the open box, or 0.
    internal int BoxWeapon(NightWatch state)
    {
        int i=(int)state.ActiveBox-(int)NightWatch.Site.GardenBox;
        return boxOpen>.9f && reveals[i].gameObject.activeInHierarchy?displayed[i]:0;
    }

    void DrawGear(NightWatch state,NightWatch hands)
    {
        int selected=System.Array.IndexOf(NightWatch.Catalogue,hands.Current);
        flash.transform.localPosition=MuzzleLocal(hands,selected);
        if(gearIndex!=selected)
        {
            skins[gearIndex].SetActive(false);
            gearIndex=selected;
            skins[selected].SetActive(true);
        }
        for(int i=0;i<BoxPlaces;i++)
        {
            var chest=lids[i].parent.gameObject;
            bool live=(int)state.ActiveBox==(int)NightWatch.Site.GardenBox+i;
            chest.SetActive(live);
            if(!live) continue;
            var owner=state.RollOwner;
            float left=(int)owner.Box==(int)NightWatch.Site.GardenBox+i?owner.OfferTime:0;
            // The lid flies open as soon as the roll is paid for, with the weapons already changing.
            float spun=NightWatch.BoxRoll+NightWatch.BoxWait-left;
            float open=left<=0?0:Mathf.Clamp01(spun*3);
            boxOpen=open;
            prizeLamps[i].intensity=1.5f*open;
            lids[i].localRotation=Quaternion.Euler(81*open,0,0);
            var prize=reveals[i];
            prize.gameObject.SetActive(open>0);
            if(open==0) continue;
            prize.localPosition=Vector3.up*(-.3f*(1-open)+.45f*Mathf.SmoothStep(0,1,spun/NightWatch.BoxRoll)+.04f*Mathf.Sin(left*5));
            prize.localRotation=Quaternion.Euler(-9,90+32*Mathf.Sin(left*1.8f),14);
            int next=System.Array.IndexOf(NightWatch.Catalogue,owner.Offer);
            // Fourteen weapons a second at first, four just before the prize stays.
            if(left>NightWatch.BoxWait) next=1+(next+(int)(spun*(14-1.11f*spun)))%(NightWatch.BoxEnd-1);
            if(displayed[i]==next) continue;
            if(displayed[i]!=0) previews[i,displayed[i]].SetActive(false);
            previews[i,next].SetActive(true);
            displayed[i]=next;
        }
    }
}
