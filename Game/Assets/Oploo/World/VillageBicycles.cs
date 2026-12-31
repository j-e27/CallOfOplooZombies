using UnityEngine;

public sealed partial class WatchView
{
    sealed partial class HouseMesh
    {
        public int VertexCount=>vertices.Count;
        public void TurnFrom(int first,Vector3 pivot,Quaternion turn)
        {
            for(int i=first;i<vertices.Count;i++) vertices[i]=pivot+turn*(vertices[i]-pivot);
        }
    }

    // One bicycle in local metres. The caller batches it with the surrounding
    // scenery and decides whether it needs a walking collider.
    static void CityBike(Vector3 origin,HouseMesh frame,HouseMesh tyre,HouseMesh metal,
        HouseMesh reflector,HouseMesh leather,int style,int seed,bool display=false)
    {
        var parts=new[]{frame,tyre,metal,reflector,leather};
        var start=System.Array.ConvertAll(parts,m=>m.VertexCount);
        bool stepThrough=style%2==0;
        var axle=Vector3.forward;
        var rear=origin+new Vector3(-.535f,.35f,0);
        var front=origin+new Vector3(.535f,.35f,0);
        var crank=origin+new Vector3(-.092f,.295f,0);
        var post=origin+new Vector3(-.224f,.786f,0);
        var fork=origin+new Vector3(.413f,.706f,0);
        var head=origin+new Vector3(.371f,.864f,0);
        var saddle=origin+new Vector3(-.264f,.935f,0);
        var bars=origin+new Vector3(.339f,stepThrough?1.086f:1.021f,0);
        void Rod(HouseMesh mesh,Vector3 a,Vector3 b,float r)=>mesh.Tube(a,b,r,r,6);
        Vector3 Radius(float angle)=>new(Mathf.Cos(angle),Mathf.Sin(angle),0);

        void WheelSet(Vector3 hub,bool back)
        {
            // Rounded tyre profile, rim and alternating tangential spokes.
            const int count=32;
            for(int i=0;i<count;i++)
            {
                var a=Radius(i*Mathf.PI*2/count);
                var b=Radius((i+1)*Mathf.PI*2/count);
                Vector3 section=hub+a*.349f, next=hub+b*.349f;
                tyre.Face(section-axle*.011f,next-axle*.011f,next+axle*.011f,section+axle*.011f,a+b);
                float side=(i%2==0?1:-1)*.025f;
                var spoke=hub+Radius((i+(i%4<2?3:-3))*Mathf.PI*2/count)*.031f+axle*side;
                metal.Tube(spoke,hub+a*.304f,.0021f,.0016f,3);
                for(int s=-1;s<=1;s+=2)
                {
                    Vector3 rim=hub+axle*(.018f*s),lip=axle*(.011f*s);
                    tyre.Face(section+lip,next+lip,rim+b*.319f,rim+a*.319f,a+axle*s);
                    metal.Face(rim+a*.319f,rim+b*.319f,rim+b*.302f,rim+a*.302f,axle*s);
                }
            }
            Rod(metal,hub-axle*.079f,hub+axle*.079f,.031f);
            if(style==1) return;
            // Mudguards with thin stays on either side of the wheel.
            float start=back?.24f:.65f;
            for(int i=0;i<17;i++)
            {
                var a=Radius(start+i*.174f);
                var b=Radius(start+(i+1)*.174f);
                var p=hub+a*.372f;
                var q=hub+b*.372f;
                var offset=axle*.033f;
                frame.Face(p-offset,q-offset,q+offset,p+offset,a+b);
                for(int s=-1;s<=1;s+=2)
                {
                    frame.Face(p+s*offset,q+s*offset,q+s*offset-b*.018f,p+s*offset-a*.018f,s*axle);
                    if(i==13) Rod(metal,hub+s*axle*.061f,p+s*offset,.004f);
                }
            }
        }
        WheelSet(rear,true);
        // The entire front assembly turns around the inclined head tube.
        var steering=System.Array.ConvertAll(parts,m=>m.VertexCount);
        WheelSet(front,false);
        Rod(metal,head,bars,.015f);
        Rod(metal,head+Vector3.right*.035f,head+Vector3.right*.127f,.043f);
        for(int s=-1;s<=1;s+=2)
        {
            Rod(frame,front+axle*(s*.064f),fork,.016f);
            var grip=bars+new Vector3(-.077f,.033f,s*.204f);
            Rod(metal,bars,grip,.012f);
            Rod(tyre,grip,grip+new Vector3(-.05f,0,s*.108f),.018f);
            Rod(metal,grip,grip+new Vector3(.037f,-.044f,s*.082f),.007f);
        }
        float sign=seed%2==0?1:-1;
        var steer=Quaternion.AngleAxis(sign*(display?8:14+seed%19),head-fork);
        for(int i=0;i<parts.Length;i++) parts[i].TurnFrom(steering[i],fork,steer);
        Rod(frame,crank,post,.021f);
        Rod(frame,crank,fork,.027f);
        Rod(frame,fork,head,.026f);
        Rod(frame,stepThrough?Vector3.Lerp(crank,post,.37f):post,head,.018f);
        Rod(metal,post,saddle,.014f);
        // Tapered saddle and pedals.
        leather.Tube(saddle-Vector3.right*.102f,saddle+Vector3.right*.147f,.069f,.029f,10);
        leather.Box(saddle+Vector3.up*.039f,new(.169f,.043f,.146f));
        for(int s=-1;s<=1;s+=2)
        {
            var end=axle*(s*.064f);
            Rod(frame,rear+end,post,.011f);
            Rod(frame,rear+end,crank+end,.013f);
            var elbow=crank+end+new Vector3(.122f*s,.1f*s,0);
            Rod(metal,crank+end,elbow,.014f);
            tyre.Box(elbow+end*.63f,new(.085f,.024f,.108f));
        }
        Rod(metal,crank-axle*.071f,crank+axle*.071f,.029f);
        metal.Ring(crank-axle*.069f,-axle,.096f,.078f,0,360,.013f);
        for(int j=0;j<5;j++) Rod(metal,crank-axle*.07f,crank-axle*.07f+Radius(j*1.257f)*.085f,.008f);
        for(int s=-1;s<=1;s+=2)
            Rod(tyre,crank-axle*.078f+Vector3.up*(s*.09f),rear-axle*.078f+Vector3.up*(s*.042f),.007f);
        var lean=Quaternion.Euler(display?3:7+seed%6,display?0:sign*(3+seed%8),0);
        if(!display) Rod(tyre,crank,origin+Quaternion.Inverse(lean)*new Vector3(-.28f,0,.24f),.009f);
        if(style!=1) Rack();
        for(int i=0;i<parts.Length;i++) parts[i].TurnFrom(start[i],origin,lean);

        void Rack()
        {
            var rack=rear+Vector3.up*.43f;
            for(int s=-1;s<=1;s+=2)
            {
                var rail=rack+axle*(s*.076f);
                Rod(metal,rail-Vector3.right*.25f,rail+Vector3.right*.22f,.01f);
                Rod(metal,rear+axle*(s*.064f),rail-Vector3.right*.16f,.008f);
            }
            for(int j=-2;j<=2;j++)
                metal.Box(rack+Vector3.right*(.104f*j),new(.023f,.015f,.16f));
            reflector.Box(rack-Vector3.right*.251f,new(.038f,.066f,.108f));
            if(style==2)
            {
                leather.Box(rack+new Vector3(-.018f,-.11f,-.145f),new(.327f,.274f,.13f));
                tyre.Box(rack+new Vector3(-.018f,-.017f,-.158f),new(.34f,.093f,.149f));
                metal.Box(rack+new Vector3(-.018f,-.066f,-.239f),new(.033f,.052f,.016f));
            }
        }
    }

    internal sealed partial class SchoolRoute
    {
        readonly Material bikeTyre=Finish(new(.111f,.114f,.122f),"Graphite"),
            alloy=Finish(new(.7f,.73f,.74f),"Graphite"),
            saddleLeather=Finish(new(.37f,.225f,.149f),"Graphite");

        readonly Material midnight=Finish(new(.13f,.19f,.24f),"Graphite");
        Material Enamel(int seed)=>(seed%5) switch {0=>midnight,1=>alloyTrim,_=>graphite};
        readonly Material alloyTrim=Finish(new(.44f,.45f,.46f),"Graphite");

        void Bicycle(float x,float z,float lift=0)
        {
            int seed=Mathf.Abs(Mathf.RoundToInt(x*11+z*7));
            int style=seed%4;
            CityBike(new(x,.06f+lift,z),Batch(Enamel(seed)),Batch(bikeTyre),Batch(alloy),Batch(red),
                Batch(style==1?iron:saddleLeather),style,seed,lift>0);
            if(lift==0) Solid(new(x,.41f,z),new(1.7f,.8f,.3f));
        }
    }
}
