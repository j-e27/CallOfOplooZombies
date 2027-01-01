using System.Collections.Generic;
using UnityEngine;

// Route 23 keeps open windows so riders can shoot out and walkers can climb in.
public sealed partial class WatchView
{
    Transform hull,ramp;
    readonly Transform[] busDoors=new Transform[2],busWheels=new Transform[4],postTags=new Transform[Shuttle.Posts.Length];
    readonly Renderer[] busLamps=new Renderer[4];
    readonly TextMesh[] destinations=new TextMesh[3],timetables=new TextMesh[Shuttle.Posts.Length];
    readonly string[] timetableText=new string[Shuttle.Posts.Length];
    Material busPaint,busWhite,busRed,busReady,busBusy;
    GameObject doorBlock;
    AudioSource busSound;
    AudioClip busChime,busHorn;
    float doorsOpen=1,wheelTurn,hornAt;
    int shownStop=-1;
    Shuttle.Stage busStage;
    bool soundedLastCall;

    // Built by tools/vehicles/build_bus.py: one mesh per moving part. Every corner carries its surface,
    // which OplooBus.shader paints, and how much light reaches it.
    static Dictionary<string,Mesh> BusModel()
    {
        using var file=new System.IO.BinaryReader(new System.IO.MemoryStream(Resources.Load<TextAsset>("Vehicles/bus").bytes));
        var parts=new Dictionary<string,Mesh>();
        for(int n=file.ReadInt32();n>0;n--)
        {
            string name=file.ReadString();
            var points=new Vector3[file.ReadInt32()];
            var index=new int[file.ReadInt32()];
            var normals=new Vector3[points.Length];
            var surface=new Vector2[points.Length];
            for(int i=0;i<points.Length;i++) points[i]=new Vector3(file.ReadInt16(),file.ReadInt16(),file.ReadInt16())/8000f;
            for(int i=0;i<points.Length;i++) normals[i]=new Vector3(file.ReadSByte(),file.ReadSByte(),file.ReadSByte())/127f;
            for(int i=0;i<points.Length;i++) surface[i].x=file.ReadByte();
            for(int i=0;i<points.Length;i++) surface[i].y=file.ReadByte()/255f;
            for(int i=0;i<index.Length;i++) index[i]=file.ReadInt32();
            var mesh=new Mesh{name="Oploo bus "+name,indexFormat=points.Length>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16};
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,surface);
            mesh.SetTriangles(index,0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            parts[name]=mesh;
        }
        return parts;
    }

    void BuildBus()
    {
        var model=BusModel();
        var noise=LookClouds();
        Material Paint(float cabin)
        {
            var mat=new Material(Resources.Load<Shader>("OplooBus")){name="Oploo bus"};
            mat.SetFloat("_Cabin",cabin);
            if(noise!=null) mat.SetTexture("_Clouds",noise);
            return mat;
        }
        Renderer Piece(Transform parent,string part,Material mat)
        {
            var node=Group(parent,"Bus",Vector3.zero).gameObject;
            node.AddComponent<MeshFilter>().sharedMesh=model[part];
            var skin=node.AddComponent<MeshRenderer>();
            skin.sharedMaterial=mat;
            return skin;
        }
        busPaint=Paint(1);
        busWhite=Finish(new Color(1,.95f,.8f),"Graphite",2.2f);
        busRed=Finish(new Color(1,.06f,.03f),"Graphite",1.3f);
        busReady=Finish(new Color(.25f,1,.45f),"Graphite",1.8f);
        busBusy=Finish(new Color(1,.45f,.08f),"Graphite",1.3f);

        hull=Group(root,"Bus",Vector3.zero);
        var body=hull.gameObject.AddComponent<Rigidbody>();
        body.isKinematic=true;
        body.useGravity=false;
        HousePaths.Vehicle=hull.gameObject;
        const float W=Shuttle.HalfWidth,L=Shuttle.HalfLength,Sill=.95f;
        const float stretch=L/2.5f;
        Piece(hull,"hull",busPaint).transform.localScale=new(1,1,stretch);
        var logo=Sign(hull,new(-W-.016f,.59f,0),"Bravo",.058f,new Color(.87f,.1f,.075f));
        logo.fontStyle=FontStyle.BoldAndItalic;
        logo.transform.localRotation=Quaternion.Euler(0,90,0);
        Drape(logo);
        var guard=new HouseMesh();
        var bolts=new HouseMesh();
        foreach(int end in new[]{-1,1})
        {
            for(int i=-4;i<=4;i++)
            {
                float x=i*.263f;
                guard.Tube(new(x,.22f,end*(L+.32f)),new(x,1.25f,end*(L+.025f)),.061f,.047f,10);
                foreach(float y in new[]{.36f,.72f,1.08f})
                    bolts.Tube(new(x,y,end*(L+.39f-.28f*y)),new(x,y,end*(L+.49f-.28f*y)),.038f,.038f,6);
            }
            foreach(float y in new[]{.36f,.72f,1.08f})
                {
                float z=end*(L+.39f-.28f*y);
                guard.Tube(new(-1.16f,y,z),new(1.16f,y,z),.084f,.084f,12);
                foreach(int s in new[]{-1,1})
                    guard.Tube(new(1.16f*s,y,z),new(1.24f*s,y,end*(L-.12f)),.084f,.071f,10);
            }
        }
        guard.Attach(hull,"Ram guards",VillageSurface("Graphite"));
        bolts.Attach(hull,"Guard fasteners",VillageSurface("Brass"));
        // Plain blocks inside the model stop players, walkers and bullets.
        void Solid(float x,float y,float z,float w,float h,float d)
        {
            var block=Group(hull,"Bus",new(x,y,z)).gameObject.AddComponent<BoxCollider>();
            block.size=new(w,h,d);
        }
        void Open(float x,float bottom,float top,float z,float w,float d)
            =>PlayerBlock(hull,new(x,(bottom+top)*.5f,z),new(w,top-bottom,d));

        Solid(0,.21f,0,2*W,.18f,2*L);
        Solid(0,2.61f,0,2*W,.18f,2*L);
        Solid(-W+.05f,.625f,0,.1f,.65f,2*L-.1f);
        Open(-W+.05f,Sill,2.52f,0,.1f,2*L);
        for(int k=-1;k<=1;k+=2)
        {
            Solid(W-.05f,.625f,k*1.585f*stretch,.1f,.65f,1.73f*stretch);
            Open(W-.05f,Sill,2.52f,k*1.6f*stretch,.1f,1.76f*stretch);
            Solid(0,.65f,k*(L-.05f),2*W,.7f,.1f);
            Open(0,1,2.52f,k*(L-.05f),2*W,.1f);
            // The seats across the end.
            Solid(0,.54f,k*2.16f*stretch,2*W-.2f,.48f,.48f);
            Open(0,.78f,2.52f,k*2.16f*stretch,2*W-.2f,.48f);
            foreach(int side in new[]{-1,1})
            {
                Solid(side*(W-.05f),(Sill+2.52f)*.5f,k*(L-.05f),.1f,2.52f-Sill,.1f);
                Solid(side*(W-.05f),(Sill+2.52f)*.5f,k*.77f*stretch,.09f,2.52f-Sill,.09f);
            }
        }
        // Nobody can stand on the roof.
        PlayerBlock(hull,new(0,4.6f,0),new(2*W,3.8f,2*L));
        doorBlock=new GameObject("Player block"){layer=PlayerOnly};
        doorBlock.transform.SetParent(hull,false);
        doorBlock.AddComponent<BoxCollider>().size=new(.1f,2.2f,1.5f*stretch);
        doorBlock.transform.localPosition=new(W-.05f,1.4f,0);
        // Also carries players over the step. Walkers ignore it.
        ramp=Group(hull,"Bus",new(W+.38f,.135f,0));
        ramp.localRotation=Quaternion.Euler(0,0,-19.5f);
        Piece(ramp,"ramp",busPaint);
        ramp.gameObject.layer=3;
        ramp.gameObject.AddComponent<BoxCollider>().size=new(.88f,.05f,1.36f);

        for(int i=0;i<4;i++)
        {
            int side=i<2?-1:1;
            busWheels[i]=Group(hull,"Wheel",new(side*(W-.11f),.36f,(i%2==0?-1:1)*Shuttle.Axle*stretch));
            // Modelled lying down with its outer face up.
            Piece(busWheels[i],"wheel",busPaint).transform.localRotation=Quaternion.Euler(0,0,-90*side);
            busLamps[i]=Piece(hull,"lamp"+i,busWhite);
            busLamps[i].transform.localScale=new(1,1,stretch);
            busLamps[i].shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        for(int end=0;end<2;end++)
        {
            int k=end==0?-1:1;
            destinations[end]=Sign(hull,new(0,2.42f,k*(L+.055f)),"",.023f,new Color(1,.64f,.08f),.7f);
            destinations[end].transform.localRotation=Quaternion.Euler(0,end==0?0:180,0);
        }
        destinations[2]=Sign(hull,new(W+.11f,2.4f,1.6f),"",.014f,new Color(1,.64f,.08f),.7f);
        destinations[2].transform.localRotation=Quaternion.Euler(0,-90,0);
        for(int i=0;i<2;i++) Piece(busDoors[i]=Group(hull,"Bus door",new(W+.02f,0,0)),"door",busPaint).transform.localScale=new(1,1,stretch);
        // Above the roof and without shadows: under the ceiling it would hang right beside a
        // rider's hands and bleach them.
        var lamp=Group(hull,"Bus light",new(0,3.5f,0)).gameObject.AddComponent<Light>();
        lamp.color=new Color(1,.86f,.63f);
        lamp.range=4.6f;
        // For hands and walkers. The bus itself is lit by its own finish.
        lamp.intensity=1.1f;
        lamp.shadows=LightShadows.None;

        // The stops have their own finish, which stays in place.
        var fixedPaint=Paint(0);
        for(int i=0;i<Shuttle.Posts.Length;i++)
        {
            var post=Group(root,"Bus stop",Shuttle.Posts[i]);
            post.localRotation=Quaternion.Euler(0,Shuttle.AtStop(i).Degrees,0);
            // Players and grenades only: the pole is too thin to bother a horde with.
            post.gameObject.layer=3;
            var pole=post.gameObject.AddComponent<BoxCollider>();
            pole.center=Vector3.up*1.3f;
            pole.size=new(.12f,2.6f,.12f);
            Piece(post,"stop",fixedPaint);
            postTags[i]=Piece(post,"beacon",busReady).transform;
            var board=Group(post,"Board",Vector3.zero);
            for(int side=0;side<2;side++)
            {
                var face=Group(board,"Face",Vector3.zero);
                face.localRotation=Quaternion.Euler(0,side*180,0);
                Sign(face,new(0,2.41f,-.055f),"23",.036f,new Color(.05f,.05f,.06f));
                Sign(face,new(0,2.18f,-.055f),Shuttle.Names[i],.0125f,new Color(.05f,.05f,.06f));
                Sign(face,new(0,1.5f,-.055f),i==2?"Huisarts":"Grotestraat",.0085f,new Color(.05f,.05f,.06f));
                Sign(face,new(0,1.36f,-.055f),i==2?"Terug gratis":"Rit  "+Shuttle.Fare,.0085f,new Color(.05f,.05f,.06f));
            }
            // One live line, on the side people walk up to from the village.
            timetables[i]=Sign(post,new(0,1.92f,i==1?-.055f:.055f),"",.0155f,new Color(1,.72f,.25f),.55f);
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
        busPaint.SetVector("_Ride",ride);
        float dt=Mathf.Min(.05f,Time.deltaTime);
        bool open=bus.DoorsOpen;
        doorsOpen=Mathf.MoveTowards(doorsOpen,open?1:0,dt*2);
        float slide=Mathf.SmoothStep(0,1,doorsOpen);
        for(int i=0;i<2;i++) busDoors[i].localPosition=new(Shuttle.HalfWidth+.02f+.03f*slide,0,(i==0?-1:1)*(Shuttle.DoorHalf*(.5f+slide)));
        doorBlock.SetActive(!open);
        ramp.gameObject.SetActive(open);

        var step=bus.Shown.Position-bus.Before.Position;
        if(step.sqrMagnitude<4) wheelTurn=(wheelTurn+step.magnitude*Mathf.Sign(bus.Speed)/.36f*Mathf.Rad2Deg)%360;
        foreach(var wheel in busWheels) wheel.localRotation=Quaternion.Euler(wheelTurn,0,0);

        // Where it goes next: a bus at rest leaves for the other end.
        int next=open?Shuttle.Next(bus.Target):bus.Target;
        if(shownStop!=next)
        {
            shownStop=next;
            foreach(var sign in destinations){sign.text="23  "+Shuttle.Names[next];Drape(sign);}
            for(int i=0;i<4;i++) busLamps[i].sharedMaterial=i/2==(Shuttle.AtStop(next).Route>bus.Shown.Route?1:0)?busWhite:busRed;
        }
        for(int i=0;i<Shuttle.Posts.Length;i++)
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
        if(!state.BusRuns) return "Weg dicht";
        switch(bus.State)
        {
            case Shuttle.Stage.Rest: return bus.Wait>0?"Over "+Clock(bus.Wait):"Staat klaar";
            case Shuttle.Stage.Boarding: return bus.Target==stop?"Instappen":"Onderweg";
            default: return bus.Target==stop?"Komt eraan":"Vertrokken";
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
        if(bus.State!=Shuttle.Stage.Boarding) soundedLastCall=false;
        else if(!soundedLastCall && bus.Wait<=Shuttle.LastCall)
        {
            soundedLastCall=true;
            Carry(busHorn,at,.72f,1,50);
        }
        if(bus.Held && Time.time>hornAt)
        {
            hornAt=Time.time+2.4f;
            Carry(busHorn,at,.8f,1,50);
        }
    }
}
