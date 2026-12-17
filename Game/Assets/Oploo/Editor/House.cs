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
        void Doorway(float x,float south,float north)
        {
            float s=x<10?-19.44f:-19.75f,n=x<10?-18.1f:-17.25f;
            void Side(float start,float end)
            {
                float centre=(start+end)/2,width=end-start;
                if(x<27)
                {
                    Room("Render",x,1.56f,centre,.28f,3.12f,width);
                    return;
                }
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
        Room("Timber",10,.98f,-22.8f,.48f,1.8f,2.8f);
        string[] bindings={"Rug","Ink","Door","Linen","Couch","Plinth"};
        for(int tier=0;tier<3;tier++)
        {
            float y=.22f+tier*.53f;
            Trim("Oak",10.29f,y,-22.8f,.21f,.047f,2.82f);
            for(int i=0;i<16;i++)
            {
                float h=.31f+.039f*((i*3+tier)%4);
                float z=-24+i*.159f;
                Trim(bindings[(i*5+tier)%6],10.31f,y+.023f+h*.5f,z,.14f,h,.146f);
                Trim("Linen",10.383f,y+.12f,z,.009f,.018f,.126f);
            }
        }
        Trim("Oak",10.15f,1.91f,-22.8f,.64f,.08f,2.86f);
        foreach(float z in new[]{-24.18f,-21.42f}) Trim("Timber",10.31f,.98f,z,.17f,1.83f,.08f);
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
        // Leaf cards break up the trimmed hedge cores.
        HedgeBox(new Vector3(36.4f,.95f,-13.25f),18f,1.9f,.44f,11);
        HedgeBox(new Vector3(45.5f,.8f,-16.52f),.5f,1.6f,6.95f,12);
        HedgeBox(new Vector3(28.82f,1.08f,-27.53f),19.08f,2.16f,.52f,13);
        HouseStreet(rooms,garden);
        // Low cordon in line with the broken kitchen window.
        Barrier(garden,"Timber hurdle",new(31.5f,.416f,-21),new(.18f,.76f,2.4f),Quaternion.identity);
        foreach(float z in new[]{-22.11f,-19.89f})
        {
            Trim("Timber",31.5f,.47f,z,.14f,.88f,.14f);
            Trim("Amber",31.5f,.92f,z,.15f,.085f,.15f);
        }
        foreach(float y in new[]{.37f,.7f})
        {
            Trim("Deck",31.5f,y,-21,.12f,.18f,2.4f);
            for(int j=-3;j<=3;j++) Trim("Ivory",31.5f,y,-21+.28f*j,.131f,.181f,.115f);
        }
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
        for(int i=0;i<23;i++)
        {
            float x=28+i*.74f;
            // Clipped hedge and border plants: blob cores with leaf cards.
            Crown(new Vector3(x,1.4f,-13.37f),.46f,i%2==0?"Hedge":"Leaf");
            CrownCards("OplooFoliageHedge",new Vector3(x,1.4f,-13.37f),.5f,i*29+2,2,1);
            Crown(new Vector3(x,.31f,-13.96f),.33f,"Leaf");
            CrownCards("OplooFoliageGrass",new Vector3(x,.34f,-13.96f),.36f,i*31+6,2,2);
            // Petal cards replace the coloured blossom spheres.
            for(int j=0;j<4;j++)
            {
                float bx=x+.22f*Mathf.Cos(j*2.1f);
                float bz=-14.09f+.18f*Mathf.Sin(j*2.1f);
                float by=.63f+.1f*Mathf.Sin(i+j);
                string flower=(i+j)%3==0?"OplooFlowersRug":j==1?"OplooFlowersIvory":"OplooFlowersAmber";
                float yaw=(i*31+j*47)%180f;
                var centre=new Vector3(bx,by,bz);
                var q1=Quaternion.Euler(((i*7+j*13)%25)-12,yaw,0);
                LeafCard(flower,centre,q1*Vector3.right*.115f,q1*Vector3.up*.115f,3,(Vector3.back+up*.45f).normalized);
                var q2=Quaternion.Euler(0,yaw+74f,8f);
                LeafCard(flower,centre,q2*Vector3.right*.105f,q2*Vector3.up*.105f,3,(Vector3.forward+Vector3.right*.3f+up*.45f).normalized);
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
    }
}
