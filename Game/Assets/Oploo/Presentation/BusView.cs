using UnityEngine;

// The bus and its two stops. The village has no working transport company, so it carries no
// brand. The windows are gone: riders shoot out and walkers climb in through them.
public sealed partial class WatchView
{
    Transform hull,ramp;
    readonly Transform[] busDoors=new Transform[2],busWheels=new Transform[4],postTags=new Transform[2];
    readonly Renderer[] busLamps=new Renderer[4];
    readonly TextMesh[] destinations=new TextMesh[3],timetables=new TextMesh[2];
    readonly string[] timetableText=new string[2];
    Material busWhite,busRed,busReady,busBusy;
    Material[] busFinish;
    GameObject doorBlock;
    AudioSource busSound;
    AudioClip busChime,busHorn;
    float doorsOpen=1,wheelTurn,hornAt;
    int shownStop=-1;
    Shuttle.Stage busStage;

    void BuildBus()
    {
        var paint=Finish(new Color(.72f,.47f,.13f),"Graphite",.06f);
        var dark=Finish(new Color(.075f,.085f,.1f),"Graphite");
        var skirt=Finish(new Color(.23f,.25f,.27f),"Graphite",.05f);
        var steel=Finish(new Color(.4f,.42f,.43f),"Graphite",.05f);
        var rim=Finish(new Color(.66f,.67f,.63f),"Graphite",.4f);
        var cream=Finish(new Color(.66f,.62f,.5f),"Graphite",.08f);
        var seat=Finish(new Color(.13f,.3f,.31f),"Oak",.05f);
        var grip=Finish(new Color(.95f,.67f,.12f),"Graphite",.3f);
        var rubber=Finish(new Color(.05f,.05f,.055f),"Graphite");
        var arch=Finish(new Color(.13f,.14f,.15f),"Graphite");
        var strip=Finish(new Color(1,.9f,.7f),"Graphite",1.5f);
        busWhite=Finish(new Color(1,.95f,.8f),"Graphite",2.2f);
        busRed=Finish(new Color(1,.06f,.03f),"Graphite",1.3f);
        busReady=Finish(new Color(.25f,1,.45f),"Graphite",1.8f);
        busBusy=Finish(new Color(1,.45f,.08f),"Graphite",1.3f);

        busFinish=new[]{paint,dark,skirt,steel,rim,cream,seat,grip,rubber,arch,strip,busWhite,busRed};
        foreach(var mat in busFinish) mat.SetFloat("_Cabin",1);

        hull=Group(root,"Bus",Vector3.zero);
        var body=hull.gameObject.AddComponent<Rigidbody>();
        body.isKinematic=true;
        body.useGravity=false;
        HousePaths.Vehicle=hull.gameObject;
        const float W=Shuttle.HalfWidth,L=Shuttle.HalfLength,Sill=.95f,Head=2.4f;
        Transform Part(Material mat,float x,float y,float z,float w,float h,float d)
            =>Shape(hull,"Bus",new(x,y,z),new(w,h,d),mat);
        // Stops players, walkers and bullets.
        void Solid(Material mat,float x,float y,float z,float w,float h,float d)
            =>Part(mat,x,y,z,w,h,d).gameObject.AddComponent<BoxCollider>();
        void Open(float x,float bottom,float top,float z,float w,float d)
            =>PlayerBlock(hull,new(x,(bottom+top)*.5f,z),new(w,top-bottom,d));

        Solid(dark,0,.21f,0,2*W,.18f,2*L);
        Solid(dark,0,2.61f,0,2*W,.18f,2*L);
        Solid(paint,-W+.05f,.625f,0,.1f,.65f,2*L-.1f);
        Open(-W+.05f,Sill,2.52f,0,.1f,2*L);
        for(int k=-1;k<=1;k+=2)
        {
            Solid(paint,W-.05f,.625f,k*1.585f,.1f,.65f,1.73f);
            Open(W-.05f,Sill,2.52f,k*1.6f,.1f,1.76f);
            Solid(paint,0,.65f,k*(L-.05f),2*W,.7f,.1f);
            Open(0,1,2.52f,k*(L-.05f),2*W,.1f);
            // Bench across the end, with room for standing in between.
            Solid(seat,0,.54f,k*2.16f,2*W-.2f,.48f,.48f);
            Part(seat,0,1,k*2.36f,2*W-.24f,.5f,.09f);
            Open(0,.78f,2.52f,k*2.16f,2*W-.2f,.48f);
            foreach(int side in new[]{-1,1})
            {
                Solid(skirt,side*(W-.05f),(Sill+2.52f)*.5f,k*(L-.05f),.1f,2.52f-Sill,.1f);
                Solid(skirt,side*(W-.05f),(Sill+2.52f)*.5f,k*.77f,.09f,2.52f-Sill,.09f);
            }
        }
        // Nobody can stand on the roof.
        PlayerBlock(hull,new(0,4.6f,0),new(2*W,3.8f,2*L));
        doorBlock=new GameObject("Player block"){layer=PlayerOnly};
        doorBlock.transform.SetParent(hull,false);
        doorBlock.AddComponent<BoxCollider>().size=new(.1f,2.2f,1.5f);
        doorBlock.transform.localPosition=new(W-.05f,1.4f,0);
        // Also carries players over the step. Walkers ignore it.
        ramp=Group(hull,"Bus",new(W+.38f,.135f,0));
        ramp.localRotation=Quaternion.Euler(0,0,-19.5f);
        Shape(ramp,"Bus",Vector3.zero,new(.88f,.05f,1.36f),steel);
        foreach(int k in new[]{-1,1}) Shape(ramp,"Bus",new(0,.03f,k*.64f),new(.86f,.014f,.05f),grip);
        ramp.gameObject.layer=3;
        ramp.gameObject.AddComponent<BoxCollider>().size=new(.88f,.05f,1.36f);

        foreach(int side in new[]{-1,1})
        {
            // Skirt, belt line and the band above the windows.
            if(side<0) Part(skirt,-W-.012f,.4f,0,.03f,.3f,2*L-.2f);
            else foreach(int k in new[]{-1,1}) Part(skirt,W+.012f,.4f,k*1.56f,.03f,.3f,1.64f);
            Part(paint,side*(W-.04f),2.46f,0,.12f,.13f,2*L);
            foreach(int k in new[]{-1,1})
            {
                Part(cream,side*(W+.012f),.86f,k*1.585f,.03f,.09f,1.71f);
                // Wheel, arch and the box over it inside.
                Part(arch,side*(W-.005f),.46f,k*Shuttle.Axle,.05f,.62f,.94f);
                Part(arch,side*(W-.005f),.72f,k*Shuttle.Axle,.05f,.2f,.7f);
                Part(dark,side*(W-.14f),.52f,k*Shuttle.Axle,.1f,.44f,.84f);
                var wheel=Group(hull,"Wheel",new(side*(W-.03f),.36f,k*Shuttle.Axle));
                Shape(wheel,"Bus",Vector3.zero,new(.72f,.09f,.72f),rubber,PrimitiveType.Cylinder);
                Shape(wheel,"Bus",Vector3.zero,new(.5f,.1f,.5f),rim,PrimitiveType.Cylinder);
                Shape(wheel,"Bus",Vector3.zero,new(.36f,.208f,.07f),dark);
                Shape(wheel,"Bus",Vector3.zero,new(.07f,.208f,.36f),dark);
                busWheels[(side<0?0:2)+(k<0?0:1)]=wheel;
                // Shards left in the frames.
                Part(steel,side*(W-.05f),1,k*(1.2f+.2f*side),.012f,.12f,.16f).localRotation=Quaternion.Euler(38,0,0);
                Part(steel,side*(W-.05f),.99f,k*2.28f,.012f,.17f,.13f).localRotation=Quaternion.Euler(-31,0,0);
                // Grab poles beside the doors.
                if(side>0) Part(grip,W-.17f,1.42f,k*.8f,.035f,2.2f,.035f);
            }
            Part(grip,side*.62f,2.3f,0,.035f,.035f,3.7f);
            foreach(float z in new[]{-1.5f,-.5f,.5f,1.5f}) Part(grip,side*.62f,2.41f,z,.025f,.22f,.025f);
        }
        Part(cream,0,2.513f,0,2*W-.2f,.014f,2*L-.2f);
        Part(strip,0,2.498f,0,.16f,.03f,3.6f);
        Part(steel,0,.305f,0,1.7f,.014f,3.7f);
        Part(grip,W-.2f,.312f,0,.06f,.014f,1.4f);
        for(int end=0;end<2;end++)
        {
            int k=end==0?-1:1;
            Part(skirt,0,.36f,k*(L+.03f),2*W-.1f,.3f,.09f);
            Part(cream,0,.86f,k*(L+.012f),2*W-.1f,.09f,.03f);
            Part(dark,0,Head+.02f,k*(L+.01f),1.7f,.27f,.08f);
            foreach(int side in new[]{-1,1})
            {
                Part(dark,side*.78f,.66f,k*(L+.02f),.38f,.2f,.05f);
                busLamps[end*2+(side<0?0:1)]=Part(busWhite,side*.78f,.66f,k*(L+.045f),.3f,.12f,.03f).GetComponent<Renderer>();
            }
            destinations[end]=Sign(hull,new(0,Head+.02f,k*(L+.055f)),"",.026f,new Color(1,.72f,.25f));
            destinations[end].transform.localRotation=Quaternion.Euler(0,end==0?0:180,0);
        }
        // Far enough out for the open door to slide behind it.
        Part(dark,W+.05f,2.4f,1.6f,.11f,.2f,1.3f);
        destinations[2]=Sign(hull,new(W+.11f,2.4f,1.6f),"",.017f,new Color(1,.72f,.25f));
        destinations[2].transform.localRotation=Quaternion.Euler(0,-90,0);
        // Sensors of the driverless system.
        Shape(hull,"Bus",new(0,2.77f,0),new(.34f,.07f,.34f),dark,PrimitiveType.Cylinder);
        Shape(hull,"Bus",new(0,2.85f,0),new(.24f,.04f,.24f),steel,PrimitiveType.Cylinder);
        Part(dark,-.2f,2.73f,1.5f,1.1f,.08f,.9f);
        for(int i=0;i<2;i++)
        {
            var leaf=busDoors[i]=Group(hull,"Bus door",new(W+.02f,0,0));
            Shape(leaf,"Bus",new(0,.62f,0),new(.045f,.62f,.7f),paint);
            Shape(leaf,"Bus",new(0,2.36f,0),new(.045f,.12f,.7f),paint);
            foreach(int k in new[]{-1,1}) Shape(leaf,"Bus",new(0,1.6f,k*.32f),new(.045f,1.4f,.06f),dark);
        }
        // Above the roof and without shadows: under the ceiling it would hang right beside a
        // rider's hands and bleach them.
        var lamp=Group(hull,"Bus light",new(0,3.5f,0)).gameObject.AddComponent<Light>();
        lamp.color=new Color(1,.86f,.63f);
        lamp.range=4.6f;
        // For hands and walkers. The bus itself is lit by its own finish.
        lamp.intensity=1.1f;
        lamp.shadows=LightShadows.None;

        // The stops have their own finish, which stays in place.
        paint=Finish(new Color(.72f,.47f,.13f),"Graphite",.06f);
        dark=Finish(new Color(.075f,.085f,.1f),"Graphite");
        steel=Finish(new Color(.4f,.42f,.43f),"Graphite",.05f);
        cream=Finish(new Color(.66f,.62f,.5f),"Graphite",.08f);
        for(int i=0;i<2;i++)
        {
            var post=Group(root,"Bus stop",Shuttle.Posts[i]);
            post.localRotation=Quaternion.Euler(0,new Shuttle.Pose(i==0?-50:41).Degrees,0);
            // Players and grenades only: the pole is too thin to bother a horde with.
            post.gameObject.layer=3;
            var pole=post.gameObject.AddComponent<BoxCollider>();
            pole.center=Vector3.up*1.3f;
            pole.size=new(.12f,2.6f,.12f);
            void Bit(Material mat,float x,float y,float w,float h,float d)
                =>Shape(post,"Bus stop",new(x,y,0),new(w,h,d),mat);
            Bit(steel,0,1.3f,.075f,2.6f,.075f);
            Bit(dark,0,.05f,.34f,.1f,.34f);
            Bit(paint,0,2.35f,.72f,.52f,.1f);
            Bit(dark,0,1.92f,.72f,.24f,.1f);
            Bit(cream,0,1.36f,.4f,.54f,.1f);
            postTags[i]=Shape(post,"Bus stop",new(0,2.67f,0),new(.2f,.07f,.1f),busReady);
            var board=Group(post,"Board",Vector3.zero);
            for(int side=0;side<2;side++)
            {
                var face=Group(board,"Face",Vector3.zero);
                face.localRotation=Quaternion.Euler(0,side*180,0);
                Sign(face,new(0,2.41f,-.055f),"BUS",.036f,new Color(.05f,.05f,.06f));
                Sign(face,new(0,2.18f,-.055f),Shuttle.Names[i],.0125f,new Color(.05f,.05f,.06f));
                Sign(face,new(0,1.5f,-.055f),"Grotestraat",.0085f,new Color(.05f,.05f,.06f));
                Sign(face,new(0,1.36f,-.055f),"Fare  "+Shuttle.Fare,.0085f,new Color(.05f,.05f,.06f));
            }
            // One live line, on the side people walk up to from the village.
            timetables[i]=Sign(post,new(0,1.92f,i==1?-.055f:.055f),"",.0155f,new Color(1,.72f,.25f));
            timetables[i].transform.localRotation=Quaternion.Euler(0,i==1?0:180,0);
        }
        busChime=Tone("Bus chime",880,.55f);
        busHorn=Tone("Bus horn",330,.6f,.12f);
    }

    // Called with the pose on screen, and by the host with an older one while a shot resolves.
    internal void PlaceBus(Shuttle.Pose pose)=>
        hull.SetPositionAndRotation(pose.Position,Quaternion.Euler(0,pose.Degrees,0));
    // The bus carried the player: that is no step, no sprint and no bob.
    internal void RideAlong(Vector3 by)
    {
        lastPosition+=by;
        audioAt+=by;
    }

    void DrawBus(NightWatch state)
    {
        var bus=state.bus;
        PlaceBus(bus.Shown);
        var ride=new Vector4(bus.Shown.X,bus.Shown.Z,Mathf.Sin(bus.Shown.Yaw),Mathf.Cos(bus.Shown.Yaw));
        foreach(var mat in busFinish) mat.SetVector("_Ride",ride);
        float dt=Mathf.Min(.05f,Time.deltaTime);
        bool open=bus.DoorsOpen;
        doorsOpen=Mathf.MoveTowards(doorsOpen,open?1:0,dt*2);
        float slide=Mathf.SmoothStep(0,1,doorsOpen);
        for(int i=0;i<2;i++) busDoors[i].localPosition=new(Shuttle.HalfWidth+.02f+.03f*slide,0,(i==0?-1:1)*(.355f+.71f*slide));
        doorBlock.SetActive(!open);
        ramp.gameObject.SetActive(open);

        var step=bus.Shown.Position-bus.Before.Position;
        if(step.sqrMagnitude<4) wheelTurn=(wheelTurn+step.magnitude*Mathf.Sign(bus.Speed)/.36f*Mathf.Rad2Deg)%360;
        foreach(var wheel in busWheels) wheel.localRotation=Quaternion.Euler(wheelTurn,0,0)*Quaternion.Euler(0,0,90);

        // Where it goes next: a bus at rest leaves for the other end.
        int next=open?1-bus.Target:bus.Target;
        if(shownStop!=next)
        {
            shownStop=next;
            foreach(var sign in destinations){sign.text=Shuttle.Names[next];Drape(sign);}
            for(int i=0;i<4;i++) busLamps[i].sharedMaterial=i/2==next?busWhite:busRed;
        }
        for(int i=0;i<2;i++)
        {
            string text=BusNews(state,i);
            if(text==timetableText[i]) continue;
            timetableText[i]=text;
            timetables[i].text=text;
            Drape(timetables[i]);
            postTags[i].GetComponent<Renderer>().sharedMaterial=state.BusRuns && bus.Ready?busReady:busBusy;
        }
        BusAudio(state,dt);
    }
    static string BusNews(NightWatch state,int stop)
    {
        var bus=state.bus;
        if(!state.BusRuns) return "Road closed";
        switch(bus.State)
        {
            case Shuttle.Stage.Rest: return bus.Wait>0?"Next "+Clock(bus.Wait):"Ready";
            case Shuttle.Stage.Boarding: return bus.Target==stop?"Boarding":"On its way";
            default: return bus.Target==stop?"Arriving":"Departed";
        }
    }
    internal static string Clock(float time)
    {
        int left=Mathf.CeilToInt(time);
        return $"{left/60}:{left%60:00}";
    }
    void BusAudio(NightWatch state,float dt)
    {
        if(bank==null) return;
        var bus=state.bus;
        busSound??=Loop(hull,"generator_loop",26);
        float pace=Mathf.Abs(bus.Speed);
        busSound.pitch=Mathf.MoveTowards(busSound.pitch,.62f+pace*.085f,dt);
        bool idle=bus.State==Shuttle.Stage.Rest;
        Run(busSound,Mathf.MoveTowards(busSound.volume,(idle?0:.16f+.035f*pace)*effectsGain,dt));
        var at=bus.Shown.Position+Vector3.up*1.6f;
        if(busStage!=bus.State)
        {
            busStage=bus.State;
            if(busStage==Shuttle.Stage.Boarding || busStage==Shuttle.Stage.Rest)
                Carry(busChime,at,.5f,1,60);
            Carry(bank.Pick("gate_open"),at,.4f,1.5f,24);
        }
        if(bus.Held && Time.time>hornAt)
        {
            hornAt=Time.time+2.4f;
            Carry(busHorn,at,.8f,1,50);
        }
    }
}
