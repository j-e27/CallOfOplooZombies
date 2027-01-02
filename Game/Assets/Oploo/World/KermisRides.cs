using UnityEngine;
using System;
using Hue=FairKit.Hue;
using Coat=FairKit.Coat;

// The rides of the kermis: bumper cars, the Cycloon, the children's carousel and the trampoline.
public sealed partial class WatchView
{
    // One tilted band around all four sides of a canopy, from the lower to the upper rectangle.
    void CanopyBand(Rect art,float x0,float z0,float y0,float x1,float z1,float y1)
    {
        var side=new Rect(art.x,art.y,art.width*Mathf.Round(z0/x0*6)/6,art.height);
        foreach(int s in new[]{-1,1})
        {
            // As seen from the front (s=-1) or the back, then from the left or the right.
            fair.Print(art,V(s*x0,y0,s*z0),V(-s*x0,y0,s*z0),V(-s*x1,y1,s*z1),V(s*x1,y1,s*z1),Coat.Backlit,12);
            fair.Print(side,V(s*x0,y0,-s*z0),V(s*x0,y0,s*z0),V(s*x1,y1,s*z1),V(s*x1,y1,-s*z1),Coat.Backlit,8);
        }
    }

    void BuildBumperCars()
    {
        Attraction("Autoscooter",-50,-69.6f,200);
        const float w=3.04f,d=1.9f,top=.26f;
        FairBlock(0,1.6f,1.855f,2*w,3.2f,.08f);
        KeepOff(0,3.2f,0,6.7f,4.4f);
        // The gaps between the parked cars can only be reached by climbing over them.
        KeepOff(0,0,.23f,5.62f,3.2f,3.2f);

        // Raised steel floor with a tread plate walkway around it, on jacks.
        fair.Box(Hue.Dark,V(0,.13f,0),V(2*w,.2f,2*d));
        fair.Box(Hue.Night,V(0,.25f,.16f),V(2*w-.62f,.03f,2*d-.36f));
        for(int i=-3;i<=3;i++) fair.Box(Hue.Grey,V(i*.76f,.2655f,.16f),V(.012f,.002f,2*d-.4f));
        fair.Tiles(FairKit.Tread,V(-w,top+.008f,-d),V(2*w,0,0),V(0,0,.32f),.32f);
        fair.Tiles(FairKit.Tread,V(-w,.05f,-d-.24f),V(2*w,0,0),V(0,top-.05f,.24f),.32f);
        foreach(int s in new[]{-1,1})
        {
            fair.Tiles(FairKit.Tread,V(s*(w-.155f)-.155f,top+.008f,-d+.32f),V(.31f,0,0),V(0,0,2*d-.32f),.31f);
            fair.Box(Hue.Gold,V(s*(w+.005f),.2f,0),V(.02f,.09f,2*d));
            fair.Box(Hue.BlueLamp,V(s*(w-.31f),.3f,.16f),V(.03f,.05f,2*d-.36f),Coat.LampsA);
            fair.Box(Hue.Black,V(s*(w-.34f),.33f,.16f),V(.05f,.14f,2*d-.36f));
        }
        fair.Box(Hue.Gold,V(0,.235f,-d-.005f),V(2*w,.05f,.02f));
        fair.Box(Hue.Black,V(0,.33f,-1.52f),V(2*w-.62f,.14f,.05f));
        fair.Box(Hue.BlueLamp,V(0,.3f,-1.555f),V(2*w-.62f,.05f,.02f),Coat.LampsA);
        for(int i=-3;i<=3;i++) fair.Rod(Hue.Steel,V(i*.95f,0,-d+.1f),V(i*.95f,.06f,-d+.1f),.05f,.03f);

        // Square posts at the colliders of the corners.
        foreach(int s in new[]{-1,1}) foreach(int k in new[]{-1,1})
        {
            float x=s*2.926f,z=k*1.778f;
            FairBlock(x,1.62f,z,.114f,3.24f,.114f);
            fair.Box(Hue.Silver,V(x,1.6f,z),V(.12f,2.8f,.12f));
            fair.Box(Hue.Steel,V(x,.3f,z),V(.24f,.07f,.24f));
            fair.Box(Hue.Steel,V(x,2.92f,z),V(.22f,.14f,.22f));
            fair.Rod(Hue.Steel,V(x,2.6f,z),V(x-s*.42f,2.96f,z),.03f,-1,6);
        }
        // Painted wall behind the floor.
        fair.Box(Hue.Night,V(0,1.6f,1.855f),V(2*w,2.75f,.08f));
        fair.Print(FairKit.CarsWall,0,1.68f,1.805f,5.7f,1.9f);
        fair.Bulbs(Hue.RedLamp,V(-2.85f,2.68f,1.79f),V(2.85f,2.68f,1.79f),.2f,.06f,Hue.Amber);
        fair.Bulbs(Hue.RedLamp,V(-2.85f,.69f,1.79f),V(2.85f,.69f,1.79f),.2f,.06f,Hue.Amber);

        // The canopy: a band with zigzag frames below, lightning above, and rails of bulbs between.
        const float x0=3.05f,z0=1.93f,y0=2.95f,x1=3.38f,z1=2.26f,y1=3.4f,x2=3.2f,z2=2.08f,y2=3.78f;
        CanopyBand(FairKit.CarsBand,x0,z0,y0,x1,z1,y1);
        CanopyBand(FairKit.CarsCrown,x1,z1,y1+.06f,x2,z2,y2);
        fair.Box(Hue.Dark,V(0,y1+.03f,0),V(2*x1+.02f,.06f,2*z1+.02f));
        fair.Box(Hue.Grey,V(0,y2+.02f,0),V(2*x2,.05f,2*z2));
        // Corrugated sheets, seen from the stairs of the mill. The wind bent one corner up.
        fair.Tiles(FairKit.Shutter,V(-x2+.05f,y2+.052f,-z2+.05f),V(2*x2-1.3f,0,0),V(0,0,2*z2-.1f),.66f);
        fair.Tiles(FairKit.Shutter,V(x2-1.25f,y2+.052f,-z2+.05f),V(1.2f,0,0),V(0,0,2*z2-1.5f),.66f);
        fair.Box(Hue.Steel,V(x2-.66f,y2+.25f,z2-.72f),V(1.28f,.018f,1.42f),Quaternion.Euler(-17,0,5));
        fair.Box(Hue.Dark,V(-.4f,y2+.056f,.3f),V(1.9f,.006f,.9f),Quaternion.Euler(0,12,0));
        fair.Box(Hue.Silver,V(0,y0-.02f,-z0),V(2*x0,.07f,.06f));
        foreach(int s in new[]{-1,1})
        {
            fair.Box(Hue.Silver,V(s*x0,y0-.02f,0),V(.06f,.07f,2*z0));
            fair.Bulbs(Hue.RedLamp,V(-x1,y1+.03f,s*(z1+.03f)),V(x1,y1+.03f,s*(z1+.03f)),.13f,.065f);
            fair.Bulbs(Hue.RedLamp,V(s*(x1+.03f),y1+.03f,-z1),V(s*(x1+.03f),y1+.03f,z1),.13f,.065f);
            fair.Bulbs(Hue.Amber,V(s*(x2+.01f),y2+.05f,-z2),V(s*(x2+.01f),y2+.05f,z2),.15f,.06f);
        }
        fair.Bulbs(Hue.Amber,V(-x2,y2+.05f,-z2),V(x2,y2+.05f,-z2),.15f,.06f);
        // Bulbs on the painted frames. Pixels on the drawing, for each of its six parts.
        Vector3 OnBand(float px,float py)
        {
            float u=px/1536,v=1-py/176;
            return Vector3.Lerp(Vector3.Lerp(V(-x0,y0,-z0),V(x0,y0,-z0),u),Vector3.Lerp(V(-x1,y1,-z1),V(x1,y1,-z1),u),v)+V(0,-.018f,-.022f);
        }
        for(int i=0;i<6;i++)
        {
            void Frame(Hue hue,float gap,params Vector2[] p)
            {
                for(int j=0;j<p.Length;j++)
                {
                    var a=p[j];var b=p[(j+1)%p.Length];
                    fair.Bulbs(hue,OnBand(i*256+a.x,a.y),OnBand(i*256+b.x,b.y),gap,.05f);
                }
            }
            Frame(Hue.Yellow,.095f,new(16,18),new(150,18),new(236,158),new(102,158));
            Frame(Hue.Amber,.115f,new(62,42),new(138,42),new(190,134),new(114,134));
        }
        // Name board on the roof, cut out like a wing.
        float Wing(float u)=>.52f+.46f*Mathf.Pow(Mathf.Clamp01(Mathf.Sin(Mathf.PI*u)),.6f)+(Mathf.Abs(u-.5f)<.06f?.02f:0);
        Vector3 OnWing(float u,float v)=>V(-2.1f+4.2f*u,y2+.02f+.98f*v,-1.93f+.1f*v);
        fair.Board(FairKit.CarsSign,36,Wing,OnWing,Coat.Backlit,Hue.Grey);
        fair.Outline(Hue.RedLamp,u=>OnWing(u,Wing(u))+V(0,.025f,0),.1f,.06f);
        foreach(int s in new[]{-1,1}) fair.Rod(Hue.Steel,V(s*1.5f,y2+.7f,-1.82f),V(s*1.5f,y2,-.9f),.025f,-1,6);

        // Ceiling with the live net, trusses and rows of lights.
        fair.Box(Hue.Purple,V(0,3.06f,0),V(2*x0-.02f,.03f,2*z0-.02f),Coat.Backlit);
        for(int i=-8;i<=8;i++) fair.Box(Hue.Black,V(i*.35f,3.035f,0),V(.012f,.012f,2*z0-.1f));
        for(int i=-5;i<=5;i++) fair.Box(Hue.Black,V(0,3.035f,i*.35f),V(2*x0-.1f,.012f,.012f));
        for(int i=-1;i<=1;i++)
        {
            float z=i*1.15f;
            foreach(float y in new[]{2.86f,3.02f}) fair.Rod(Hue.Silver,V(-x0+.05f,y,z),V(x0-.05f,y,z),.018f,-1,5);
            for(int j=0;j<20;j++)
                fair.Rod(Hue.Steel,V(-3+j*.3f,j%2==0?2.86f:3.02f,z),V(-2.7f+j*.3f,j%2==0?3.02f:2.86f,z),.01f,-1,4,Coat.Painted,false);
            fair.Bulbs(i==0?Hue.VioletLamp:Hue.Amber,V(-x0+.1f,2.83f,z),V(x0-.1f,2.83f,z),.22f,.06f,i==0?Hue.BlueLamp:Hue.RedLamp);
        }

        var paints=new[]{(Hue.Yellow,Hue.Red),(Hue.Red,Hue.White),(Hue.Blue,Hue.Yellow),(Hue.Orange,Hue.Purple),(Hue.Green,Hue.White)};
        var yaws=new[]{24f,-14,8,-31,17};
        for(int i=0;i<5;i++)
        {
            float x=(i-2)*1.094f,z=i%2==0?.737f:-.707f;
            FairBlock(x,.58f,z,.927f,1.16f,1.3f);
            fair.Place(V(x,.265f,z),yaws[i]);
            BumperCar(paints[i].Item1,paints[i].Item2,i%2==0?Hue.BlueLamp:Hue.RedLamp);
            // The pole up to the net.
            fair.Rod(Hue.Steel,V(.16f,.5f,.55f),V(.16f,2.7f,.55f),.014f,-1,6);
            fair.Rod(Hue.Gold,V(.16f,2.7f,.55f),V(.16f,2.765f,.46f),.02f,-1,5);
        }
        fair.Place();
        BumperRoot();
        FairLamp("Autoscooter lamp",V(0,2.6f,-.5f),new Color(.72f,.5f,1),6.5f,3.4f);
    }

    // It came up through the steel floor, between the cars, and out through the canopy.
    void BumperRoot()
    {
        var wood=new RootMesh();
        void Grow(float thick,float thin,float seed,params Vector3[] nodes)=>
            wood.Sweep(Ruins.Curve(new System.Collections.Generic.List<Vector3>(nodes),.16f),t=>Mathf.Lerp(thick,thin,t),seed,11);
        Grow(.25f,.015f,2.2f,V(.5f,-.4f,.3f),V(.52f,.3f,.14f),V(.66f,1.05f,-.1f),V(.95f,1.9f,.1f),V(1.15f,2.7f,.5f),V(1.35f,3.5f,.55f),V(1.75f,4.35f,.2f),
            V(2.35f,4.42f,-.75f),V(2.8f,4.05f,-1.75f),V(3.05f,3.4f,-2.45f),V(3.02f,2.75f,-2.5f));
        Grow(.12f,.02f,4.8f,V(.7f,1.2f,-.08f),V(.1f,1.75f,.2f),V(-.7f,2.2f,.15f),V(-1.4f,2.62f,-.3f),V(-1.9f,2.78f,-1.1f),V(-2.3f,2.55f,-1.75f));
        Grow(.10f,.015f,7.4f,V(1.5f,4,.4f),V(.6f,4.15f,.8f),V(-.5f,3.98f,.5f),V(-1.5f,4.05f,-.2f),V(-2.4f,3.95f,-.1f));
        wood.Attach(fair.Root,"Bumper car root",new Material(VillageSurface("Bark")){name="Fair root",color=new(.62f,.54f,.46f)});
        // Plates of the floor and the roof that it pushed aside.
        for(int i=0;i<7;i++)
        {
            float a=i*Mathf.PI*2/7+.3f;
            var way=V(Mathf.Cos(a),0,Mathf.Sin(a));
            fair.Box(Hue.Night,V(.52f,.33f,.22f)+way*.33f,V(.24f,.02f,.3f),Quaternion.LookRotation(way)*Quaternion.Euler(-38-6*(i%3),0,i%2*8));
            fair.Box(i%2==0?Hue.Grey:Hue.Dark,V(1.5f,3.9f,.45f)+way*.3f,V(.2f,.02f,.34f),Quaternion.LookRotation(way)*Quaternion.Euler(-52+7*(i%3),0,-6));
        }
    }

    // A moulded car with a rubber ring, on its own spot. The nose looks to the front.
    void BumperCar(Hue paint,Hue second,Hue strip)
    {
        fair.Hull(Hue.Black,20,Coat.Painted,(.05f,.4f,.62f,0),(.07f,.47f,.7f,0),(.13f,.5f,.735f,0),(.2f,.5f,.735f,0),(.25f,.46f,.69f,0));
        fair.Hull(paint,20,Coat.Painted,(.22f,.45f,.67f,0),(.3f,.465f,.685f,0),(.42f,.45f,.66f,.01f),(.52f,.41f,.6f,.03f),(.555f,.36f,.54f,.05f));
        fair.Hull(second,20,Coat.Painted,(.285f,.47f,.69f,0),(.3f,.474f,.695f,0),(.315f,.47f,.69f,0));
        fair.Hull(strip,20,Coat.LampsB,(.25f,.464f,.69f,0),(.262f,.474f,.7f,0),(.274f,.464f,.69f,0));
        // Bonnet with a scoop and a stripe.
        fair.Ball(paint,V(0,.47f,-.34f),V(.33f,.17f,.32f),Coat.Painted,14,8);
        fair.Ball(second,V(0,.478f,-.34f),V(.1f,.18f,.33f),Coat.Painted,10,8);
        fair.Ball(Hue.Dark,V(0,.62f,-.2f),V(.12f,.04f,.1f),Coat.Painted,10,5);
        // Open cockpit.
        fair.Hull(Hue.Black,18,Coat.Painted,(.5f,.3f,.33f,.17f),(.562f,.32f,.35f,.17f),(.563f,.02f,.02f,.17f));
        fair.Hull(second,18,Coat.Painted,(.54f,.34f,.375f,.17f),(.575f,.35f,.385f,.17f),(.585f,.325f,.355f,.17f),(.555f,.31f,.34f,.17f));
        // Seat back in a painted shell, with side wings.
        fair.Ball(paint,V(0,.66f,.5f),V(.36f,.31f,.13f),Quaternion.Euler(-12,0,0),Coat.Painted,14,8);
        fair.Ball(Hue.Black,V(0,.67f,.45f),V(.3f,.27f,.12f),Quaternion.Euler(-12,0,0),Coat.Painted,14,8);
        fair.Box(Hue.Dark,V(0,.58f,.27f),V(.52f,.09f,.34f));
        foreach(int s in new[]{-1,1})
        {
            fair.Ball(paint,V(s*.37f,.53f,.3f),V(.09f,.11f,.3f),Coat.Painted,10,6);
            fair.Ball(Hue.Silver,V(s*.23f,.46f,-.58f),V(.085f,.065f,.06f),Coat.Painted,10,6);
            fair.Ball(Hue.WhiteLamp,V(s*.23f,.46f,-.605f),V(.065f,.05f,.05f),Coat.LampsA,10,6);
            fair.Ball(Hue.RedLamp,V(s*.27f,.43f,.655f),V(.07f,.035f,.03f),Coat.LampsB,8,5);
        }
        fair.Rod(Hue.Steel,V(0,.52f,-.12f),V(0,.71f,.05f),.018f,-1,6);
        fair.Hoop(Hue.Black,V(0,.72f,.055f),V(0,.75f,.66f),.125f,.017f);
        fair.Rod(second,V(0,.7f,.045f),V(0,.73f,.065f),.045f,-1,8);
    }

    // The Cycloon: a ring of cars under a beach front with rolling waves. Its public side is south.
    void BuildCycloon()
    {
        var home=Attraction("Snelheidsmolen",-33.7f,-51.6f,0);
        FairBlock(0,.66f,0,4.24f,1.32f,4.24f);
        KeepOff(0,1.32f,0,4.24f,4.24f);
        const float rim=2.25f;
        // Point on a circle, counted from the public side.
        Vector3 Round(float degrees,float radius,float y)
            =>V(Mathf.Sin(degrees*Mathf.Deg2Rad)*radius,y,-Mathf.Cos(degrees*Mathf.Deg2Rad)*radius);
        fair.Lathe(Hue.Dark,Vector3.zero,40,Coat.Painted,new(2.12f,0),new(2.12f,.36f));
        fair.Lathe(Hue.Grey,Vector3.zero,40,Coat.Painted,new(1.2f,.46f),new(rim,.46f),new(rim,.4f),new(2.1f,.38f));
        fair.Lathe(Hue.Gold,Vector3.zero,40,Coat.Painted,new(rim+.005f,.385f),new(rim+.025f,.42f),new(rim+.005f,.455f));
        // Framed grey panels around the foot, and a stair on the public side.
        for(int i=0;i<20;i++)
        {
            float a=i*18;
            fair.Place(Round(a,2.15f,.2f),-a);
            fair.Box(Hue.Silver,Vector3.zero,V(.62f,.3f,.03f));
            fair.Box(Hue.Grey,V(0,0,-.018f),V(.54f,.22f,.012f));
        }
        for(int i=0;i<3;i++)
        {
            fair.Place(Round(-24,2.38f-i*.1f,0),24);
            fair.Tiles(FairKit.Tread,V(-.45f,.12f+i*.11f,-.06f),V(.9f,0,0),V(0,0,.13f),.13f);
            fair.Box(Hue.Dark,V(0,.09f+i*.11f,0),V(.9f,.05f,.11f));
        }
        fair.Place();

        // Painted beach behind the cars. It stops shots like the solid thing it looks like.
        Vector3 Behind(float u,float v)=>Round(180-68+136*u,2.08f,.5f+2.2f*v);
        // Seen from the public side, so left and right swap places on the far wall.
        var shore=new Rect(FairKit.Beach.x,FairKit.Beach.y,530,FairKit.Beach.height);
        fair.Board(shore,12,null,(u,v)=>Behind(1-u*.5f,v),Coat.Backlit,Hue.Night);
        fair.Board(shore,12,null,(u,v)=>Behind(.5f-u*.5f,v),Coat.Backlit,Hue.Night);
        for(int i=0;i<5;i++)
        {
            float a=180+(i-2)*27.2f;
            var wall=Group(home,"Painted wall",Round(a,2.08f,2));
            wall.localRotation=Quaternion.Euler(0,-a,0);
            wall.gameObject.AddComponent<BoxCollider>().size=new(1,1.4f,.06f);
        }
        // Yellow posts carry the ring with palms and gold garlands.
        for(int i=0;i<8;i++)
        {
            var foot=Round(22.5f+i*45,2.17f,.45f);
            fair.Rod(Hue.Yellow,foot,foot+V(0,2.3f,0),.04f,-1,10);
            fair.Ball(Hue.Gold,foot+V(0,.06f,0),V(.075f,.06f,.075f));
        }
        for(int i=0;i<2;i++)
        {
            float start=180*i;
            fair.Board(FairKit.Palms,28,null,(u,v)=>Round(-90+start+180*u,2.27f+.05f*v,2.66f+.44f*v));
        }
        fair.Lathe(Hue.Gold,Vector3.zero,48,Coat.Painted,new(2.24f,2.6f),new(2.31f,2.63f),new(2.29f,2.67f));
        fair.Lathe(Hue.Gold,Vector3.zero,48,Coat.Painted,new(2.3f,3.08f),new(2.36f,3.11f),new(2.3f,3.14f));
        for(int i=0;i<72;i++) fair.Bulb(i%3==0?Hue.RedLamp:Hue.Amber,Round(i*5,2.33f,2.62f),.06f,i%2==0);
        // Scallops hang between the posts.
        for(int i=0;i<24;i++)
        {
            Vector3 Hang(float t)=>Round(i*15+15*t,2.29f,2.6f-.16f*Mathf.Sin(t*Mathf.PI));
            for(int j=0;j<5;j++) fair.Rod(Hue.Yellow,Hang(j*.2f),Hang((j+1)*.2f),.018f,-1,5,Coat.Backlit,false);
        }
        // The name in the waves above it, on the public half.
        float Crest(float u)
        {
            float middle=Mathf.Clamp01(1-Mathf.Abs(u-.5f)/.235f);
            return middle>0?.72f+.27f*Mathf.Pow(middle,.4f):.52f+.3f*Mathf.Abs(Mathf.Sin((u<.5f?u:1-u)/.265f*Mathf.PI));
        }
        Vector3 OnCrest(float u,float v)=>Round(-78+156*u,2.3f-.08f*v,3.12f+1.1f*v);
        fair.Board(FairKit.Beach,48,Crest,OnCrest,Coat.Backlit,Hue.Blue);
        fair.Outline(Hue.WhiteLamp,u=>OnCrest(u,Crest(u))+V(0,.025f,0),.12f,.055f);
        // Striped roof, open around the middle.
        for(int i=0;i<24;i++)
        {
            float a=i*15,b=a+15;
            fair.Cloth(i%2==0?Hue.Sky:Hue.White,Round(a,2.28f,3.12f),Round(b,2.28f,3.12f),Round(b,.3f,3.5f),Round(a,.3f,3.5f));
        }
        // The middle: a drum with mirrors under a crown of palm leaves.
        fair.Lathe(Hue.Purple,Vector3.zero,16,Coat.Painted,new(.62f,.45f),new(.66f,.6f),new(.5f,1.5f),new(.42f,2.5f),new(.5f,3.3f));
        for(int i=0;i<8;i++)
        {
            fair.Place(V(0,0,0),i*45);
            fair.Print(FairKit.Wheel,V(-.19f,.78f,-.655f),V(.19f,.78f,-.655f),V(.17f,1.16f,-.6f),V(-.17f,1.16f,-.6f));
            fair.Bulbs(i%2==0?Hue.VioletLamp:Hue.BlueLamp,V(0,1.3f,-.56f),V(0,3,-.49f),.17f,.06f);
        }
        fair.Place();

        // The turning part: ten cars nose to tail on their arms. It turns clockwise.
        whirl=fair.Root=Group(home,"Rotor",Vector3.zero);
        fair.Lathe(Hue.Gold,Vector3.zero,32,Coat.Painted,new(.7f,.5f),new(.95f,.52f),new(.95f,.6f),new(.7f,.62f));
        var coats=new[]{Hue.Purple,Hue.Teal,Hue.Pink,Hue.Orange,Hue.Blue};
        for(int i=0;i<10;i++)
        {
            float a=i*36;
            // Clockwise from above, the nose points to a lower angle.
            fair.Place(Round(a,1.6f,.5f),90-a);
            // One seat has broken off its arm and hangs by a corner.
            if(i==3) fair.Place(Round(a,1.72f,.64f),Quaternion.Euler(7,82-a,27));
            var paint=coats[i%5];
            fair.Hull(Hue.Black,16,Coat.Painted,(.02f,.24f,.36f,0),(.1f,.26f,.39f,0));
            fair.Hull(paint,18,Coat.Worn,(.09f,.29f,.42f,0),(.2f,.35f,.47f,0),(.34f,.36f,.47f,.01f),(.42f,.33f,.43f,.02f));
            fair.Hull(Hue.Yellow,18,Coat.Worn,(.25f,.362f,.478f,0),(.27f,.368f,.484f,0),(.29f,.362f,.478f,0));
            fair.Ball(paint,V(0,.36f,-.28f),V(.29f,.17f,.2f),Coat.Worn,12,7);
            fair.Hull(Hue.Black,14,Coat.Worn,(.4f,.25f,.24f,.1f),(.432f,.26f,.25f,.1f),(.433f,.02f,.02f,.1f));
            fair.Ball(paint,V(0,.56f,.33f),V(.32f,.27f,.09f),Quaternion.Euler(-10,0,0),Coat.Worn,12,7);
            fair.Ball(Hue.Black,V(0,.55f,.29f),V(.26f,.22f,.09f),Quaternion.Euler(-10,0,0),Coat.Worn,12,7);
            fair.Rod(Hue.Silver,V(-.3f,.5f,-.05f),V(.3f,.5f,-.05f),.02f,-1,6);
            foreach(int s in new[]{-1,1})
            {
                fair.Rod(Hue.Silver,V(s*.3f,.5f,-.05f),V(s*.32f,.38f,.12f),.018f,-1,6);
                fair.Bulb(Hue.WhiteLamp,V(s*.17f,.36f,-.47f),.08f,i%2==0);
            }
            fair.Place(V(0,0,0),-a);
            fair.Rod(Hue.Silver,V(0,.56f,-.8f),V(0,.56f,-1.45f),.035f,-1,6);
        }
        fair.Root=home;
        fair.Place();
        FairLamp("Cycloon lamp",V(0,2.4f,-2.6f),new Color(1,.72f,.5f),7,3);
    }

    void BuildCarousel()
    {
        var home=Attraction("Kindermolen",-51,-63,0);
        FairBlock(0,.66f,0,4.24f,1.32f,4.24f);
        KeepOff(0,1.32f,0,4.24f,4.24f);
        Vector3 Round(float degrees,float radius,float y)
            =>V(Mathf.Sin(degrees*Mathf.Deg2Rad)*radius,y,-Mathf.Cos(degrees*Mathf.Deg2Rad)*radius);
        fair.Lathe(Hue.Maroon,Vector3.zero,36,Coat.Painted,new(2.1f,0),new(2.16f,.05f),new(2.16f,.34f),new(2.1f,.37f));
        fair.Lathe(Hue.Gold,Vector3.zero,36,Coat.Painted,new(2.17f,.27f),new(2.19f,.3f),new(2.17f,.33f));
        for(int i=0;i<24;i++) fair.Bulb(Hue.Amber,Round(i*15,2.18f,.17f),.06f,i%2==0);
        carousel=fair.Root=Group(home,"Rotor",Vector3.zero);
        fair.Lathe(Hue.Plank,Vector3.zero,36,Coat.Painted,new(.4f,.45f),new(2.25f,.45f),new(2.27f,.41f),new(2.2f,.38f));
        fair.Lathe(Hue.Gold,Vector3.zero,36,Coat.Painted,new(2.262f,.4f),new(2.29f,.425f),new(2.262f,.45f));

        // Drum in the middle with mirrors in gold frames.
        fair.Lathe(Hue.Cream,Vector3.zero,12,Coat.Painted,new(.62f,.45f),new(.62f,.55f),new(.52f,.62f),new(.52f,2.35f),new(.7f,2.55f));
        for(int i=0;i<6;i++)
        {
            fair.Place(Vector3.zero,i*60);
            fair.Box(Hue.Gold,V(0,1.48f,-.51f),V(.42f,1.3f,.04f));
            fair.Box(Hue.Sky,V(0,1.48f,-.535f),V(.34f,1.2f,.02f),Coat.Backlit);
            fair.Bulbs(Hue.WhiteLamp,V(0,.9f,-.55f),V(0,2.1f,-.55f),.2f,.045f);
        }
        // Twelve painted boards, a scalloped edge and a striped roof with a flag.
        const float rim=2.27f;
        for(int i=0;i<12;i++)
        {
            float a=i*30;
            fair.Board(FairKit.Rounding,1,null,(u,v)=>Round(a-15+30*u,rim+.06f*v,2.46f+.42f*v),Coat.Backlit,Hue.Maroon);
            Vector3 left=Round(a-15,rim,2.46f),right=Round(a+15,rim,2.46f);
            for(int j=0;j<4;j++)
            {
                Vector3 p=Vector3.Lerp(left,right,j*.25f),q=Vector3.Lerp(left,right,(j+1)*.25f);
                fair.Cloth(j%2==0?Hue.Red:Hue.Cream,Vector3.Lerp(p,q,.25f)+V(0,-.13f,0),Vector3.Lerp(p,q,.75f)+V(0,-.13f,0),q,p,Coat.Backlit);
            }
            fair.Bulbs(Hue.Amber,Round(a-15,rim+.08f,2.9f),Round(a+15,rim+.08f,2.9f),.15f,.06f,Hue.RedLamp);
            fair.Rod(Hue.Gold,Round(a-15,rim+.02f,2.84f),Round(a-15,rim+.04f,2.9f),.022f,.014f,8);
            fair.Ball(Hue.Gold,Round(a-15,rim+.05f,2.94f),V(.035f,.055f,.035f));
            for(int j=0;j<2;j++)
            {
                float from=a-15+15*j,to=from+15;
                Vector3 Slope(float angle,float t)=>Round(angle,Mathf.Lerp(rim+.04f,.1f,t),2.88f+1.12f*Mathf.Pow(t,1.35f));
                for(int k=0;k<5;k++)
                    fair.Cloth((2*i+j)%2==0?Hue.Red:Hue.Cream,Slope(from,k*.2f),Slope(to,k*.2f),Slope(to,(k+1)*.2f),Slope(from,(k+1)*.2f));
            }
            fair.Rod(Hue.Gold,Round(a,rim-.11f,2.5f),Round(a,.6f,2.52f),.018f,-1,5);
        }
        fair.Lathe(Hue.Gold,V(0,3.95f,0),10,Coat.Painted,new(.12f,0),new(.14f,.08f),new(.04f,.16f),new(.07f,.24f),new(.012f,.34f),new(.01f,.7f));
        fair.Cloth(Hue.Red,V(0,4.42f,0),V(.42f,4.5f,.03f),V(.42f,4.54f,.03f),V(0,4.64f,0));

        // Horses and little cars take turns. The roundabout runs counterclockwise from above.
        var paints=new[]{Hue.White,Hue.Red,Hue.Brown,Hue.Yellow,Hue.Cream,Hue.Teal,Hue.Dark,Hue.Pink};
        for(int i=0;i<8;i++)
        {
            float a=i*45;
            bool horse=i%2==0;
            var at=Round(a,1.62f,0);
            fair.Place();
            fair.Rod(Hue.Gold,at+V(0,.45f,0),at+V(0,2.52f,0),.024f,-1,8);
            fair.Place(at+V(0,horse?1.08f+.12f*(i/2%2):.45f,0),-90-a);
            if(horse) CarouselHorse(paints[i],i%4==0?Hue.Red:Hue.Blue);
            else CarouselCar(paints[i]);
        }
        fair.Root=home;
        fair.Place();
        // Crowd barriers. Nobody put them up again.
        void Barrier(Vector3 at,Quaternion lie)
        {
            fair.Place(at,lie);
            foreach(int s in new[]{-1,1})
            {
                fair.Rod(Hue.Steel,V(s*1.05f,.06f,0),V(s*1.05f,1.06f,0),.019f);
                fair.Rod(Hue.Steel,V(s*.72f,.03f,-.24f),V(s*.72f,.03f,.24f),.016f,-1,6);
                fair.Rod(Hue.Steel,V(s*.72f,.03f,0),V(s*.72f,.16f,0),.016f,-1,6);
            }
            foreach(float y in new[]{.16f,1.06f}) fair.Rod(Hue.Steel,V(-1.05f,y,0),V(1.05f,y,0),.019f);
            for(int i=-8;i<=8;i++) fair.Rod(Hue.Silver,V(i*.117f,.16f,0),V(i*.117f,1.06f,0),.008f,-1,5,Coat.Painted,false);
            fair.Box(Hue.Maroon,V(0,.64f,-.016f),V(.62f,.26f,.012f));
            fair.Place();
        }
        Barrier(V(-.9f,.06f,-3.55f),Quaternion.Euler(0,14,0)*Quaternion.Euler(89,0,0));
        Barrier(V(1.35f,.07f,-3.9f),Quaternion.Euler(0,-31,0)*Quaternion.Euler(88,0,0));
        Barrier(V(2.5f,.02f,-2.02f),Quaternion.Euler(0,-52,0)*Quaternion.Euler(34,0,0));
        FairLamp("Carousel lamp",V(0,2.3f,-2.75f),new Color(1,.78f,.5f),6.5f,2.8f);
    }

    // A galloping horse around its pole. The nose looks to the front.
    void CarouselHorse(Hue coat,Hue saddle)
    {
        fair.Ball(coat,V(0,0,0),V(.13f,.145f,.31f),Coat.Worn,12,8);
        fair.Ball(coat,V(0,.03f,-.2f),V(.12f,.15f,.13f),Coat.Worn,10,7);
        fair.Rod(coat,V(0,.03f,-.24f),V(0,.34f,-.4f),.11f,.062f,10,Coat.Worn);
        fair.Ball(coat,V(0,.35f,-.45f),V(.062f,.075f,.13f),Quaternion.Euler(-32,0,0),Coat.Worn,10,7);
        fair.Ball(coat,V(0,.29f,-.55f),V(.045f,.045f,.06f),Coat.Worn,8,6);
        for(int i=0;i<5;i++) fair.Ball(Hue.Gold,V(0,.41f-i*.075f,-.34f+i*.04f),V(.028f,.065f,.055f),Coat.Worn,6,5);
        foreach(int s in new[]{-1,1})
        {
            fair.Rod(coat,V(s*.03f,.41f,-.41f),V(s*.036f,.49f,-.4f),.02f,.003f,5,Coat.Worn);
            fair.Ball(Hue.Black,V(s*.053f,.37f,-.48f),V(.012f,.014f,.014f),Coat.Painted,5,4);
            // Bent front legs and stretched hind legs.
            Vector3 knee=V(s*.08f,-.2f,-.4f),hock=V(s*.08f,-.24f,.32f);
            fair.Rod(coat,V(s*.07f,-.04f,-.22f),knee,.05f,.03f,7,Coat.Worn);
            fair.Rod(coat,knee,V(s*.08f,-.36f,-.28f),.028f,.02f,7,Coat.Worn);
            fair.Rod(coat,V(s*.07f,-.02f,.2f),hock,.062f,.032f,7,Coat.Worn);
            fair.Rod(coat,hock,V(s*.08f,-.4f,.44f),.028f,.02f,7,Coat.Worn);
            fair.Rod(Hue.Gold,V(s*.08f,-.36f,-.28f),V(s*.08f,-.41f,-.25f),.024f,.03f,7,Coat.Worn);
            fair.Rod(Hue.Gold,V(s*.08f,-.4f,.44f),V(s*.08f,-.44f,.47f),.024f,.03f,7,Coat.Worn);
            fair.Rod(saddle,V(s*.06f,.36f,-.55f),V(s*.11f,.16f,-.14f),.008f,-1,4,Coat.Worn);
        }
        fair.Ball(saddle,V(0,.06f,.03f),V(.14f,.12f,.16f),Coat.Worn,12,7);
        fair.Ball(Hue.Gold,V(0,.14f,.03f),V(.1f,.05f,.14f),Coat.Worn,10,6);
        fair.Ball(Hue.Gold,V(0,.19f,.14f),V(.09f,.05f,.03f),Coat.Worn,8,5);
        for(int i=0;i<4;i++) fair.Ball(Hue.Gold,V(0,.04f-i*.08f,.32f+.03f*i),V(.035f,.065f,.045f),Coat.Worn,6,5);
    }
    void CarouselCar(Hue paint)
    {
        fair.Hull(paint,18,Coat.Worn,(.1f,.2f,.4f,0),(.16f,.26f,.47f,0),(.32f,.27f,.47f,0),(.4f,.24f,.43f,0));
        fair.Ball(paint,V(0,.38f,-.26f),V(.21f,.11f,.19f),Coat.Worn,12,6);
        fair.Hull(Hue.Black,14,Coat.Worn,(.38f,.19f,.22f,.08f),(.408f,.2f,.23f,.08f),(.409f,.02f,.02f,.08f));
        fair.Ball(paint,V(0,.48f,.3f),V(.22f,.17f,.07f),Coat.Worn,12,6);
        fair.Hull(Hue.White,18,Coat.Worn,(.24f,.274f,.476f,0),(.255f,.278f,.48f,0),(.27f,.274f,.476f,0));
        foreach(int s in new[]{-1,1})
        {
            fair.Ball(Hue.WhiteLamp,V(s*.14f,.32f,-.46f),V(.045f,.045f,.03f),Coat.LampsA,8,5);
            foreach(int k in new[]{-1,1})
            {
                fair.Rod(Hue.Black,V(s*.23f,.13f,k*.28f),V(s*.3f,.13f,k*.28f),.12f,-1,12);
                fair.Disc(Hue.Silver,V(s*.302f,.13f,k*.28f),V(s,0,0),.07f,10);
            }
        }
        fair.Rod(Hue.Steel,V(0,.4f,-.1f),V(0,.5f,-.02f),.01f,-1,5);
        fair.Hoop(Hue.Black,V(0,.5f,-.02f),V(0,.8f,.6f),.075f,.01f,10);
    }

    void BuildTrampoline()
    {
        // Set back so the path around the mill stays wide enough to run with a horde behind.
        Attraction("Trampoline",-41,-49.4f,0);
        FairBlock(0,.66f,0,2.95f,1.32f,2.95f);
        KeepOff(0,1.32f,0,2.95f,2.95f);
        Vector3 Round(float degrees,float radius,float y)
            =>V(Mathf.Sin(degrees*Mathf.Deg2Rad)*radius,y,-Mathf.Cos(degrees*Mathf.Deg2Rad)*radius);
        fair.Lathe(Hue.Black,V(0,.72f,0),32,Coat.Painted,new(.01f,.005f),new(1.16f,.03f));
        fair.Hoop(Hue.Silver,V(0,.72f,0),Vector3.up,1.46f,.035f,32);
        var pads=new[]{Hue.Red,Hue.Yellow,Hue.Blue,Hue.Green};
        for(int i=0;i<8;i++)
        {
            float a=i*45;
            // Padded cover over the springs, legs, posts in foam and the net between them.
            for(int j=0;j<3;j++)
            {
                float from=a+j*15,to=from+15;
                fair.Cloth(pads[i%4],Round(from,1.52f,.78f),Round(to,1.52f,.78f),Round(to,1.17f,.79f),Round(from,1.17f,.79f),Coat.Painted);
                fair.Cloth(pads[i%4],Round(from,1.54f,.66f),Round(to,1.54f,.66f),Round(to,1.52f,.78f),Round(from,1.52f,.78f),Coat.Painted);
            }
            if(i%2==0)
            {
                fair.Rod(Hue.Silver,Round(a,1.48f,.7f),Round(a,1.5f,.03f),.028f,-1,7);
                fair.Rod(Hue.Silver,Round(a+45,1.48f,.7f),Round(a+45,1.5f,.03f),.028f,-1,7);
                fair.Rod(Hue.Silver,Round(a,1.5f,.04f),Round(a+45,1.5f,.04f),.028f,-1,7);
            }
            fair.Rod(pads[(i+1)%4],Round(a,1.5f,.8f),Round(a,1.5f,2.5f),.05f,-1,9);
            fair.Bulb(Hue.Amber,Round(a,1.5f,2.57f),.13f,i%2==0);
            for(int j=1;j<9;j++)
            {
                float t=j/9f;
                fair.Rod(Hue.Black,Vector3.Lerp(Round(a,1.48f,.8f),Round(a+45,1.48f,.8f),t),Vector3.Lerp(Round(a,1.48f,2.42f),Round(a+45,1.48f,2.42f),t),.004f,-1,3,Coat.Painted,false);
                fair.Rod(Hue.Black,Round(a,1.48f,.8f+t*1.62f),Round(a+45,1.48f,.8f+t*1.62f),.004f,-1,3,Coat.Painted,false);
            }
            fair.Rod(Hue.Blue,Round(a,1.49f,2.44f),Round(a+45,1.49f,2.44f),.022f,-1,6);
        }
        // Ladder towards the path.
        foreach(int s in new[]{-1,1}) fair.Rod(Hue.Silver,V(s*.2f,.02f,-1.68f),V(s*.2f,.78f,-1.5f),.02f,-1,6);
        for(int i=0;i<3;i++) fair.Box(Hue.Silver,V(0,.18f+i*.22f,-1.645f+i*.052f),V(.4f,.03f,.08f));
    }
}
