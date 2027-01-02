using System.Collections.Generic;
using UnityEngine;

// The second floor of the starting house and the corner of it that collapsed into the bend of the road.
// Upstairs holds the measurements and everything solid.
public sealed partial class WatchView
{
    // Part of the way from the eave to the ridge along which the roof is gone.
    const float RoofBreak=.62f;
    static float Rubble(int i)=>Mathf.Repeat(Mathf.Sin(i*12.9898f+4.1f)*43758.547f,1);
    // How far the south wall and the front wall still stand at a height.
    static float SideWall(float y)=>y<Upstairs.Stub?9.04f:
        y<4.7f?Mathf.Lerp(9.96f,11.56f,(y-Upstairs.Stub)/.38f):Mathf.Lerp(11.56f,13.21f,Mathf.Pow((y-4.7f)/1.4f,.7f));
    static float FrontWall(float y)=>y<4.5f?Mathf.Lerp(-24.2f,-23.95f,(y-Upstairs.Floor)/1.3f):Mathf.Lerp(-23.95f,-23.1f,(y-4.5f)/1.6f);
    // The last tile of a row: the row at the eave has lost the most.
    static float SideRoof(float t)=>Mathf.Lerp(13.3f,12.05f,t/RoofBreak);
    static float FrontRoof(float t)=>Mathf.Lerp(-23.2f,-25.27f,t/RoofBreak);

    // The two slopes that meet above the corner, laid row by row up to where they broke.
    static void BreakRoof(HouseMesh tiles)
    {
        const int rows=20;
        Vector3 sw=new(EaveWest,EaveTop,EaveSouth),se=new(EaveEast,EaveTop,EaveSouth),nw=new(EaveWest,EaveTop,EaveNorth);
        for(int i=0;i<rows;i++)
        {
            float a=(float)i/rows,b=(i+1f)/rows,jag=.3f*Rubble(i)-.1f;
            Vector3 left=Vector3.Lerp(sw,RidgeSouth,a),right=Vector3.Lerp(se,RidgeSouth,a);
            Vector3 leftTop=Vector3.Lerp(sw,RidgeSouth,b),rightTop=Vector3.Lerp(se,RidgeSouth,b);
            if(b<=RoofBreak) left.x=leftTop.x=SideRoof(a)-jag;
            tiles.Slope(left,right,rightTop,leftTop,sw);
            left=Vector3.Lerp(nw,RidgeNorth,a);right=Vector3.Lerp(sw,RidgeSouth,a);
            leftTop=Vector3.Lerp(nw,RidgeNorth,b);rightTop=Vector3.Lerp(sw,RidgeSouth,b);
            if(b<=RoofBreak) right.z=rightTop.z=FrontRoof(a)+.3f*Rubble(i+40)-.1f;
            tiles.Slope(left,right,rightTop,leftTop,nw);
        }
    }

    void BuildUpstairs(Transform detail)
    {
        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        Vector3 up=Vector3.up,east=Vector3.right,north=Vector3.forward;
        const float floor=Upstairs.Floor,ceiling=Upstairs.Ceiling,west=Upstairs.West,east0=Upstairs.East,south=Upstairs.South,back=Upstairs.North;
        ClearUpstairs();
        var solid=Group(null,"House • second floor",Vector3.zero);
        foreach(var (name,centre,size,turn,layer) in Upstairs.Solids())
        {
            var block=Group(solid,name,centre);
            block.localRotation=turn;
            block.gameObject.layer=layer;
            block.gameObject.AddComponent<BoxCollider>().size=size;
        }
        HouseMesh brick=new(),plaster=new(),boards=new(),soaked=new(),leaf=new(),beams=new(),white=new(),glass=new(),paper=new(),slate=new(),cloth=new(),rug=new(),brass=new();
        void Slab(HouseMesh mesh,float x0,float x1,float y0,float y1,float z0,float z1)
            =>mesh.Box(new((x0+x1)/2,(y0+y1)/2,(z0+z1)/2),new Vector3(x1-x0,y1-y0,z1-z0));
        void Beam(HouseMesh mesh,Vector3 a,Vector3 b,float width,float depth)
        {
            var along=b-a;
            var side=Vector3.Cross(along.normalized,Mathf.Abs(along.normalized.y)>.9f?north:up).normalized;
            mesh.Box((a+b)/2,along,Vector3.Cross(side,along.normalized)*depth,side*width);
        }

        // ---------- Outer walls, one course of bricks at a time ----------
        const float course=.0675f;
        const float outer=-27.66f,garden=Upstairs.OuterEast,front=Upstairs.OuterWest;
        // The two windows of the living room are left open, see KitchenBreach.
        Slab(brick,9.04f,9.25f,0,3.12f,outer,-27.56f);
        Slab(brick,19.25f,garden+.06f,0,3.12f,outer,-27.56f);
        int count=Mathf.RoundToInt((6.1f-3.12f)/course);
        for(int i=0;i<count;i++)
        {
            float y=3.12f+i*course,top=y+course;
            float tooth=(i%2==0?.11f:0)+.12f*Rubble(i+7);
            bool stub=y<Upstairs.Stub;
            float start=SideWall(y)+(stub?0:tooth);
            Slab(brick,start,garden+.06f,y,top,outer,south-.02f);
            // Bare bricks along the top of what is left.
            if(stub && i>15) Slab(brick,start,11.6f+.5f*Rubble(i),y,top,south-.02f,south+.02f*Rubble(i));
            Slab(brick,front,west-.02f,y,top,y<floor-.03f?south-.02f:FrontWall(y)+tooth,-14.94f);
            // The plaster let go a little further than the bricks behind it.
            if(y<floor-.03f) continue;
            float gap=.12f+.22f*Rubble(i/3+90);
            Slab(plaster,Mathf.Max(start,10.16f)+gap,east0,y,top,south-.02f,south);
            Slab(plaster,west-.02f,west,y,top,FrontWall(y)+tooth+gap,back);
        }
        Slab(brick,east0+.02f,garden-.03f,3.12f,6.1f,south-.02f,back);
        brick.Face(new(9.27f,3.12f,-14.96f),new(18.8f,3.12f,-14.96f),new(18.8f,6.06f,-14.96f),new(9.27f,6.06f,-14.96f),north);
        Slab(plaster,west,east0,floor,ceiling,back,back+.02f);
        Slab(plaster,east0,east0+.02f,floor,ceiling,south,back);

        // ---------- Floor and the ceiling of the living room ----------
        // Boards run from the garden to the street. Near the hole their ends are splintered.
        int plank=0;
        for(float z=south;z<back-.02f;z+=.2037f,plank++)
        {
            float next=Mathf.Min(z+.2f,back);
            float start=z<FrontWall(floor)?front+.42f-.5f*Rubble(plank+200):west;
            float lift=.004f*Rubble(plank);
            if(next<=Upstairs.WellSouth+.05f)
            {
                // Rain came in through the hole for days.
                float dry=z<-22.9f?Mathf.Max(start,Mathf.Lerp(14.2f,west,(z-south)/4.4f)+.8f*(Rubble(plank+240)-.3f)):start;
                if(dry>start) Slab(soaked,start,dry,floor-.03f,floor+lift,z,next);
                Slab(boards,dry,east0,floor-.03f,floor+lift,z,next);
            }
            else
            {
                Slab(boards,start,Upstairs.WellWest,floor-.03f,floor+lift,z,next);
                Slab(boards,Upstairs.WellEast,east0,floor-.03f,floor+lift,z,next);
            }
        }
        // Joists between the boards and the plaster below, bare where the wall fell away.
        for(float z=south+.25f;z<Upstairs.WellSouth;z+=.6f)
            Slab(beams,z<FrontWall(floor)?front+.1f-.25f*Rubble((int)(z*-5)):9.36f,z<FrontWall(floor)?9.86f:9.56f,3.04f,floor-.03f,z-.04f,z+.04f);
        const float wellSouth=Upstairs.WellSouth,wellWest=Upstairs.WellWest,wellEast=Upstairs.WellEast;
        Slab(plaster,9.25f,19.2f,3.02f,3.06f,-27.5f,wellSouth);
        Slab(plaster,9.25f,wellWest,3.02f,3.06f,wellSouth,-14.94f);
        Slab(plaster,wellEast,19.2f,3.02f,3.06f,wellSouth,-14.94f);
        // White boards line the opening.
        Slab(white,wellWest-.03f,wellEast+.03f,3,floor+.02f,wellSouth-.03f,wellSouth);
        Slab(white,wellWest-.03f,wellWest,3,floor+.02f,wellSouth,back);
        Slab(white,wellEast,wellEast+.03f,3,floor-.02f,wellSouth,back);

        // ---------- Ceiling, attic and the broken roof ----------
        for(int i=0;i<61;i++)
        {
            float z0=south+i*.2f,z1=Mathf.Min(z0+.2f,back);
            float start=z0<-23.4f?Mathf.Lerp(13.16f,west,(z0-south)/3.9f)+.35f*Rubble(i+300):west;
            // Behind the hole the plaster came down and only the laths are left.
            float whole=z0<-21.4f?Mathf.Max(start,Mathf.Lerp(15.1f,west,(z0-south)/5.9f)+.5f*(Rubble(i/2+360)-.4f)):start;
            Slab(plaster,whole,east0,ceiling,ceiling+.03f,z0,z1);
            if(whole>start) foreach(float lath in new[]{.02f,.12f}) Slab(beams,start,whole+.04f,ceiling+.01f,ceiling+.022f,z0+lath,z0+lath+.045f);
            // Laths stick out past the plaster.
            if(z0<-23.4f) Slab(beams,start-.1f-.4f*Rubble(i+340),start+.3f,ceiling+.035f,ceiling+.05f,z0+.06f,z0+.11f);
        }
        for(float x=9.8f;x<19;x+=.62f)
        {
            float z=x>13.06f?south:Mathf.Lerp(south,-23.4f,(13.16f-x)/3.75f);
            Slab(beams,x-.035f,x+.035f,ceiling+.05f,ceiling+.2f,z-.25f*Rubble((int)(x*9)),back);
        }
        // Rafters under the tiles. Those above the corner snapped off, and went down with the hip rafter.
        Vector3 deck=up*.16f;
        for(int i=0;i<10;i++)
        {
            float x=14.8f-i*.62f;
            float t=Mathf.Clamp01((x-EaveWest)/(RidgeSouth.x-EaveWest));
            var foot=new Vector3(x,EaveTop,EaveSouth);
            var head=Vector3.Lerp(foot,new Vector3(x,RidgeSouth.y,RidgeSouth.z),x>RidgeSouth.x?1:t);
            if(x<13.3f) foot=Vector3.Lerp(foot,head,t<RoofBreak-.1f?1:.35f+.3f*Rubble(i+400));
            if(foot!=head) Beam(beams,foot-deck,head-deck,.07f,.15f);
            float z=-27.4f+i*.62f;
            t=Mathf.Clamp01((z-EaveSouth)/(RidgeSouth.z-EaveSouth));
            foot=new Vector3(EaveWest,EaveTop,z);
            head=Vector3.Lerp(foot,new Vector3(RidgeSouth.x,RidgeSouth.y,z),t);
            if(z<-23.2f) foot=Vector3.Lerp(foot,head,t<RoofBreak-.1f?1:.4f+.3f*Rubble(i+430));
            if(foot!=head) Beam(beams,foot-deck,head-deck,.07f,.15f);
        }
        // The hip rafter, broken halfway.
        var corner=new Vector3(EaveWest,EaveTop,EaveSouth);
        Beam(beams,Vector3.Lerp(corner,RidgeSouth,RoofBreak-.1f)-deck,RidgeSouth-deck,.09f,.19f);
        // Dark boarding on the inside of the tiles.
        void Lining(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 inwards)=>beams.Face(a-up*.07f,b-up*.07f,c-up*.07f,d-up*.07f,inwards);
        Vector3 Hip(float t)=>Vector3.Lerp(corner,RidgeSouth,t);
        Vector3 SideAt(float x,float t)=>new(x,Mathf.Lerp(EaveTop,RidgeSouth.y,t),Mathf.Lerp(EaveSouth,RidgeSouth.z,t));
        Vector3 FrontAt(float z,float t)=>new(Mathf.Lerp(EaveWest,RidgeSouth.x,t),Mathf.Lerp(EaveTop,RidgeSouth.y,t),z);
        Lining(SideAt(EaveEast,0),SideAt(SideRoof(0)+.1f,0),Hip(RoofBreak),RidgeSouth,new(0,-1,.6f));
        Lining(FrontAt(FrontRoof(0)+.1f,0),FrontAt(EaveNorth,0),RidgeNorth,RidgeSouth,new(.6f,-1,0));
        Lining(FrontAt(FrontRoof(0)+.1f,0),RidgeSouth,Hip(RoofBreak),FrontAt(FrontRoof(.3f)+.1f,.3f),new(.6f,-1,0));
        Lining(new(EaveEast,EaveTop,EaveSouth),RidgeSouth,RidgeNorth,new(EaveEast,EaveTop,EaveNorth),new(-.6f,-1,0));
        Lining(new(EaveWest,EaveTop,EaveNorth),RidgeNorth,RidgeNorth,new(EaveEast,EaveTop,EaveNorth),new(0,-1,-.6f));
        // A rafter came down across the corner, out of the way of the hole.
        Beam(beams,new(13.16f,5.95f,-26.95f),new(11.7f,floor+.06f,-26.95f),.09f,.17f);
        Beam(beams,new(14.2f,floor+.05f,-26.6f),new(11.2f,floor+.12f,-27.05f),.08f,.13f);

        // ---------- Stair ----------
        float run=(wellEast-Upstairs.StairFoot)/Upstairs.Steps,rise=(floor-.07f)/Upstairs.Steps;
        float near=Upstairs.StairZ-Upstairs.StairWidth/2,far=back;
        for(int i=0;i<Upstairs.Steps;i++)
        {
            float x=Upstairs.StairFoot+i*run,y=.07f+(i+1)*rise;
            if(i+1<Upstairs.Steps) Slab(boards,x-.025f,x+run,y-.035f,y,near-.02f,far);
            Slab(white,x,x+.02f,y-rise,y-.03f,near,far);
            // Panelling below, and a baluster on every step.
            Slab(white,x,x+run,.07f,y-.035f,near,near+.03f);
            Slab(beams,x+.1f,x+.13f,y,y+.84f,near-.005f,near+.025f);
        }
        Slab(white,wellEast-.02f,wellEast,.07f,3.02f,near,far);
        var rail=new Vector3(0,.9f,near+.01f);
        Beam(beams,new Vector3(Upstairs.StairFoot-.05f,.07f+rise,0)+rail,new Vector3(wellEast-.2f,floor-.02f,0)+rail,.055f,.07f);
        void Post(float x,float y,float z,float height)
        {
            Slab(beams,x-.05f,x+.05f,y,y+height,z-.05f,z+.05f);
            Slab(beams,x-.065f,x+.065f,y+height,y+height+.04f,z-.065f,z+.065f);
        }
        Post(Upstairs.StairFoot-.05f,.07f,near+.01f,1.14f);
        Post(wellEast-.05f,floor,wellSouth-.04f,1.08f);
        Post(wellWest-.04f,floor,wellSouth-.04f,1.08f);
        Slab(beams,wellWest,wellEast,floor+.94f,floor+1,wellSouth-.07f,wellSouth-.01f);
        Slab(beams,wellWest-.07f,wellWest-.01f,floor+.94f,floor+1,wellSouth,back);
        for(float x=wellWest+.14f;x<wellEast-.1f;x+=.15f) Slab(beams,x-.014f,x+.014f,floor,floor+.94f,wellSouth-.054f,wellSouth-.026f);
        for(float z=wellSouth+.12f;z<back;z+=.15f) Slab(beams,wellWest-.054f,wellWest-.026f,floor,floor+.94f,z-.014f,z+.014f);

        // ---------- Windows from the inside, boarded up ----------
        void Window(Vector3 c,Vector3 n,int seed)
        {
            var side=Vector3.Cross(up,n);
            glass.Box(c+n*.012f,side*.96f,up*1.6f,n*.01f);
            foreach(float s in new[]{-1f,1f})
            {
                white.Box(c+side*(s*.52f)+n*.03f,side*.09f,up*1.78f,n*.06f);
                white.Box(c+up*(s*.85f)+n*.03f,side*1.13f,up*.09f,n*.06f);
            }
            white.Box(c+n*.022f,side*.05f,up*1.62f,n*.035f);
            white.Box(c-up*.92f+n*.08f,side*1.26f,up*.05f,n*.18f);
            for(int i=0;i<3;i++)
            {
                var turn=Quaternion.AngleAxis(16*(Rubble(seed*7+i)-.5f),n);
                beams.Box(c+up*(-.5f+i*.5f)+n*(.075f+.012f*i),turn*side*1.36f,turn*up*.17f,n*.028f);
            }
        }
        int pane=0;
        foreach(var w in HouseWindows.Layout())
        {
            if(w.centre.y<Upstairs.Floor) continue;
            Window(Mathf.Abs(w.normal.x)>.5f?new(w.normal.x<0?west:east0,w.centre.y,w.centre.z):new(w.centre.x,w.centre.y,south),-w.normal,pane++);
        }

        // ---------- What is left of the rooms ----------
        // Skirting, wallpaper on the street side, and half a partition with bare studs.
        Slab(white,west,west+.03f,floor,floor+.14f,-23.6f,back);
        Slab(white,west,wellWest-.08f,floor,floor+.14f,back-.03f,back);
        Slab(white,wellEast+.03f,east0,floor,floor+.14f,back-.03f,back);
        Slab(white,east0-.03f,east0,floor,floor+.14f,south,back);
        Slab(white,11.1f,east0,floor,floor+.14f,south,south+.03f);
        for(int i=0;i<30;i++)
        {
            float y0=floor+i*.09f,end=12.7f-Mathf.Max(0,i-8)*.045f-.16f*Rubble(i+500);
            Slab(paper,west,end,y0,y0+.09f,-22.72f,-22.70f);
            Slab(paper,west,end-.12f*Rubble(i+530),y0,y0+.09f,-22.60f,-22.58f);
        }
        for(int i=0;i<6;i++) Slab(beams,west+.3f+i*.56f,west+.37f+i*.56f,floor,i<5?ceiling:floor+1.9f,-22.7f,-22.6f);
        Slab(beams,west,12.9f,ceiling-.08f,ceiling,-22.7f,-22.6f);
        // The other half of it, on the garden side, lost nearly all its paper.
        for(int i=0;i<30;i++)
        {
            float y0=floor+i*.09f,from=16.9f+Mathf.Max(0,i-5)*.07f+.2f*Rubble(i+560);
            if(from<east0) Slab(paper,from,east0,y0,y0+.09f,-22.60f,-22.58f);
            if(i<11) Slab(paper,17.6f+.05f*i+.2f*Rubble(i+590),east0,y0,y0+.09f,-22.72f,-22.70f);
        }
        for(int i=0;i<6;i++) Slab(beams,16+i*.596f,16.07f+i*.596f,floor,i==1?floor+1.6f:ceiling,-22.7f,-22.6f);
        Slab(beams,16,east0,ceiling-.08f,ceiling,-22.7f,-22.6f);
        Slab(beams,16,east0,floor,floor+.07f,-22.7f,-22.6f);
        // Bed, wardrobe and a child's cot on its side.
        Slab(beams,9.5f,11.6f,floor+.12f,floor+.3f,-21.3f,-19.8f);
        Slab(beams,9.45f,9.53f,floor,floor+1.05f,-21.34f,-19.76f);
        Slab(beams,11.55f,11.62f,floor,floor+.55f,-21.34f,-19.76f);
        Cushion(cloth,new(10.55f,floor+.4f,-20.55f),new(2.02f,.26f,1.46f),Quaternion.identity);
        Cushion(cloth,new(9.85f,floor+.56f,-20.9f),new(.48f,.17f,.66f),Quaternion.Euler(0,8,6));
        Cushion(rug,new(10.95f,floor+.5f,-20.5f),new(1.25f,.12f,1.56f),Quaternion.Euler(0,4,-2));
        Slab(boards,17.3f,18.8f,floor+.08f,floor+2,-15.68f,-15.1f);
        Slab(beams,17.25f,18.85f,floor+2,floor+2.05f,-15.74f,-15.1f);
        Slab(beams,17.34f,18.76f,floor,floor+.08f,-15.64f,-15.1f);
        boards.Profile(new(17.68f,floor+1.04f,-15.68f),-north,.7f,1.86f,(0,0),(0,.02f),(.07f,.02f),(.08f,.008f));
        // One of its doors hangs open.
        boards.Box(new(18.98f,floor+1.04f,-16.0f),Quaternion.Euler(0,-66,0)*east*.7f,up*1.86f,Quaternion.Euler(0,-66,0)*north*.025f);
        brass.Box(new(17.98f,floor+1.05f,-15.71f),new Vector3(.02f,.14f,.03f));
        Slab(rug,12.3f,15.9f,floor+.006f,floor+.014f,-20.7f,-18.2f);
        for(int i=0;i<4;i++)
        {
            // Its legs point at the wall: along is 1.2 m, and the two barred sides lie flat.
            var turn=Quaternion.Euler(0,Upstairs.CotYaw,0);
            Vector3 At(float x,float y,float z)=>Upstairs.Cot+turn*new Vector3(x,y,z);
            float end=i%2==0?-.6f:.6f,level=i<2?.03f:.6f;
            white.Box(At(end,level,.02f),turn*east*.045f,up*.045f,turn*north*.86f);
            if(i>=2) continue;
            level=i==0?.03f:.6f;
            white.Box(At(0,level,.43f),turn*east*1.2f,up*.045f,turn*north*.04f);
            white.Box(At(0,level,-.1f),turn*east*1.2f,up*.045f,turn*north*.04f);
            for(int bar=-5;bar<=5;bar++) white.Box(At(bar*.1f,level,.17f),turn*east*.02f,up*.02f,turn*north*.52f);
            white.Box(At(i==0?-.6f:.6f,.315f,.17f),turn*east*.022f,up*.55f,turn*north*.5f);
            if(i>0) continue;
            boards.Box(At(0,.315f,-.13f),turn*east*1.16f,up*.54f,turn*north*.018f);
            Cushion(cloth,At(.05f,.17f,.1f),new(1.05f,.12f,.5f),turn*Quaternion.Euler(-28,0,4));
        }

        // ---------- Rubble on the floor and under the hole ----------
        // Nothing here is solid and it all stays low, so no foot catches on it.
        void Heap(Vector3 centre,float wide,float deep,float high,int pieces,int seed)
        {
            for(int i=0;i<pieces;i++)
            {
                float angle=Rubble(seed+i)*6.283f,out_=Mathf.Sqrt(Rubble(seed+i+1000));
                float height=high*(1-out_)*Rubble(seed+i+2000);
                var at=centre+new Vector3(Mathf.Cos(angle)*out_*wide,height+.03f,Mathf.Sin(angle)*out_*deep);
                var turn=Quaternion.Euler(30*(Rubble(seed+i+3000)-.5f),360*Rubble(seed+i+4000),30*(Rubble(seed+i+5000)-.5f));
                bool tile=i%7==3;
                var size=tile?new Vector3(.32f,.02f,.26f):new Vector3(.21f,.06f,.1f)*(.6f+.4f*Rubble(seed+i+6000));
                (tile?slate:i%5==1?plaster:brick).Box(at,turn*east*size.x,turn*up*size.y,turn*north*size.z);
            }
        }
        Heap(new(10.5f,floor,-26.6f),1.1f,.6f,.2f,70,10);
        Heap(new(10.05f,floor,-23.6f),.6f,.6f,.12f,34,120);
        Heap(new(7.9f,.1f,-26.1f),1.5f,1.4f,.3f,210,300);
        Heap(new(8.1f,.1f,-27.8f),1.1f,.9f,.22f,80,600);
        Beam(beams,new(8.5f,.2f,-27.3f),new(6.4f,.2f,-27.9f),.08f,.15f);
        Beam(beams,new(6.9f,.16f,-24.9f),new(5.2f,.18f,-25.8f),.07f,.13f);

        // The plaster that fell from the ceiling, and leaves that blew in.
        for(int i=0;i<90;i++)
        {
            float z=Mathf.Lerp(south+.2f,-22.9f,Rubble(i+7000)),edge=Mathf.Lerp(13.16f,west,(z-south)/3.9f);
            float x=edge+2.1f*Rubble(i+7100);
            float size=.06f+.2f*Rubble(i+7200)*Rubble(i+7300);
            if(x<west+.2f) continue;
            plaster.Box(new(x,floor+.02f,z),Quaternion.Euler(8*(Rubble(i+7400)-.5f),360*Rubble(i+7500),9*(Rubble(i+7600)-.5f))*east*size,up*.016f,
                Quaternion.Euler(0,360*Rubble(i+7500),0)*north*size*.7f);
        }
        for(int i=0;i<130;i++)
        {
            float far_=Rubble(i+8000);
            var turn=Quaternion.Euler(24*(Rubble(i+8300)-.5f),360*Rubble(i+8200),0);
            leaf.Box(new(Mathf.Lerp(west+.2f,14.6f,far_*far_),floor+.014f,Mathf.Lerp(south+.1f,-22.9f,Rubble(i+8100))),turn*east*.075f,turn*up*.002f,turn*north*.05f);
        }
        soaked.Attach(lookRoot,"Soaked boards",Tint(Surface("Oak"),new Color(.36f,.33f,.31f)));
        leaf.Attach(lookRoot,"Leaves upstairs",Tint(Surface("Timber"),new Color(.52f,.30f,.16f)),false);
        brick.Attach(lookRoot,"Broken outer walls",Surface("Rose"));
        plaster.Attach(lookRoot,"Second floor plaster",Surface("Render"));
        boards.Attach(lookRoot,"Second floor boards and steps",Surface("Oak"));
        beams.Attach(lookRoot,"Rafters, laths and railing",Tint(Surface("Timber"),new Color(.62f,.56f,.50f)));
        white.Attach(lookRoot,"Second floor woodwork",Tint(Surface("Ivory"),new Color(.60f,.57f,.50f)));
        glass.Attach(lookRoot,"Second floor panes",Surface("Pane"),false);
        glass.Glaze(lookRoot);
        paper.Attach(lookRoot,"Torn wallpaper",Tint(Surface("Render"),new Color(.55f,.68f,.62f)));
        slate.Attach(lookRoot,"Fallen tiles",Tint(Surface("Ivory"),new Color(.13f,.13f,.14f)));
        cloth.Attach(lookRoot,"Mattress and pillow",Surface("Linen"));
        rug.Attach(lookRoot,"Blanket and rug",Tint(Surface("Rug"),new Color(.34f,.17f,.14f)));
        brass.Attach(lookRoot,"Wardrobe handle",Surface("Brass"));
        void Lamp(Vector3 position,float range,float intensity)
        {
            var light=Group(lookRoot,"Interior lamp",position).gameObject.AddComponent<Light>();
            light.type=LightType.Point;
            light.range=range;
            light.intensity=intensity;
            light.color=new Color(1,.76f,.49f);
        }
        // A lantern on the cord of the old bulb, and light on the stair.
        var bulb=new HouseMesh();
        bulb.Tube(new(14.1f,5.02f,-19.5f),new(14.1f,5.13f,-19.5f),.05f,.05f);
        beams=new();
        beams.Tube(new(14.1f,5.2f,-19.5f),new(14.1f,ceiling,-19.5f),.009f,.009f);
        beams.Tube(new(14.1f,4.97f,-19.5f),new(14.1f,5.02f,-19.5f),.075f,.055f);
        beams.Tube(new(14.1f,5.13f,-19.5f),new(14.1f,5.2f,-19.5f),.082f,.022f);
        bulb.Attach(lookRoot,"Bare bulb",Tint(Surface("Ivory"),new Color(1,.81f,.52f),1.25f));
        beams.Attach(lookRoot,"Bulb cord",Surface("Graphite"),false);
        Lamp(new(14.1f,4.95f,-19.5f),8,1.5f);
        Lamp(new(13.4f,4.6f,-15.9f),4.5f,.8f);
    }

    // What is left of the shell, and the tiles of the main roof: they stop birds and grenades.
    static Mesh Cover(Mesh shell)
    {
        var corner=Vector3.Lerp(new(EaveWest,EaveTop,EaveSouth),RidgeSouth,RoofBreak);
        var points=new List<Vector3>(shell.vertices);
        int first=points.Count;
        points.AddRange(new Vector3[]{new(EaveWest,EaveTop,EaveNorth),new(EaveEast,EaveTop,EaveNorth),new(EaveEast,EaveTop,EaveSouth),
            RidgeSouth,RidgeNorth,corner,new(SideRoof(0),EaveTop,EaveSouth),new(EaveWest,EaveTop,FrontRoof(0))});
        var faces=new List<int>(shell.triangles);
        foreach(int i in new[]{0,1,4,2,3,4,2,4,1,2,5,3,2,6,5,0,4,3,0,3,5,0,5,7}) faces.Add(first+i);
        var mesh=new Mesh{name="House cover"};
        mesh.SetVertices(points);
        mesh.SetTriangles(faces,0);
        return mesh;
    }

    // The surveyed shell is one closed box. Only the kitchen wing of it stays, and the ceiling of
    // the living room makes way for a floor with an opening above the stair.
    static void ClearUpstairs()
    {
        foreach(var shell in Object.FindObjectsByType<MeshCollider>())
        {
            if(shell.name!="House") continue;
            var filter=shell.GetComponent<MeshFilter>();
            var mesh=Object.Instantiate(filter.sharedMesh);
            var points=mesh.vertices;
            bool Wing(int i)=>points[i].x>18.78f && points[i].z>-22.28f;
            for(int part=0;part<mesh.subMeshCount;part++)
            {
                var all=mesh.GetTriangles(part);
                var kept=new List<int>(all.Length);
                for(int i=0;i<all.Length;i+=3)
                    if(Wing(all[i]) && Wing(all[i+1]) && Wing(all[i+2]))
                        for(int j=0;j<3;j++) kept.Add(all[i+j]);
                mesh.SetTriangles(kept,part);
            }
            mesh.RecalculateBounds();
            filter.sharedMesh=mesh;
            shell.sharedMesh=Cover(mesh);
        }
        foreach(var slab in Object.FindObjectsByType<BoxCollider>())
        {
            var c=slab.center;
            if(slab.name=="Render" && slab.size.y<.2f && Mathf.Abs(c.x-14.25f)<.01f && Mathf.Abs(c.y-3.09f)<.01f) slab.enabled=false;
        }
    }
}
