using UnityEngine;

public static partial class OplooBuild
{
    static void Beam(string mat,Vector3 a,Vector3 b,Vector3 normal,float width,float depth)
    {
        var direction=b-a;
        Box(mat,(a+b)*.5f,direction,Vector3.Cross(normal,direction.normalized)*width,normal*depth);
    }

    static void HouseStreet(Transform rooms,Transform garden)
    {
        var west=Vector3.left;
        var south=Vector3.back;
        var east=Vector3.right;
        var north=Vector3.forward;
        void Window(Vector3 pos,Vector3 n,float w,float h,int panes)
        {
            var r=Vector3.Cross(up,n);
            Box("Frame",pos,r*w,up*h,n*.085f);
            Panel("Pane",pos+n*.05f,r*(w-.16f),up*(h-.16f));
            if(pos.y<3)
                for(int i=0;i<18;i++)
                    Panel("Linen",pos+n*.056f+up*h*(i*.036f-.438f),r*(w-.17f),up*.016f);
            Panel("Linen",pos+n*.062f+up*h*.36f,r*(w-.12f),up*(h*.22f));
            Panel("Frame",pos+n*.075f+up*h*.235f,r*w,up*.075f);
            for(int i=1;i<panes;i++)
                Panel("Frame",pos+n*.08f+r*w*((float)i/panes-.5f)-up*h*.12f,r*.062f,up*h*.73f);
            Box("Sill",pos-up*h/2+n*.024f,r*(w+.06f),up*.08f,n*.21f);
        }
        // West is Grotestraat. The bay projects from the ground floor only.
        foreach(float z in new[]{-17.15f,-21.65f,-25.15f})
            Window(new(9.01f,4.96f,z),west,1.04f,1.65f,2);
        foreach(float x in new[]{14.4f,17.42f}) Window(new(x,4.9f,-27.68f),south,1.08f,1.72f,2);
        Block("Rose",new(9.09f,4.58f,-21.23f),new(.11f,3.04f,12.58f));
        Block("Rose",new(14.24f,3.04f,-27.61f),new(10.24f,6.08f,.1f));
        foreach(float x in new[]{10.83f,14.4f,17.38f}) Window(new(x,1.78f,-27.72f),south,1.17f,1.93f,2);
        foreach(var span in new[]{new Vector2(-27.51f,-19.44f),new Vector2(-18.1f,-14.92f)})
            Block("Rose",new(9.09f,1.56f,(span.x+span.y)/2),new(.15f,3.12f,span.y-span.x));
        Block("Rose",new(9.09f,2.9f,-18.77f),new(.15f,.44f,1.6f));
        Window(new(8.95f,1.82f,-16.53f),west,1.98f,1.96f,3);
        Window(new(8.95f,1.82f,-25.15f),west,1.09f,1.96f,2);
        Solid(rooms,"Rose",new(8.79f,1.92f,-21.66f),new(.77f,3.84f,1.94f));
        Window(new(8.34f,1.83f,-21.66f),west,1.23f,2.02f,2);
        for(int i=0;i<2;i++)
        {
            float s=i==0?-1:1;
            var a=new Vector3(8.43f,0,-21.66f+s*.94f);
            var b=new Vector3(9.1f,0,-21.66f+s*1.57f);
            var n=new Vector3(-.69f,0,s*.73f);
            Box("Rose",(a+b)*.5f+up*1.9f,(b-a)*s,up*3.8f,n*.18f);
            Window((a+b)/2+up*1.83f+n*.125f,n,.64f,2.02f,1);
        }
        Block("Rose",new(8.72f,3.92f,-21.66f),new(.92f,.12f,2.13f));
        for(int i=0;i<8;i++) Block("Plinth",new(8.36f,3.72f,-22.56f+i*.26f),new(.14f,.22f,.13f));
        Block("Frame",new(9.02f,2.44f,-18.77f),new(.14f,.48f,1.34f));
        Block("Pane",new(8.94f,2.44f,-18.77f),new(.06f,.34f,1.18f));
        Lettering("38",new Vector3(8.97f,1.58f,-19.86f),west,.22f,0,"Frame");
        var hinge=new GameObject("Front door").transform;
        hinge.SetParent(rooms);
        hinge.position=new Vector3(9.16f,0,-19.405f);
        hinge.gameObject.AddComponent<PorchDoor>();
        void Leaf(string mat,Vector3 c,Vector3 size)
        {
            var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(hinge,false);
            part.transform.localPosition=c;
            part.transform.localScale=size;
            part.GetComponent<Renderer>().sharedMaterial=Paint(mat,mat=="Graphite"?"383636":"d4bb7d");
        }
        Leaf("Graphite",new(0,1.14f,.635f),new(.1f,2.2f,1.27f));
        Leaf("Brass",new(-.07f,1.07f,1.09f),new(.09f,.07f,.19f));
        Leaf("Brass",new(-.07f,1.69f,.635f),new(.05f,.1f,.32f));
        Leaf("Brass",new(-.066f,1.25f,.635f),new(.035f,.12f,.09f));
        // Hipped roof, deep white fascia and paired flush rooflights.
        Block("Frame",new(9.04f,6.13f,-21.2f),new(.85f,.18f,13.18f));
        Block("Frame",new(14.12f,6.13f,-27.66f),new(10.87f,.18f,.41f));
        // White bargeboards follow the measured garden gable.
        var peak=new Vector3(27.5f,5.55f,-17.92f);
        foreach(float z in new[]{-22.38f,-13.49f})
        {
            Beam("Frame",peak,new(27.5f,3.38f,z),east,.135f,.21f);
            Block("Graphite",new(23.37f,3.39f,z),new(8.42f,.105f,.147f));
            Block("Sill",new(27.57f,1.74f,z),new(.095f,3.36f,.095f));
        }
        foreach(float z in new[]{-19.02f,-23.45f})
        {
            var slope=new Vector3(1,.707f,0).normalized;
            var normal=Vector3.Cross(north,slope);
            var c=new Vector3(11.62f,7.81f,z);
            Box("Graphite",c,north*1.02f,slope*1.32f,normal*.12f);
            Panel("Pane",c+normal*.065f,north*.88f,slope*1.14f);
            Panel("Sill",c+normal*.072f-slope*.555f,north*.94f,slope*.072f);
        }
        Block("Pavers",new(8,.124f,-21.27f),new(2.34f,.03f,12.6f));
        Solid(garden,"Hedge",new(14.1f,1.06f,-28.69f),new(10.54f,2.12f,.58f));
        Solid(garden,"Hedge",new(19.2f,1.06f,-28.15f),new(.47f,2.12f,1.15f));
        HedgeBox(new Vector3(14.1f,1.06f,-28.69f),10.54f,2.12f,.58f,21);
        HedgeBox(new Vector3(19.2f,1.06f,-28.15f),.47f,2.12f,1.15f,22);
        // The driveway meets the surveyed strip alongside the diagonal road.
        Block("Drive",new(47.62f,.034f,-25.1f),new(4.32f,.02f,10.64f));
        for(int i=0;i<17;i++)
        {
            var centre=new Vector3(46.04f,.22f,-27.13f+i*.41f);
            Crown(centre,.27f+i%3*.02f,i%2==0?"Hedge":"Leaf");
            if(i%2==0) CrownCards("OplooFoliageHedge",centre,.3f,i*19+4,1,1);
        }
        Solid(garden,"Rose",new(43.06f,1.52f,-23.6f),new(5.1f,3.04f,7.54f));
        for(int i=0;i<2;i++)
        {
            int side=i*2-1;
            Vector3 slope=new(2.77f*side,-1.62f,0);
            Box("Graphite",new(43.06f+side*1.385f,3.81f,-23.6f),slope,north*(8*side),Vector3.Cross(slope,north*side).normalized*.13f);
            for(int j=0;j<28;j++)
                Beam("SlateTrim",new(43.06f,4.72f,-27.52f+j*.29f),new(43.06f+side*2.77f,3.1f,-27.52f+j*.29f),north,.046f,.06f);
        }
        foreach(float z in new[]{-27.37f,-19.83f})
        {
            var c=new Vector3(43.06f,3.04f,z);
            var tri=Batch("Rose");
            tri.Add(c+east*2.55f);tri.Add(c-east*2.55f);tri.Add(c+up*1.57f);
            tri.Add(c+east*2.55f);tri.Add(c+up*1.57f);tri.Add(c-east*2.55f);
        }
        Block("Graphite",new(43.12f,1.24f,-27.41f),new(2.82f,2.48f,.12f));
        for(int j=1;j<7;j++) Block("SlateTrim",new(43.12f,j*.36f,-27.49f),new(2.8f,.025f,.03f));
        Block("Sill",new(45.65f,1.5f,-27.48f),new(.11f,3,.12f));
        foreach(float x in new[]{45.97f,46.56f})
        {
            Solid(garden,"Ink",new(x,.5f,-27.13f),new(.5f,.91f,.64f));
            Block("MillGreen",new(x,.98f,-27.13f),new(.56f,.08f,.68f));
        }
        for(int j=0;j<10;j++) Block("Graphite",new(38.33f,1,-27.48f+j*.188f),new(.12f,2,.176f));
        foreach(float x in new[]{38.33f,40.44f})
            Solid(garden,"Timber",new(x,1.048f,-27.5f),new(.15f,2.096f,.16f));
        for(int i=0;i<71;i++)
        {
            float x=9.19f+i*.408f;
            var p=new Vector3(x,1.88f+.05f*Mathf.Sin(3*x),x<19.35f?-28.69f:-27.53f);
            // Keep the clipped hedge silhouette free of repeated spherical caps.
            if(i%2==0) CrownCards("OplooFoliageHedge",p,.32f,i*23+9,1,1);
        }

        // WS-6b roof/facade details: painted shutters on the three first-floor windows,
        // a half-round gutter under the west eave and two downpipes at the facade ends.
        void Shutter(float zc,float side)
        {
            const float cx=8.95f, y=4.96f, h=1.72f, w=.52f;
            float sz=zc+side*.80f;
            foreach(float s in new[]{-1f,1f})
                Box("MillGreen",new(cx,y,sz+s*(w*.5f-.035f)),Vector3.right*.045f,up*h,Vector3.forward*.07f);
            foreach(float s in new[]{-1f,1f})
                Box("MillGreen",new(cx,y+s*(h*.5f-.035f),sz),Vector3.right*.045f,up*.07f,Vector3.forward*(w-.14f));
            for(int i=0;i<12;i++)
                Box("MillGreen",new(cx,y-.66f+i*.12f,sz),Vector3.right*.02f+up*.028f,up*.024f,Vector3.forward*(w-.14f));
            foreach(float s in new[]{-1f,1f})
                Box("Ink",new(cx-.026f,y+s*.55f,sz-side*.24f),Vector3.right*.012f,up*.06f,Vector3.forward*.16f);
            Box("Brass",new(cx-.03f,y,sz+side*.2f),Vector3.right*.016f,up*.05f,Vector3.forward*.05f);
        }
        foreach(float z in new[]{-17.15f,-21.65f,-25.15f})
        {
            Shutter(z,-1f);
            Shutter(z,1f);
        }
        Box("Graphite",new(9.42f,5.98f,-21.2f),Vector3.right*.14f,up*.1f,Vector3.forward*13.3f);
        for(int i=0;i<12;i++)
            Box("Graphite",new(9.42f,6.03f,-27.2f+i*1.1f),Vector3.right*.17f,up*.05f,Vector3.forward*.06f);
        foreach(float z in new[]{-27.35f,-15.1f})
        {
            Octagon("Graphite",new(8.97f,.12f,z),.055f,.055f,5.48f);
            Box("Graphite",new(9.16f,.2f,z),Vector3.right*.1f,up*.1f,Vector3.forward*.16f);
            Box("Graphite",new(9.42f,5.82f,z),Vector3.right*.17f,up*.24f,Vector3.forward*.17f);
            Beam("Graphite",new(8.97f,5.62f,z),new(9.42f,5.96f,z),Vector3.forward,.1f,.1f);
        }
    }
}
