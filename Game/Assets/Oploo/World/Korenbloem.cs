using System.Collections.Generic;
using UnityEngine;

// De Korenbloem as it stands in Oploo: the painted side panels, brown shingles, white
// weatherboards, twisted sails and the planting around the green. The baked scene still holds
// the ground floor, which the match uses, and every collider. Everything above it is drawn here.
public sealed partial class WatchView
{
    static readonly Vector3 KorenbloemCentre=new(-42.35f,0,-58.1f);
    static readonly HashSet<string> MillBatches=new(){"Board","Door","Frame","Graphite","Ink","Ivory",
        "MillGreen","MillRed","MillRoof","SlateTrim","Timber","Brass","Linen"};
    // The sails hang on a pivot of their own in the head of the mill, and turn once the power is on.
    static readonly Vector3 SailHub=new(4.62f,13.05f,0),SailAxis=Quaternion.AngleAxis(10,Vector3.forward)*Vector3.right;
    Transform sailcross;
    GameObject ridgeLamp;
    float sailAngle,sailSpeed;
    static readonly Quaternion BackTurn=Quaternion.Euler(0,315,0);

    // What stood in the way of the back door: one of the eight walls, and a barrel against it.
    static bool BackDoor(Vector3 p)
    {
        float barrelX=p.x+3.35f,barrelZ=p.z-1.82f;
        if(p.y<.7f && barrelX*barrelX+barrelZ*barrelZ<.08f) return true;
        float outward=(p.z-p.x)*.7071f,along=(p.x+p.z)*.7071f;
        return outward>3.72f && outward<4.1f && Mathf.Abs(along)<1.6f;
    }

    // The two walls beside the entrance, which have a window now: see BreachWalls.
    static bool BreachWall(Vector3 p)
    {
        foreach(float side in new[]{-1f,1f})
        {
            float outward=(side*p.x-p.z)*.7071f,along=(p.x+side*p.z)*.7071f;
            if(outward>3.72f && outward<4.1f && Mathf.Abs(along)<1.6f) return true;
        }
        return false;
    }

    // Box sacks, mint green blocks on the benches and a square hoist rope: MillLife puts other things there.
    static bool MillClutter(string batch,Vector3 p)=>batch switch {
        "Brass"=>p.y>1.02f && p.y<1.22f && Mathf.Abs(p.x)>2.9f && Mathf.Abs(p.x)<3.5f && Mathf.Abs(p.z)<.95f,
        "Linen"=>p.y<.68f && p.x< -2.95f && Mathf.Abs(p.z)<1.8f || p.y>1.8f && Mathf.Abs(p.x+2.43f)<.04f && Mathf.Abs(p.z-1.2f)<.04f,
        "Ink"=>p.y>.6f && p.y<.7f && p.x< -3.3f && Mathf.Abs(p.z)<1.7f,
        "Graphite"=>p.y>1.7f && p.y<1.9f && Mathf.Abs(p.x+2.43f)<.04f && Mathf.Abs(p.z-1.2f)<.06f,
        _=>false
    };

    // Compacts the index buffer like HouseVerge.PruneTrees and returns what is left of it.
    // Where the old fence around the mill stood in the way of the fair.
    static bool FairSide(Vector3 p)=>p.x< -44;
    internal static int PruneMill(string batch,Vector3[] points,int[] indices,int count)
    {
        // The planks of the floor are oak too. Only the lid of the barrel goes.
        bool lid=batch=="Oak";
        if(!lid && !MillBatches.Contains(batch)) return count;
        var inverse=Quaternion.Inverse(NightWatch.MillRotation);
        int kept=0;
        for(int i=0;i<count;i+=3)
        {
            var centre=(points[indices[i]]+points[indices[i+1]]+points[indices[i+2]])/3-KorenbloemCentre;
            float away=centre.x*centre.x+centre.z*centre.z;
            if(batch=="Timber" && centre.y<1 && away>7.4f*7.4f && away<8.4f*8.4f && FairSide(centre+KorenbloemCentre)) continue;
            if(away<182)
            {
                var p=inverse*centre;
                if(MillClutter(batch,p)) continue;
                // The ceiling lies at 2.52 m. The stair behind the mill reaches the ground.
                if(lid)
                {
                    if(p.y>.5f && BackDoor(p) && p.y<.7f) continue;
                }
                else if(batch is "Brass" or "Linen") {}
                // The old roof was laid flat over the room. Planks take its place.
                else if(batch=="MillRoof" && away<36) continue;
                // A lintel and a strip of the old door, which was wider than the one that hangs there now.
                else if(p.x>4.04f && p.x<4.26f && Mathf.Abs(p.z)<.95f) continue;
                else if(p.y>2.56f || p.x< -4.3f && p.x> -11.5f && Mathf.Abs(p.z)<1.3f) continue;
                else if(BackDoor(p) || BreachWall(p)) continue;
            }
            if(kept!=i)
                for(int j=0;j<3;j++) indices[kept+j]=indices[i+j];
            kept+=3;
        }
        return kept;
    }

    void BuildKorenbloem(Transform detail)
    {
        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        var mill=Group(lookRoot,"De Korenbloem exterior",KorenbloemCentre);
        mill.localRotation=NightWatch.MillRotation;
        var roof=Surface("MillRoof");
        var shape=new MillShape();
        shape.Base();
        shape.BackDoor();
        shape.Case();
        shape.Hood(mill);
        shape.Ceiling();
        shape.Breaches();
        shape.Stair();
        Material white=Tint(Surface("Ivory"),new Color(.84f,.82f,.74f)),green=Tint(Surface("MillGreen"),new Color(.16f,.36f,.18f)),
            dark=Tint(Surface("MillGreen"),new Color(.075f,.12f,.10f)),pale=Tint(Surface("Ivory"),new Color(.62f,.62f,.55f));
        sailcross=Group(mill,"Sailcross",SailHub);
        var cross=Group(sailcross,"Sails",-SailHub);
        var sails=new MillShape();
        sails.Sails();
        foreach(var (part,where) in new[]{(shape,mill),(sails,cross)})
        {
            part.white.Attach(where,"White boards",white);
            part.green.Attach(where,"Green trim",green);
            part.dark.Attach(where,"Tarred stocks",dark);
            part.pale.Attach(where,"Weathered lattice",pale);
            part.oak.Attach(where,"Oak frame",Surface("Timber"));
            part.red.Attach(where,"Red ironwork",Surface("MillRed"));
        }
        shape.ink.Attach(mill,"Painted lettering",Surface("Ink"));
        shape.plaster.Attach(mill,"Back wall",Surface("Ivory"));
        OpenMillWalls();
        var tints=new[]{new Color(.56f,.41f,.32f),new Color(.45f,.33f,.26f),new Color(.66f,.50f,.38f)};
        for(int i=0;i<tints.Length;i++)
        {
            shape.shingles[i].Attach(mill,"Shingles",Tint(roof,tints[i]));
            // Moss has settled on the low roof.
            shape.mossy[i].Attach(mill,"Mossy shingles",Tint(roof,Color.Lerp(tints[i],new Color(.62f,.64f,.36f),.4f)));
        }
        Shape(mill,"Ridge lamp foot",new(0,15.77f,0),new(.16f,.14f,.16f),Surface("Ink"));
        ridgeLamp=Shape(mill,"Ridge lamp",new(0,15.9f,0),new(.19f,.22f,.19f),Finish(new(1,.05f,.03f),"Graphite",2.2f),PrimitiveType.Sphere).gameObject;
        MillLife(mill);
        BuildMillGreen(detail);
    }

    // Three turns a minute with the power on. Before that the cross only rocks a little in the wind.
    void TurnSails(bool powered,float dt)
    {
        if(sailcross==null) return;
        // The old wood groans when the cross comes loose.
        if(powered && sailSpeed==0 && dt>0 && bank!=null) Carry(bank.Pick("wood_creak"),sailcross.position,.9f,.5f,75);
        sailSpeed=Mathf.MoveTowards(sailSpeed,powered?18:0,dt*3);
        sailAngle=(sailAngle+sailSpeed*dt)%360;
        float rock=Mathf.Sin(Time.unscaledTime*.43f)*1.1f*(1-sailSpeed/18);
        sailcross.localRotation=Quaternion.AngleAxis(rock-sailAngle,SailAxis);
        // On the last of its battery, until the generator runs.
        ridgeLamp.SetActive(powered || Mathf.PerlinNoise(Time.unscaledTime*2.3f,5.1f)>.47f);
    }

    // What is left of the work, and the last stand of the miller on the gallery.
    static void MillLife(Transform mill)
    {
        new Scene(mill,"Mill store",Vector3.zero,0,1808)
            .FlourSack(-3.46f,0,-1.50f,20).FlourSack(-3.50f,0,1.52f,70)
            .FlourSack(-3.28f,1.04f,-.62f,96,true).FlourSack(-3.22f,1.04f,.20f,80,true,true).FlourSack(3.26f,1.04f,.66f,94,true,true)
            .Millstone(-2.60f,.02f,.52f).Hoist(-2.43f,2.36f,1.2f,.62f).Finish(.02f);
        new Scene(mill,"Miller's watch",Vector3.zero,0,1809)
            .SleepingBag(-3.78f,5.93f,1.50f,0,2).Tins(-4.55f,5.93f,2.25f,.18f,6).Candles(-3.62f,5.93f,.42f,.09f,3)
            .FlourSack(-4.66f,5.93f,-1.62f,4,true).FlourSack(-4.66f,6.28f,-1.66f,-7,true)
            .Carton(-3.54f,5.93f,-1.20f,12,.34f).Finish(.02f);
    }

    // Local x points to the sails and local z away from the entrance.
    sealed class MillShape
    {
        const float HalfX=3.22f,HalfZ=2.51f,Foot=5.72f,Eave=12.3f;
        static readonly Vector3 up=Vector3.up,ahead=Vector3.right,side=Vector3.forward;
        public readonly HouseMesh white=new(),green=new(),dark=new(),pale=new(),oak=new(),red=new(),ink=new(),plaster=new();
        public readonly HouseMesh[] shingles={new(),new(),new()},mossy={new(),new(),new()};
        readonly System.Random random=new(1807);
        float Range(float min,float max)=>Mathf.Lerp(min,max,(float)random.NextDouble());
        // The wind took some shingles, and a whole piece out of the hood above the entrance.
        static readonly Vector3 gap=new(-1.3f,13.35f,-2.5f);
        static bool Torn(Vector3 p)
        {
            var d=p-gap;
            float ragged=.14f*Mathf.Sin(p.x*9.1f)+.1f*Mathf.Sin(p.y*12.7f);
            return p.z<0 && d.x*d.x/.62f+d.y*d.y/.40f<1+ragged*2;
        }

        static void Flat(HouseMesh mesh,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outward)
        {
            // A triangle repeats its last corner, so take the normal from the diagonals.
            if(Vector3.Dot(Vector3.Cross(c-a,d-b),outward)>0) mesh.Quad(a,b,c,d);
            else mesh.Quad(d,c,b,a);
        }
        static void Box(HouseMesh mesh,Vector3 centre,Vector3 x,Vector3 y,Vector3 z)
        {
            x*=.5f;y*=.5f;z*=.5f;
            void Face(Vector3 n,Vector3 u,Vector3 v)
                =>Flat(mesh,centre+n-u-v,centre+n+u-v,centre+n+u+v,centre+n-u+v,n);
            Face(x,y,z);Face(-x,y,z);Face(y,x,z);Face(-y,x,z);Face(z,x,y);Face(-z,x,y);
        }
        static void Block(HouseMesh mesh,float x,float y,float z,float w,float h,float d)
            =>Box(mesh,new(x,y,z),ahead*w,up*h,side*d);
        static void Beam(HouseMesh mesh,Vector3 a,Vector3 b,Vector3 across,float width,float depth)
        {
            var along=b-a;
            across=Vector3.Cross(Vector3.Cross(along,across),along).normalized;
            Box(mesh,(a+b)*.5f,along,across*width,Vector3.Cross(along,across).normalized*depth);
        }

        // Rows of split shingles from the edge a-b up to the edge c-d.
        void Shingle(HouseMesh[] tones,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outward,float course=.24f)
        {
            var n=Vector3.Cross(b-a,(c+d-a-b)*.5f).normalized;
            if(Vector3.Dot(n,outward)<0) n=-n;
            int rows=Mathf.Max(1,Mathf.RoundToInt(((c+d-a-b)*.5f).magnitude/course));
            // Oak sheathing behind the joints, where a shingle has gone.
            Flat(oak,a,b,d,c,n);
            for(int row=0;row<rows;row++)
            {
                float low=(float)row/rows,high=Mathf.Min(1,(row+1.25f)/rows);
                Vector3 l0=Vector3.Lerp(a,c,low),r0=Vector3.Lerp(b,d,low);
                Vector3 l1=Vector3.Lerp(a,c,high),r1=Vector3.Lerp(b,d,high);
                int count=Mathf.Max(1,Mathf.RoundToInt((r0-l0).magnitude/.27f));
                float from=0;
                for(int i=0;i<count;i++)
                {
                    float to=i==count-1?1:(i+1+(row%2-.5f)*.5f+Range(-.12f,.12f))/count;
                    var lift=n*Range(.034f,.052f);
                    var drop=(l0-l1).normalized*Range(0,.035f);
                    Vector3 p=Vector3.Lerp(l0,r0,from)+lift+drop,q=Vector3.Lerp(l0,r0,to)+lift+drop;
                    var tone=tones[random.Next(3)];
                    if(random.NextDouble()<(tones==mossy?.02f:.055f) || Torn((p+q)*.5f)){from=to;continue;}
                    Flat(tone,p,q,Vector3.Lerp(l1,r1,to)+n*.006f,Vector3.Lerp(l1,r1,from)+n*.006f,n);
                    Flat(tone,p,q,q-lift,p-lift,l0-l1);
                    from=to;
                }
            }
        }

        // Green leaf with a white hourglass, the livery on every door and shutter of the mill.
        void Hourglass(Vector3 centre,Vector3 n,float width,float height,float depth=.07f)
        {
            var x=Vector3.Cross(up,n);
            Box(green,centre+n*depth*.5f,x*width,up*height,n*depth);
            var face=centre+n*(depth+.008f);
            foreach(float sign in new[]{-1f,1f})
            {
                var edge=face+up*(sign*(height*.5f-.05f));
                var half=x*(width*.5f-.07f);
                Flat(white,edge-half,edge+half,face,face,n);
            }
        }

        public void Base()
        {
            Vector3 Corner(int i,float radius,float y)
                =>Quaternion.AngleAxis(i*45+22.5f,up)*ahead*radius+up*y;
            for(int i=0;i<8;i++)
            {
                var outward=Quaternion.AngleAxis(i*45+45,up)*ahead;
                // A slight flare throws the rain clear of the wall.
                Shingle(mossy,Corner(i,4.86f,2.5f),Corner(i+1,4.86f,2.5f),Corner(i,3.9f,3.18f),Corner(i+1,3.9f,3.18f),outward+up);
                Shingle(mossy,Corner(i,3.9f,3.18f),Corner(i+1,3.9f,3.18f),Corner(i,1.2f,5.36f),Corner(i+1,1.2f,5.36f),outward+up);
                Flat(oak,Corner(i,4.4f,2.5f),Corner(i+1,4.4f,2.5f),Corner(i+1,4.86f,2.5f),Corner(i,4.86f,2.5f),-up);
                Beam(shingles[1],Corner(i,4.88f,2.55f),Corner(i,3.9f,3.23f),Vector3.Cross(up,Corner(i,1,0)),.17f,.05f);
                Beam(shingles[1],Corner(i,3.9f,3.23f),Corner(i,1.2f,5.41f),Vector3.Cross(up,Corner(i,1,0)),.17f,.05f);
            }
            // Doors on the closed faces, and the two open leaves beside the entrance.
            foreach(float angle in new[]{0f,90})
            {
                var n=Quaternion.Euler(0,angle,0)*side;
                Hourglass(n*(angle==90?4.03f:4.032f)+up*1.24f,n,angle==90?1.62f:1.05f,2.3f);
            }
            foreach(float y in new[]{.55f,1.95f}) Block(ink,4.125f,y,-.42f,.02f,.06f,.74f);
            Block(ink,4.13f,1.2f,.68f,.05f,.2f,.04f);
            // A dirty band where the rain splashes up, all round but for the two doorways.
            for(int i=0;i<8;i++)
            {
                var n=Quaternion.Euler(0,i*45,0)*side;
                if(i is 4 or 7) continue;
                Box(ink,n*4.033f+up*.28f,Vector3.Cross(up,n)*3.2f,up*.5f,n*.006f);
            }
            foreach(float sign in new[]{-1f,1f})
            {
                Hourglass(new(sign*1.42f,1.24f,-4.032f),-side,.5f,2.3f);
                Block(green,sign*1.002f,1.2f,-4.1f,.14f,2.41f,.03f);
            }
            Block(green,0,2.42f,-4.1f,2.14f,.21f,.03f);
        }

        // Planks over the joists, a little wider than the walls.
        public void Ceiling()
        {
            const float pitch=.26f,reach=4.03f,flank=1.67f;
            float Half(float z)=>Mathf.Min(reach,reach+flank-Mathf.Abs(z));
            for(float z=-reach+pitch*.5f;z<reach;z+=pitch)
            {
                float half=Half(z);
                Block(oak,0,2.55f+Range(0,.008f),z,half*2,.03f,pitch-.012f);
            }
            Block(ink,0,2.60f,0,5.6f,.02f,5.6f);
            // Two crossed beams with braces carry the trestle.
            Block(oak,0,2.24f,0,7.4f,.24f,.3f);
            Block(oak,0,2.245f,0,.3f,.24f,7.4f);
        }

        // The two boarded windows: what is left of the wall around the hole, and the shutter beside it, half torn off.
        public void Breaches()
        {
            foreach(float angle in new[]{135f,225})
            {
                var n=Quaternion.Euler(0,angle,0)*side;
                var x=Vector3.Cross(up,n);
                float away=angle==135?-1:1;
                var at=n*4.034f;
                // Like the other walls: a dark foot, plaster and a strip of oak under the ceiling.
                var wall=n*3.93f;
                Box(ink,wall+up*.24f,x*3.35f,up*.48f,n*.2f);
                Box(plaster,wall+up*.49f,x*BreachWide,up*.02f,n*.2f);
                Box(plaster,wall+up*(BreachHigh+2.52f)*.5f,x*BreachWide,up*(2.52f-BreachHigh),n*.2f);
                foreach(float s in new[]{-1f,1f}) Box(plaster,wall+x*(s*BreachSide)+up*1.5f,x*(3.35f-BreachWide)*.5f,up*2.04f,n*.2f);
                Box(oak,wall+up*2.36f-n*.13f,x*3.35f,up*.18f,n*.1f);
                foreach(float s in new[]{-1f,1f})
                {
                    Box(oak,at+x*(s*.76f)+up*1.31f+n*.03f,x*.11f,up*1.76f,n*.09f);
                    Box(oak,at+up*(1.31f+s*.84f)+n*.035f,x*1.62f,up*.11f,n*.1f);
                }
                // Broken boards, still nailed on one side.
                for(int i=0;i<3;i++)
                {
                    float s=i==1?away:-away,length=.24f+.07f*i;
                    var lean=Quaternion.AngleAxis(s*(i==1?-13:9),n);
                    Box(oak,at+x*(s*(.80f-length*.5f))+up*(.82f+i*.47f)+n*.09f,lean*x*length,lean*up*.19f,n*.045f);
                }
                var sag=Quaternion.AngleAxis(angle==135?-7:12,n);
                var leaf=at+x*(away*1.26f)+up*1.22f;
                Box(green,leaf+n*.05f,sag*x*.76f,sag*up*1.9f,n*.07f);
                foreach(float s in new[]{-1f,1f})
                {
                    var edge=leaf+n*.094f+sag*up*(s*.9f);
                    var half=sag*x*.31f;
                    Flat(white,edge-half,edge+half,leaf+n*.094f,leaf+n*.094f,n);
                }
            }
        }

        // The same doorway as the entrance, with what is left of the wall on both sides.
        public void BackDoor()
        {
            Vector3 n=BackTurn*side,x=BackTurn*ahead;
            foreach(float sign in new[]{-1f,1f})
            {
                var wall=n*3.93f+x*(sign*1.33f);
                Box(ink,wall+up*.24f,x*.72f,up*.48f,n*.2f);
                Box(plaster,wall+up*1.5f,x*.72f,up*2.04f,n*.2f);
                Box(oak,wall+up*2.36f-n*.13f,x*.72f,up*.18f,n*.1f);
                Box(green,n*3.94f+x*sign+up*1.2f,x*.13f,up*2.4f,n*.31f);
                Hourglass(n*4.032f+x*(sign*1.42f)+up*1.24f,n,.5f,2.3f);
            }
            Box(green,n*3.94f+up*2.42f,x*2.12f,up*.2f,n*.3f);
            // A worn sill over the ends of the floor planks, which run slantwise to this wall.
            Box(oak,n*3.87f+up*.03f,x*1.87f,up*.06f,n*.46f);
        }

        public void Case()
        {
            // The trestle head and the floor beams that carry the case.
            Block(oak,0,5.32f,0,1.9f,.8f,1.9f);
            foreach(float z in new[]{-1.5f,0,1.5f}) Block(oak,0,5.6f,z,6.5f,.3f,.3f);
            foreach(float x in new[]{-2.7f,-.9f,.9f,2.7f}) Block(oak,x,5.66f,0,.26f,.22f,5);
            float height=Eave-Foot,middle=(Eave+Foot)*.5f;
            Block(white,0,middle,0,HalfX*2-.04f,height,HalfZ*2-.04f);
            foreach(float sign in new[]{-1f,1f})
            {
                var n=side*sign;
                const int boards=26;
                float pitch=(HalfX*2-.1f)/boards;
                for(int i=0;i<boards;i++)
                {
                    float x=(i-(boards-1)*.5f)*pitch,lost=0;
                    // Above the entrance one board fell, one broke off and one slipped.
                    if(sign<0) lost=i switch {2=>height,4=>2.1f,23=>1.3f,_=>0};
                    if(lost>0) Block(oak,x,Foot+height-lost*.5f,sign*(HalfZ-.008f),pitch,lost,.012f);
                    if(lost>=height) continue;
                    white.Profile(new(x,middle-lost*.5f,sign*HalfZ),n,pitch-.004f,height-lost,
                        (0,-.03f),(0,.008f),(.012f,.02f));
                }
                Panel(new Vector3(0,middle,sign*(HalfZ+.02f)),n,height);
            }
            // White weatherboards at the back, brown shingles behind the sails.
            for(float y=Foot;y<Eave-.05f;y+=.235f)
            {
                Vector3 a=new(-HalfX-.055f,y,-HalfZ),b=new(-HalfX-.055f,y,HalfZ);
                Vector3 rise=new(.045f,.25f,0);
                Flat(white,a,b,b+rise,a+rise,-ahead);
                Flat(white,a,b,b+ahead*.055f,a+ahead*.055f,-up);
            }
            Shingle(shingles,new(HalfX,Foot-.12f,-HalfZ),new(HalfX,Foot-.12f,HalfZ),
                new(HalfX,Eave,-HalfZ),new(HalfX,Eave,HalfZ),ahead);
            foreach(float sign in new[]{-1f,1f})
            {
                Block(green,-HalfX-.03f,middle,sign*(HalfZ-.02f),.17f,height,.24f);
                Block(white,HalfX+.05f,middle,sign*(HalfZ-.01f),.13f,height,.13f);
                Hourglass(new(-HalfX-.06f,10.3f,sign*1.35f),-ahead,.62f,1.05f,.06f);
            }
            Block(green,-HalfX-.03f,Foot+.06f,0,.17f,.2f,HalfZ*2);
            Hourglass(new(-HalfX-.06f,6.96f,0),-ahead,1.12f,2.06f);
            // The miller scratched a stroke into the door for every day, five to a group. He got to eleven.
            for(int i=0;i<11;i++)
            {
                bool slash=i%5==4;
                float z=.34f-.17f*(i/5)-(slash?.05f:.032f*(i%5));
                Box(pale,new(-HalfX-.143f,7.12f+.01f*Mathf.Sin(i*3),z),ahead*.006f,
                    Quaternion.Euler(slash?58:4*Mathf.Sin(i*5),0,0)*up*(slash?.19f:.13f),Quaternion.Euler(slash?58:0,0,0)*side*.009f);
            }
            foreach(float sign in new[]{-1f,1f}) Block(white,-HalfX-.1f,6.98f,sign*.63f,.12f,2.16f,.12f);
            Block(white,-HalfX-.1f,8.08f,0,.12f,.12f,1.4f);
        }

        void Panel(Vector3 centre,Vector3 n,float height)
        {
            var x=Vector3.Cross(up,-n);
            const float border=.27f;
            float w=HalfX,h=height*.5f;
            foreach(float sign in new[]{-1f,1f})
            {
                Box(green,centre+x*(sign*(w-border*.5f))+n*.03f,x*border,up*height,n*.09f);
                Box(green,centre+up*(sign*(h-border*.5f))+n*.03f,x*(w*2-border*2),up*border,n*.09f);
                foreach(float end in new[]{-1f,1f})
                {
                    // Hollow corners with a small painted flower in each.
                    var corner=centre+x*(sign*(w-border))+up*(end*(h-border))+n*.034f;
                    var inward=-x*sign;var down=-up*end;
                    var last=corner+inward*.36f;
                    for(int i=1;i<=6;i++)
                    {
                        float a=i*15*Mathf.Deg2Rad;
                        var p=corner+inward*(.36f*Mathf.Cos(a))+down*(.36f*Mathf.Sin(a));
                        Flat(green,corner,last,p,p,n);
                        last=p;
                    }
                    var flower=corner+(inward+down)*.41f;
                    for(int i=0;i<4;i++)
                    {
                        var petal=Quaternion.AngleAxis(i*90+45,n)*up;
                        var across=Vector3.Cross(n,petal)*.035f;
                        Flat(ink,flower+petal*.02f-across,flower+petal*.02f+across,
                            flower+petal*.1f+across,flower+petal*.1f-across,n);
                    }
                }
            }
            var star=centre+up*.12f+n*.012f;
            for(int i=0;i<6;i++)
            {
                var tip=Quaternion.AngleAxis(i*60,n)*up;
                var left=Quaternion.AngleAxis(-30,n)*tip*.5f;
                var right=Quaternion.AngleAxis(30,n)*tip*.5f;
                // Each point is painted green on one half and red on the other.
                Flat(green,star,star+left,star+tip*.88f,star+tip*.88f,n);
                Flat(red,star,star+right,star+tip*.88f,star+tip*.88f,n);
            }
            Letters("P. RUTTEN's",star+n*.004f,x,n,1.42f,true);
            Letters("OCHTENDVOER",star+n*.004f,x,n,1.98f,false);
        }

        // Pen strokes on an 8 by 8 grid. A tilde rounds the stroke.
        static readonly Dictionary<char,string> pen=new(){
            ['P']="0008 ~08487886744404",['R']="0008 ~08487886744404 4480",['U']="~080412407284 8488",
            ['T']="0888 4840",['E']="88080080 0464",['N']="00088088",['H']="0008 8088 0484",
            ['O']="~401104174877847140",['C']="~76481704114072",['D']="0008 ~08387784713000",
            ['V']="084088",['s']="~56371634533120 2011",['\'']="2826",['.']="1011"};

        void Letters(string text,Vector3 centre,Vector3 x,Vector3 n,float radius,bool above)
        {
            const float size=.5f,stroke=.072f;
            float Width(char c)=>c switch{' '=>.18f,'.' or '\''=>.16f,'s'=>.32f,_=>.43f};
            float total=0;
            foreach(char c in text) total+=Width(c);
            // Letters above the star stand on the circle. Those below hang inside it.
            float at=-total*.5f;
            float middle=above?radius+size*.5f:radius-size*.5f;
            foreach(char c in text)
            {
                float width=Width(c),angle=(at+width*.5f)/middle*(above?1:-1);
                at+=width;
                if(!pen.TryGetValue(c,out var strokes)) continue;
                var radial=x*Mathf.Sin(angle)+up*Mathf.Cos(angle);
                var tangent=x*Mathf.Cos(angle)-up*Mathf.Sin(angle);
                if(!above) radial=-radial;
                var origin=centre+radial*middle;
                var rise=above?radial:-radial;
                float half=width*.36f;
                foreach(string part in strokes.Split(' '))
                {
                    bool round=part[0]=='~';
                    var points=new List<Vector2>();
                    for(int i=round?1:0;i<part.Length;i+=2) points.Add(new((part[i]-'4')*.25f,(part[i+1]-'4')*.125f));
                    if(round) points=Round(points);
                    for(int i=1;i<points.Count;i++)
                    {
                        Vector3 Place(Vector2 p)=>origin+tangent*(p.x*half)+rise*(p.y*size);
                        var a=Place(points[i-1]);var b=Place(points[i]);
                        var along=(b-a).normalized*stroke*(round?.12f:.4f);
                        var across=Vector3.Cross(n,(b-a).normalized)*stroke*.5f;
                        a-=along;b+=along;
                        Flat(ink,a-across,b-across,b+across,a+across,n);
                    }
                }
            }
        }

        // Catmull-Rom through the pen points. Matching ends join smoothly.
        static List<Vector2> Round(List<Vector2> points)
        {
            var curve=new List<Vector2>();
            int last=points.Count-1;
            bool closed=points[0]==points[last];
            for(int i=0;i<last;i++)
            {
                Vector2 p0=i>0?points[i-1]:closed?points[last-1]:points[0],p1=points[i],p2=points[i+1];
                Vector2 p3=i+2<=last?points[i+2]:closed?points[1]:p2;
                for(int k=0;k<4;k++)
                {
                    float t=k*.25f;
                    curve.Add(.5f*(2*p1+(p2-p0)*t+(2*p0-5*p1+4*p2-p3)*(t*t)+(3*p1-p0-3*p2+p3)*(t*t*t)));
                }
            }
            curve.Add(points[last]);
            return curve;
        }

        // Each closed convex hull uses the same rings as the shingles. The lower
        // face also gives players and birds a real ceiling inside the mill.
        static void SolidRoof(Transform mill,string name,List<Vector3> rings,int sides)
        {
            var triangles=new List<int>();
            for(int i=sides;i<rings.Count;i++)
            {
                int next=(i+1)%sides==0?i+1-sides:i+1;
                triangles.AddRange(new[]{i-sides,i,next,next,next-sides,i-sides});
            }
            var mesh=new Mesh{name=name};
            mesh.SetVertices(rings);
            mesh.SetTriangles(triangles,0);
            var roof=Group(mill,name,Vector3.zero).gameObject.AddComponent<MeshCollider>();
            roof.convex=true;
            roof.sharedMesh=mesh;
        }

        public void Hood(Transform mill)
        {
            // Height, half width, back and front of the hood from the eaves to the ridge.
            var rings=new (float y,float z,float back,float front)[]{
                (12.02f,2.92f,-3.86f,3.78f),(13.15f,2.62f,-3.42f,3.76f),(14.2f,2.1f,-2.85f,3.68f),
                (15.02f,1.36f,-2.3f,3.56f),(15.55f,.55f,-1.92f,3.46f),(15.7f,.04f,-1.8f,3.42f)};
            var baseRoof=new List<Vector3>();
            foreach(var ring in new[]{(4.86f,2.5f),(3.9f,3.18f),(1.2f,5.36f)})
                for(int j=0;j<8;j++)
                    baseRoof.Add(Quaternion.AngleAxis(j*45+22.5f,up)*ahead*ring.Item1+up*ring.Item2);
            SolidRoof(mill,"Mill skirt roof",baseRoof,8);
            var hood=new List<Vector3>();
            foreach(var r in rings)
            {
                hood.Add(new(r.back,r.y,-r.z));
                hood.Add(new(r.front,r.y,-r.z));
                hood.Add(new(r.front,r.y,r.z));
                hood.Add(new(r.back,r.y,r.z));
            }
            SolidRoof(mill,"Mill hood",hood,4);
            // The dark attic shows through the hole, behind two bare rafters and a loose lath.
            {
                Vector3 low=new(gap.x,12.62f,-2.79f),high=new(gap.x,14.0f,-2.24f),lean=(high-low).normalized,n=Vector3.Cross(lean,ahead);
                if(n.z>0) n=-n;
                Box(ink,(low+high)*.5f+n*.03f,ahead*1.22f,high-low,n*.01f);
                foreach(float s in new[]{-.34f,.3f}) Box(oak,(low+high)*.5f+ahead*s+n*.06f,ahead*.12f,(high-low)*1.05f,n*.06f);
                Box(oak,(low+high)*.5f+n*.1f,Quaternion.AngleAxis(17,n)*ahead*1.25f,lean*.07f,n*.03f);
            }
            for(int i=1;i<rings.Length;i++)
            {
                var low=rings[i-1];var high=rings[i];
                foreach(float s in new[]{-1f,1f})
                {
                    Vector3 a=new(low.back,low.y,s*low.z),b=new(low.front,low.y,s*low.z);
                    Vector3 c=new(high.back,high.y,s*high.z),d=new(high.front,high.y,s*high.z);
                    Shingle(shingles,a,b,c,d,side*s+up*.5f,.21f);
                    // Hip capping, then the white barge board and its brown soffit at the front.
                    Beam(shingles[1],a+up*.04f,c+up*.04f,side,.14f,.12f);
                    var inset=up*.17f+side*(s*.02f);
                    Flat(white,b+ahead*.05f,d+ahead*.05f,d+ahead*.05f-inset,b+ahead*.05f-inset,ahead);
                    Flat(oak,a-up*.03f,b-up*.03f,d-up*.03f,c-up*.03f,-side*s-up);
                }
                Shingle(shingles,new(low.back,low.y,-low.z),new(low.back,low.y,low.z),
                    new(high.back,high.y,-high.z),new(high.back,high.y,high.z),-ahead+up*.5f,.21f);
                // The boarded gable behind the sails follows the same outline.
                float x=HalfX+.06f;
                Flat(white,new(x,low.y,-low.z+.1f),new(x,low.y,low.z-.1f),
                    new(x,high.y,Mathf.Max(0,high.z-.1f)),new(x,high.y,-Mathf.Max(0,high.z-.1f)),ahead);
            }
            foreach(float s in new[]{-1f,1f})
            {
                Block(oak,0,12.03f,s*2.72f,7.5f,.06f,.46f);
                Hourglass(new(HalfX+.07f,12.98f,s*1.42f),ahead,.86f,1.3f,.06f);
            }
            Block(oak,-3.55f,12.03f,0,.56f,.06f,5.7f);
            Block(green,HalfX+.09f,12.22f,0,.14f,.2f,5.1f);
            Beam(shingles[1],new(-1.85f,15.76f,0),new(3.5f,15.76f,0),side,.3f,.08f);
            // Weather vane on the back of the ridge.
            Block(dark,-1.7f,16.2f,0,.04f,.95f,.04f);
            Block(dark,-1.92f,16.52f,0,.42f,.2f,.025f);
            Block(dark,-1.42f,16.52f,0,.36f,.035f,.025f);
        }

        public void Sails()
        {
            // The windshaft leans back, which brings the lower sail clear of the roundhouse.
            var tilt=Quaternion.AngleAxis(10,side);
            Vector3 axis=SailAxis,hub=SailHub;
            Beam(oak,hub-axis*2.2f,hub-axis*.55f,side,.62f,.62f);
            Beam(red,hub-axis*.62f,hub+axis*.42f,side,.68f,.68f);
            Beam(red,hub+axis*.4f,hub+axis*.56f,side,.4f,.4f);
            for(int i=0;i<4;i++)
            {
                var radial=tilt*Quaternion.AngleAxis(20+i*90,ahead)*up;
                var trail=Vector3.Cross(axis,radial);
                // One stock passes in front of the other.
                var root=hub+axis*(i%2==0?.18f:-.26f);
                const int steps=6;
                const float reach=11.3f;
                for(int j=0;j<steps;j++)
                {
                    float a=reach*j/steps,b=reach*(j+1)/steps,w=Mathf.Lerp(.36f,.17f,(j+.5f)/steps);
                    Beam(dark,root+radial*a,root+radial*b,trail,w,w);
                }
                Vector3 Twist(float r)
                {
                    float angle=Mathf.Lerp(21,3,Mathf.InverseLerp(2,11,r))*Mathf.Deg2Rad;
                    return trail*Mathf.Cos(angle)-axis*Mathf.Sin(angle);
                }
                const int bars=25;
                float Along(int k)=>1.95f+k*.38f;
                // One sail lost its outer half, another some of its bars.
                bool broken=i==1;
                for(int k=0;k<bars;k++)
                {
                    if(broken && k>13)
                    {
                        if(k is 15 or 18 or 22)
                        {
                            var bent=Quaternion.AngleAxis(k*2-50,axis);
                            var stub=Twist(Along(k));
                            Box(pale,root+radial*Along(k)+bent*stub*.42f,radial*.045f,bent*stub*(1.7f-.04f*k),axis*.05f);
                        }
                        continue;
                    }
                    if(i==3 && (k is 6 or 11 or 12 or 17 or 20)) continue;
                    bool tip=broken && k==13;
                    float r=Along(k);
                    var across=Twist(r);
                    var p=root+radial*r;
                    Box(pale,p+across*.79f,radial*.045f,across*2.42f,axis*.05f);
                    if(k==bars-1 || tip) continue;
                    var next=root+radial*Along(k+1);
                    var ahead2=Twist(Along(k+1));
                    foreach(float offset in new[]{.68f,1.33f,1.97f})
                        Beam(pale,p+across*offset,next+ahead2*offset,trail,.045f,.04f);
                    // The leading boards are green with a white edge.
                    Beam(green,p-across*.24f,next-ahead2*.24f,trail,.2f,.03f);
                    Beam(white,p-across*.4f,next-ahead2*.4f,trail,.11f,.045f);
                }
                Box(white,root+radial*(reach+.02f),radial*.05f,trail*.2f,axis*.2f);
            }
        }

        public void Stair()
        {
            Block(oak,-4.1f,5.79f,0,1.82f,.24f,5.4f);
            for(int i=-13;i<=13;i++) Block(oak,-4.1f,5.915f,i*.2f,1.86f,.02f,.185f);
            foreach(float s in new[]{-1f,1f})
            {
                foreach(float x in new[]{-4.92f,-3.34f}) Block(white,x,6.5f,2.58f*s,.1f,1.2f,.1f);
                Block(white,-4.92f,6.5f,.9f*s,.1f,1.2f,.1f);
                foreach(float y in new[]{6.12f,7.02f})
                {
                    Block(white,-4.13f,y,2.58f*s,1.6f,.07f,.08f);
                    Block(white,-4.92f,y,1.74f*s,.08f,.07f,1.7f);
                }
                for(int i=1;i<8;i++) Block(white,-4.92f+i*.2f,6.57f,2.58f*s,.035f,.86f,.035f);
                for(int i=1;i<8;i++) Block(white,-4.92f,6.57f,s*(.9f+i*.21f),.035f,.86f,.035f);
                // Struts from the floor beams carry the gallery.
                Beam(oak,new(-3.1f,5.55f,1.9f*s),new(-4.85f,5.68f,1.9f*s),side,.2f,.2f);

                Vector3 foot=new(-10.62f,.03f,.88f*s),top=new(-4.94f,5.82f,.88f*s);
                Beam(pale,foot,top,side,.08f,.27f);
                foreach(float h in new[]{.56f,1.02f}) Beam(white,foot+up*h,top+up*h,side,.065f,.075f);
                for(int i=0;i<=8;i++)
                {
                    var p=Vector3.Lerp(foot,top,i/8f);
                    Beam(white,p,p+up*1.04f,side,.06f,.07f);
                }
                // Mooring posts beside the stair foot.
                Block(green,-10.5f,.8f,1.04f*s,.15f,1.6f,.15f);
                Block(white,-10.5f,1.63f,1.04f*s,.18f,.07f,.18f);
                // Braces from the case to the tail pole that turns the mill into the wind.
                Beam(oak,new(-3.0f,5.6f,2.2f*s),new(-8.5f,2.1f,.12f*s),side,.15f,.15f);
            }
            for(int i=0;i<24;i++) Block(oak,-4.98f-i*.24f,5.83f-i*.247f,0,.29f,.06f,1.7f);
            Beam(oak,new(-2.6f,5.5f,0),new(-8.75f,2.0f,0),side,.27f,.27f);
        }
    }

    // The baked wall is one box over its full width. Two short ones take its place.
    const float BreachWide=1.46f,BreachLow=.5f,BreachHigh=2.12f,BreachSide=(3.35f+BreachWide)*.25f;
    static void OpenMillWalls()
    {
        var walls=System.Array.FindAll(Object.FindObjectsByType<BoxCollider>(),w=>w.name=="Mill wall");
        // Takes one of the eight walls away. Each part that stays has a middle and a size, seen from the middle of that wall.
        void Cut(Quaternion turn,params (float x,float y,float wide,float high,int layer)[] parts)
        {
            var middle=NightWatch.MillPoint(0,1.26f,0)+turn*Vector3.forward*3.93f;
            var wall=System.Array.Find(walls,w=>(w.bounds.center-middle).sqrMagnitude<.04f);
            if(!wall){Debug.LogError("A wall of De Korenbloem was not found");return;}
            wall.enabled=false;
            foreach(var part in parts)
            {
                var rest=Group(wall.transform.parent,"Mill wall",Vector3.zero);
                rest.gameObject.layer=part.layer<0?wall.gameObject.layer:part.layer;
                rest.SetPositionAndRotation(middle+turn*new Vector3(part.x,part.y,0),turn);
                rest.gameObject.AddComponent<BoxCollider>().size=new(part.wide,part.high,.2f);
            }
        }
        Cut(NightWatch.MillBackDoor,(-1.33f,0,.72f,2.52f,-1),(1.33f,0,.72f,2.52f,-1));
        // Players stay on their side of a window. Shots and walkers pass.
        const float side=(3.35f-BreachWide)*.5f,centre=(BreachLow+BreachHigh)*.5f-1.26f;
        foreach(float angle in new[]{135f,225})
            Cut(NightWatch.MillRotation*Quaternion.Euler(0,angle,0),(-BreachSide,0,side,2.52f,-1),(BreachSide,0,side,2.52f,-1),
                (0,BreachLow*.5f-1.26f,BreachWide,BreachLow,-1),(0,(BreachHigh+2.52f)*.5f-1.26f,BreachWide,2.52f-BreachHigh,-1),
                (0,centre,BreachWide,BreachHigh-BreachLow,3));
    }

    // Clip the green into short beds. Keep the two mill doors, flood crossing
    // and the walk to Vloetweg clear between the returns.
    void BuildMillGreen(Transform detail)
    {
        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        var up=Vector3.up;
        var green=Group(lookRoot,"Mill green",Vector3.zero);
        var random=new System.Random(1954);
        float Range(float min,float max)=>Mathf.Lerp(min,max,(float)random.NextDouble());
        Vector3 Around(float angle)=>new(Mathf.Cos(angle),0,Mathf.Sin(angle));
        var beech=HouseVerge.LeafMaterial(Surface("OplooFoliageHedge"),3,new Color(1.2f,.92f,.66f));
        foreach(var (a,b) in new[]{(new Vector3(-27.6f,0,-46.3f),new Vector3(-17.4f,0,-46.7f)),
            (new Vector3(-49,0,-43.1f),new Vector3(-39,0,-42.7f)),(new Vector3(-50.6f,0,-75.6f),new Vector3(-41,0,-74.6f)),
            // Along the outside of the round path.
            (new Vector3(-26.4f,0,-55.3f),new Vector3(-27.1f,0,-52.5f)),
            (new Vector3(-26.6f,0,-62),new Vector3(-27.5f,0,-64.7f)),(new Vector3(-27.5f,0,-64.7f),new Vector3(-28.9f,0,-67.2f)),
            (new Vector3(-32.5f,0,-64.8f),new Vector3(-32.3f,0,-66.5f))})
        {
            const float height=1.76f,depth=.72f;
            var along=(b-a).normalized;
            var side=Vector3.Cross(up,along);
            float length=(b-a).magnitude;
            var row=Group(green,"Beech hedge",(a+b)*.5f);
            row.localRotation=Quaternion.LookRotation(side);
            var box=row.gameObject.AddComponent<BoxCollider>();
            box.center=up*height*.5f;
            box.size=new(length,height,depth);
            Shape(row,"Hedge core",up*(height*.5f-.04f),new(length-.12f,height-.08f,depth-.12f),Surface("Hedge"));
            var leaves=new HouseVerge.Batch();
            int count=Mathf.RoundToInt(length*(height*2+depth)*28);
            for(int i=0;i<count;i++)
            {
                float across=Range(-1,1)*(height+depth*.5f);
                bool top=Mathf.Abs(across)<depth*.5f;
                float sign=Mathf.Sign(across);
                var p=new Vector3(Range(-.5f,.5f)*length,top?height:height+depth*.5f-Mathf.Abs(across),top?across:sign*depth*.5f);
                // Close both ends with some of the same leaves.
                if(i%14==0) p=new(length*(i%28==0?.5f:-.5f),Range(.05f,height),Range(-.5f,.5f)*depth);
                var n=i%14==0?new Vector3(Mathf.Sign(p.x),0,0):top?up:Vector3.forward*sign;
                leaves.Clip(p+n*Range(-.05f,.05f),n,Range(.17f,.25f),random);
            }
            leaves.Attach(row,"Beech leaves",beech);
        }

        // The last of that row is a wall of sandbags, from which somebody defended the generator.
        {
            Vector3 a=new(-27.15f,0,-52.3f),b=new(-28.3f,0,-50),middle=(a+b)*.5f;
            var turn=Quaternion.LookRotation(Vector3.Cross(up,(b-a).normalized));
            var burlap=new Material(Resources.Load<Shader>("OplooBurlap")){name="Mill sandbags"};
            burlap.SetFloat("_Wet",.3f);
            burlap.SetTexture("_Clouds",LookClouds());
            AddSandbagPile(green,middle,turn.eulerAngles.y,new[]{4,4,4,3,2},burlap,new[]{BagGeometry(0),BagGeometry(1),BagGeometry(2)},new System.Random(1807));
            // It stands there in every mode, because the collision does too.
            survivalCover.RemoveAt(survivalCover.Count-1);
            var wall=Group(green,"Mill sandbags",middle);
            wall.localRotation=turn;
            var box=wall.gameObject.AddComponent<BoxCollider>();
            box.center=up*.49f;
            box.size=new((b-a).magnitude,.98f,.5f);
            // Nobody gets on top, out of reach of the dead.
            PlayerBlock(wall,up*1.99f,new((b-a).magnitude,2,.5f));
        }
        var yellow=new HouseVerge.Batch();
        var ivory=new HouseVerge.Batch();
        var blades=new HouseVerge.Batch();
        // The rides, stalls and the path to the door keep their ground.
        var clear=new[]{new Vector3(-33.7f,3.4f,-51.6f),new Vector3(-42.35f,2.4f,-66.8f),new Vector3(-45.6f,2.4f,-49.9f),
            new Vector3(-48.8f,2.4f,-51.15f),new Vector3(-51,3.4f,-63),new Vector3(-50,4.6f,-69.6f)};
        void Daffodil(Vector3 p)
        {
            foreach(var c in clear)
                if((p.x-c.x)*(p.x-c.x)+(p.z-c.z)*(p.z-c.z)<c.y*c.y) return;
            float height=Range(.26f,.38f),turn=Range(0,6.28f);
            for(int j=0;j<2;j++)
                blades.Card(p+up*height*.48f,Around(turn+j*1.57f)*.13f,up*height*.5f,up);
            var heads=random.Next(4)==0?ivory:yellow;
            for(int j=0;j<2;j++)
                heads.Card(p+up*height,Around(turn+j*1.57f)*.085f,(up+Around(turn)*.3f)*.08f,(up*.6f+Around(turn)).normalized);
        }
        // Two drifts on the green, then loose bands along the outside of the circular path.
        for(int i=0;i<520;i++)
        {
            float angle=(i%2==0?1:-1)*Range(.40f,1.28f);
            Daffodil(KorenbloemCentre+Around(angle)*(10.25f+.75f*Range(-1,1)*Range(.4f,1)));
        }
        for(int i=0;i<260;i++) Daffodil(KorenbloemCentre+Around(Range(2.75f,3.35f))*Range(14.2f,15.5f));
        for(int i=0;i<240;i++) Daffodil(new(Range(-27,-18),0,-45.2f+Range(-.45f,.45f)));
        yellow.Attach(green,"Daffodils",Surface("OplooFlowersAmber"));
        ivory.Attach(green,"White daffodils",Surface("OplooFlowersIvory"));
        blades.Attach(green,"Daffodil leaves",Surface("OplooFoliageGrass"));

        // The weathered steel tree beside the path, with its split crown.
        var steel=new HouseVerge.Batch();
        var trunk=new Vector3(0,2.35f,0);
        steel.Branch(Vector3.zero,trunk,.25f,.19f,8);
        foreach(var (elbow,tip,twig) in new[]{
            (new Vector3(-.3f,3.05f,.05f),new Vector3(-.42f,4.05f,.1f),new Vector3(-.12f,3.75f,0)),
            (new Vector3(.27f,3.15f,-.04f),new Vector3(.68f,4.0f,-.1f),new Vector3(.2f,4.12f,.05f))})
        {
            steel.Branch(trunk-up*.12f,elbow,.17f,.1f,7);
            steel.Branch(elbow-up*.05f,tip,.1f,.02f,6);
            steel.Branch(elbow-up*.05f,twig,.08f,.02f,6);
        }
        var sculpture=Group(green,"Steel tree",new(-28.7f,0,-45.2f));
        steel.Attach(sculpture,"Weathering steel",Tint(Surface("MillRed"),new Color(.36f,.17f,.10f)));
        var post=sculpture.gameObject.AddComponent<BoxCollider>();
        post.center=up*1.2f;
        post.size=new(.5f,2.4f,.5f);
    }
}
