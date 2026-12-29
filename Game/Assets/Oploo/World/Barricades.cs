using System.Collections.Generic;
using UnityEngine;

// What stands across the roads and around the graves. The colliders come from the surveyed scene;
// CompactVillage leaves out the boxes and bars that were baked with them.
public sealed partial class WatchView
{
    static readonly (Vector2 at,float yaw)[] Roadblocks={
        (new(23,-31),26),(new(15.8f,115),-25),(new(12,129),32),(new(-16,-61),56),(new(-24,-53),-31),(new(-25,-65),30)};
    static readonly (Vector2 a,Vector2 b)[] GraveFences={
        (new(65,141),new(65,157)),(new(65,160),new(65,169)),(new(65,141),new(71,141)),(new(74,141),new(86,141)),
        (new(86,141),new(86,169)),(new(65,169),new(74,169)),(new(77,169),new(86,169))};
    // True for a baked triangle of a roadblock or of the iron around the graves.
    internal static bool OldBarrier(string batch,Vector3 c)
    {
        if(batch is "Sill" or "Graphite" or "Amber")
            foreach(var (at,yaw) in Roadblocks)
            {
                var p=Quaternion.Euler(0,-yaw,0)*new Vector3(c.x-at.x,0,c.z-at.y);
                if(Mathf.Abs(p.x)<1.95f && Mathf.Abs(p.z)<.39f && c.y>-.02f && c.y<1.18f) return true;
            }
        if(batch is "Ink" or "Graphite" && c.y>-.02f && c.y<1.42f)
            foreach(var (a,b) in GraveFences)
            {
                Vector2 p=new Vector2(c.x,c.z)-a,v=b-a;
                float length=v.magnitude,along=Vector2.Dot(p,v)/length;
                if(along>-.05f && along<length+.05f && Mathf.Abs(p.x*v.y-p.y*v.x)/length<.06f) return true;
            }
        return false;
    }

    // What each of them is made of, in the same order. The scene lists its colliders in any order,
    // so the heading tells which one this is, wherever the village has moved it.
    static readonly int[] roadblockKinds={5,3,2,0,4,1};
    static int RoadblockKind(float yaw)
    {
        int nearest=0;
        for(int i=1;i<Roadblocks.Length;i++)
            if(Mathf.Abs(Mathf.DeltaAngle(yaw,Roadblocks[i].yaw))<Mathf.Abs(Mathf.DeltaAngle(yaw,Roadblocks[nearest].yaw))) nearest=i;
        return roadblockKinds[nearest];
    }

    // Every roadblock is made of something else.
    void BuildRoadblock(Transform frame,int kind)
    {
        var f=EdgeFinishes();
        var s=new Stretch(frame,3.6f,kind+40);
        switch(kind%6)
        {
            case 0: // Two concrete barriers, one of them knocked out of line.
                Jersey(s,f,new(-.92f,0,.03f),3,1.72f);
                Jersey(s,f,new(.92f,0,-.05f),-5,1.72f);
                foreach(float y in new[]{.3f,.7f}) s[f.iron].Loop(new(0,y,0),Vector3.right,Vector3.forward,.07f,.012f);
                break;
            case 1: // Stacked concrete blocks with studs on top.
                void Cube(float x,float y,float w,float yaw)
                {
                    var turn=Quaternion.Euler(0,yaw,0);
                    float half=w*.5f;
                    BarrierShell(s[f.kerb],new(x,y,0),turn,.038f,
                        (0,half-.02f,.31f),(.025f,half,.33f),(.53f,half,.33f),(.56f,half-.03f,.30f));
                    int studs=Mathf.RoundToInt(w/.55f);
                    for(int i=0;i<studs;i++) s[f.kerb].Tube(new(x+((i+.5f)/studs-.5f)*w,y+.55f,0),new(x+((i+.5f)/studs-.5f)*w,y+.62f,0),.13f,.09f,10);
                }
                Cube(-1.2f,0,1.18f,1);Cube(0,0,1.18f,-2);Cube(1.2f,0,1.18f,2);
                Cube(-.95f,.57f,1.18f,-4);Cube(.32f,.57f,1.18f,3);
                Cube(1.38f,.57f,.7f,9);
                foreach(float x in new[]{-.95f,.32f}) s[f.iron].Loop(new(x,1.16f,0),Vector3.right,Vector3.up,.07f,.012f,0,180,7);
                break;
            case 2: // Red and white plastic, filled with water.
                for(int i=0;i<3;i++) Water(s,i%2==0?f.plastic[0]:f.plastic[1],i%2==0?f.plastic[1]:f.plastic[0],new((i-1)*1.2f,0,i==1?.04f:-.03f),i==2?7:-2);
                break;
            case 3: // Oil drums with pallets against them.
                for(int i=0;i<6;i++) Drum(s,f,new(-1.45f+i*.59f,0,i%2==0?.04f:-.05f),i);
                Pallet(s,f,new(-.85f,.62f,.3f),12);Pallet(s,f,new(.75f,.62f,.3f),9);
                break;
            case 4: // Tyres from the garage under a warning board.
                for(int i=0;i<5;i++)
                {
                    int count=i==2?3:4;
                    for(int k=0;k<count;k++) Tyre(s,f,new(-1.42f+i*.71f+s.Range(-.03f,.03f),.115f+k*.225f,s.Range(-.03f,.03f)),Vector3.up);
                }
                WarningBoard(s[f.sheet[1]],s[f.red],new(0,1.03f,.0f),3.3f,.2f,.03f);
                break;
            default: // Baskets of rubble.
                for(int i=0;i<3;i++) Gabion(s,f,new((i-1)*1.2f,0,0),1.17f,i==1?1.12f:1.02f,.68f);
                break;
        }
        s.Finish("Roadblock",cover:true);
        // One lamp on each, so that it is seen in the dark.
        if(kind%6 is 0 or 4) return;
        var lamp=new HouseMesh();
        float top=kind%6==1?1.13f:kind%6==5?1.03f:kind%6==3?.9f:1.0f;
        lamp.Tube(new(-1.3f,top,0),new(-1.3f,top+.1f,0),.075f,.07f,12);
        lamp.Tube(new(-1.3f,top+.1f,0),new(-1.3f,top+.14f,0),.07f,.03f,12);
        lamp.Attach(frame,"Roadblock lamp",f.lamp,cover:true);
    }

    static void Jersey(Stretch s,EdgeFinish f,Vector3 at,float yaw,float length)
    {
        var profile=new (float y,float z)[]{(0,.31f),(.09f,.31f),(.36f,.17f),(1.03f,.1f),(1.07f,.075f)};
        var turn=Quaternion.Euler(0,yaw,0);
        Vector3 x=turn*Vector3.right*(length*.5f),z=turn*Vector3.forward;
        var mesh=s[f.kerb];
        foreach(float side in new[]{-1f,1f})
        for(int k=1;k<profile.Length;k++)
        {
            Vector3 low=at+Vector3.up*profile[k-1].y,high=at+Vector3.up*profile[k].y,a=z*profile[k-1].z,b=z*profile[k].z;
            mesh.Face(low+a*side-x,low+a*side+x,high+b*side+x,high+b*side-x,z*side);
            mesh.Face(low+a+x*side,low-a+x*side,high-b+x*side,high+b+x*side,x*side);
        }
        var top=at+Vector3.up*1.07f;
        mesh.Face(top-x-z*.075f,top+x-z*.075f,top+x+z*.075f,top-x+z*.075f,Vector3.up);
        foreach(float side in new[]{-1f,1f})
        {
            var up=new Vector3(0,.67f,0)-z*side*.07f;
            s[f.red].Stripes(at+Vector3.up*.7f+z*side*.139f,turn*Vector3.right*side,up.normalized,length-.1f,.24f,.16f);
        }
    }
    // Horizontal rings with clipped corners. Changes of slope catch the light along the edges.
    static void BarrierShell(HouseMesh mesh,Vector3 at,Quaternion turn,float cut,
        params (float y,float halfWidth,float halfDepth)[] rings)
    {
        Vector3 Point(int row,int i)
        {
            var (y,w,d)=rings[row];
            float x=i is 0 or 3 or 4 or 7?w-cut:w;
            float z=i is 1 or 2 or 5 or 6?d-cut:d;
            return at+turn*new Vector3(i<4?x:-x,y,i is 0 or 1 or 6 or 7?-z:z);
        }
        int last=rings.Length-1;
        for(int i=0;i<8;i++)
        {
            int j=(i+1)%8;
            var outward=Vector3.ProjectOnPlane(Point(0,i)+Point(0,j)-2*at,Vector3.up);
            for(int k=0;k<last;k++)
                mesh.Face(Point(k,i),Point(k,j),Point(k+1,j),Point(k+1,i),outward);
        }
        foreach(int k in new[]{0,last})
        {
            var normal=k==0?Vector3.down:Vector3.up;
            for(int i=1;i<=5;i+=2)
                mesh.Face(Point(k,0),Point(k,i),Point(k,i+1),Point(k,i+2),normal);
        }
    }

    static void Water(Stretch s,Material body,Material band,Vector3 at,float yaw)
    {
        var turn=Quaternion.Euler(0,yaw,0);
        Vector3 x=turn*Vector3.right,up=Vector3.up;
        BarrierShell(s[body],at,turn,.055f,
            (0,.55f,.305f),(.04f,.58f,.33f),(.2f,.58f,.33f),(.26f,.58f,.31f),
            (.48f,.57f,.18f),(.75f,.57f,.15f),(.965f,.57f,.15f),(1.01f,.53f,.11f));
        // Moulded ribs follow the sloping sides below the reflective band.
        foreach(float k in new[]{-.42f,-.14f,.14f,.42f})
            BarrierShell(s[body],at+x*k,turn,.014f,
                (.16f,.044f,.325f),(.23f,.044f,.348f),(.5f,.044f,.21f),(.69f,.04f,.18f),(.75f,.033f,.145f));
        BarrierShell(s[band],at,turn,.053f,(.79f,.572f,.153f),(.92f,.572f,.153f));
        s[band].Tube(at+up*1.0f+x*.3f,at+up*1.045f+x*.3f,.06f,.06f,10);
        s[body].Tube(at+x*.6f+up*.1f,at+x*.6f+up*.95f,.05f,.05f,8);
    }
    static void Drum(Stretch s,EdgeFinish f,Vector3 at,int i)
    {
        var paint=s[f.drum[i%f.drum.Length]];
        const float R=.285f,H=.88f;
        paint.Tube(at,at+Vector3.up*H,R,R,18);
        foreach(float y in new[]{.02f,.3f,.58f,.86f}) paint.Tube(at+Vector3.up*(y-.012f),at+Vector3.up*(y+.022f),R+.013f,R+.013f,18);
        s[f.iron].Tube(at+new Vector3(.14f,H+.02f,.05f),at+new Vector3(.14f,H+.045f,.05f),.035f,.035f,8);
    }
    // Stands on its side and leans back.
    static void Pallet(Stretch s,EdgeFinish f,Vector3 at,float lean)
    {
        var turn=Quaternion.Euler(-lean,0,s.Range(-2,2));
        Vector3 x=turn*Vector3.right,y=turn*Vector3.up,z=turn*Vector3.forward;
        var wood=s[f.fence[1]];
        for(int i=0;i<7;i++) wood.Box(at+y*((i-3)*.155f)+z*.05f,x*1.18f,y*.1f,z*.02f);
        foreach(float k in new[]{-.54f,0,.54f}) wood.Box(at+x*k,x*.08f,y*1.03f,z*.08f);
        foreach(float k in new[]{-.46f,0,.46f}) wood.Box(at+y*k-z*.05f,x*1.18f,y*.1f,z*.02f);
    }
    static void Tyre(Stretch s,EdgeFinish f,Vector3 at,Vector3 axle)
    {
        const float R=.335f,Hole=.19f,Half=.105f;
        const int Sides=18;
        var a=Vector3.Cross(axle,Vector3.right).normalized;
        var b=Vector3.Cross(axle,a);
        var mesh=s[f.rubber];
        var ring=new (float r,float h)[]{(Hole,-Half*.7f),(Hole+.05f,-Half),(R-.03f,-Half),(R,-Half*.6f),(R,Half*.6f),(R-.03f,Half),(Hole+.05f,Half),(Hole,Half*.7f)};
        for(int i=0;i<Sides;i++)
        {
            Vector3 P(int j,int k){float t=j*Mathf.PI*2/Sides;return at+(a*Mathf.Cos(t)+b*Mathf.Sin(t))*ring[k].r+axle*ring[k].h;}
            float m=(i+.5f)*Mathf.PI*2/Sides;
            var o=a*Mathf.Cos(m)+b*Mathf.Sin(m);
            for(int k=1;k<ring.Length;k++)
            {
                var n=o*(ring[k].h-ring[k-1].h)-axle*(ring[k].r-ring[k-1].r);
                mesh.Face(P(i,k-1),P(i+1,k-1),P(i+1,k),P(i,k),n);
            }
            mesh.Box(at+o*(R+.004f),o*.016f,Vector3.Cross(axle,o)*.05f,axle*Half*1.1f);
        }
    }
    static void Gabion(Stretch s,EdgeFinish f,Vector3 at,float w,float h,float d)
    {
        // Broken stone, packed tighter towards the faces.
        s[f.iron].Box(at+Vector3.up*h*.5f,new(w-.16f,h-.16f,d-.16f));
        void Stone(Vector3 p)
        {
            var turn=Quaternion.Euler(s.Range(-14,14),s.Range(-22,22),s.Range(-14,14));
            s[f.rock[s.random.Next(f.rock.Length)]].Rock(at+p,turn,new(s.Range(.15f,.21f),s.Range(.12f,.16f),s.Range(.13f,.18f)),s.random);
        }
        for(float y=.08f;y<h-.03f;y+=.135f)
        for(float x=-w*.5f+.1f;x<w*.5f-.04f;x+=.165f)
        foreach(float z in new[]{-1f,1f}) Stone(new(x+s.Range(-.03f,.03f),y,z*(d*.5f-.08f)));
        for(float y=.08f;y<h-.03f;y+=.135f)
        for(float z=-.16f;z<.2f;z+=.16f)
        foreach(float x in new[]{-1f,1f}) Stone(new(x*(w*.5f-.09f),y,z));
        for(float x=-w*.5f+.1f;x<w*.5f-.04f;x+=.165f)
        for(float z=-.16f;z<.2f;z+=.16f) Stone(new(x,h-.09f,z));
        var wire=s[f.zinc];
        foreach(float z in new[]{-1f,1f})
        {
            for(int i=0;i<=8;i++) wire.Box(at+new Vector3((i/8f-.5f)*w,h*.5f,z*d*.5f),new(.007f,h,.007f));
            for(int i=0;i<=7;i++) wire.Box(at+new Vector3(0,h*i/7f,z*d*.5f),new(w,.007f,.007f));
        }
        foreach(float x in new[]{-1f,1f})
        for(int i=0;i<=4;i++) wire.Box(at+new Vector3(x*w*.5f,h*.5f,(i/4f-.5f)*d),new(.007f,h,.007f));
        for(int i=0;i<=8;i++) wire.Box(at+new Vector3((i/8f-.5f)*w,h,0),new(.007f,.007f,d));
    }

    // The side streets: warning boards on legs, held down by blocks. The second one has a road sign.
    void BuildClosure(Transform frame,int kind)
    {
        var f=EdgeFinishes();
        var s=new Stretch(frame,2.84f,kind+60);
        foreach(float x in new[]{-1.12f,1.12f})
        {
            foreach(float z in new[]{-1f,1f}) s.Beam(f.zinc,new(x,.05f,z*.26f),new(x,1.34f,z*.035f),.05f,.05f);
            s[f.zinc].Box(new(x,.05f,0),new(.07f,.07f,.7f));
            s[f.kerb].Box(new(x,.15f,0),new(.4f,.14f,.3f));
        }
        for(int k=0;k<3;k++) WarningBoard(s[f.sheet[1]],s[f.red],new(0,.42f+k*.39f,.0f),2.8f,.25f,.09f);
        foreach(float x in new[]{-1.12f,1.12f})
        {
            s[f.iron].Box(new(x,1.38f,0),new(.16f,.07f,.1f));
            s[f.lamp].Disc(new(x,1.51f,-.045f),new(x,1.51f,.045f),.095f,14);
            s[f.iron].Disc(new(x,1.51f,-.02f),new(x,1.51f,.02f),.108f,14);
        }
        if(kind==0)
        {
            foreach(float z in new[]{-1f,1f})
            {
                var hub=new Vector3(.1f,.82f,z*.05f);
                var n=Vector3.forward*z;
                s[f.plastic[0]].Tube(hub,hub+n*.012f,.3f,.3f,24);
                s[f.sheet[1]].Tube(hub+n*.01f,hub+n*.016f,.215f,.215f,24);
            }
        }
        else for(int i=0;i<4;i++) Tyre(s,f,new(-.78f+i%2*.06f,.115f+(i<3?i*.225f:0),i<3?-.3f:-.66f),i<3?Vector3.up:new Vector3(0,.35f,1).normalized);
        s.Finish("Street closure");
    }

    // Wrought iron around the graves, between the brick piers of the survey. x runs along it.
    void BuildGraveFence(Transform frame,float length,int seed)
    {
        var f=EdgeFinishes();
        var s=new Stretch(frame,length,seed);
        var iron=s[f.verdigris];
        float half=length*.5f-.25f;
        foreach(float y in new[]{.2f,.98f,1.2f}) iron.Box(new(0,y,0),new(half*2,y>1?.036f:.03f,.03f));
        int bars=Mathf.RoundToInt(half*2/.16f);
        float step=half*2/bars;
        // One stretch has been pushed over, and here and there a bar is gone.
        float push=s.Range(-half*.8f,half*.8f);
        for(int i=0;i<bars;i++)
        {
            float x=-half+(i+.5f)*step;
            if(s.random.Next(23)==0) continue;
            float near=Mathf.Max(0,1-Mathf.Abs(x-push)/.75f),lean=near*near*.26f;
            bool tall=i%2==0;
            var knee=new Vector3(x,1.2f,0);
            iron.Tube(new(x,0,0),knee,.0115f,.0115f,6);
            var top=knee+new Vector3(lean*.4f*Mathf.Sin(i*1.9f),tall?.24f:.12f,lean);
            Spear(iron,knee,top,.0115f);
            // Rings between the two upper rails.
            iron.Loop(new(x+step*.5f,1.09f,0),Vector3.right,Vector3.up,step*.44f,.006f,0,360,9);
        }
        // Heavier posts with a stay behind them.
        int posts=Mathf.Max(1,Mathf.RoundToInt(length/2.6f));
        for(int i=1;i<posts;i++)
        {
            float x=-half+half*2*i/posts;
            iron.Box(new(x,.76f,0),new(.045f,1.52f,.045f));
            iron.Tube(new(x,1.52f,0),new(x,1.57f,0),.034f,.034f,8);
            iron.Tube(new(x,1.57f,0),new(x,1.66f,0),.03f,.004f,8);
            iron.Tube(new(x,.95f,.02f),new(x,.02f,.34f),.013f,.013f,6);
        }
        s.Finish("Wrought iron");
    }

    // Hastily built walls around the areas for matches between players. Nothing shows through them.
    void BuildHoarding(Transform frame,float length,float high,int kind,Material metal)
    {
        var f=EdgeFinishes();
        var s=new Stretch(frame,length,kind*7+Mathf.RoundToInt(length*10));
        if(kind%3==1)
        {
            // Corrugated sheets, each a little different in height and colour.
            int sheets=Mathf.Max(1,Mathf.RoundToInt(length/.95f));
            float w=length/sheets;
            for(int i=0;i<sheets;i++)
            {
                var tin=s[f.tin[s.random.Next(f.tin.Length)]];
                float a=-length*.5f+i*w,top=high-s.Range(0,.12f),deep=.02f;
                const int Waves=12;
                for(int k=0;k<Waves*2;k++)
                {
                    float x0=a+w*k/(Waves*2f),x1=a+w*(k+1)/(Waves*2f),z0=(k%2==0?-1:1)*deep,z1=-z0,lift=i%2*.006f;
                    foreach(float side in new[]{-1f,1f})
                    {
                        var off=Vector3.forward*(side*.002f+lift);
                        tin.Face(new Vector3(x0,0,z0)+off,new Vector3(x1,0,z1)+off,new Vector3(x1,top,z1)+off,new Vector3(x0,top,z0)+off,Vector3.forward*side);
                    }
                }
            }
        }
        else
        {
            var plank=f.fence[kind%3==0?1:0];
            int count=Mathf.RoundToInt(length/.2f);
            float w=length/count;
            for(int i=0;i<count;i++)
            {
                float top=high-s.Range(0,.09f);
                // A second row covers the gaps, so that nothing shines through.
                s[i%9==4?f.fence[0]:plank].Upright(new((i+.5f)*w-length*.5f,top*.5f,s.Range(-.005f,.005f)),new(w-.006f,top,.03f));
            }
            if(kind%3==2)
            {
                // Pallets nailed over the planks and a tarpaulin over the top.
                for(float x=-length*.5f+1;x<length*.5f-.7f;x+=s.Range(2.6f,3.8f))
                    foreach(float side in new[]{-1f,1f})
                        for(int k=0;k<6;k++) s[f.fence[1]].Box(new(x+side*.2f,.25f+k*.19f,side*.075f),new(1.18f,.12f,.022f));
                for(float x=-length*.5f+2.6f;x<length*.5f-1.1f;x+=s.Range(4.2f,5.6f))
                {
                    const int Folds=12;
                    float seed=s.Range(0,9);
                    for(int k=0;k<Folds;k++)
                    foreach(float side in new[]{-1f,1f})
                    {
                        Vector3 P(int j,bool low)
                        {
                            float u=j/(float)Folds;
                            return new(x+(u-.5f)*2,low?high-.75f-.12f*Mathf.Sin(u*8+seed+side):high+.015f,low?side*(.085f+.02f*Mathf.Sin(u*17+seed)):side*.06f);
                        }
                        s[f.sheet[0]].Face(P(k,true),P(k+1,true),P(k+1,false),P(k,false),Vector3.forward*side);
                        if(side>0) s[f.sheet[0]].Face(P(k,false),P(k+1,false),P(k+1,false)-Vector3.forward*.12f,P(k,false)-Vector3.forward*.12f,Vector3.up);
                    }
                }
            }
        }
        foreach(float side in new[]{-1f,1f})
        foreach(float y in new[]{.35f,1.75f}) s[f.timber].Box(new(0,y,side*.043f),new(length,.1f,.036f));
        int posts=Mathf.Max(2,Mathf.CeilToInt(length/2.2f)+1);
        for(int i=0;i<posts;i++)
        foreach(float side in new[]{-1f,1f})
        {
            float x=Mathf.Lerp(-.48f,.48f,i/(posts-1f))*length;
            s[metal].Tube(new(x,0,side*.075f),new(x,high+.03f,side*.075f),.022f,.022f);
        }
        s.Finish("Boards");
    }
}
