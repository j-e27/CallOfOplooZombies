using System.Collections.Generic;
using UnityEngine;

public static partial class OplooBuild
{
    // Keep the measured roof and upper walls. Replace the sealed lower shell.
    static void OpenGroundFloor(List<Vector3> vertices, ref int split)
    {
        const float cut=3.12f;
        var upper=new List<Vector3>();
        var ring=new List<Vector3>(4);
        for(int i=0;i<split;i+=3)
        {
            ring.Clear();
            for(int j=0;j<3;j++)
            {
                var a=vertices[i+j];
                var b=vertices[i+(j+1)%3];
                if(a.y>=cut) ring.Add(a);
                if((a.y>cut && b.y<cut)||(a.y<cut && b.y>cut))
                    ring.Add(Vector3.Lerp(a,b,(cut-a.y)/(b.y-a.y)));
            }
            for(int k=2;k<ring.Count;k++)
                upper.AddRange(new[]{ring[0],ring[k-1],ring[k]});
        }
        vertices.RemoveRange(0,split);
        vertices.InsertRange(0,upper);
        split=upper.Count;
    }

    static void Block(string material,Vector3 c,Vector3 size)
    {
        Box(material,c,Vector3.right*size.x,up*size.y,Vector3.forward*size.z);
    }

    static void Solid(Transform parent,string material,Vector3 c,Vector3 size)
    {
        Block(material,c,size);
        var collider=new GameObject(material).AddComponent<BoxCollider>();
        collider.transform.SetParent(parent,false);
        collider.center=c;
        collider.size=size;
    }

    static void HouseAndGarden()
    {
        var rooms=new GameObject("House • living room and kitchen").transform;
        var garden=new GameObject("House • east garden").transform;
        void Room(string m,float x,float y,float z,float w,float h,float d)
            => Solid(rooms,m,new(x,y,z),new(w,h,d));
        void Yard(string m,float x,float y,float z,float w,float h,float d)
            => Solid(garden,m,new(x,y,z),new(w,h,d));
        void Trim(string m,float x,float y,float z,float w,float h,float d)
            => Block(m,new(x,y,z),new(w,h,d));
        // Face only the outside in the same brick as the surveyed upper storey.
        void BrickX(float x,float z,float width,float y,float height,float sign)
            => Panel("House",new(x,y,z),up*height,Vector3.forward*(width*sign));
        void BrickZ(float x,float z,float width,float sign)
            => Panel("House",new(x,1.56f,z),Vector3.right*(width*sign),up*3.12f);
        void Doorway(float x,float south,float north)
        {
            float s=x<10?-19.44f:-19.75f,n=x<10?-18.1f:-17.25f;
            void Side(float start,float end)
            {
                float centre=(start+end)/2,width=end-start;
                if(x<27)
                {
                    if(x<10) BrickX(x-.145f,centre,width,1.56f,3.12f,-1);
                    Room("Render",x,1.56f,centre,.28f,3.12f,width);
                    return;
                }
                BrickX(x+.145f,centre,width,.475f,.95f,1);
                BrickX(x+.145f,centre,width,2.875f,.49f,1);
                foreach(float edge in new[]{-1f,1f})
                    BrickX(x+.145f,centre+edge*(width*.5f-.16f),.32f,1.79f,1.68f,1);
                bool breach=centre< -20;
                if(breach)
                {
                    Barrier(rooms,"Garden sill",new(x,.475f,centre),new(.28f,.95f,width),Quaternion.identity);
                    Barrier(rooms,"Garden lintel",new(x,2.875f,centre),new(.28f,.49f,width),Quaternion.identity);
                    foreach(float side in new[]{-1f,1f})
                        Barrier(rooms,"Window jamb",new(x,1.79f,centre+side*(width*.5f-.16f)),new(.28f,1.68f,.32f),Quaternion.identity);
                }
                else Barrier(rooms,"Garden window",new(x,1.56f,centre),new(.28f,3.12f,width),Quaternion.identity);
                Trim("Render",x,.475f,centre,.28f,.95f,width);
                Trim("Render",x,2.875f,centre,.28f,.49f,width);
                foreach(float sign in new[]{-1f,1f})
                    Trim("Render",x,1.79f,centre+sign*(width*.5f-.16f),.28f,1.68f,.32f);
                foreach(float z in breach?new[]{start+.32f,end-.32f}:new[]{start+.32f,centre,end-.32f})
                    Trim("Frame",x,1.79f,z,.18f,1.68f,.082f);
                foreach(float y in breach?new[]{.95f,2.61f}:new[]{.95f,2.22f,2.61f})
                    Trim("Frame",x,y,centre,.18f,.072f,width-.56f);
                Trim("Oak",x,.94f,centre,.39f,.08f,width-.39f);
                if(!breach) Trim("WindowGlass",x,1.79f,centre,.018f,1.66f,width-.65f);
            }
            Side(south,s);
            Side(n,north);
            if(x<10 || x>27) BrickX(x+(x<10?-.145f:.145f),(s+n)*.5f,n-s,2.88f,.48f,x<10?-1:1);
            Room("Render",x,2.88f,(s+n)*.5f,.28f,.48f,n-s);
            foreach(float z in new[]{s,n}) Trim("Door",x,1.34f,z,.37f,2.68f,.12f);
            Trim("Door",x,2.65f,(s+n)*.5f,.38f,.13f,n-s+.16f);
        }
        // Two joined rectangles follow the L-shaped footprint, in metres.
        foreach(var room in new[]{new Vector4(14.25f,-21.22f,10,12.56f),new Vector4(23.32f,-17.94f,8.14f,8.7f)})
        {
            Room("Oak",room.x,.035f,room.y,room.z,.07f,room.w);
            Room("Render",room.x,3.09f,room.y,room.z,.14f,room.w);
            for(float z=room.y-room.w/2;z<room.y+room.w/2;z+=.28f)
                Trim("Timber",room.x,.071f,z,room.z,.003f,.009f);
        }
        BrickZ(14.2f,-14.82f,10,1);
        BrickZ(23.25f,-13.52f,8.34f,1);
        BrickZ(23.25f,-22.36f,8.34f,-1);
        BrickZ(14.25f,-27.55f,10,-1);
        BrickX(19.30f,-24.94f,5.22f,1.56f,3.12f,1);
        BrickX(19f,-14.22f,1.38f,1.56f,3.12f,-1);
        Doorway(9.27f,-27.5f,-14.96f);
        Doorway(27.36f,-22.24f,-13.6f);
        Doorway(19.15f,-27.5f,-13.6f);
        Room("Render",14.2f,1.56f,-14.95f,10,3.12f,.25f);
        Room("Render",23.25f,1.56f,-13.65f,8.34f,3.12f,.25f);
        Room("Render",23.25f,1.56f,-22.23f,8.34f,3.12f,.25f);
        Room("Render",14.25f,1.56f,-27.42f,10,3.12f,.25f);
        foreach(float x in new[]{11.45f,14.3f,17.1f,21.6f,24.7f})
        {
            float z=x<19?-27.42f:-22.23f;
            foreach(float side in x<19?new[]{1f}:new[]{-1f,1f})
            {
                Trim("Frame",x,1.64f,z+.14f*side,2.15f,1.85f,.04f);
                Trim("Glass",x,1.64f,z+.165f*side,1.99f,1.69f,.04f);
                Trim("Frame",x,1.64f,z+.19f*side,.06f,1.8f,.04f);
                Trim("Frame",x,2.07f,z+.19f*side,2.05f,.06f,.04f);
                Trim("Oak",x,.68f,z+.2f*side,2.3f,.1f,.32f);
            }
        }
        // Sitting area, bookcase, rug, coffee table and framed artwork.
        Trim("Rug",14,.08f,-23,6,.012f,4.6f);
        foreach(float sign in new[]{-1f,1f})
        {
            Trim("Frame",14+sign*2.85f,.09f,-23,.05f,.01f,4.36f);
            Trim("Frame",14,.09f,-23+sign*2.17f,5.7f,.01f,.05f);
            Trim("Timber",14+sign*2.69f,.09f,-23,.1f,.01f,4.05f);
            for(int j=0;j<21;j++) Trim("Linen",14+sign*3.06f,.087f,-25.1f+j*.21f,.14f,.011f,.112f);
        }
        Room("Couch",14,.39f,-24.4f,3.8f,.64f,1.15f);
        Room("Couch",14,.85f,-24.91f,3.8f,.84f,.27f);
        foreach(float x in new[]{12.25f,15.75f}) Room("Couch",x,.66f,-24.4f,.3f,.68f,1.14f);
        foreach(float x in new[]{13f,14f,15f})
        {
            Trim("Fabric",x,.75f,-24.26f,.96f,.15f,.8f);
            Box("Fabric",new(x,1.01f,-24.66f),Vector3.right*.96f,new(0,.62f,-.1f),new(0,.026f,.16f));
        }
        Barrier(rooms,"Coffee table",new(14,.39f,-22.2f),new(2,.56f,1),Quaternion.identity);
        Trim("Oak",14,.61f,-22.2f,2,.12f,1);
        foreach(float x in new[]{13.19f,14.81f})
        foreach(float z in new[]{-22.56f,-21.84f})
            Trim("Ink",x,.33f,z,.07f,.47f,.07f);
        Trim("Frame",14.3f,.714f,-22.2f,.47f,.08f,.32f);
        Trim("Door",14.3f,.765f,-22.2f,.48f,.023f,.33f);
        Octagon("Frame",new(13.45f,.68f,-22.2f),.099f,.12f,.18f);
        Octagon("Timber",new(13.45f,.861f,-22.2f),.095f,.095f,.004f);
        // Bookcase sits against the west wall, clear of the wainscot rail (x 9.472).
        Room("Timber",9.72f,.98f,-22.8f,.48f,1.8f,2.8f);
        string[] bindings={"Rug","Ink","Door","Linen","Couch","Plinth"};
        for(int tier=0;tier<3;tier++)
        {
            float y=.22f+tier*.53f;
            Trim("Oak",10.01f,y,-22.8f,.21f,.047f,2.82f);
            for(int i=0;i<16;i++)
            {
                float h=.31f+.039f*((i*3+tier)%4);
                float z=-24+i*.159f;
                Trim(bindings[(i*5+tier)%6],10.03f,y+.023f+h*.5f,z,.14f,h,.146f);
                Trim("Linen",10.103f,y+.12f,z,.009f,.018f,.126f);
            }
        }
        Trim("Oak",9.87f,1.91f,-22.8f,.64f,.08f,2.86f);
        foreach(float z in new[]{-24.18f,-21.42f}) Trim("Timber",10.03f,.98f,z,.17f,1.83f,.08f);
        Room("Door",14.2f,.46f,-15.58f,3,.78f,.6f);
        Trim("Timber",14.2f,1.94f,-15.11f,2.32f,1.4f,.08f);
        Trim("Glass",14.2f,1.94f,-15.17f,2.12f,1.22f,.06f);
        Trim("Amber",14.6f,2.2f,-15.22f,.38f,.38f,.06f);
        // Fitted kitchen and island leave a continuous east-west passage.
        Room("Door",23.25f,.53f,-14.25f,6.6f,.96f,.9f);
        Trim("Frame",23.25f,1.04f,-14.25f,6.72f,.09f,.97f);
        Room("Door",23,.53f,-16.3f,3.6f,.96f,1);
        Trim("Oak",23,1.04f,-16.3f,3.8f,.09f,1.14f);
        for(int i=0;i<4;i++)
        {
            float x=21.66f+i*.894f;
            Trim("Couch",x,.59f,-16.814f,.861f,.77f,.058f);
            Trim("Brass",x,.85f,-16.872f,.25f,.043f,.068f);
        }
        Trim("Sill",22,1.10f,-14.32f,1.23f,.04f,.6f);
        Trim("Glass",22,1.13f,-14.32f,1.08f,.03f,.49f);
        Trim("Timber",22,1.29f,-14.04f,.05f,.4f,.05f);
        Trim("Timber",22,1.49f,-14.17f,.05f,.05f,.29f);
        Trim("Frame",23.65f,1.11f,-16.3f,.62f,.05f,.41f);
        for(int j=0;j<4;j++)
            Crown(new Vector3(23.44f+j*.13f,1.21f,-16.3f),.098f,j%2==0?"MillRed":"Leaf");
        for(int j=0;j<7;j++)
        {
            float x=20.48f+j*.92f;
            Trim("Couch",x,2.14f,-14.03f,.89f,1.05f,.48f);
            Trim("Amber",x,1.75f,-14.29f,.19f,.04f,.05f);
            Trim("Amber",x,.86f,-14.73f,.25f,.04f,.05f);
        }
        foreach(var pos in new[]{new Vector3(14,2.41f,-20),new Vector3(23,2.41f,-18.5f),new Vector3(8.65f,2.32f,-19.95f),new Vector3(27.9f,2.5f,-16.6f)})
        {
            bool exterior=pos.x<9 || pos.x>27;
            var lamp=new GameObject(exterior?"Porch light":"Warm lamp").AddComponent<Light>();
            lamp.transform.SetParent(rooms);
            lamp.transform.position=pos;
            lamp.type=LightType.Point;
            lamp.color=new Color(1,.73f,.46f);
            lamp.range=7;
            lamp.intensity=exterior?0:1.55f;
            lamp.shadows=LightShadows.None;
            if(exterior)
            {
                float inward=pos.x<9?1:-1;
                Trim("Graphite",pos.x+.3f*inward,pos.y+.31f,pos.z,.37f,.09f,.24f);
                Trim("Ivory",pos.x+.19f*inward,pos.y+.18f,pos.z,.15f,.2f,.17f);
            }
            else
            {
                Octagon("Bronze",pos+up*.08f,.32f,.145f,.22f);
                Octagon("Ivory",pos+up*.056f,.3f,.3f,.026f);
                Trim("Timber",pos.x,pos.y+.45f,pos.z,.041f,.34f,.041f);
            }
        }
        // Hedge openings lead back to the street along the southern boundary.
        Trim("Grass",36.4f,.079f,-20.35f,18,.02f,14.1f);
        Trim("Footway",30,.102f,-18.5f,5.2f,.02f,8);
        Trim("Pavers",36,.114f,-18.5f,7,.02f,1.55f);
        Trim("Pavers",39,.115f,-23.5f,1.6f,.02f,9.5f);
        Trim("Grass",23.35f,.06f,-24.91f,8,.03f,5);
        Yard("Hedge",36.4f,.95f,-13.25f,18,1.9f,.44f);
        Yard("Hedge",45.5f,.8f,-16.52f,.5f,1.6f,6.95f);
        Yard("Hedge",28.82f,1.08f,-27.53f,19.08f,2.16f,.52f);
        // Leaf detail along the trimmed hedge tops.
        HedgeBox(new Vector3(36.4f,.95f,-13.25f),18f,1.9f,.44f,11);
        HedgeBox(new Vector3(45.5f,.8f,-16.52f),.5f,1.6f,6.95f,12);
        HedgeBox(new Vector3(28.82f,1.08f,-27.53f),19.08f,2.16f,.52f,13);
        HouseStreet(rooms,garden);
        // Low vaulting hurdle in line with the broken kitchen window (walkers vault it at the
        // authored x=31.5 garden lane). Open timber rails and sparse uprights, ~0.93 m top rail.
        Barrier(garden,"Timber hurdle",new(31.5f,.416f,-21),new(.18f,.76f,2.4f),Quaternion.identity);
        foreach(float z in new[]{-22.11f,-19.89f})
        {
            Trim("Timber",31.5f,.47f,z,.14f,.88f,.14f);
            Trim("Amber",31.5f,.92f,z,.15f,.085f,.15f);
        }
        Box("Timber",new(31.5f,.895f,-21),Vector3.right*.1f,up*.075f,Vector3.forward*2.24f);
        Box("Timber",new(31.5f,.46f,-21),Vector3.right*.07f,up*.06f,Vector3.forward*2.24f);
        foreach(float z in new[]{-21.65f,-21f,-20.35f})
            Box("Timber",new(31.5f,.51f,z),Vector3.right*.05f,up*.7f,Vector3.forward*.05f);
        // Slatted picnic set. Keep the centre line from the kitchen clear.
        Barrier(garden,"Picnic set",new(30,.51f,-16),new(2.4f,.85f,2.15f),Quaternion.identity);
        for(int i=-2;i<=2;i++) Trim("Deck",30,.88f,-16+i*.185f,2.4f,.09f,.173f);
        foreach(float x in new[]{29.18f,30.82f})
        {
            Trim("Timber",x,.475f,-16,.14f,.12f,2.14f);
            Trim("Timber",x,.771f,-16,.14f,.13f,.91f);
            foreach(float sign in new[]{-1f,1f})
                Beam("Timber",new(x,.13f,-16+sign*.69f),new(x,.8f,-16+sign*.21f),Vector3.right,.115f,.14f);
        }
        foreach(float z in new[]{-17,-16.81f,-15.19f,-15})
            Trim("Deck",30,.58f,z,2.4f,.085f,.18f);
        Octagon("Frame",new(30,.93f,-16),.14f,.18f,.21f);
        Crown(new(30,1.22f,-16),.17f,"Leaf");
        for(int i=0;i<5;i++) Crown(new(30+.1f*Mathf.Cos(i*1.26f),1.37f,-16+.1f*Mathf.Sin(i*1.26f)),.063f,"MillRed");
        // Border bed along the hedge foot: dark soil strip with low grass/hedge card clumps and
        // blossom cards (no rounded blob cores, which read as a row of pots/sandbags).
        Trim("Soil",36.14f,.094f,-14.0f,16.8f,.022f,.46f);
        for(int i=0;i<23;i++)
        {
            float x=28+i*.74f;
            float yaw=(i*37)%180f;
            // Low grass clump: two crossed cards at the hedge foot, no solid core.
            var clump=new Vector3(x+((i%3)-1)*.06f,.2f,-13.98f);
            var q1=Quaternion.Euler(6f,yaw,0);
            LeafCard("OplooFoliageGrass",clump,q1*Vector3.right*.19f,q1*Vector3.up*.2f,2,(Vector3.back+up*.7f).normalized);
            var q1b=Quaternion.Euler(-4f,yaw+74f,3f);
            LeafCard("OplooFoliageGrass",clump+Vector3.right*.07f,q1b*Vector3.right*.17f,q1b*Vector3.up*.18f,2,(Vector3.forward+Vector3.right*.35f+up*.65f).normalized);
            // Hedge spray leaning out of the clipped hedge base.
            var q2=Quaternion.Euler(26f,yaw+31f,0);
            LeafCard("OplooFoliageHedge",new Vector3(x+.1f,.36f,-13.72f),q2*Vector3.right*.23f,q2*Vector3.up*.22f,1,(Vector3.back+up*.8f).normalized);
            // Petal cards above the low foliage.
            for(int j=0;j<4;j++)
            {
                float bx=x+.22f*Mathf.Cos(j*2.1f);
                float bz=-14.09f+.18f*Mathf.Sin(j*2.1f);
                float by=.44f+.08f*Mathf.Sin(i+j);
                string flower=(i+j)%3==0?"OplooFlowersRug":j==1?"OplooFlowersIvory":"OplooFlowersAmber";
                float yawF=(i*31+j*47)%180f;
                var centre=new Vector3(bx,by,bz);
                var qf1=Quaternion.Euler(((i*7+j*13)%25)-12,yawF,0);
                LeafCard(flower,centre,qf1*Vector3.right*.105f,qf1*Vector3.up*.105f,3,(Vector3.back+up*.45f).normalized);
                var qf2=Quaternion.Euler(0,yawF+74f,8f);
                LeafCard(flower,centre,qf2*Vector3.right*.095f,qf2*Vector3.up*.095f,3,(Vector3.forward+Vector3.right*.3f+up*.45f).normalized);
            }
        }
        Plant(new Vector3(42,.06f,-16f),6.3f,7,garden,true);
        foreach(float z in new[]{-15.06f,-21.68f})
        {
            var pot=new Vector3(28.1f,.12f,z);
            Octagon("Rose",pot,.2f,.32f,.46f);
            Octagon("Plinth",pot+up*.42f,.34f,.34f,.08f);
            Crown(pot+up*.67f,.33f,"Hedge");
            CrownCards("OplooFoliageHedge",pot+up*.67f,.33f,(int)(z*10)+40,2,1);
            for(int i=0;i<6;i++)
            {
                var dir=Quaternion.AngleAxis(i*60,up)*Vector3.right;
                string flower=i%2==0?"OplooFlowersIvory":"OplooFlowersRug";
                var centre=pot+up*.93f+dir*.22f+up*.05f*Mathf.Sin(i);
                var q=Quaternion.Euler(-10f,i*60f+20f,0);
                LeafCard(flower,centre,q*Vector3.right*.1f,q*Vector3.up*.1f,3,(dir+up*.45f).normalized);
                var q2=Quaternion.Euler(0,i*60f+80f,10f);
                LeafCard(flower,centre,q2*Vector3.right*.095f,q2*Vector3.up*.095f,3,(dir+Vector3.forward*.4f+up*.45f).normalized);
            }
        }
        for(int i=0;i<3;i++)
        {
            float x=31+i*1.95f;
            Yard("Timber",x,.31f,-24.6f,1.5f,.5f,3);
            Trim("Soil",x,.58f,-24.6f,1.35f,.05f,2.82f);
            for(int j=0;j<5;j++)
            {
                var centre=new Vector3(x,.73f,-25.65f+j*.52f);
                Crown(centre,.3f,"Leaf");
                CrownCards("OplooFoliageGrass",centre,.34f,i*41+j*17+3,2,2);
                if((i+j)%2==0)
                {
                    string flower=(i+j)%3==0?"OplooFlowersAmber":"OplooFlowersIvory";
                    var q=Quaternion.Euler(-8f,i*37f+j*61f,0);
                    var bloom=centre+up*.2f+Vector3.right*.09f;
                    LeafCard(flower,bloom,q*Vector3.right*.1f,q*Vector3.up*.1f,3,(Vector3.back+up*.4f).normalized);
                }
            }
        }
        HouseDressing();
    }

    // ---------- WS-6b: ground-floor interior dressing (batched, no colliders) ----------

    // A fitted run along a wall face from a to b (XZ only); `n` points into the room.
    static void TrimRun(string mat,Vector3 a,Vector3 b,Vector3 n,float depth,float y0,float y1)
    {
        var d=b-a;
        d.y=0;
        float len=d.magnitude;
        if(len<.001f || y1<=y0) return;
        var dir=d/len;
        // Box() winds each face from cross(width,height): keep cross(width,up) aligned with n so
        // the boarded/panelled face is front-facing into the room instead of culled behind the wall.
        var across=Vector3.Dot(Vector3.Cross(dir,up),n)<0?-dir:dir;
        Box(mat,new Vector3((a.x+b.x)*.5f,(y0+y1)*.5f,(a.z+b.z)*.5f)+n*(depth*.5f),across*len,up*(y1-y0),n*depth);
    }

    // One pleated curtain panel hanging from yTop to yBot at a fixed z, facing +Z/-Z.
    static void DetailCurtain(float x0,float x1,float z,float yTop,float yBot,string mat="Linen")
    {
        float span=x1-x0;
        if(span<.06f) return;
        int folds=Mathf.Max(2,Mathf.RoundToInt(span/.06f));
        float w=span/folds;
        for(int i=0;i<folds;i++)
        {
            float cx=x0+(i+.5f)*w;
            float fold=(i%2==0?.022f:-.018f)*(.7f+.3f*Mathf.Sin(i*1.7f));
            Box(mat,new Vector3(cx,(yTop+yBot)*.5f,z+fold),Vector3.right*w*.97f,up*(yTop-yBot),Vector3.forward*.032f);
        }
    }

    // Framed painting hung flat on a wall; centre lies on the wall plane, n points into the room.
    static void DetailPicture(Vector3 centre,Vector3 n,float w,float h,int variant,string frameMat="Timber")
    {
        n=n.normalized;
        var r=Vector3.Cross(up,n);
        string[] skies={"Pane","Linen","Board","Slate"};
        string[] lands={"Hedge","Soil","Couch","MillGreen","Door"};
        string[] accents={"Gold","Amber","MillRed","Ivory"};
        float th=.05f, d=.045f;
        Box(frameMat,centre+up*(h*.5f-th*.5f)+n*(d*.5f),r*w,up*th,n*d);
        Box(frameMat,centre-up*(h*.5f-th*.5f)+n*(d*.5f),r*w,up*th,n*d);
        Box(frameMat,centre+r*(w*.5f-th*.5f)+n*(d*.5f),r*th,up*(h-2*th),n*d);
        Box(frameMat,centre-r*(w*.5f-th*.5f)+n*(d*.5f),r*th,up*(h-2*th),n*d);
        float iw=w-2*th, ih=h-2*th;
        Box("Ivory",centre+n*(d*.5f+.004f),r*(iw-.02f),up*(ih-.02f),n*.014f);
        float cw=iw-.12f, ch=ih-.12f;
        string sky=skies[variant%skies.Length];
        string land=lands[(variant*3+1)%lands.Length];
        string accent=accents[(variant*2+1)%accents.Length];
        Box(sky,centre+n*(d*.5f+.016f),r*cw,up*ch,n*.012f);
        Box(land,centre+n*(d*.5f+.026f)-up*(ch*.27f),r*cw,up*(ch*.46f),n*.012f);
        Box(land,centre+n*(d*.5f+.038f)-r*(cw*.3f)-up*(ch*.10f),r*(cw*.36f),up*(ch*.22f),n*.008f);
        Disc(centre+n*(d*.5f+.036f)+r*(cw*.22f)+up*(ch*.2f),n,Mathf.Min(cw,ch)*.13f,accent);
        if(variant%3==0)
            Box("Ink",centre+n*(d*.5f+.045f)+r*(cw*.1f)-up*(ch*.3f),r*(cw*.14f),up*(ch*.34f),n*.008f);
    }

    static void HouseDressing()
    {
        // Interior faces: living room x 9.41 / 19.01, z -27.295 / -15.075; kitchen x 19.29 / 27.22,
        // z -22.105 / -13.775. Floor top 0.07, ceiling underside 3.02.
        const float floor=0.07f, ceil=3.02f;
        var X=Vector3.right; var Z=Vector3.forward;
        void Skirt(Vector3 a,Vector3 b,Vector3 n)
        {
            TrimRun("Frame",a,b,n,.034f,floor,floor+.125f);
            TrimRun("Frame",a,b,n,.05f,floor+.125f,floor+.152f);
        }
        void Wainscot(Vector3 a,Vector3 b,Vector3 n,float top)
        {
            TrimRun("Board",a,b,n,.026f,floor+.152f,top);
            TrimRun("Oak",a,b,n,.05f,top,top+.05f);
            TrimRun("Oak",a,b,n,.062f,top+.05f,top+.068f);
            float len=(b-a).magnitude;
            var dir=(b-a).normalized;
            int bays=Mathf.Max(1,Mathf.RoundToInt(len/.72f));
            for(int i=0;i<=bays;i++)
            {
                var p=a+dir*(len*i/bays);
                if(i==0) p+=dir*.025f;
                if(i==bays) p-=dir*.025f;
                TrimRun("Oak",p-dir*.026f,p+dir*.026f,n,.042f,floor+.152f,top);
            }
        }

        // --- skirting boards + painted plank wainscot -------------------------
        // Living room, west wall (broken by the front door).
        Skirt(new(9.41f,0,-27.295f),new(9.41f,0,-19.44f),X);
        Wainscot(new(9.41f,0,-27.295f),new(9.41f,0,-19.44f),X,1.02f);
        Skirt(new(9.41f,0,-18.1f),new(9.41f,0,-15.075f),X);
        Wainscot(new(9.41f,0,-18.1f),new(9.41f,0,-15.075f),X,1.02f);
        // South wall: skirting only (window sills sit low), split at the three window reveals
        // (frames 2.15 m / sills 2.3 m wide at x 11.45, 14.3, 17.1).
        foreach(var seg in new[]{new Vector2(9.41f,10.29f),new Vector2(12.61f,13.14f),new Vector2(15.46f,15.94f),new Vector2(18.26f,19.01f)})
            Skirt(new(seg.x,0,-27.295f),new(seg.y,0,-27.295f),Z);
        // East wall, both sides of the passage to the kitchen.
        Skirt(new(19.01f,0,-27.295f),new(19.01f,0,-19.75f),-X);
        Wainscot(new(19.01f,0,-27.295f),new(19.01f,0,-19.75f),-X,1.02f);
        Skirt(new(19.01f,0,-17.25f),new(19.01f,0,-15.075f),-X);
        Wainscot(new(19.01f,0,-17.25f),new(19.01f,0,-15.075f),-X,1.02f);
        // North wall.
        Skirt(new(9.41f,0,-15.075f),new(19.01f,0,-15.075f),-Z);
        Wainscot(new(9.41f,0,-15.075f),new(19.01f,0,-15.075f),-Z,1.02f);
        // Kitchen: west wall either side of the passage, south wall under the windows,
        // east wall below the breach sill.
        Skirt(new(19.29f,0,-22.105f),new(19.29f,0,-19.75f),X);
        Wainscot(new(19.29f,0,-22.105f),new(19.29f,0,-19.75f),X,.86f);
        Skirt(new(19.29f,0,-17.25f),new(19.29f,0,-13.775f),X);
        Wainscot(new(19.29f,0,-17.25f),new(19.29f,0,-13.775f),X,.86f);
        // Kitchen south wall windows at x 21.6 / 24.7 (frames 2.15 m, sills 2.3 m wide): stop the
        // panelling at each reveal so the rail and stiles never cross the frames or glass.
        foreach(var seg in new[]{new Vector2(19.29f,20.43f),new Vector2(22.77f,23.53f),new Vector2(25.87f,27.22f)})
        {
            Skirt(new(seg.x,0,-22.105f),new(seg.y,0,-22.105f),Z);
            Wainscot(new(seg.x,0,-22.105f),new(seg.y,0,-22.105f),Z,.68f);
        }
        // End the kitchen trim at both jambs of the garden doorway.
        foreach(var seg in new[]{new Vector2(-22.105f,-19.75f),new Vector2(-17.25f,-13.775f)})
        {
            Skirt(new(27.22f,0,seg.x),new(27.22f,0,seg.y),-X);
            Wainscot(new(27.22f,0,seg.x),new(27.22f,0,seg.y),-X,.80f);
        }

        // --- painted architraves around the two openings -----------------------
        // Front door, living-room side (opening z -19.44..-18.1, head 2.64). Deeper than the
        // wainscot rail so the panelling dies cleanly into the casing.
        foreach(float z in new[]{-19.44f,-18.1f})
        {
            float off=z<-18.7f?-.05f:.05f;
            Box("Frame",new(9.446f,(floor+2.64f)*.5f,z+off),X*.072f,up*(2.64f-floor),Z*.1f);
        }
        Box("Frame",new(9.452f,2.69f,-18.77f),X*.084f,up*.1f,Z*1.54f);
        // Passage to the kitchen (opening z -19.75..-17.25), both faces.
        foreach(float x in new[]{19.01f,19.29f})
        {
            float s=x<19.15f?-1f:1f;
            foreach(float z in new[]{-19.75f,-17.25f})
            {
                float off=z<-18.5f?-.05f:.05f;
                Box("Frame",new(x+s*.036f,(floor+2.64f)*.5f,z+off),X*.072f,up*(2.64f-floor),Z*.1f);
            }
            Box("Frame",new(x+s*.042f,2.69f,-18.5f),X*.084f,up*.1f,Z*2.7f);
        }

        // --- curtains on the south living-room windows -------------------------
        void CurtainWindow(float xc,float leftWidth,float rightWidth)
        {
            const float z=-27.02f, rodY=2.72f, top=2.69f, bottom=.13f;
            Box("Brass",new(xc,rodY,z),X*2.62f,up*.03f,Z*.03f);
            foreach(float s in new[]{-1f,1f})
            {
                Box("Brass",new(xc+s*1.31f,rodY,z),X*.055f,up*.08f,Z*.08f);
                Box("Brass",new(xc+s*1.02f,rodY-.005f,z-.12f),X*.034f,up*.034f,Z*.27f);
                if(s<0f && leftWidth>.05f) DetailCurtain(xc-1.27f,xc-1.27f+leftWidth,z,top,bottom);
                if(s>0f && rightWidth>.05f) DetailCurtain(xc+1.27f-rightWidth,xc+1.27f,z,top,bottom);
            }
        }
        CurtainWindow(11.45f,.44f,.44f);
        CurtainWindow(14.3f,.66f,.3f);
        CurtainWindow(17.1f,.42f,.42f);
        // Kitchen windows carry short draw-curtains.
        void CafeCurtain(float xc,float lower)
        {
            const float z=-21.99f, rodY=2.05f;
            Box("Brass",new(xc,rodY,z),X*2.32f,up*.026f,Z*.026f);
            foreach(float s in new[]{-1f,1f})
            {
                Box("Brass",new(xc+s*1.16f,rodY,z),X*.05f,up*.07f,Z*.07f);
                Box("Brass",new(xc+s*.98f,rodY,z-.11f),X*.03f,up*.03f,Z*.13f);
            }
            DetailCurtain(xc-1.12f,xc-.64f,z,rodY-.03f,1.12f);
            DetailCurtain(xc+.64f,xc+1.12f,z,rodY-.03f,1.12f);
            if(lower>.05f) DetailCurtain(xc-1.1f,xc+1.1f,z,rodY-.03f,1.12f+lower);
        }
        CafeCurtain(21.6f,0f);
        CafeCurtain(24.7f,.38f);

        // --- pictures, clock ------------------------------------------------
        DetailPicture(new(9.41f,2.4f,-22.8f),X,1.05f,.72f,0,"Timber");
        DetailPicture(new(9.41f,1.78f,-20.85f),X,.52f,.68f,3,"Oak");
        DetailPicture(new(11.15f,1.82f,-15.075f),-Z,.78f,.6f,1,"Oak");
        DetailPicture(new(11.9f,1.5f,-15.075f),-Z,.42f,.5f,2,"Timber");
        DetailPicture(new(17.35f,1.82f,-15.075f),-Z,.58f,.76f,4,"Gold");
        DetailPicture(new(19.01f,1.78f,-16.05f),-X,.72f,.92f,5,"Timber");
        DetailPicture(new(19.01f,1.85f,-26.15f),-X,.6f,.78f,2,"Oak");
        DetailPicture(new(12.88f,2.08f,-27.295f),Z,.5f,.68f,4,"Timber");
        DetailPicture(new(15.72f,2.08f,-27.295f),Z,.5f,.68f,0,"Oak");
        // Wall clock above the sideboard.
        var clock=new Vector3(16.05f,2.38f,-15.075f);
        Disc(clock-Z*.012f,-Z,.19f,"Timber");
        Disc(clock-Z*.02f,-Z,.162f,"Ivory");
        Box("Ink",clock-Z*.03f+up*.055f,X*.018f,up*.115f,Z*.012f);
        Box("Ink",clock-Z*.03f+X*.045f,X*.1f,up*.018f,Z*.012f);
        Box("Brass",clock-Z*.034f,X*.03f,up*.03f,Z*.018f);

        // --- wall switches + coat pegs by the front door -----------------------
        foreach(var spot in new[]{new Vector3(9.41f,1.25f,-17.9f),new Vector3(19.01f,1.25f,-16.95f)})
        {
            var n=spot.x<10?X:-X;
            Box("Ivory",spot+n*.016f,X*.032f,up*.09f,Z*.09f);
            Box("Ink",spot+n*.038f,X*.016f,up*.038f,Z*.022f);
        }
        // Peg rail (z -17.0..-16.25) with hanging cloth coat, scarf and cap (no dark slab).
        Box("Timber",new(9.44f,1.68f,-16.62f),X*.036f,up*.13f,Z*.86f);
        foreach(float z in new[]{-16.95f,-16.72f,-16.5f,-16.28f})
        {
            Box("Brass",new(9.48f,1.70f,z),X*.085f,up*.032f,Z*.032f);
            Box("Brass",new(9.515f,1.72f,z),X*.04f,up*.05f,Z*.05f);
        }
        // Muted cloth coat: narrow body with two sleeves and a darker collar.
        Box("Fabric",new(9.512f,1.21f,-16.74f),X*.05f,up*.82f,Z*.17f);
        Box("Fabric",new(9.508f,1.34f,-16.875f),X*.045f,up*.58f,Z*.075f);
        Box("Fabric",new(9.508f,1.34f,-16.625f),X*.045f,up*.58f,Z*.075f);
        Box("Couch",new(9.53f,1.63f,-16.74f),X*.035f,up*.13f,Z*.15f);
        Box("Couch",new(9.532f,1.06f,-16.70f),X*.03f,up*.09f,Z*.09f);
        // Knitted scarf over the second hook, hanging end straight.
        Box("Rug",new(9.505f,1.58f,-16.5f),X*.04f,up*.2f,Z*.09f);
        Box("Rug",new(9.505f,1.28f,-16.485f),X*.04f,up*.56f,Z*.06f);
        Box("Rug",new(9.505f,.98f,-16.47f),X*.045f,up*.12f,Z*.07f);
        // Peaked cap on the last hook.
        Octagon("Timber",new(9.535f,1.74f,-16.29f),.125f,.115f,.022f);
        Octagon("Timber",new(9.535f,1.762f,-16.29f),.082f,.07f,.06f);
        Octagon("Rug",new(9.535f,1.763f,-16.29f),.085f,.084f,.018f);

        // --- doormat + kitchen runner -----------------------------------------
        Box("Graphite",new(10.15f,floor+.008f,-18.77f),X*.96f,up*.012f,Z*.66f);
        Box("Timber",new(10.15f,floor+.014f,-18.77f),X*.82f,up*.014f,Z*.52f);
        Box("Rug",new(23f,floor+.008f,-15.19f),X*2.9f,up*.012f,Z*.56f);
        foreach(float t in new[]{-.2f,.2f})
            Box("Linen",new(23f,floor+.013f,-15.19f),X*2.6f,up*.004f,Z*.07f);
        Box("Linen",new(23f,floor+.013f,-15.19f),X*.07f,up*.004f,Z*.56f);

        // --- sideboard top (y 0.85) ------------------------------------------
        Box("Brass",new(14.2f,.862f,-15.58f),X*1.1f,up*.018f,Z*.38f);
        foreach(float x in new[]{13.2f,15.25f})
        {
            Octagon("Brass",new(x,.85f,-15.6f),.062f,.03f,.03f);
            Octagon("Brass",new(x,.88f,-15.6f),.03f,.055f,.025f);
            Octagon("Ivory",new(x,.905f,-15.6f),.026f,.026f,.13f);
            Octagon("Amber",new(x,1.035f,-15.6f),.017f,.007f,.05f);
        }
        Octagon("Sill",new(14.05f,.872f,-15.57f),.09f,.14f,.085f);
        foreach(var f in new[]{new Vector3(14.0f,.937f,-15.6f),new Vector3(14.1f,.937f,-15.53f),new Vector3(14.03f,.937f,-15.48f)})
            Crown(f,.05f,"MillRed");
        for(int i=0;i<3;i++)
        {
            float h=.032f+.012f*(i%2);
            Box(i==1?"Door":"Linen",new(13.55f,.85f+h*.5f,-15.55f-i*.012f),X*.24f,up*h,Z*.17f);
        }
        // A free-standing photograph frame.
        Box("Timber",new(14.62f,.872f+.095f,-15.66f),X*.022f,up*.19f,Z*.165f);
        Box("Ivory",new(14.635f,.872f+.1f,-15.66f),X*.012f,up*.15f,Z*.125f);
        Box("Pane",new(14.642f,.872f+.108f,-15.66f),X*.008f,up*.1f,Z*.08f);

        // --- kitchen worktop clutter (top y 1.085) -----------------------------
        const float top=1.085f;
        // Kettle on the left run.
        Octagon("Graphite",new(20.35f,top,-14.15f),.135f,.085f,.17f);
        Octagon("Bronze",new(20.35f,top+.17f,-14.15f),.088f,.05f,.03f);
        Octagon("Brass",new(20.35f,top+.2f,-14.15f),.028f,.02f,.028f);
        Beam("Graphite",new(20.46f,top+.08f,-14.15f),new(20.6f,top+.21f,-14.15f),Z,.06f,.06f);
        Box("Ink",new(20.35f,top+.27f,-14.15f),X*.19f,up*.03f,Z*.036f);
        foreach(float s in new[]{-1f,1f})
            Box("Ink",new(20.35f+s*.085f,top+.215f,-14.15f),X*.03f,up*.1f,Z*.03f);
        // Bread bin, tea caddy.
        Box("Board",new(20.95f,top+.12f,-14.08f),X*.4f,up*.24f,Z*.27f);
        Box("Oak",new(20.95f,top+.25f,-14.08f),X*.42f,up*.036f,Z*.29f);
        Box("Brass",new(20.95f,top+.282f,-14.08f),X*.15f,up*.028f,Z*.032f);
        Octagon("MillRed",new(21.18f,top,-14.56f),.062f,.056f,.135f);
        Octagon("Graphite",new(21.18f,top+.135f,-14.56f),.06f,.058f,.022f);
        // Jars on the back of the right run.
        float[] jarH={.19f,.155f,.21f,.17f};
        for(int i=0;i<4;i++)
        {
            float x=23.02f+i*.205f;
            Octagon("Glass",new(x,top,-13.925f),.064f,.06f,jarH[i]);
            Octagon(i%2==0?"Sill":"Brass",new(x,top+jarH[i],-13.925f),.06f,.056f,.024f);
        }
        // Two bottles, a leaning board, a utensil crock, plates and a fruit bowl.
        foreach(var b in new[]{new Vector3(23.86f,top,-14.02f),new Vector3(23.98f,top,-14.1f)})
        {
            Octagon("MillGreen",b,.038f,.033f,.25f);
            Octagon("MillGreen",b+up*.25f,.018f,.015f,.085f);
            Octagon("Ink",b+up*.335f,.017f,.016f,.02f);
        }
        Box("Oak",new(24.2f,top+.18f,-13.835f),X*.3f,up*.36f,Z*.032f);
        Box("Oak",new(24.2f,top+.18f,-13.812f),X*.3f,up*.03f,Z*.02f);
        Octagon("Sill",new(24.6f,top,-13.94f),.078f,.07f,.16f);
        foreach(float t in new[]{-.03f,.01f,.045f})
            Beam("Timber",new(24.6f+t,top+.12f,-13.94f),new(24.6f+t*2.4f,top+.34f,-13.9f+t),Z,.022f,.022f);
        for(int i=0;i<4;i++)
            Octagon(i%2==0?"Ivory":"Sill",new(25.02f,top+i*.024f,-14.16f),.115f,.1f,.022f);
        Octagon("Oak",new(25.5f,top,-14.12f),.085f,.17f,.085f);
        Crown(new(25.43f,top+.105f,-14.15f),.052f,"MillRed");
        Crown(new(25.57f,top+.105f,-14.1f),.05f,"Leaf");
        Crown(new(25.5f,top+.115f,-14.2f),.048f,"Amber");
        // Mug, tea towel over the counter edge.
        Octagon("Ivory",new(22.84f,top,-14.3f),.05f,.044f,.095f);
        Box("Ivory",new(22.9f,top+.045f,-14.3f),X*.045f,up*.055f,Z*.018f);
        Box("Linen",new(22.98f,top-.195f,-14.752f),X*.18f,up*.4f,Z*.022f);
        Box("Rug",new(22.98f,top-.14f,-14.766f),X*.18f,up*.27f,Z*.01f);
        // Pan and pot left of the hob on the island.
        Octagon("Ink",new(22.12f,top,-16.12f),.155f,.175f,.045f);
        Beam("Ink",new(22.12f,top+.036f,-15.97f),new(22.12f,top+.05f,-15.6f),up,.05f,.022f);
        Octagon("Graphite",new(22.72f,top,-16.44f),.1f,.1f,.14f);
        Octagon("Sill",new(22.72f,top+.14f,-16.44f),.105f,.06f,.028f);
        Octagon("Brass",new(22.72f,top+.168f,-16.44f),.022f,.018f,.026f);
        // Tiled stone splashback, utensil rail and hanging ladle/spatula.
        Box("Sill",new(23.25f,top+.265f,-13.784f),X*6.56f,up*.53f,Z*.02f);
        Box("Graphite",new(23.2f,1.4f,-13.762f),X*1.1f,up*.022f,Z*.024f);
        foreach(float x in new[]{22.88f,23.52f})
            Box("Graphite",new(x,1.39f,-13.755f),X*.02f,up*.055f,Z*.02f);
        Beam("Graphite",new(22.88f,1.36f,-13.755f),new(22.88f,1.2f,-13.755f),Z,.014f,.014f);
        Crown(new(22.88f,1.175f,-13.755f),.048f,"Graphite");
        Beam("Timber",new(23.52f,1.36f,-13.755f),new(23.52f,1.2f,-13.755f),Z,.022f,.014f);
        Box("Timber",new(23.52f,1.15f,-13.755f),X*.078f,up*.11f,Z*.012f);
        // Cabinet seams and a recessed kick on the base units.
        Box("Ink",new(23.25f,.06f,-14.715f),X*6.58f,up*.07f,Z*.03f);
        foreach(float x in new[]{20.6f,21.3f,22.0f,22.7f,23.4f,24.1f,24.8f,25.5f,26.2f})
            Box("Ink",new(x,.55f,-14.702f),X*.012f,up*.86f,Z*.014f);

        // --- wall plate-rack on the kitchen's west wall (z -17.1..-15.3) ------
        Box("Oak",new(19.425f,1.6f,-16.2f),X*.27f,up*.04f,Z*1.8f);
        foreach(float z in new[]{-16.95f,-16.2f,-15.45f})
        {
            Box("Timber",new(19.355f,1.51f,z),X*.13f,up*.15f,Z*.042f);
            Beam("Timber",new(19.31f,1.43f,z),new(19.5f,1.58f,z),Z,.038f,.038f);
        }
        Box("Oak",new(19.51f,1.655f,-16.2f),X*.02f,up*.05f,Z*1.8f);
        for(int i=0;i<5;i++)
        {
            float z=-17.0f+i*.225f;
            Disc(new Vector3(19.335f,1.72f,z),X,.102f,i%2==0?"Ivory":"Sill");
            Disc(new Vector3(19.342f,1.72f,z),X,.06f,"Pane");
        }
        foreach(var c in new[]{new Vector3(19.43f,1.62f,-15.62f),new Vector3(19.47f,1.62f,-15.48f),new Vector3(19.42f,1.62f,-15.36f)})
        {
            Octagon("Ivory",c,.046f,.042f,.09f);
            Box("Ivory",c+X*.055f+up*.05f,X*.042f,up*.05f,Z*.016f);
        }
        Octagon("Sill",new(19.42f,1.62f,-15.78f),.095f,.065f,.05f);
        Octagon("Sill",new(19.42f,1.67f,-15.78f),.075f,.055f,.04f);
        // Lower shelf with copper pan, casserole and a storage jar.
        Box("Oak",new(19.415f,1.18f,-16.2f),X*.25f,up*.035f,Z*1.5f);
        Octagon("Copper",new(19.42f,1.198f,-16.66f),.115f,.12f,.13f);
        Beam("Copper",new(19.42f,1.26f,-16.54f),new(19.42f,1.27f,-16.28f),up,.03f,.022f);
        Octagon("Sill",new(19.42f,1.198f,-16.28f),.1f,.1f,.11f);
        Octagon("Sill",new(19.42f,1.308f,-16.28f),.103f,.06f,.026f);
        Octagon("Glass",new(19.42f,1.198f,-15.84f),.064f,.06f,.19f);
        Octagon("Sill",new(19.42f,1.388f,-15.84f),.06f,.056f,.024f);

        // --- ceiling roses on the two warm pendants ---------------------------
        foreach(var p in new[]{new Vector3(14f,2.41f,-20f),new Vector3(23f,2.41f,-18.5f)})
        {
            Octagon("Ivory",new(p.x,ceil-.02f,p.z),.075f,.095f,.018f);
            Octagon("Amber",new(p.x,p.y-.045f,p.z),.046f,.04f,.06f);
        }
    }
}
