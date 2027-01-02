using System;
using System.Collections.Generic;
using UnityEngine;

// The Watermolen, modelled on the real building. Everything stands on the surveyed footprint.
// Local metres: U runs along the wheel gable from its left corner to its right corner, N points
// out over the millrace. The body lies behind the gable, from N 0 to N -Length.
internal sealed class Watermill
{
    internal const string Survey="BAG 1702100000003912";
    internal static readonly Vector3 Centre=new(34.685f,0,-131.53f);
    internal static readonly Vector3 U=new(-.6943f,0,-.7197f), N=new(-.7197f,0,.6943f);
    static readonly Vector3 up=Vector3.up;

    const float Half=3.363f,Length=15.38f,AnnexFront=5.89f,AnnexSide=5.99f;
    const float HoistAt=12.72f;
    const float Eave=4.24f,Ridge=8.4f,Break=3.1f,BreakY=4.6f;
    // Wheel shaft and radii. The lower half turns below the water.
    const float WheelU=-.12f,WheelY=.92f,WheelN=.72f,Tip=2.5f,Rim=1.79f,WheelHalf=.42f;

    internal static Vector3 At(float u,float y,float n)=>Centre+U*u+up*y+N*n;

    // The baked house, windows, wheel and handrail that this replaces.
    internal static bool Replaces(Vector3 p)
    {
        var d=p-Centre;
        float u=Vector3.Dot(d,U),n=Vector3.Dot(d,N);
        bool body=u>-Half-.4f && u<AnnexSide+.4f && n<.45f && n>-Length-.4f;
        // The old wheel hung on the long wall and its rail crossed the stream below it.
        bool wheel=u>Half-.3f && u<Half+6.2f && n>-6.4f && n<1.6f;
        return p.y>-1 && p.y<10 && (body || wheel);
    }

    // Prunes a triangle list in place. Ground surfaces and planting stay.
    internal static int Prune(string batch,Vector3[] points,int[] indices,int count)
    {
        if(batch is not ("Timber" or "Door" or "Frame" or "Glass" or "Sill" or "Plinth")) return count;
        int kept=0;
        for(int i=0;i<count;i+=3)
        {
            if(Replaces((points[indices[i]]+points[indices[i+1]]+points[indices[i+2]])/3)) continue;
            for(int j=0;j<3;j++) indices[kept++]=indices[i+j];
        }
        return kept;
    }

    internal sealed class Part
    {
        public readonly List<Vector3> vertices=new();
        public readonly List<Vector4> uv=new();
        public readonly List<int> triangles=new();

        // Convex outline. The winding follows the outward normal.
        public void Face(Vector3 outward,Func<Vector3,Vector4> map,params Vector3[] p)
        {
            var n=Vector3.zero;
            for(int j=1;j+1<p.Length;j++) n+=Vector3.Cross(p[j]-p[0],p[j+1]-p[0]);
            if(n.sqrMagnitude<1e-12f) return;
            bool flip=Vector3.Dot(n,outward)<0;
            int start=vertices.Count;
            foreach(var v in p) { vertices.Add(v); uv.Add(map(v)); }
            for(int j=1;j+1<p.Length;j++)
            {
                triangles.Add(start);
                triangles.Add(start+(flip?j+1:j));
                triangles.Add(start+(flip?j:j+1));
            }
        }

        // One texture repeat every two metres, like the other village surfaces.
        public void Face(Vector3 outward,Vector3 right,Vector3 rise,params Vector3[] p)
            => Face(outward,v=>new Vector4(Vector3.Dot(v-Centre,right),Vector3.Dot(v-Centre,rise))*.5f,p);

        // Half extents are given as full edge vectors. Grain follows the longest edge.
        public void Box(Vector3 c,Vector3 x,Vector3 y,Vector3 z)
        {
            Vector3 a=x,b=y;
            if(b.sqrMagnitude>a.sqrMagnitude) (a,b)=(b,a);
            if(z.sqrMagnitude>a.sqrMagnitude) a=z;
            var grain=a.normalized;
            void Side(Vector3 n,Vector3 s,Vector3 t)
            {
                bool along=Mathf.Abs(Vector3.Dot(s.normalized,grain))>.7f;
                var right=(along?s:t).normalized;
                var rise=(along?t:s).normalized;
                Face(n,right,rise,c+(n-s-t)*.5f,c+(n+s-t)*.5f,c+(n+s+t)*.5f,c+(n-s+t)*.5f);
            }
            Side(x,y,z); Side(-x,y,z); Side(y,x,z); Side(-y,x,z); Side(z,x,y); Side(-z,x,y);
        }

        public void Beam(Vector3 a,Vector3 b,float width,float height)
        {
            var along=b-a;
            var side=Vector3.Cross(up,along);
            if(side.sqrMagnitude<1e-6f) side=U;
            side=side.normalized;
            var top=Vector3.Cross(along,side).normalized;
            Box((a+b)*.5f,along,side*width,top*height);
        }
    }

    readonly Dictionary<string,Part> parts=new();
    internal IReadOnlyDictionary<string,Part> Parts=>parts;
    // Solid parts the player walks into: centre, size and forward axis.
    internal readonly List<(string name,Vector3 centre,Vector3 size,Vector3 forward)> Solids=new();
    internal readonly List<(Vector3 at,Vector3 normal,Vector2 half)> Burnt=new();

    Part this[string name]
    {
        get
        {
            if(!parts.TryGetValue(name,out var part)) parts[name]=part=new Part();
            return part;
        }
    }

    // A wall seen from outside, with x to the right.
    readonly struct Wall
    {
        public readonly Vector3 origin,right,normal;
        public Wall(Vector3 origin,Vector3 right,Vector3 normal){this.origin=origin;this.right=right;this.normal=normal;}
        public Vector3 At(float x,float y,float depth=0)=>origin+right*x+up*y+normal*depth;
    }

    readonly struct Opening
    {
        public readonly float x,low,width,high;
        public readonly bool arched;
        public Opening(float x,float low,float high,float width,bool arched=false)
        {this.x=x;this.low=low;this.high=high;this.width=width;this.arched=arched;}
        public float Left=>x-width/2;
        public float Right=>x+width/2;
        // Arches are half circles up to the crown.
        public float Spring=>arched?high-width/2:high;
        public Vector2 Arc(float t,float grow=0)
            => new(x-(width/2+grow)*Mathf.Cos(t*Mathf.PI),Spring+(width/2+grow)*Mathf.Sin(t*Mathf.PI));
    }

    const float Reveal=.13f;
    const int Arch=12;

    // Bricks fill the outline in horizontal bands and leave the openings out.
    void Masonry(Wall wall,Func<float,string> finish,(float x,float y)[] left,(float x,float y)[] right,
        List<Opening> openings,params float[] courses)
    {
        static float Edge((float x,float y)[] line,float y)
        {
            for(int i=1;i<line.Length;i++)
                if(y<=line[i].y)
                    return Mathf.Lerp(line[i-1].x,line[i].x,(y-line[i-1].y)/(line[i].y-line[i-1].y));
            return line[^1].x;
        }
        var levels=new SortedSet<float>(courses);
        foreach(var p in left) levels.Add(p.y);
        foreach(var p in right) levels.Add(p.y);
        foreach(var o in openings) { levels.Add(o.low); levels.Add(o.high); }
        float below=float.NaN;
        foreach(float above in levels)
        {
            if(above-below>.0005f)
            {
                var row=openings.FindAll(o=>o.low<=below+.0005f && o.high>=above-.0005f);
                row.Sort((a,b)=>a.x.CompareTo(b.x));
                var brick=this[finish((below+above)/2)];
                float x0=Edge(left,below),x1=Edge(left,above);
                void Fill(float r0,float r1)=>brick.Face(wall.normal,wall.right,up,
                    wall.At(x0,below),wall.At(r0,below),wall.At(r1,above),wall.At(x1,above));
                foreach(var o in row) { Fill(o.Left,o.Left); x0=x1=o.Right; }
                Fill(Edge(right,below),Edge(right,above));
            }
            below=above;
        }
        foreach(var o in openings)
        {
            var brick=this[finish((o.low+o.high)/2)];
            void Jamb(Vector2 a,Vector2 b,Vector3 inward)=>brick.Face(inward,wall.normal,(b-a).x==0?up:wall.right,
                wall.At(a.x,a.y),wall.At(b.x,b.y),wall.At(b.x,b.y,-Reveal),wall.At(a.x,a.y,-Reveal));
            Jamb(new(o.Left,o.low),new(o.Left,o.Spring),wall.right);
            Jamb(new(o.Right,o.low),new(o.Right,o.Spring),-wall.right);
            Jamb(new(o.Left,o.low),new(o.Right,o.low),up);
            if(!o.arched) { Jamb(new(o.Left,o.high),new(o.Right,o.high),-up); continue; }
            for(int i=0;i<Arch;i++)
            {
                Vector2 a=o.Arc((float)i/Arch),b=o.Arc((i+1f)/Arch);
                // Spandrel between the arch and its bounding rectangle.
                brick.Face(wall.normal,wall.right,up,wall.At(a.x,a.y),wall.At(b.x,b.y),wall.At(b.x,o.high),wall.At(a.x,o.high));
                var middle=(a+b)*.5f;
                Jamb(a,b,wall.right*(o.x-middle.x)+up*(o.Spring-middle.y-.01f));
            }
        }
    }

    // Bricks on edge round an arch, or a flat row over a square head.
    void Voussoirs(Wall wall,Opening o,float depth=.2f)
    {
        var brick=this["Header"];
        int count=o.arched?Mathf.RoundToInt((o.width/2+.08f)*Mathf.PI/.075f):Mathf.RoundToInt((o.width+.12f)/.075f);
        for(int i=0;i<count;i++)
        {
            Vector2 a,b,c,d;
            if(o.arched)
            {
                float t0=(i+.06f)/count,t1=(i+.94f)/count;
                a=o.Arc(t0,.01f); b=o.Arc(t1,.01f); c=o.Arc(t1,depth); d=o.Arc(t0,depth);
            }
            else
            {
                float w=(o.width+.12f)/count,x=o.Left-.06f+w*i;
                a=new(x+.004f,o.high+.01f); b=new(x+w-.004f,o.high+.01f);
                c=b+Vector2.up*depth; d=a+Vector2.up*depth;
            }
            float shade=.5f*(i*7%5);
            float proud=.008f+.003f*(i*5%3);
            var middle=(a+b+c+d)*.25f;
            Vector3 P(Vector2 p,float n)=>wall.At(p.x,p.y,n);
            // Keep each brick inside one stretcher of the texture.
            Vector4 Map(Vector3 v)=>new(.05f+shade+.1f*Vector3.Dot(v-P(middle,0),wall.right),.02f+shade*.7f+.05f*(v.y-middle.y));
            brick.Face(wall.normal,Map,P(a,proud),P(b,proud),P(c,proud),P(d,proud));
            brick.Face(wall.right*(a-b).x+up*(a-b).y,Map,P(a,0),P(d,0),P(d,proud),P(a,proud));
            brick.Face(wall.right*(b-a).x+up*(b-a).y,Map,P(b,0),P(c,0),P(c,proud),P(b,proud));
            brick.Face(wall.right*(d-a).x+up*(d-a).y,Map,P(d,0),P(c,0),P(c,proud),P(d,proud));
        }
    }

    void Sill(Wall wall,Opening o)
        => this["Stone"].Box(wall.At(o.x,o.low-.03f,.01f),wall.right*(o.width+.12f),up*.075f,wall.normal*.14f);

    // Follows the outline of an opening with a flat strip of joinery.
    void Border(string finish,Wall wall,Opening o,float width,float back,float front)
    {
        var wood=this[finish];
        float mid=(o.low+o.Spring)/2,h=o.Spring-o.low,depth=front-back,n=(front+back)/2;
        foreach(float side in new[]{-1f,1f})
            wood.Box(wall.At(o.x+side*(o.width-width)/2,mid,n),up*h,wall.right*width,wall.normal*depth);
        wood.Box(wall.At(o.x,o.low+width/2,n),wall.right*(o.width-2*width),up*width,wall.normal*depth);
        if(!o.arched)
        {
            wood.Box(wall.At(o.x,o.high-width/2,n),wall.right*(o.width-2*width),up*width,wall.normal*depth);
            return;
        }
        for(int i=0;i<Arch;i++)
        {
            float t0=(float)i/Arch,t1=(i+1f)/Arch;
            Vector2 a=o.Arc(t0),b=o.Arc(t1),c=o.Arc(t1,-width),d=o.Arc(t0,-width);
            wood.Face(wall.normal,wall.right,up,wall.At(a.x,a.y,front),wall.At(b.x,b.y,front),wall.At(c.x,c.y,front),wall.At(d.x,d.y,front));
            var centre=(c+d)*.5f;
            wood.Face(wall.right*(o.x-centre.x)+up*(o.Spring-centre.y),wall.normal,up,
                wall.At(c.x,c.y,front),wall.At(d.x,d.y,front),wall.At(d.x,d.y,back),wall.At(c.x,c.y,back));
        }
    }

    void Glaze(Wall wall,Opening o,float depth)
    {
        Vector3 a=wall.At(o.Left,o.low,depth);
        float w=o.width,h=o.high-o.low;
        // The glazing shader takes the position in the pane and the size of the pane.
        this["Glass"].Face(wall.normal,v=>new Vector4(Vector3.Dot(v-a,wall.right)/w,(v.y-a.y)/h,w,h),
            a,a+wall.right*w,a+wall.right*w+up*h,a+up*h);
    }

    void Bar(string finish,Wall wall,Vector2 a,Vector2 b,float width,float back,float front)
    {
        var d=b-a;
        var along=wall.right*d.x+up*d.y;
        var side=(wall.right*-d.y+up*d.x).normalized;
        var c=(a+b)*.5f;
        this[finish].Box(wall.At(c.x,c.y,(back+front)/2),along,side*width,wall.normal*(front-back));
    }

    // White window with a cross. Arched lights have the Y shaped tracery of the real frames.
    void Window(Wall wall,Opening o,bool header=true)
    {
        if(header) Voussoirs(wall,o);
        Sill(wall,o);
        Border("White",wall,o,.055f,-Reveal,-.045f);
        Glaze(wall,o,-.1f);
        void Rail(Vector2 a,Vector2 b,float width=.032f)=>Bar("White",wall,a,b,width,-.1f,-.06f);
        float inner=o.width-.1f;
        if(!o.arched)
        {
            float split=Mathf.Lerp(o.low,o.high,.62f);
            Rail(new(o.x,o.low+.05f),new(o.x,o.high-.05f),.04f);
            Rail(new(o.x-inner/2,split),new(o.x+inner/2,split),.04f);
            return;
        }
        Rail(new(o.x,o.low+.05f),new(o.x,o.Spring),.04f);
        Rail(new(o.x-inner/2,o.Spring),new(o.x+inner/2,o.Spring),.05f);
        foreach(float side in new[]{-1f,1f})
        {
            float r=o.width/2-.03f;
            Rail(new(o.x,o.Spring),new(o.x+side*r*.62f,o.Spring+r*.78f));
        }
        float middle=(o.low+o.Spring)/2;
        if(o.Spring-o.low>.75f) Rail(new(o.x-inner/2,middle),new(o.x+inner/2,middle));
    }

    // A white square cross on the shutters and the mill door.
    void Cross(Wall wall,float x,float y,float size,float depth)
    {
        for(int i=0;i<4;i++)
        {
            var d=new Vector2(Mathf.Cos(i*Mathf.PI/2),Mathf.Sin(i*Mathf.PI/2));
            var s=new Vector2(-d.y,d.x);
            Vector3 P(float along,float across)
            {
                var p=new Vector2(x,y)+(d*along+s*across)*size;
                return wall.At(p.x,p.y,depth);
            }
            this["White"].Face(wall.normal,wall.right,up,P(.1f,-.07f),P(.42f,-.2f),P(.5f,0),P(.42f,.2f),P(.1f,.07f));
        }
        this["White"].Box(wall.At(x,y,depth-.002f),wall.right*size*.16f,up*size*.16f,wall.normal*.006f);
    }

    // The painted hourglass on the hoist doors.
    void Hourglass(Wall wall,float x,float low,float high,float width,float depth)
    {
        float mid=(low+high)/2,w=width/2;
        var white=this["White"];
        white.Face(wall.normal,wall.right,up,wall.At(x-w,low,depth),wall.At(x+w,low,depth),wall.At(x+w*.16f,mid-.06f,depth),wall.At(x-w*.16f,mid-.06f,depth));
        white.Face(wall.normal,wall.right,up,wall.At(x-w,high,depth),wall.At(x+w,high,depth),wall.At(x+w*.16f,mid+.06f,depth),wall.At(x-w*.16f,mid+.06f,depth));
        var disc=new Vector3[14];
        for(int i=0;i<disc.Length;i++)
        {
            float a=i*2*Mathf.PI/disc.Length;
            disc[i]=wall.At(x+Mathf.Cos(a)*.085f,mid+Mathf.Sin(a)*.085f,depth+.003f);
        }
        white.Face(wall.normal,wall.right,up,disc);
    }

    void Boards(string finish,Wall wall,float left,float right,float low,float high,float depth,float pitch=.15f)
    {
        int count=Mathf.Max(1,Mathf.RoundToInt((right-left)/pitch));
        float w=(right-left)/count;
        for(int i=0;i<count;i++)
            this[finish].Box(wall.At(left+w*(i+.5f),(low+high)/2,depth-.02f),wall.right*(w-.012f),up*(high-low),wall.normal*.04f);
        this["Dark"].Face(wall.normal,wall.right,up,wall.At(left,low,depth-.02f),wall.At(right,low,depth-.02f),wall.At(right,high,depth-.02f),wall.At(left,high,depth-.02f));
    }

    // Boards cut to an arched head.
    void ArchedLeaf(Wall wall,Opening o,float depth)
    {
        var outline=new Vector3[Arch+3];
        outline[0]=wall.At(o.Right,o.low,depth);
        outline[1]=wall.At(o.Left,o.low,depth);
        for(int i=0;i<=Arch;i++) { var p=o.Arc((float)i/Arch); outline[i+2]=wall.At(p.x,p.y,depth); }
        this["Red"].Face(wall.normal,up,wall.right,outline);
        for(float x=o.Left+.14f;x<o.Right-.05f;x+=.14f)
        {
            float dx=(x-o.x)/(o.width/2);
            float top=o.Spring+o.width/2*Mathf.Sqrt(Mathf.Max(0,1-dx*dx));
            this["Dark"].Box(wall.At(x,(o.low+top)/2,depth),up*(top-o.low),wall.right*(Mathf.Abs(x-o.x)<.07f?.022f:.009f),wall.normal*.008f);
        }
    }

    void Anchor(Wall wall,float x,float y,float height=.55f)
        => this["Iron"].Box(wall.At(x,y,.012f),up*height,wall.right*.035f,wall.normal*.03f);

    // Everything on the four walls.
    void Walls()
    {
        string Weathered(float y)=>y<.3f?"Base":y<4.26f?"Brick":"Gable";
        (float,float)[] left={(-Half,0),(-Half,Eave),(-Break,BreakY-.13f),(0,Ridge-.12f)};
        (float,float)[] right={(Half,0),(Half,Eave),(Break,BreakY-.13f),(0,Ridge-.12f)};

        // Wheel gable over the race.
        var gable=new Wall(At(0,0,0),U,N);
        var lights=new List<Opening>{new(-1.3f,4.46f,5.4f,.56f,true),new(1.43f,4.46f,5.4f,.56f,true)};
        var hatch=new Opening(2.87f,3.2f,3.68f,.24f);
        var holes=new List<Opening>(lights){hatch};
        Masonry(gable,Weathered,left,right,holes,.3f,4.26f);
        foreach(var o in lights)
        {
            Window(gable,o);
            // A former opening below each window is filled with newer brick.
            this["Gable"].Face(N,U,up,gable.At(o.x-.34f,3.22f,.004f),gable.At(o.x+.34f,3.22f,.004f),gable.At(o.x+.34f,4.2f,.004f),gable.At(o.x-.34f,4.2f,.004f));
            this["Iron"].Box(gable.At(o.x-.1f,4.1f,.05f),U*.14f,up*.1f,N*.12f);
            Anchor(gable,o.x+(o.x<0?.64f:-.74f),5.7f,.46f);
        }
        this["Dark"].Face(N,U,up,gable.At(hatch.Left,hatch.low,-Reveal),gable.At(hatch.Right,hatch.low,-Reveal),gable.At(hatch.Right,hatch.high,-Reveal),gable.At(hatch.Left,hatch.high,-Reveal));
        Anchor(gable,-2.92f,2.55f,.7f);
        Anchor(gable,2.88f,2.45f,.7f);

        // Sluice gear beside the wheel: a rocker in the hatch and two pull rods.
        this["Timber"].Beam(gable.At(2.86f,3.3f,-.1f),gable.At(2.74f,3.12f,.6f),.13f,.14f);
        this["Iron"].Beam(gable.At(2.62f,3.1f,.3f),gable.At(2.62f,.3f,.3f),.035f,.035f);
        this["Iron"].Beam(gable.At(2.98f,3.1f,.36f),gable.At(2.98f,.3f,.36f),.035f,.035f);

        // Long wall with the doors. X runs from the hoist end to the wheel gable.
        float X(float fromGable)=>Length-fromGable;
        var front=new Wall(At(-Half,0,-Length),N,-U);
        var upper=new List<Opening>();
        foreach(float s in new[]{1.5f,3.48f,5.33f}) upper.Add(new(X(s),3.13f,3.95f,.56f));
        var shutters=new List<Opening>{new(X(1.46f),1.28f,2.42f,.66f),new(X(3.78f),1.28f,2.42f,.66f)};
        var arched=new List<Opening>{new(X(9.16f),1.22f,2.5f,.64f,true),new(X(10.8f),1.22f,2.5f,.64f,true),new(X(10.8f),2.95f,3.72f,.42f,true)};
        var door=new Opening(X(5.68f),.02f,2.3f,1.24f,true);
        var hoist=new Opening(X(HoistAt),.02f,2.55f,1.3f,true);
        var loft=new Opening(X(HoistAt),2.78f,Eave,1.02f);
        var all=new List<Opening>(upper){door,hoist,loft};
        all.AddRange(shutters);
        all.AddRange(arched);
        Masonry(front,Weathered,new[]{(0f,0f),(0f,Eave)},new[]{(Length,0f),(Length,Eave)},all,.3f);
        foreach(var o in upper)
        {
            Window(front,o,false);
            // One red shutter is folded back on the side of the wheel. One of the three came down.
            if(o.x==upper[0].x) Boards("Red",front,o.Right+.05f,o.Right+.53f,o.low,o.high,.05f);
        }
        // The third lost its upper hinge and sags away from the window.
        const float sag=.2f;
        Vector2 foot=new(upper[2].Right+.06f,upper[2].low+.03f),rise=new(Mathf.Sin(sag),Mathf.Cos(sag)),aside=new(rise.y,-rise.x);
        for(int i=0;i<3;i++)
        {
            var plank=foot+aside*(.16f*(i+.5f));
            Bar("Red",front,plank,plank+rise*(upper[2].high-upper[2].low),.148f,.01f,.05f);
        }
        foreach(var o in shutters)
        {
            Voussoirs(front,o,.11f);
            Sill(front,o);
            Border("White",front,o,.065f,-Reveal,-.02f);
            Boards("Red",front,o.Left+.065f,o.Right-.065f,o.low+.065f,o.high-.065f,-.04f);
            Cross(front,o.x,(o.low+o.high)/2,.46f,-.034f);
        }
        foreach(var o in arched) Window(front,o);

        Voussoirs(front,door);
        ArchedLeaf(front,door,-.08f);
        foreach(float side in new[]{-1f,1f}) Cross(front,door.x+side*.3f,1.42f,.36f,-.072f);

        // Hoist doors with their hourglass and fan light.
        Voussoirs(front,hoist);
        Border("White",front,hoist,.06f,-Reveal,-.03f);
        float head=hoist.Spring-.02f;
        Bar("Red",front,new(hoist.Left+.05f,head),new(hoist.Right-.05f,head),.12f,-.12f,-.03f);
        Glaze(front,new Opening(hoist.x,head,hoist.high,hoist.width,true),-.1f);
        foreach(float a in new[]{.31f,.69f})
        {
            var p=hoist.Arc(a,-.05f);
            Bar("White",front,new(hoist.x,head+.05f),p,.035f,-.1f,-.05f);
        }
        Boards("Red",front,hoist.x+.005f,hoist.Right-.06f,.06f,head-.05f,-.06f);
        Hourglass(front,hoist.x+.29f,.12f,head-.1f,.5f,-.054f);
        // The left leaf stands ajar, with the dark mill behind it.
        const float ajar=.3f;
        float leaf=hoist.width/2-.07f;
        var swung=new Wall(front.At(hoist.Left+.06f,0,-.06f),front.right*Mathf.Cos(ajar)+front.normal*Mathf.Sin(ajar),front.normal*Mathf.Cos(ajar)-front.right*Mathf.Sin(ajar));
        Boards("Red",swung,0,leaf,.06f,head-.05f,0);
        Hourglass(swung,leaf/2,.12f,head-.1f,.5f,.006f);
        this["Dark"].Face(front.normal,front.right,up,front.At(hoist.Left,.02f,-Reveal),front.At(hoist.x+.02f,.02f,-Reveal),front.At(hoist.x+.02f,head,-Reveal),front.At(hoist.Left,head,-Reveal));
        // Soot above the two round windows beside the mill wheel.
        foreach(var o in new[]{arched[0],arched[1]}) Burnt.Add((front.At(o.x,o.high,.045f),front.normal,new(o.width*.62f,o.x==arched[0].x?.9f:.34f)));
        this["Dark"].Box(front.At(hoist.x,(head+.06f)/2,-.06f),up*(head-.1f),N*.02f,-U*.02f);

        foreach(var (s,y) in new[]{(.62f,2.7f),(2.45f,2.72f),(4.75f,2.72f),(7.1f,2.75f),(9.98f,2.75f),(11.7f,2.75f),(14.4f,2.75f)}) Anchor(front,X(s),y);
        // Plaque between the red shutters, and the downpipe on the building joint.
        this["White"].Box(front.At(X(2.62f),2.05f,.015f),N*.46f,up*.46f,-U*.03f);
        this["Iron"].Beam(front.At(X(7.85f),.05f,.07f),front.At(X(7.85f),Eave-.1f,.07f),.075f,.075f);

        // Far gable. The roof runs on over the annex, so its right side in local U is lower.
        var rear=new Wall(At(0,0,-Length),-U,-N);
        (float,float)[] nearSide={(Half,0),(Half,Eave),(Break,BreakY-.13f),(0,Ridge-.12f)};
        (float,float)[] farSide={(-AnnexSide,0),(-AnnexSide,Lean(AnnexSide)-.13f),(-Break,BreakY-.13f),(0,Ridge-.12f)};
        var rearLights=new List<Opening>{new(1f,1.35f,2.5f,.56f,true),new(-.95f,1.35f,2.5f,.56f,true),new(.1f,3.85f,4.85f,.5f,true)};
        var side0=new Opening(-5.2f,.02f,2.02f,.9f);
        Masonry(rear,y=>y<.3f?"Base":"Brick",farSide,nearSide,new List<Opening>(rearLights){side0},.3f);
        foreach(var o in rearLights) Window(rear,o);
        Border("White",rear,side0,.06f,-Reveal,-.03f);
        Boards("Red",rear,side0.Left+.06f,side0.Right-.06f,.04f,side0.high-.06f,-.05f);
        Anchor(rear,2.35f,2.95f); Anchor(rear,-2.2f,2.95f);

        // Wall towards the stream, then the annex with its own front and long wall.
        var stream=new Wall(At(Half,0,0),-N,U);
        Masonry(stream,Weathered,new[]{(0f,0f),(0f,Eave)},new[]{(AnnexFront,0f),(AnnexFront,Eave)},new List<Opening>(),.3f);
        Anchor(stream,1.6f,2.75f); Anchor(stream,4.4f,2.75f);
        var annex=new Wall(At(0,0,-AnnexFront),U,N);
        var small=new Opening(4.75f,1.42f,2f,.46f);
        float outer=Lean(AnnexSide)-.13f;
        Masonry(annex,Weathered,new[]{(Half,0f),(Half,Lean(Half)-.13f)},new[]{(AnnexSide,0f),(AnnexSide,outer),(Half,Lean(Half)-.13f)},new List<Opening>{small},.3f);
        Window(annex,small);
        var low=new Wall(At(AnnexSide,0,-AnnexFront),-N,U);
        float span=Length-AnnexFront;
        var lowLights=new List<Opening>{new(2.3f,.85f,1.5f,.8f),new(6.9f,.85f,1.5f,.8f)};
        Masonry(low,Weathered,new[]{(0f,0f),(0f,outer)},new[]{(span,0f),(span,outer)},lowLights,.3f);
        foreach(var o in lowLights) Window(low,o,false);
    }

    // Height of the annex roof, which carries on the main slope at a flatter pitch.
    static float Lean(float u)=>BreakY-(u-Break)*.86f;

    void Buttress()
    {
        // A raked buttress leans on the left corner of the wheel gable. Its courses lie across the slope.
        const float top=2.5f,foot=1.12f,deep=.62f;
        var brick=this["Brick"];
        Vector3 a=At(-Half,top,0),b=At(-Half-foot,0,0),c=At(-Half,0,0);
        var fall=(b-a).normalized;
        var across=Vector3.Cross(N,fall).normalized;
        if(Vector3.Dot(across,U)<0) across=-across;
        brick.Face(N,across,-fall,a+N*.004f,b+N*.004f,At(-Half+1.15f,0,.004f));
        brick.Face(-N,U,up,a-N*deep,b-N*deep,c-N*deep);
        brick.Face(-across,N,-fall,a+N*.004f,b+N*.004f,b-N*deep,a-N*deep);
    }

    void Roofs()
    {
        var tiles=this["Tiles"];
        const float front=.13f,back=-Length-.13f,thick=.09f;
        // Run is measured from the ridge. Tile rows follow the slope.
        void Slope(float side,float u0,float y0,float u1,float y1,float n0,float n1,bool eave)
        {
            Vector3 a=At(side*u0,y0,n0),b=At(side*u0,y0,n1),c=At(side*u1,y1,n1),d=At(side*u1,y1,n0);
            var fall=(d-a).normalized;
            var normal=Vector3.Cross(N,fall);
            if(normal.y<0) normal=-normal;
            tiles.Face(normal,N,-fall,a,b,c,d);
            var drop=normal*thick;
            this["Timber"].Face(-normal,N,-fall,a-drop,b-drop,c-drop,d-drop);
            if(!eave) return;
            tiles.Face(U*side,N,up,c,d,d-drop,c-drop);
            tiles.Face(-N,fall,normal,a,d,d-drop,a-drop);
            tiles.Face(N,fall,normal,b,c,c-drop,b-drop);
        }
        const float end=3.86f;
        float endY=BreakY-(end-Break)*.78f;
        Slope(-1,0,Ridge,Break,BreakY,back,front,false);
        // The eave stops on both sides of the loading door.
        Slope(-1,Break,BreakY,end,endY,back,-HoistAt-.56f,true);
        Slope(-1,Break,BreakY,end,endY,-HoistAt+.56f,front,true);
        // The giant root came down here and broke the roof open on the side of the meadow.
        const float torn=.75f,hole0=-4.5f,hole1=-.95f;
        float tornY=Mathf.Lerp(Ridge,BreakY,torn/Break);
        Slope(1,0,Ridge,torn,tornY,back,front,false);
        Slope(1,torn,tornY,Break,BreakY,back,hole0,false);
        Slope(1,torn,tornY,Break,BreakY,hole1,front,false);
        {
            Vector3 head=At(torn,tornY,0),foot=At(Break,BreakY,0),fall=(foot-head).normalized,skin=Vector3.Cross(fall,N);
            if(skin.y<0) skin=-skin;
            float long_=(foot-head).magnitude;
            Vector3 Q(float down,float n,float off)=>head+fall*down+N*n+skin*off;
            this["Dark"].Box(Q(long_/2,(hole0+hole1)/2,-.62f),fall*(long_+.7f),skin*.03f,N*(hole1-hole0+.7f));
            var dice=new System.Random(1702);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)dice.NextDouble());
            // Bare rafters, two of them snapped.
            for(int i=0;i<6;i++)
            {
                float n=Mathf.Lerp(hole0+.3f,hole1-.3f,i/5f),stop=i is 2 or 4?long_*(.35f+.05f*i):long_+.05f;
                this["Timber"].Beam(Q(-.1f,n,-.12f),Q(stop,n,i is 2 or 4?-.34f:-.12f),.11f,.15f);
            }
            foreach(float down in new[]{.55f,1.5f,2.6f})
                this["Timber"].Beam(Q(down,hole0-.05f,-.02f),Q(down+R(-.06f,.06f),Mathf.Lerp(hole0,hole1,R(.3f,.8f)),-.05f),.05f,.035f);
            // Tiles hang loose all around the edge, and a heap lies below the eave.
            void Tile(Vector3 p,Quaternion turn)=>tiles.Box(p,turn*N*.24f,turn*skin*.025f,turn*fall*.34f);
            for(int i=0;i<26;i++)
            {
                float side=i%2==0?hole0:hole1,down=(i+.5f)/26*long_;
                Tile(Q(down,side+(side==hole0?1:-1)*R(-.05f,.17f),R(.02f,.06f)),Quaternion.AngleAxis(R(-24,24),skin)*Quaternion.AngleAxis(R(-10,10),N));
            }
            for(int i=0;i<11;i++) Tile(Q(R(-.02f,.14f),Mathf.Lerp(hole0,hole1,(i+.5f)/11),R(.01f,.06f)),Quaternion.AngleAxis(R(-20,20),skin));
            for(int i=0;i<34;i++)
            {
                float reach=R(0,1)*R(0,1);
                Tile(At(Half+.4f+1.1f*reach,.03f+.26f*(1-reach)*R(.2f,1),R(-4.7f,-1.1f)),Quaternion.Euler(R(0,360),R(0,360),R(-25,25)));
            }
        }
        Slope(1,Break,BreakY,end,endY,-AnnexFront+.13f,front,true);
        float lean=AnnexSide+.28f;
        Slope(1,Break,BreakY,lean,Lean(lean),back,-AnnexFront+.13f,true);

        // Overlapping ridge tiles.
        for(float n=front;n>back+.1f;n-=.36f)
            for(int i=0;i<6;i++)
            {
                float a0=(i-.6f)*Mathf.PI/4.8f,a1=(i+.4f)*Mathf.PI/4.8f,r=.135f;
                float end0=Mathf.Max(n-.385f,back);
                Vector3 P(float a,float along,float grow)=>At(-Mathf.Cos(a)*(r+grow),Ridge-.1f+Mathf.Sin(a)*(r+grow),along);
                float am=(a0+a1)/2;
                tiles.Face(-U*Mathf.Cos(am)+up*Mathf.Sin(am),N,up,P(a0,n,.014f),P(a1,n,.014f),P(a1,end0,0),P(a0,end0,0));
            }

        // Red barge boards with a white top lath, on both gables and on the annex.
        void Verge(float side,float u0,float y0,float u1,float y1,float n,float face)
        {
            Vector3 a=At(side*u0,y0+.03f,n),b=At(side*u1,y1+.03f,n);
            var fall=(b-a).normalized;
            var square=Vector3.Cross(N,fall);
            if(square.y<0) square=-square;
            const float depth=.3f;
            this["Trim"].Box((a+b)/2-square*depth/2,b-a+fall*.07f,square*depth,N*.05f);
            this["White"].Box((a+b)/2+square*.012f+N*face*.012f,b-a+fall*.07f,square*.026f,N*.085f);
        }
        foreach(var (n,face) in new[]{(front+.02f,1f),(back-.02f,-1f)})
        {
            foreach(float side in new[]{-1f,1f})
            {
                Verge(side,0,Ridge,Break,BreakY,n,face);
                if(side<0 || face>0) Verge(side,Break,BreakY,end,endY,n,face);
                else Verge(side,Break,BreakY,lean,Lean(lean),n,face);
            }
            Finial(At(0,Ridge-.4f,n+face*.05f),U,1.12f);
        }
        Verge(1,Half,Lean(Half),lean,Lean(lean),-AnnexFront+.15f,1);
        // Purlin ends under the front verge.
        foreach(var (u,y) in new[]{(1.0f,7f),(1.95f,5.85f),(3.12f,4.36f)})
            foreach(float side in new[]{-1f,1f}) this["Timber"].Box(At(side*u,y-.08f,.04f),U*.12f,up*.12f,N*.2f);
    }

    void Finial(Vector3 foot,Vector3 across,float height)
    {
        var white=this["White"];
        var depth=Vector3.Cross(across,up).normalized;
        float s=height/1.12f;
        white.Box(foot+up*.33f*s,up*.66f*s,across*.13f*s,depth*.05f);
        white.Box(foot+up*.7f*s,up*.09f*s,across*.2f*s,depth*.07f);
        Vector3 a=foot+up*.74f*s-across*.05f*s,b=foot+up*.74f*s+across*.05f*s,c=foot+up*height;
        foreach(float side in new[]{-1f,1f}) white.Face(depth*side,across,up,a+depth*side*.02f,b+depth*side*.02f,c);
        white.Face(-across,depth,up,a-depth*.02f,a+depth*.02f,c);
        white.Face(across,depth,up,b-depth*.02f,b+depth*.02f,c);
    }

    // The hoist loft breaks through the eave and hangs over the loading doors.
    void Dormer()
    {
        const float s=HoistAt,half=.86f,out_=1.3f,ridge=6.72f,eave=5.72f,verge=1.2f;
        float pitch=(ridge-eave)/verge;
        Vector3 P(float along,float y,float outwards)=>At(-Half-outwards,y,-s+along);
        // Where a height meets the main roof, measured inwards from the wall.
        float Meet(float y)=>Half-(Ridge-y)*Break/(Ridge-BreakY);
        var tiles=this["Tiles"];
        foreach(float side in new[]{-1f,1f})
        {
            var normal=(up*verge+N*side*(ridge-eave)).normalized;
            var fall=(N*side*verge-up*(ridge-eave)).normalized;
            Vector3 a=P(0,ridge,out_),b=P(side*verge,eave,out_),c=P(side*verge,eave,-Meet(eave)-.05f),d=P(0,ridge,-Meet(ridge)-.05f);
            tiles.Face(normal,U,-fall,a,b,c,d);
            this["Timber"].Face(-normal,U,-fall,a-normal*.08f,b-normal*.08f,c-normal*.08f,d-normal*.08f);
            tiles.Face(N*side,U,up,b,c,c-normal*.08f,b-normal*.08f);
            tiles.Face(-U,fall,normal,a,b,b-normal*.08f,a-normal*.08f);
            // Red cheeks above the main roof.
            var cheek=this["Red"];
            float reach=Meet(eave)+.05f;
            cheek.Face(N*side,up,U,P(side*half,Eave-.05f,.02f),P(side*half,eave+(verge-half)*pitch-.08f,.02f),P(side*half,eave+(verge-half)*pitch-.08f,-reach-.3f),P(side*half,Eave-.05f,-reach-.3f));
            for(float i=.14f;i<1.05f;i+=.14f)
                this["Dark"].Box(P(side*half,5.05f,.02f-i),up*1.5f,U*.012f,N*.012f);
            // Struts from the door posts to the overhang.
            this["White"].Beam(P(side*.56f,4.3f,.04f),P(side*.72f,eave+.2f,out_-.2f),.085f,.1f);
            this["White"].Beam(P(side*.8f,eave+.2f,-.1f),P(side*.8f,eave+.2f,out_-.02f),.09f,.11f);
            // Barge board of the overhang.
            Vector3 top=P(0,ridge+.03f,out_+.03f),low=P(side*verge,eave+.03f,out_+.03f);
            this["Trim"].Box((top+low)/2-normal*.09f,low-top,normal*.18f,U*.04f);
        }
        // Boarded gable of the overhang and the wall behind it.
        void Gable(float outwards,float y0)
        {
            this["Dark"].Face(-U,N,up,P(-.93f,y0,outwards-.02f),P(.93f,y0,outwards-.02f),P(0,ridge-.12f,outwards-.02f));
            for(int i=-6;i<6;i++)
            {
                float x0=i*.16f,x1=x0+.15f;
                float h0=ridge-.1f-Mathf.Abs(x0)*pitch,h1=ridge-.1f-Mathf.Abs(x1)*pitch;
                if(Mathf.Min(h0,h1)<y0) continue;
                this["Trim"].Face(-U,up,N,P(x0,y0,outwards),P(x1,y0,outwards),P(x1,h1,outwards),P(x0,h0,outwards));
                this["Trim"].Face(U,up,N,P(x0,y0,outwards-.03f),P(x1+.01f,y0,outwards-.03f),P(x1+.01f,h1,outwards-.03f),P(x0,h0,outwards-.03f));
            }
        }
        Gable(out_-.01f,eave+.05f);
        this["Trim"].Box(P(0,eave+.06f,out_-.02f),N*1.9f,up*.12f,U*.05f);
        this["Timber"].Beam(P(0,ridge-.32f,-.2f),P(0,ridge-.32f,out_+.22f),.12f,.15f);
        this["Iron"].Box(P(0,ridge-.5f,out_+.14f),up*.26f,N*.05f,U*.05f);
        Finial(P(0,ridge-.18f,out_+.07f),N,.62f);

        // Tall white loading frame from the first floor to the dormer.
        var wall=new Wall(At(-Half,0,-Length),N,-U);
        const float sill=2.78f;
        float x=Length-s;
        foreach(float side in new[]{-1f,1f})
        {
            this["White"].Box(wall.At(x+side*.47f,(sill+eave+.2f)/2,.01f),up*(eave+.2f-sill),N*.1f,U*.16f);
            Boards("Red",wall,side<0?x-half-.008f:x+.52f,side<0?x-.52f:x+half+.008f,Eave-.05f,eave+.24f,.02f);
        }
        this["White"].Box(wall.At(x,sill+.05f,.01f),N*.84f,up*.1f,U*.18f);
        this["White"].Box(wall.At(x,eave+.16f,.01f),N*.84f,up*.1f,U*.16f);
        Boards("Red",wall,x-.42f,x+.42f,sill+.1f,eave+.11f,-.02f);
        this["Red"].Face(-U,up,N,wall.At(x-half,eave+.2f,0),wall.At(x+half,eave+.2f,0),wall.At(x,ridge-.1f,0));
        Hourglass(wall,x,sill+.2f,eave-.35f,.62f,-.012f);
    }

    void Wheel()
    {
        var hub=At(WheelU,WheelY,WheelN);
        Vector3 P(float angle,float radius,float axial)
            => hub+U*(Mathf.Sin(angle)*radius)+up*(Mathf.Cos(angle)*radius)+N*axial;
        const int paddles=32,steps=4;
        var wood=this["Paddle"];
        var iron=this["Rust"];
        var loose=new System.Random(8);
        for(int i=0;i<paddles;i++)
        {
            float at=i*2*Mathf.PI/paddles;
            // The giant root grew through this side and jammed the wheel. It broke these blades.
            if(Mathf.Sin(at)*2.2f+WheelU is > -2.5f and < -.95f) continue;
            // Blades lean back and curl towards their tips.
            Vector3 Q(int k,float axial,float lift)
            {
                float t=(float)k/steps;
                float r=Mathf.Lerp(Rim-.02f,Tip,t);
                return P(at-.03f*t-.085f*t*t+lift/r,r,axial);
            }
            for(int k=0;k<steps;k++)
            {
                Vector3 a=Q(k,-WheelHalf,0),b=Q(k,WheelHalf,0),c=Q(k+1,WheelHalf,0),d=Q(k+1,-WheelHalf,0);
                Vector3 e=Q(k,-WheelHalf,.03f),f=Q(k,WheelHalf,.03f),g=Q(k+1,WheelHalf,.03f),h=Q(k+1,-WheelHalf,.03f);
                var turn=e-a;
                var rise=(d-a).normalized;
                wood.Face(-turn,N,rise,a,b,c,d);
                wood.Face(turn,N,rise,e,f,g,h);
                wood.Face(N,rise,turn.normalized,b,c,g,f);
                wood.Face(-N,rise,turn.normalized,a,d,h,e);
                if(k==steps-1) wood.Face(rise,N,turn.normalized,d,c,g,h);
                if(k==0) wood.Face(-rise,N,turn.normalized,a,b,f,e);
            }
            // Brackets that carry each blade on the two rims.
            foreach(float side in new[]{-1f,1f})
            {
                Vector3 p=P(at,Rim-.12f,side*.3f),q=P(at-.05f,Rim+.3f,side*.3f);
                iron.Box((p+q)/2,q-p,Vector3.Cross(q-p,N).normalized*.07f,N*.05f);
            }
        }
        for(int i=0;i<4;i++)
        {
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)loose.NextDouble());
            var turn=Quaternion.Euler(R(-4,9),R(0,360),R(-7,7));
            wood.Box(At(WheelU-3.1f+i*.62f,.10f+.03f*i,2.3f+R(-.35f,.5f)),turn*Vector3.right*.84f,turn*up*.035f,turn*Vector3.forward*R(.45f,.7f));
        }
        const int segments=64;
        foreach(float side in new[]{-1f,1f})
            for(int i=0;i<segments;i++)
            {
                float a=i*2*Mathf.PI/segments,b=(i+1)*2*Mathf.PI/segments,m=(a+b)/2;
                const float inner=Rim-.13f;
                float n0=side*.3f-.035f,n1=side*.3f+.035f;
                var radial=U*Mathf.Sin(m)+up*Mathf.Cos(m);
                var tangent=U*Mathf.Cos(m)-up*Mathf.Sin(m);
                iron.Face(N,tangent,radial,P(a,inner,n1),P(b,inner,n1),P(b,Rim,n1),P(a,Rim,n1));
                iron.Face(-N,tangent,radial,P(a,inner,n0),P(b,inner,n0),P(b,Rim,n0),P(a,Rim,n0));
                iron.Face(radial,tangent,N,P(a,Rim,n0),P(b,Rim,n0),P(b,Rim,n1),P(a,Rim,n1));
                iron.Face(-radial,tangent,N,P(a,inner,n0),P(b,inner,n0),P(b,inner,n1),P(a,inner,n1));
            }
        // Eight pairs of iron rods from the hub flanges to the rims.
        for(int i=0;i<8;i++)
        {
            float a=(i+.35f)*Mathf.PI/4;
            foreach(float side in new[]{-1f,1f})
            {
                Vector3 p=P(a-.35f*side,.24f,side*.16f),q=P(a,Rim-.07f,side*.3f);
                this["Iron"].Box((p+q)/2,q-p,Vector3.Cross(q-p,N).normalized*.045f,N*.045f);
            }
        }
        void Drum(string finish,float radius,float n0,float n1,int sides)
        {
            var cap=new Vector3[sides];
            for(int i=0;i<sides;i++)
            {
                float a=i*2*Mathf.PI/sides,b=(i+1)*2*Mathf.PI/sides,m=(a+b)/2;
                cap[i]=P(a,radius,n1);
                this[finish].Face(U*Mathf.Sin(m)+up*Mathf.Cos(m),N,up,P(a,radius,n0),P(b,radius,n0),P(b,radius,n1),P(a,radius,n1));
            }
            this[finish].Face(N,U,up,cap);
            for(int i=0;i<sides;i++) cap[i]+=N*(n0-n1);
            this[finish].Face(-N,U,up,cap);
        }
        Drum("Iron",.11f,-WheelN-.05f,.72f,10);
        Drum("Timber",.24f,-.34f,.34f,12);
        foreach(float side in new[]{-1f,1f}) Drum("Iron",.33f,side*.16f-.03f,side*.16f+.03f,16);
        // The outer bearing sits on a brick pier at the far bank.
        this["Base"].Box(At(WheelU,.33f,1.45f),U*.55f,up*.72f,N*.3f);
        this["Timber"].Box(At(WheelU,.77f,1.42f),U*.42f,up*.16f,N*.3f);
        Solids.Add(("Wheel",At(WheelU,1.7f,WheelN+.05f),new(4.95f,3.5f,1.5f),N));
        this["Dark"].Box(At(WheelU,WheelY,.01f),U*.5f,up*.5f,N*.04f);
    }

    // Weathered posts with two or three rails. The finish names the paint.
    void Fence(string finish,float height,int rails,float spacing,bool cap,bool solid,params Vector3[] line)
    {
        var wood=this[finish];
        for(int i=1;i<line.Length;i++)
        {
            Vector3 a=line[i-1],b=line[i];
            var along=(b-a).normalized;
            var side=Vector3.Cross(up,along);
            float length=(b-a).magnitude;
            int bays=Mathf.Max(1,Mathf.RoundToInt(length/spacing));
            for(int j=i==1?0:1;j<=bays;j++)
                wood.Box(Vector3.Lerp(a,b,(float)j/bays)+up*height/2,up*(height+.02f*(j%2)),along*.115f,side*.115f);
            for(int j=0;j<rails;j++)
            {
                float y=height*(cap?(j+.55f)/rails:(j+.72f)/rails);
                wood.Box((a+b)/2+up*y+side*.075f,along*(length+.12f),up*.13f,side*.04f);
            }
            if(cap) wood.Box((a+b)/2+up*(height+.025f),along*(length+.16f),side*.16f,up*.05f);
            if(solid) Solids.Add(("Rail",(a+b)/2+up*(height/2+.1f),new(.16f,height+.2f,length),along));
        }
    }

    // Rail-mounted details share the mill meshes and keep the bridge decks clear.
    void Lifebuoy(Vector3 centre,Vector3 along)
    {
        along.Normalize();
        Vector3 side=Vector3.Cross(up,along);
        centre+=side*.17f+up*.77f;
        this["Iron"].Box(centre-side*.09f,along*.08f,up*.55f,side*.12f);
        Vector3 Rim(float a)=>centre+.30f*(along*Mathf.Cos(a)+up*Mathf.Sin(a));
        for(int i=0;i<24;i++)
        {
            float a=i*Mathf.PI/12;
            this[i%6<2?"White":"Red"].Beam(Rim(a-.015f),Rim(a+.277f),.105f,.105f);
        }
    }
    void FlowerBox(Vector3 centre,Vector3 along)
    {
        along.Normalize();
        Vector3 side=Vector3.Cross(up,along);
        centre+=up*.91f+side*.20f;
        this["Timber"].Box(centre,along*1.14f,up*.23f,side*.25f);
        this["Dark"].Box(centre+up*.12f,along*1.17f,up*.045f,side*.27f);
        for(int s=-1;s<=1;s+=2)
            this["Iron"].Box(centre+along*(s*.42f),along*.045f,up*.26f,side*.29f);
        for(int i=0;i<17;i++)
        {
            Vector3 foot=centre+along*((i-8)*.061f)+up*.13f;
            Vector3 tip=foot+up*(.11f+i*7%5*.027f)+side*(i%2==0?.09f:-.09f);
            // Nobody watered them: bare stems that hang over the edge.
            tip+=side*((i%2==0?.05f:-.05f)*(1+i%3))-up*(.05f*(i%4));
            this["Paddle"].Beam(foot,tip,.013f,.013f);
            if(i%3!=0) this["Paddle"].Beam(tip,tip+side*(i%2==0?.07f:-.07f)-up*.07f,.011f,.011f);
        }
    }
    void Yard()
    {
        Vector3 rail=new(5.45f,0,6.2f);
        Lifebuoy(new(40.875f,0,-124.95f),rail);
        FlowerBox(new(39.35f,0,-126.68f),rail);
        FlowerBox(new(42.4f,0,-123.22f),rail);
        Lifebuoy(new(3.21f,0,-97.27f),new(-4.82f,0,-3.94f));
        FlowerBox(new(4.75f,0,-96.01f),new(-4.82f,0,-3.94f));
        // Paddock fence between the mill corner and the road, along the brick quay.
        Vector3 corner=new(38.15f,0,-128.05f),road=new(43.6f,0,-121.85f);
        Fence("Timber",1.02f,2,2.1f,false,true,corner,road);
        this["Base"].Box((corner+road)/2+N*.3f+up*.03f,road-corner,up*.16f,N*.24f);

        // Bridge over the tail of the race, along the right side of the wheel.
        Fence("Bridge",1.05f,2,1.4f,true,true,new(31.3f,0,-132.95f),new(32.2f,0,-133.83f));
        Fence("Bridge",1.05f,2,1.3f,true,true,new(29.6f,0,-134.2f),new(32.55f,0,-137.05f));

        // Footbridge at the pond. The deck widens to a platform over the water.
        Fence("Bridge",1.08f,2,1.5f,true,true,new(5.62f,0,-95.3f),new(.8f,0,-99.24f));
        Fence("Bridge",1.08f,2,1.5f,true,true,new(6.72f,0,-96.7f),new(7.45f,0,-97.86f),new(3.05f,0,-101.42f),new(1.95f,0,-100.62f));
        // Side beams close the gap under the boards.
        var beam=this["Bridge"];
        void Side(Vector3 a,Vector3 b)=>beam.Box((a+b)/2+up*.06f,b-a,up*.15f,Vector3.Cross(up,(b-a).normalized)*.12f);
        Side(new(5.55f,0,-95.42f),new(.72f,0,-99.4f));
        Side(new(7.52f,0,-97.86f),new(3.03f,0,-101.5f));
        Planks(new(6.54f,0,-96.63f),new(1.93f,0,-100.42f),3f);

        // Small bridge beside Tôntje d'n Dwerg.
        Fence("Bridge",1.05f,2,1.2f,true,true,new(16.57f,0,-140.16f),new(17.77f,0,-139.41f));
        Fence("Bridge",1.05f,2,1.2f,true,true,new(17.43f,0,-141.54f),new(18.63f,0,-140.79f));
        Planks(new(18.2f,0,-140.1f),new(17f,0,-140.85f),1.62f);
        Bench();
    }

    void Planks(Vector3 a,Vector3 b,float width)
    {
        var along=(b-a).normalized;
        var side=Vector3.Cross(up,along);
        float length=(b-a).magnitude;
        int count=Mathf.RoundToInt(length/.16f);
        for(int i=0;i<count;i++)
            this["Bridge"].Box(a+along*(length*(i+.5f)/count)+up*(.14f+.004f*(i*7%3)),side*width,along*(length/count-.012f),up*.035f);
    }

    // Bench of the bronze dwarf. He sits on the end away from the bridge.
    internal static readonly Vector3 BenchEnd=new(23f,0,-137f), BenchFoot=new(20.1f,0,-138.9f);
    internal const float BenchTop=.47f,BenchWidth=.86f;
    void Bench()
    {
        var along=(BenchFoot-BenchEnd).normalized;
        var side=Vector3.Cross(up,along);
        float length=(BenchFoot-BenchEnd).magnitude;
        for(int i=0;i<5;i++)
        {
            float x=(i-2)*.176f;
            // The dwarf sits on a metal end, the long part is weathered wood.
            this["BenchSteel"].Box(BenchEnd+along*.36f+side*x+up*(BenchTop-.025f),along*.7f,side*.155f,up*.05f);
            this["BenchTimber"].Box(BenchEnd+along*(.73f+(length-.73f)/2)+side*x+up*(BenchTop-.025f),along*(length-.73f),side*.155f,up*.05f);
        }
        foreach(float s in new[]{-1f,1f})
        {
            foreach(float y in new[]{.12f,.4f})
                this["BenchSteel"].Box(BenchEnd+along*length/2+side*s*.39f+up*y,along*(length-.06f),up*.06f,side*.05f);
            foreach(float t in new[]{.04f,.8f,length-.04f})
                this["BenchSteel"].Box(BenchEnd+along*t+side*s*.39f+up*.215f,up*.43f,along*.06f,side*.06f);
        }
        foreach(float t in new[]{.04f,length-.04f})
            foreach(float y in new[]{.12f,.4f})
                this["BenchSteel"].Box(BenchEnd+along*t+up*y,side*.76f,up*.06f,along*.05f);
        // Taller than a jump, so nobody can stand on the bench or on the statue.
        Solids.Add(("Dwarf bench",BenchEnd+along*length/2+up*1.3f,new(BenchWidth+.1f,2.6f,length+.1f),along));
    }

    internal Watermill()
    {
        Walls();
        Buttress();
        Roofs();
        Dormer();
        Wheel();
        Yard();
    }

    // Beech hedge between the road and the pond, from the footbridge path to the paddock.
    internal static readonly Vector3[] Hedge={
        new(17.1f,0,-88.2f),new(20.9f,0,-93.4f),new(24.1f,0,-96.7f),new(27.5f,0,-101.1f),new(29.7f,0,-104.4f),
        new(36.9f,0,-112.6f),new(43.9f,0,-120.8f)};
    // Low growth on the bank across the pond.
    internal static readonly Vector3[] West={new(3.6f,0,-102.4f),new(8,0,-105.8f),new(15.9f,0,-110.8f),new(20.6f,0,-122.5f)};
    // Reeds on the island shore below the wheel. Two rows follow this line.
    internal static readonly Vector3[] Reeds={
        new(17.6f,0,-132.2f),new(24.5f,0,-126.9f),new(30.9f,0,-122.2f),new(33f,0,-121.6f)};
}
