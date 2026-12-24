using UnityEngine;

public sealed partial class WatchView
{
    Transform mealTray,district,pumpWheel,bell,doorLeft,doorRight;
    GameObject floodGate,liveWire;

    Transform grenade,beacon;
    float chirp;
    float lastBell;
    readonly Transform[,] battens=new Transform[NightWatch.Windows.Length,3];
    readonly Quaternion[,] restAngle=new Quaternion[NightWatch.Windows.Length,3];
    readonly float[,] fit=new float[NightWatch.Windows.Length,3];

    float sparkAt;
    static Material Finish(Color tint,string surface,float glow=0)
    {
        var mat=new Material(Resources.Load<Shader>("OplooDefence"));
        mat.SetColor("_Tint",tint);
        mat.SetFloat("_Glow",glow);
        var batch=GameObject.Find("Village street detail/"+surface);
        if(batch!=null) mat.SetTexture("_Grain",batch.GetComponent<Renderer>().sharedMaterial.mainTexture);
        return mat;
    }

    void BuildDefences(Material water,Aftermath aftermath)
    {
        district=Group(null,"Survival defences",Vector3.zero);
        var oak=Finish(new Color(.54f,.29f,.13f),"Oak");
        var steel=Finish(new Color(.115f,.16f,.2f),"Graphite");
        var brass=Finish(new Color(.6f,.37f,.14f),"Timber");
        var lamp=Finish(new Color(1,.48f,.08f),"Oak",1.3f);
        var blue=Finish(new Color(.08f,.61f,1),"Graphite",1.6f);
        grenade=Group(district,"Frag",Vector3.zero);
        Shape(grenade,"Shell",Vector3.zero,new(.13f,.16f,.13f),steel,PrimitiveType.Sphere);
        Shape(grenade,"Cap",Vector3.up*.068f,new(.06f,.045f,.06f),brass);
        Shape(grenade,"Stripe",Vector3.zero,new(.132f,.012f,.132f),lamp,PrimitiveType.Cylinder);
        beacon=Group(district,"Lure",Vector3.zero);
        Shape(beacon,"Speaker",Vector3.zero,new(.16f,.07f,.16f),steel,PrimitiveType.Cylinder);
        Shape(beacon,"Signal",Vector3.up*.07f,new(.14f,.02f,.14f),blue,PrimitiveType.Cylinder);
        grenade.gameObject.SetActive(false);
        beacon.gameObject.SetActive(false);
        Transform Solid(string name,Vector3 centre,Vector3 size,Material mat)
        {
            var t=Shape(district,name,centre,size,mat);
            t.gameObject.AddComponent<BoxCollider>();
            return t;
        }
        void Label(Vector3 p,string text,float yaw=0)
        {
            var sign=Sign(district,p,text,.037f,new Color(1,.83f,.46f));
            sign.transform.localRotation=Quaternion.Euler(0,yaw,0);
        }
        for(int i=0;i<NightWatch.Windows.Length;i++)
        {
            var w=NightWatch.Windows[i];
            if(aftermath.TryBoards(w,out var timber)){
                for(int j=0;j<3;j++){
                    battens[i,j]=timber[j];
                    restAngle[i,j]=timber[j].localRotation;
                }
                continue;
            }
            var frame=Group(district,w.area+" breach",w.point);
            frame.rotation=Quaternion.LookRotation(w.normal);
            Shape(frame,"Recess",new(0,1.31f,.012f),new(1.46f,1.62f,.035f),steel);
            foreach(float side in new[]{-1f,1f})
            {
                Shape(frame,"Jamb",new(.74f*side,1.3f,.11f),new(.11f,1.75f,.24f),oak);
                Shape(frame,"Sill",new(0,1.31f+side*.82f,.12f),new(1.6f,.11f,.28f),oak);
            }
            for(int j=0;j<3;j++)
            {
                var plank=battens[i,j]=Group(frame,"Repair board",new(0,.82f+j*.48f,.64f));
                restAngle[i,j]=Quaternion.Euler(0,0,j==1?-8:5);
                Shape(plank,"Oak",Vector3.zero,new(1.74f,.193f,.082f),oak);
                foreach(float side in new[]{-1f,1f})
                    Shape(plank,"Bolt",new(.72f*side,0,.048f),Vector3.one*.034f,brass);
            }
            foreach(float side in new[]{-1f,1f})
                Shape(frame,"Brace",new(.74f*side,1.32f,.4f),new(.088f,1.7f,.44f),oak);
        }
        // Sealed side lanes alternate along the northern road.
        foreach(var p in new[]{new Vector3(-1.64f,.65f,10),new Vector3(8.35f,.65f,17)})
        {
            Solid("Side street closure",p,new(2.84f,1.3f,.46f),steel);
            for(int j=-3;j<=3;j++)
                Shape(district,"Reflector",p+new Vector3(.35f*j,.22f,0),new(.115f,.52f,.47f),lamp)
                    .localRotation=Quaternion.Euler(0,0,-28);
        }
        // Kom Thai faces north. The truck backs onto a sheltered prep yard so
        // both repair lanes, the perk and the route around the counter stay open.
        var red=Finish(new Color(.82f,.022f,.027f),"Graphite",.26f);
        var gold=Finish(new Color(1,.51f,.024f),"Timber",.38f);
        var silver=Finish(new Color(.72f,.73f,.68f),"Graphite",.15f);
        var black=Finish(new Color(.028f,.037f,.054f),"Graphite");
        caseMetal=brass;hullRed=red;
        var glass=Finish(new Color(.13f,.26f,.37f),"Graphite",.36f);
        var truck=Group(district,"Kom Thai / Vietnamese street food",new(-1f,0,-61));
        Transform Part(string name,float x,float y,float z,float w,float h,float d,Material m)
            =>Shape(truck,name,new(x,y,z),new(w,h,d),m);
        void Print(string text,float x,float y,float z,float size)
        {
            var t=Sign(truck,new(x,y,z),text,size,new Color(1,.94f,.78f));
            t.transform.localRotation=Quaternion.Euler(0,180,0);
        }
        void Disc(string name,float x,float y,float z,float diameter,float depth,Material m)
        {
            Shape(truck,name,new(x,y,z),new(diameter,depth*.5f,diameter),m,PrimitiveType.Cylinder)
                .localRotation=Quaternion.Euler(90,0,0);
        }
        Solid("Prep yard rear",new(-1f,1.55f,-69),new(8,3.1f,.25f),oak);
        Solid("Prep canopy",new(-1f,3,-66.35f),new(8.15f,.14f,5.55f),steel);
        Solid("Truck roof",new(-1f,3.12f,-62.4f),new(6.6f,.16f,3.26f),black);
        foreach(int side in new[]{-1,1})
            Part("Chassis",side*2.12f,.26f,-.08f,2.08f,.2f,.34f,black);
        Part("Hatch canopy",0,2.77f,.43f,3.94f,.09f,1.13f,silver).localRotation=Quaternion.Euler(6,0,0);
        Part("Header",0,2.94f,0,6.38f,.26f,.26f,red);
        Part("Banner",0,3.89f,0,4.52f,1.02f,.06f,red);
        Print("KOM  THAI",0,4.01f,.05f,.078f);
        Print("VIETNAMESE STREET FOOD",0,3.61f,.05f,.026f);
        foreach(int s in new[]{-1,1})
        {
            Part("Roof post",3.12f*s,3.86f,0,.05f,1.43f,.05f,silver);
            Part("Banner rail",0,3.86f+.7f*s,0,6.26f,.05f,.05f,silver);
            for(int j=-2;j<=2;j++)
                Part("Tie",j*.99f,3.89f+s*.58f,0,.024f,.19f,.032f,black);
            Disc("Seal",s*1.86f,3.95f,.046f,.47f,.018f,gold);
            Disc("Seal centre",s*1.86f,3.95f,.06f,.38f,.018f,red);
            Print("*",s*1.86f,3.9f,.082f,.057f);
            Solid("Kom Thai side",new(-1f+4*s,1.55f,-65),new(.22f,3.1f,8),oak);
            Solid("Truck flank",new(-1f+2.55f*s,1.48f,-61.18f),new(2.94f,2.96f,.18f),black);
            Part("Red enamel",s*2.14f,1.69f,0,2.12f,2.7f,.18f,red);
            Part("Trim",s*3.18f,1.72f,.12f,.064f,2.7f,.068f,silver);
            Part("Apron",s*2.14f,.39f,.12f,2.12f,.21f,.09f,silver);
            Part("Running light",s*2.66f,2.88f,.16f,.49f,.13f,.13f,lamp);
            Part("Open hatch",s*1.53f,2.08f,.106f,.93f,1.37f,.02f,black);
            Part("Hatch frame",s*2,2.08f,.16f,.058f,1.4f,.08f,silver);
            for(int j=0;j<7;j++) Part("Gold slat",s*2.04f,.64f+j*.117f,.127f,1.92f,.085f,.042f,gold);
            Part("Shelf",s*1.98f,1.43f,.29f,1.8f,.061f,.52f,silver);
            for(int j=0;j<3;j++)
            {
                float x=s*(1.25f+j*.21f);
                Part("Sauce",x,1.61f,.3f,.13f,.28f,.14f,j==0?gold:red);
                Part("Cap",x,1.78f,.3f,.067f,.065f,.07f,silver);
            }
            Part("Menu frame",s*2.53f,2.08f,.19f,.93f,1.23f,.09f,brass);
            Part("Menu",s*2.53f,2.08f,.25f,.85f,1.15f,.04f,s==1?black:oak);
        }
        Print("MENU",2.53f,2.45f,.281f,.029f);
        Print(NightWatch.MealName.Replace(" Speciaal","\nSpeciaal")+"\n\n"+NightWatch.MealPrice,2.53f,2.01f,.281f,.022f);
        for(int j=0;j<12;j++)
        {
            float x=-2.53f+(j%3-1)*.243f,y=1.69f+j/3*.255f;
            Part("Snapshot",x,y,.29f,.19f,.21f,.017f,silver).localRotation=Quaternion.Euler(0,0,Mathf.Sin(j*7)*14);
            Part("Print",x,y+.015f,.304f,.141f,.128f,.012f,j%2==0?glass:brass);
        }
        // The two lower serving panels slide behind the flanks to admit players.
        doorLeft=Solid("Left hatch",new(-1.54f,1.3f,-61),new(1.08f,2.6f,.16f),red);
        doorRight=Solid("Right hatch",new(-.46f,1.3f,-61),new(1.08f,2.6f,.16f),red);
        foreach(var door in new[]{doorLeft,doorRight})
        {
            door.GetComponent<Renderer>().enabled=false;
            var panel=Group(truck,"Sliding serving panel",Vector3.zero);
            panel.SetParent(door,true);
            panel.position=door.position-Vector3.up*1.3f;
            Shape(panel,"Enamel",new(0,.91f,0),new(1.08f,1.14f,.16f),red);
            Shape(panel,"Step",new(0,.39f,.09f),new(1.08f,.21f,.07f),silver);
            for(int i=0;i<7;i++)
                Shape(panel,"Slat",new(0,.64f+i*.117f,.105f),new(1.08f,.085f,.04f),gold);
            Shape(panel,"Serving ledge",new(0,1.43f,.17f),new(1.08f,.064f,.31f),silver);
        }
        // Black cab and the exposed roadside wheels.
        Solid("Kom Thai cab",new(-5.4f,.67f,-61.94f),new(2.42f,1.34f,1.93f),black);
        Solid("Cab upper",new(-5.05f,1.69f,-61.94f),new(1.79f,.84f,1.93f),black);
        Part("Cab sill",-4.26f,1.31f,.18f,1.97f,.055f,.04f,steel);
        Part("Bumper strip",-5.38f,.58f,.26f,.72f,.08f,.055f,silver);
        Part("Mirror arm",-4.93f,1.61f,.28f,.08f,.06f,.39f,steel);
        Part("Mirror",-4.93f,1.67f,.48f,.19f,.32f,.11f,steel);
        Part("Cab door",-4.1f,1.19f,.046f,1.73f,1.59f,.16f,black);
        Part("Cab glass",-4.08f,1.73f,.15f,1.39f,.72f,.05f,glass);
        Part("Window divider",-4.49f,1.73f,.19f,.055f,.76f,.05f,black);
        Part("Cab roof",-4.06f,2.14f,-1,1.98f,.15f,2.44f,black);
        Part("Windscreen",-5.19f,1.71f,-1,.1f,1.09f,2.33f,glass).localRotation=Quaternion.Euler(0,0,-29);
        Part("Bumper",-5.49f,.53f,-1,.42f,.26f,2.48f,steel);
        Part("Indicator",-5.52f,.96f,.073f,.16f,.21f,.14f,lamp);
        Part("Handle",-3.63f,1.25f,.17f,.21f,.048f,.06f,silver);
        foreach(float x in new[]{-4.43f,1.95f})
        {
            Disc("Tyre",x,.48f,.19f,.96f,.31f,black);
            Disc("Rim",x,.48f,.36f,.61f,.04f,silver);
            Disc("Hub",x,.48f,.39f,.47f,.038f,steel);
            Disc("Cap",x,.48f,.42f,.18f,.035f,silver);
            for(int j=0;j<8;j++)
            {
                float a=j*Mathf.PI/4f;
                Disc("Rim vent",x+.188f*Mathf.Cos(a),.48f+.188f*Mathf.Sin(a),.412f,.068f,.012f,black);
                Disc("Lug",x+.117f*Mathf.Cos(a),.48f+.117f*Mathf.Sin(a),.419f,.032f,.026f,silver);
            }
        }
        foreach(float x in new[]{-3.08f,3.05f})
        {
            Shape(truck,"Bistro top",new(x,1.04f,1.58f),new(1.18f,.032f,1.18f),black,PrimitiveType.Cylinder);
            foreach(int s in new[]{-1,1})
                Part("Folding leg",x,.51f,1.58f,.041f,1.26f,.047f,steel).localRotation=Quaternion.Euler(0,0,s*36);
            var col=Group(truck,"Table",new(x,.52f,1.58f)).gameObject.AddComponent<CapsuleCollider>();
            col.height=1.07f;col.radius=.51f;
        }
        Solid("Bar counter",new(-1f,.54f,-65),new(4.4f,1.08f,.64f),oak);
        Shape(district,"Countertop",new(-1f,1.1f,-65),new(4.55f,.08f,.76f),brass);
        mealTray=Group(district,NightWatch.MealName,NightWatch.Meal);
        Shape(mealTray,"Bowl",Vector3.zero,new(.48f,.23f,.44f),silver,PrimitiveType.Sphere);
        Shape(mealTray,"Rim",Vector3.up*.067f,new(.49f,.022f,.45f),silver,PrimitiveType.Cylinder);
        Shape(mealTray,"Broth",Vector3.up*.093f,new(.43f,.01f,.4f),brass,PrimitiveType.Cylinder);
        var herbs=Finish(new Color(.19f,.58f,.12f),"Oak",.32f);
        for(int i=0;i<10;i++)
            Shape(mealTray,"Garnish",new(.12f*Mathf.Cos(i*2),.114f,.11f*Mathf.Sin(i*2)),new(.09f,.038f,.045f),
                i%3==0?herbs:i%3==1?red:gold,PrimitiveType.Sphere);
        foreach(int s in new[]{-1,1})
            Shape(mealTray,"Chopstick",new(.11f+s*.027f,.24f,0),new(.014f,.46f,.014f),gold)
                .localRotation=Quaternion.Euler(0,0,-24+s*6);
        Print(NightWatch.MealName+" / "+NightWatch.MealPrice,-2.16f,1.21f,.197f,.017f);
        var light=Group(district,"Kom Thai pendant",new(-1f,2.75f,-65)).gameObject.AddComponent<Light>();
        light.color=new Color(1,.68f,.4f);light.range=9;light.intensity=8;
        var porchLamp=Group(district,"Kom Thai entrance light",new(-1f,2.2f,-59.2f)).gameObject.AddComponent<Light>();
        porchLamp.color=light.color;porchLamp.range=7;porchLamp.intensity=5;
        for(int i=0;i<5;i++)
        {
            var p=new Vector3(-2.74f+.22f*i,1.28f,-65);
            Shape(district,"Bottle",p,new(.104f,.129f,.104f),i%2==0?oak:steel,PrimitiveType.Cylinder);
            Shape(district,"Neck",p+Vector3.up*.16f,new(.05f,.06f,.05f),brass,PrimitiveType.Cylinder);
        }
        Shape(district,"Pendant",light.transform.position,new(.58f,.11f,.58f),lamp);
        // Shallow crossing, live western half and impassable drainage cut.
        water.shader=Resources.Load<Shader>("OplooFlood");
        water.SetTexture("_Clouds",LookClouds());

        FloodSurface(district,"Shallows",VillageBoundary.Shallows,.15f,water);
        floodGate=Group(district,"Drainage cut",Vector3.zero).gameObject;
        var cut=VillageBoundary.Deep;
        FloodSurface(floodGate.transform,"Deep water",cut,.5f,water);
        var hull=new Vector3[cut.Length*2];
        for(int i=0;i<cut.Length;i++)
        {
            var a=cut[i];var b=cut[(i+1)%cut.Length];
            hull[i]=new(a.x,0,a.y);
            hull[i+cut.Length]=new(a.x,2,a.y);
            var mid=(a+b)*.5f;
            var rope=Shape(floodGate.transform,"Buoy",new(mid.x,.56f,mid.y),new(.09f,.09f,(b-a).magnitude),lamp);
            rope.localRotation=Quaternion.LookRotation(new(b.x-a.x,0,b.y-a.y));
        }
        var faces=new System.Collections.Generic.List<int>();
        for(int i=0,n=cut.Length;i<n;i++)
        {
            int j=(i+1)%n;
            faces.AddRange(new[]{i,j,n+i,j,n+j,n+i});
            if(i>0 && j>0) faces.AddRange(new[]{0,j,i,n,n+i,n+j});
        }
        var block=floodGate.AddComponent<MeshCollider>();
        block.convex=true;
        block.sharedMesh=new Mesh{name="Drainage cut",vertices=hull,triangles=faces.ToArray()};
        // The roadblocks beside it would otherwise be a step up onto the deep water.
        var lid=new GameObject("Player block"){layer=PlayerOnly};
        lid.transform.SetParent(floodGate.transform,false);
        lid.transform.localPosition=Vector3.up*2;
        var cover=lid.AddComponent<MeshCollider>();
        cover.convex=true;
        cover.sharedMesh=block.sharedMesh;
        BuildPump(steel,brass,black,silver);
        liveWire=Group(district,"Live discharge",new(-25,.21f,-58)).gameObject;
        for(int j=0;j<16;j++)
            Shape(liveWire.transform,"Arc",new((j%4-1.5f)*2.4f,0,(j/4-1.5f)*2),new(2.58f,.038f,.04f),blue)
                .localRotation=Quaternion.Euler(0,j%2==0?18:-18,0);
        bell=Group(district,"Alarm bell",NightWatch.Rope+Vector3.up*2.35f);
        Shape(bell,"Bell",Vector3.zero,new(.62f,.59f,.62f),brass,PrimitiveType.Sphere);
        Shape(bell,"Lip",Vector3.down*.24f,new(.74f,.054f,.74f),brass,PrimitiveType.Cylinder);
        Shape(district,"Pull rope",NightWatch.Rope+Vector3.up,new(.035f,2.1f,.035f),oak);
        Shape(district,"Handle",NightWatch.Rope,new(.41f,.07f,.07f),lamp);
        Shape(district,"Escape mark",NightWatch.DropExit+Vector3.up*.04f,new(.8f,.035f,.46f),lamp);
        // Narrow the cemetery aisles without closing the central cross path.
        foreach(var p in new[]{new Vector3(57,.48f,42),new Vector3(68,.48f,39),new Vector3(66,.48f,54)})
        {
            Solid("Stone kerb",p,new(.52f,.96f,3.1f),steel);
            Shape(district,"Coping",p+Vector3.up*.5f,new(.59f,.09f,3.16f),brass);
        }
        // Only the lamps emit light. Use separate enamel finishes so the arcade
        // cabinets and pickup indicators keep their own colours.
        BuildFair(Finish(new(.81f,.77f,.65f),"Graphite"),
            Finish(new(.17f,.29f,.37f),"Graphite"),
            Finish(new(.66f,.22f,.19f),"Graphite"),
            Finish(new(1,.74f,.39f),"Graphite"),black,Finish(new(.55f,.55f,.49f),"Graphite"),
            Finish(new(.48f,.12f,.09f),"Graphite"),Finish(new(.8f,.55f,.23f),"Timber"),
            Finish(new(.28f,.52f,.52f),"Graphite"),oak);
        KeepPlayersDown();
        DressVillage(black,silver,oak,Finish(new(.82f,.79f,.68f),"Oak",.17f),gold,red,
            Finish(new(.025f,.14f,.38f),"Graphite",.38f),Finish(new(.17f,.27f,.065f),"Oak",.14f),
            Finish(new(.34f,.39f,.12f),"Oak",.1f),Finish(new(.17f,.108f,.064f),"Oak"),water);
        district.gameObject.SetActive(false);
    }
    public void StartDistrict(bool active)
    {
        district.gameObject.SetActive(active);
        if(active) StainVillage();
        ResetFairDamage();
        floodGate.SetActive(true);
        doorLeft.localPosition=new(-1.54f,1.3f,-61);
        doorRight.localPosition=new(-.46f,1.3f,-61);
        doorLeft.GetComponent<BoxCollider>().enabled=doorRight.GetComponent<BoxCollider>().enabled=true;
        foreach(var c in spent) if(c!=null) c.part.gameObject.SetActive(false);
        lastBell=0;
        foreach(var plank in planks)
        {
            var size=plank.transform.localScale;
            plank.transform.localScale=new(0,size.y,size.z);
            plank.SetActive(false);
        }
        for(int i=0;i<NightWatch.Windows.Length;i++)
        for(int j=0;j<3;j++)
        {
            fit[i,j]=1;
            var plank=battens[i,j];
            plank.localScale=Vector3.one;
            plank.localRotation=restAngle[i,j];
            plank.gameObject.SetActive(true);
        }
    }
    public void SyncDistrict(NightWatch state)
    {
        floodGate.SetActive(!state.Drained);
        doorLeft.GetComponent<BoxCollider>().enabled=doorRight.GetComponent<BoxCollider>().enabled=!state.HatchOpen;
        state.RefreshRoutes();
    }
    void DrawDefences(NightWatch state)
    {
        grenade.gameObject.SetActive(state.frag.active && !state.Cooking);
        grenade.position=state.frag.position;
        beacon.gameObject.SetActive(state.lure.active);
        beacon.position=state.lure.position;
        if(state.LureActive && Time.time>=chirp && bank!=null)
        {
            PlayNearby(bank.Chime,state.DecoyPosition,.6f,1.3f);
            chirp=Time.time+.68f;
        }
        for(int i=0;i<NightWatch.Windows.Length;i++)
        for(int j=0;j<3;j++)
        {
            float goal=j<state.fitted[i]?1:0;
            if(fit[i,j]==goal && battens[i,j].gameObject.activeSelf==(goal==1)) continue;
            float t=fit[i,j]=Mathf.MoveTowards(fit[i,j],goal,Time.deltaTime*5);
            var part=battens[i,j];
            if(goal==0 && part.gameObject.activeSelf && t==0)
            {
                fx.FootDust(part.position,false);
                AudioImpact(part.position,false);
            }
            part.gameObject.SetActive(t>0);
            part.localScale=new(Mathf.Max(.01f,t),1,1);
            part.localRotation=restAngle[i,j]*Quaternion.Euler(0,0,55*(1-t));
        }
        TickBrass(Time.deltaTime);
        DrawFair(state);
        mealTray.gameObject.SetActive(!state.MealPerk);
        float slide=state.HatchOpen?1.64f:.54f;
        doorLeft.localPosition=Vector3.MoveTowards(doorLeft.localPosition,new(-1-slide,1.3f,-61),Time.deltaTime*3);
        doorRight.localPosition=Vector3.MoveTowards(doorRight.localPosition,new(-1+slide,1.3f,-61),Time.deltaTime*3);
        bool pumping=state.Powered && !state.Drained;
        if(pumping) pumpWheel.Rotate(0,0,Time.deltaTime*64);
        pumpSignal.SetColor("_Tint",state.Drained?new Color(.31f,.9f,.56f):new Color(1,.51f,.11f));
        pumpSignal.SetFloat("_Glow",pumping || state.Drained?1.2f:0);
        liveWire.SetActive(state.Powered && !state.Drained);
        liveWire.transform.localPosition=new(-25,.21f+.035f*Mathf.Sin(Time.time*42),-58);
        if(liveWire.activeSelf && Time.time>=sparkAt && (actor.position-liveWire.transform.position).sqrMagnitude<625)
        {
            sparkAt=Time.time+.31f;
            var arc=liveWire.transform.position+new Vector3(Mathf.Sin(Time.time*11)*4,0,Mathf.Cos(Time.time*5)*3);
            fx.PowerSpark(arc);
            if(bank!=null && Random.value<.4f) Near("electric",arc,.4f,Random.Range(.9f,1.1f));
        }
        if(state.BellTime>lastBell) sound.PlayOneShot(bank.Bell,.9f);
        lastBell=state.BellTime;
        bell.localRotation=Quaternion.Euler(0,0,state.BellTime>0?32*Mathf.Sin(Time.time*9):0);
    }
}
