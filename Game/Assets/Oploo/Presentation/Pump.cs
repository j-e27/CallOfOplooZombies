using UnityEngine;

public sealed partial class WatchView
{
    Material pumpSignal;
    Transform pumpFan,pumpBody,outflow;
    float pumpSpeed;
    readonly Transform[] pumpNeedles=new Transform[2];

    // A site pump on a skid: an electric motor drives a round pump house. A ribbed hose sucks the water
    // out of the deep part, and a flat blue hose carries it over the sandbags.
    void BuildPump(Material steel,Material brass,Material ink,Material metal)
    {
        var unit=Group(district,"Pump",NightWatch.Pump-Vector3.up*NightWatch.Pump.y);
        var solid=unit.gameObject.AddComponent<BoxCollider>();
        solid.center=new(0,.72f,0);
        solid.size=new(1.7f,1.44f,.74f);
        // Walkers cannot follow a player onto it.
        PlayerBlock(unit,new(0,2.9f,0),new(1.7f,3,.74f));

        var blue=Finish(new(.05f,.21f,.42f),"Graphite");
        var red=Finish(new(.68f,.18f,.08f),"Graphite");
        var face=Finish(new(.91f,.86f,.69f),"Graphite",.1f);
        var rubber=Finish(new(.045f,.047f,.05f),"Graphite");
        blue.SetFloat("_TruckCoat",1);
        red.SetFloat("_TruckCoat",1);
        var hose=Finish(new(.06f,.19f,.46f),"Graphite");
        hose.SetFloat("_Grit",.32f);
        pumpSignal=Finish(new(1,.51f,.11f),"Graphite");

        // ---- Skid ----
        HouseMesh frame=new(),bolts=new();
        foreach(float z in new[]{-.3f,.3f})
        {
            frame.Box(new(0,.27f,z),new(1.66f,.11f,.07f));
            foreach(float x in new[]{-.72f,.72f})
            {
                frame.Box(new(x,.11f,z),new(.08f,.22f,.08f));
                frame.Box(new(x,.02f,z),new(.18f,.03f,.16f));
            }
        }
        foreach(float x in new[]{-.8f,-.3f,.2f,.8f}) frame.Box(new(x,.27f,0),new(.07f,.09f,.6f));
        // A guard at both ends. Nothing runs between them, so that the switch box can be read from behind.
        foreach(float x in new[]{-.78f,.78f})
        {
            foreach(float z in new[]{-.3f,.3f}) frame.Tube(new(x,.3f,z),new(x,1.28f,z*.55f),.022f,.022f);
            frame.Tube(new(x,1.28f,-.165f),new(x,1.28f,.165f),.022f,.022f);
        }
        frame.Attach(unit,"Pump skid",steel);

        // ---- Motor, with its axle along x ----
        pumpBody=Group(unit,"Pump unit",Vector3.zero);
        const float axle=.66f;
        HouseMesh motor=new(),dark=new(),pale=new();
        motor.Disc(new(.18f,axle,0),new(.70f,axle,0),.2f,20);
        for(int i=0;i<20;i++)
        {
            // Cooling fins all round, apart from where the feet and the terminal box sit.
            float angle=i*18*Mathf.Deg2Rad;
            var out_=new Vector3(0,Mathf.Cos(angle),Mathf.Sin(angle));
            if(out_.y>.94f || out_.y<-.8f) continue;
            motor.Box(new Vector3(.44f,axle,0)+out_*.215f,Vector3.right*.48f,out_*.055f,Vector3.Cross(Vector3.right,out_)*.012f);
        }
        motor.Disc(new(.13f,axle,0),new(.19f,axle,0),.225f,20);
        foreach(float x in new[]{.28f,.6f}) motor.Box(new(x,.40f,0),new(.09f,.18f,.38f));
        motor.Box(new(.44f,.9f,0),new(.2f,.1f,.16f));
        // An eye to lift it by.
        motor.Loop(new(.25f,.915f,0),Vector3.right,Vector3.up,.045f,.012f);
        // The fan cowl: a ring with bars, so that the blades show.
        for(int i=0;i<20;i++)
        {
            float a=i*18*Mathf.Deg2Rad,b=(i+1)*18*Mathf.Deg2Rad;
            Vector3 P(float t,float x,float r)=>new(x,axle+Mathf.Cos(t)*r,Mathf.Sin(t)*r);
            var out_=new Vector3(0,Mathf.Cos((a+b)*.5f),Mathf.Sin((a+b)*.5f));
            motor.Face(P(a,.69f,.225f),P(b,.69f,.225f),P(b,.83f,.225f),P(a,.83f,.225f),out_);
            motor.Face(P(a,.69f,.205f),P(b,.69f,.205f),P(b,.83f,.205f),P(a,.83f,.205f),-out_);
            motor.Face(P(a,.83f,.205f),P(b,.83f,.205f),P(b,.83f,.225f),P(a,.83f,.225f),Vector3.right);
        }
        foreach(float r in new[]{.07f,.14f}) dark.Loop(new(.835f,axle,0),Vector3.forward,Vector3.up,r,.005f);
        for(int i=0;i<4;i++)
        {
            var out_=Quaternion.Euler(i*45,0,0)*Vector3.up*.21f;
            dark.Tube(new Vector3(.835f,axle,0)-out_,new Vector3(.835f,axle,0)+out_,.005f,.005f,5);
        }
        pumpFan=Group(pumpBody,"Fan",new(.76f,axle,0));
        var blades=new HouseMesh();
        for(int i=0;i<6;i++)
        {
            var turn=Quaternion.Euler(i*60,0,0);
            blades.Box(turn*new Vector3(0,.11f,0),turn*new Vector3(.05f,0,.045f),turn*Vector3.up*.16f,turn*new Vector3(-.003f,0,.004f));
        }
        blades.Disc(new(-.03f,0,0),new(.03f,0,0),.045f,12);
        blades.Attach(pumpFan,"Fan blades",metal);

        // ---- Coupling and pump house ----
        dark.Disc(new(-.02f,axle,0),new(.14f,axle,0),.05f,12);
        foreach(float x in new[]{.02f,.09f}) bolts.Disc(new(x-.015f,axle,0),new(x+.015f,axle,0),.1f,14);
        // The house widens towards the outlet, like the shell of a snail.
        const int turns=22;
        for(int i=0;i<turns;i++)
        {
            float a=i*360f/turns,b=(i+1)*360f/turns;
            float Radius(float t)=>.235f+.10f*t/360;
            Vector3 P(float t,float x,float r)=>new(x,axle+Mathf.Cos(t*Mathf.Deg2Rad)*r,Mathf.Sin(t*Mathf.Deg2Rad)*r);
            float p=Radius(a),q=Radius(b);
            var out_=P((a+b)*.5f,0,1)-new Vector3(0,axle,0);
            const float back=-.06f,front=-.34f,bevel=.05f;
            motor.Face(P(a,back-bevel,p),P(b,back-bevel,q),P(b,front+bevel,q),P(a,front+bevel,p),out_);
            motor.Face(P(a,back,p-bevel),P(b,back,q-bevel),P(b,back-bevel,q),P(a,back-bevel,p),out_+Vector3.right);
            motor.Face(P(a,front,p-bevel),P(b,front,q-bevel),P(b,front+bevel,q),P(a,front+bevel,p),out_+Vector3.left);
            motor.Face(P(a,back,0),P(a,back,p-bevel),P(b,back,q-bevel),P(b,back,q-bevel),Vector3.right);
            motor.Face(P(a,front,0),P(a,front,p-bevel),P(b,front,q-bevel),P(b,front,q-bevel),Vector3.left);
        }
        motor.Box(new(-.2f,.38f,0),new(.2f,.14f,.34f));
        for(int i=0;i<8;i++)
        {
            var at=new Vector3(-.345f,axle,0)+Quaternion.Euler(i*45,0,0)*Vector3.up*.17f;
            bolts.Disc(at-Vector3.right*.012f,at+Vector3.right*.012f,.018f,6);
        }

        // ---- Suction: a flange, a bend and the ribbed hose into the deep water ----
        void Flange(Vector3 at,Vector3 way,float radius)
        {
            motor.Disc(at-way*.02f,at+way*.02f,radius,16);
            var side=Vector3.Cross(way,Mathf.Abs(way.y)>.9f?Vector3.right:Vector3.up).normalized;
            for(int i=0;i<6;i++)
            {
                var bolt=at+Quaternion.AngleAxis(i*60,way)*side*(radius-.025f);
                bolts.Disc(bolt-way*.032f,bolt+way*.032f,.012f,6);
            }
        }
        static Vector3 Curve(Vector3[] p,float t)
        {
            t*=p.Length-1;
            int i=Mathf.Min((int)t,p.Length-2);
            t-=i;
            Vector3 a=p[Mathf.Max(0,i-1)],b=p[i],c=p[i+1],d=p[Mathf.Min(p.Length-1,i+2)];
            return .5f*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*b-a-3*c+d)*t*t*t);
        }
        motor.Tube(new(-.34f,axle,0),new(-.5f,axle,0),.095f,.095f,16);
        Flange(new(-.5f,axle,0),Vector3.right,.15f);
        var suction=new HouseMesh();
        var path=new Vector3[]{new(-.52f,axle,0),new(-.74f,.6f,-.04f),new(-.88f,.33f,-.4f),new(-.86f,.12f,-1f),new(-.62f,.09f,-1.9f),new(-.72f,.09f,-2.9f),new(-.9f,.11f,-3.9f),new(-1.22f,.23f,-4.65f),new(-1.55f,.13f,-5.45f),new(-1.7f,.06f,-6.8f)};
        const int ribs=158;
        for(int i=0;i<ribs;i++)
        {
            Vector3 a=Curve(path,i/(float)ribs),b=Curve(path,(i+.5f)/ribs),c=Curve(path,(i+1f)/ribs);
            suction.Tube(a,b,.088f,.105f,12);
            suction.Tube(b,c,.105f,.088f,12);
        }
        suction.Attach(unit,"Suction hose",rubber);

        // ---- Outlet: a pipe with a valve and a gauge, then the flat hose over the sandbags ----
        motor.Tube(new(-.2f,axle+.12f,.18f),new(-.2f,1.07f,.18f),.075f,.075f,16);
        Flange(new(-.2f,1.07f,.18f),Vector3.up,.125f);
        var bend=new Vector3[]{new(-.2f,1.07f,.18f),new(-.2f,1.2f,.2f),new(-.2f,1.24f,.32f),new(-.2f,1.16f,.45f)};
        for(int i=0;i<8;i++) motor.Tube(Curve(bend,i/8f),Curve(bend,(i+1)/8f),.075f,.075f,14);
        // Steel hose ferrules and worm-drive clamp housings.
        for(int i=0;i<2;i++)
        {
            var at=i==0?path[0]:bend[3];
            var dir=(i==0?path[1]-at:new Vector3(0,-.44f,.21f)).normalized;
            float radius=i==0?.108f:.083f;
            foreach(float d in new[]{.024f,.108f})
            {
                bolts.Disc(at+dir*d,at+dir*(d+.026f),radius,16);
                dark.Box(at+dir*(d+.013f)+Vector3.right*radius,new(.022f,.036f,.042f));
            }
        }
        // Hand wheel on the valve.
        pale.Loop(new(-.2f,1.02f,.02f),Vector3.right,Vector3.up,.1f,.012f);
        for(int i=0;i<3;i++)
        {
            var spoke=Quaternion.Euler(0,0,i*60)*Vector3.up*.1f;
            pale.Tube(new Vector3(-.2f,1.02f,.02f)-spoke,new Vector3(-.2f,1.02f,.02f)+spoke,.009f,.009f,5);
        }
        bolts.Tube(new(-.2f,1.02f,.0f),new(-.2f,1.02f,.13f),.014f,.014f,6);
        var lay=new Vector3[]{new(-.2f,1.16f,.45f),new(-.2f,.72f,.66f),new(-.18f,.2f,.86f),new(-.05f,.07f,1.5f),new(.42f,.06f,3f),new(.15f,.06f,4.7f),
            new(-.35f,.07f,6.6f),new(-.6f,.12f,7.32f),new(-.66f,.6f,7.5f),new(-.7f,1.0f,7.76f),new(-.72f,.9f,8.2f),new(-.72f,.42f,8.42f)};
        outflow=Group(unit,"Outlet hose",Vector3.zero);
        var flat=new HouseMesh();
        const int lengths=70;
        for(int i=0;i<lengths;i++)
        {
            // An oval that lies down on the road.
            Vector3 a=Curve(lay,i/(float)lengths),b=Curve(lay,(i+1f)/lengths);
            float Flat(float t)=>Mathf.SmoothStep(0,1,t*14);
            Vector3 Skin(Vector3 at,Vector3 way,float s,int k)
            {
                var side=Vector3.Cross(Vector3.up,way).normalized;
                var top=Vector3.Cross(way,side);
                float angle=k*Mathf.PI/5;
                return at+side*(Mathf.Cos(angle)*Mathf.Lerp(.078f,.105f,s))+top*(Mathf.Sin(angle)*Mathf.Lerp(.078f,.05f,s));
            }
            Vector3 Way(float t)=>(Curve(lay,Mathf.Min(1,t+.004f))-Curve(lay,Mathf.Max(0,t-.004f))).normalized;
            Vector3 u=Way(i/(float)lengths),v=Way((i+1f)/lengths);
            float s0=Flat(i/(float)lengths),s1=Flat((i+1f)/lengths);
            for(int k=0;k<10;k++)
            {
                Vector3 p=Skin(a,u,s0,k),q=Skin(a,u,s0,k+1);
                flat.Face(p,q,Skin(b,v,s1,k+1),Skin(b,v,s1,k),p+q-2*a);
            }
        }
        flat.Attach(outflow,"Flat hose",hose);

        // ---- Switch box on a post, readable from both sides and clear of the outlet pipe ----
        HouseMesh box=new(),lamp=new(),gauge=new(),needle=new();
        frame=new HouseMesh();
        frame.Box(new(.24f,.8f,-.3f),new(.05f,1.0f,.05f));
        frame.Attach(unit,"Box post",steel);
        box.Box(new(.24f,1.12f,-.3f),new(.52f,.42f,.14f));
        box.Box(new(.24f,1.345f,-.3f),new(.56f,.03f,.155f));
        box.Attach(unit,"Switch box",red);
        foreach(int s in new[]{-1,1})
        {
            float z=-.3f+s*.072f;
            dark.Box(new(.24f,1.235f,z),new(.42f,.13f,.012f));
            var sign=Sign(unit,new(.24f,1.235f,z+s*.009f),"PUMP",.024f,new(1,.84f,.54f));
            sign.transform.localRotation=Quaternion.Euler(0,s==1?180:0,0);
            gauge.Disc(new(.1f,1.06f,z),new(.1f,1.06f,z+s*.012f),.062f,18);
            dark.Loop(new(.1f,1.06f,z+s*.012f),Vector3.right,Vector3.up,.066f,.008f);
            var centre=new Vector3(.1f,1.06f,z+s*.016f);
            for(int j=-5;j<=5;j++)
            {
                var radial=Quaternion.Euler(0,0,j*25)*Vector3.up;
                needle.Box(centre+radial*.05f,radial*(j%5==0?.014f:.008f),Vector3.Cross(Vector3.forward,radial)*.003f,Vector3.forward*.002f);
            }
            var pivot=Group(unit,"Pressure",centre+Vector3.forward*(s*.003f));
            pumpNeedles[(s+1)/2]=pivot;
            var dial=new HouseMesh();
            dial.Box(new(0,.018f,0),new(.005f,.053f,.003f));
            dial.Disc(Vector3.back*.003f,Vector3.forward*.003f,.007f,8);
            dial.Attach(pivot,"Pressure pointer",red);
            for(int vent=0;vent<4;vent++)
                dark.Box(new(.34f,.961f+.017f*vent,z),new(.22f,.008f,.009f));
            lamp.Tube(new(.25f,1.09f,z),new(.25f,1.09f,z+s*.03f),.026f,.02f,12);
            // Two push buttons under the lamp.
            pale.Disc(new(.35f,1.09f,z),new(.35f,1.09f,z+s*.022f),.024f,12);
            bolts.Disc(new(.42f,1.09f,z),new(.42f,1.09f,z+s*.022f),.024f,12);
        }
        // Power lead from the box to the motor.
        var lead=new Vector3[]{new(.42f,.92f,-.3f),new(.47f,.84f,-.3f),new(.48f,.85f,-.2f),new(.46f,.9f,-.08f)};
        for(int i=0;i<10;i++) dark.Tube(Curve(lead,i/10f),Curve(lead,(i+1)/10f),.014f,.014f,6);
        gauge.Attach(unit,"Gauge",face);
        needle.Attach(unit,"Gauge needle",ink);
        lamp.Attach(unit,"Pump lamp",pumpSignal);
        motor.Attach(pumpBody,"Motor and pump house",blue);
        dark.Attach(pumpBody,"Pump rubber",ink);
        bolts.Attach(pumpBody,"Pump bolts",brass);
        pale.Attach(pumpBody,"Pump hand wheel",red);
    }

    void DrawPump(NightWatch state,float dt)
    {
        pumpSignal.SetColor("_Tint",state.Drained?new Color(.31f,.9f,.56f):new Color(1,.51f,.11f));
        pumpSignal.SetFloat("_Glow",state.Powered || state.Drained?1.2f:0);
        // Only runs once somebody has started it.
        pumpSpeed=Mathf.MoveTowards(pumpSpeed,state.Drained?1:0,dt/1.6f);
        // Keep the outlet connected even with the pump idle.
        for(int i=0;i<2;i++)
            pumpNeedles[i].localRotation=Quaternion.Euler(0,0,(1-2*i)*Mathf.Lerp(120,-55,pumpSpeed));
        if(pumpSpeed<=0){pumpBody.localPosition=Vector3.zero;return;}
        pumpFan.Rotate(dt*1300*pumpSpeed,0,0,Space.Self);
        float t=Time.time;
        pumpBody.localPosition=new Vector3(0,Mathf.Sin(t*83),Mathf.Sin(t*67+1))*(.0022f*pumpSpeed);
    }
}
