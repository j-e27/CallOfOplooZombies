using UnityEngine;

public sealed partial class WatchView
{
    Transform mealTray,district,pumpWheel,bell;
    GameObject floodGate,liveWire;

    Transform grenade,beacon;
    Vector3 grenadeAt;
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
        // Painted steel is smooth: a light grey picture with hardly any grain in the colour.
        if(surface=="Graphite") mat.SetFloat("_Grit",.055f);
        if(surface=="Limestone") mat.SetFloat("_Grit",.35f);
        return mat;
    }

    void BuildDefences(Material water,Aftermath aftermath)
    {
        district=Group(null,"Survival defences",Vector3.zero);
        var oak=Finish(new Color(.54f,.29f,.13f),"Oak");
        var steel=Finish(new Color(.24f,.28f,.31f),"Graphite");
        var brass=Finish(new Color(.6f,.37f,.14f),"Timber");
        var lamp=Finish(new Color(1,.48f,.08f),"Oak",1.3f);
        var blue=Finish(new Color(.08f,.61f,1),"Graphite",1.6f);
        grenade=Group(district,"Frag",Vector3.zero);
        // Larger than life, so that it can be followed through the dark. The ring stays with the thrower.
        grenade.localScale=Vector3.one*1.7f;
        foreach(string part in new[]{"body","lever"})
            GunMesh.Get("frag").Part(grenade,part).GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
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
        var red=Finish(new Color(.82f,.022f,.027f),"Graphite",.26f);
        var gold=Finish(new Color(1,.51f,.024f),"Timber",.38f);
        var silver=Finish(new Color(.72f,.73f,.68f),"Graphite",.15f);
        var black=Finish(new Color(.13f,.135f,.15f),"Graphite");
        var glass=Finish(new Color(.13f,.26f,.37f),"Graphite",.36f);
        BuildFoodTruck(red,silver,steel,glass,lamp);
        // Shallow crossing, live western half and impassable drainage cut.
        FloodLook(water);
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
        var stone=Finish(new Color(.56f,.53f,.47f),"Limestone");
        var coping=Finish(new Color(.66f,.63f,.56f),"Limestone");
        foreach(var p in new[]{new Vector3(57,.48f,42),new Vector3(68,.48f,39),new Vector3(66,.48f,54)})
        {
            Solid("Stone kerb",p,new(.52f,.96f,3.1f),stone);
            Shape(district,"Coping",p+Vector3.up*.5f,new(.59f,.09f,3.16f),coping);
        }
        // Only the lamps emit light. Use separate enamel finishes so the arcade
        // cabinets and pickup indicators keep their own colours.
        BuildFair(Finish(new(.81f,.77f,.65f),"Graphite"),
            Finish(new(.17f,.29f,.37f),"Graphite"),
            Finish(new(.66f,.22f,.19f),"Graphite"),
            Finish(new(1,.74f,.39f),"Graphite"),black,Finish(new(.55f,.55f,.49f),"Graphite"),
            Finish(new(.48f,.12f,.09f),"Graphite"),Finish(new(.8f,.55f,.23f),"Timber"),
            Finish(new(.28f,.52f,.52f),"Graphite"),oak);
        BuildBales();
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
        state.RefreshRoutes();
    }
    // A grenade turns head over heels in the direction it travels, and lies still when it does.
    static void Tumble(Transform item,bool flying,Vector3 to,ref Vector3 from)
    {
        if(flying && !item.gameObject.activeSelf) item.rotation=Quaternion.Euler(24,0,-35);
        else if(flying)
        {
            var step=to-from;
            var axis=Vector3.Cross(Vector3.up,step);
            if(axis.sqrMagnitude>1e-8f) item.rotation=Quaternion.AngleAxis(step.magnitude*62,axis)*item.rotation;
        }
        item.gameObject.SetActive(flying);
        item.position=from=to;
    }
    void DrawDefences(NightWatch state)
    {
        Tumble(grenade,state.frag.active && !state.Cooking,state.frag.position,ref grenadeAt);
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
