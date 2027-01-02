using UnityEngine;
using System;
using System.Collections.Generic;

// Builds the meshes of the kermis. Every painted part, print and plush shares one printed sheet
// (Resources/Atlases/Kermis, drawn by tools/fair), so a whole attraction takes a few draw calls.
sealed class FairKit
{
    // The plain paints on the bottom rows of the sheet, in the same order.
    internal enum Hue
    {
        White,Cream,Steel,Dark,Maroon,Pink,Red,Yellow,Orange,Blue,Teal,Purple,Green,Wood,Gold,Navy,
        Amber,RedLamp,WhiteLamp,BlueLamp,VioletLamp,Tan,Rose,Lemon,Sky,Brown,Toffee,Night,Silver,Plank,Grey,Black
    }
    // Painted never shines. The others light up with the power: prints and prizes softly, tent
    // cloth faintly, and the bulbs in two groups that take turns. Worn is the scratched and dirty
    // paint of the seats, on its own sheet.
    internal enum Coat {Painted,Backlit,Cloth,LampsA,LampsB,Worn}
    // The cells of Resources/Atlases/KermisWorn, four to the row, drawn by tools/fair/worn.py.
    static readonly Hue[] WornHues=
    {
        Hue.White,Hue.Red,Hue.Brown,Hue.Yellow,Hue.Cream,Hue.Teal,Hue.Dark,Hue.Pink,
        Hue.Purple,Hue.Orange,Hue.Blue,Hue.Gold,Hue.Black,Hue.Silver,Hue.Plank,Hue.Green
    };

    // Drawings on the sheet, in pixels from the top left.
    internal static readonly Rect
        CarsBand=new(0,0,1536,176),CarsCrown=new(0,176,1536,112),CarsSign=new(0,288,1024,240),CarsWall=new(1024,288,1024,240),
        ClawLeft=new(0,528,768,300),ClawRight=new(768,528,768,300),
        West=new(0,828,1024,300),WestCounter=new(1024,828,1024,200),Cards=new(1536,528,256,256),Caps=new(1792,528,256,256),
        Diamonds=new(1536,784,512,44),Wheel=new(1792,1028,256,256),
        Beach=new(0,1128,1792,300),Palms=new(0,1428,1792,120),
        Oliebollen=new(0,1548,1024,150),Snoep=new(1024,1548,1024,150),Touw=new(0,1698,1024,150),Vis=new(1024,1698,1024,150),
        FishMenu=new(1536,0,512,46),Stripes=new(1536,50,512,46),Counter=new(1536,100,512,184),
        TentSign=new(0,1848,1024,136),Rounding=new(1024,1848,512,128),
        Tread=new(1536,1848,128,128),Shutter=new(1664,1848,128,128),Pellets=new(1792,1848,128,128),BarBoard=new(1920,1848,128,128),
        TentWindow=new(1792,1284,256,264);
    internal static Rect Plate(int i)=>new(1024+i*192,1028,192,64);

    sealed class Batch
    {
        internal readonly List<Vector3> points=new(),normals=new();
        internal readonly List<Vector2> uv=new();
        internal readonly List<int> faces=new();
    }
    const float SheetSize=2048;
    readonly Material[] coats;
    readonly Dictionary<(Transform,Coat),Batch> batches=new();
    // Everything is placed inside this attraction, and within it in the frame set by Place.
    internal Transform Root;
    Vector3 origin;
    Quaternion turn=Quaternion.identity;

    internal FairKit(Material[] coats){this.coats=coats;}
    internal void Place(Vector3 at,float yaw=0){origin=at;turn=Quaternion.Euler(0,yaw,0);}
    internal void Place(Vector3 at,Quaternion rotation){origin=at;turn=rotation;}
    internal void Place(){origin=Vector3.zero;turn=Quaternion.identity;}

    // Without power for good: nothing of this attraction lights up with the rest.
    internal bool Dead;
    Batch In(Coat coat)
    {
        if(Dead && coat is (Coat.Backlit or Coat.LampsA or Coat.LampsB)) coat=Coat.Painted;
        if(!batches.TryGetValue((Root,coat),out var batch)) batches[(Root,coat)]=batch=new();
        return batch;
    }
    static Vector2 Paint(Hue hue)=>new(((int)hue%32*64+32)/SheetSize,1-(1984+32)/SheetSize);
    // A cell holds about this many metres of worn paint. Its lower edge is muddy.
    const float WornSize=1.2f;
    static Vector2 Wear(Hue hue,float u,float v)
    {
        int cell=Array.IndexOf(WornHues,hue);
        if(cell<0) throw new ArgumentException($"No worn paint for {hue}");
        return new((cell%4+.015f+.97f*u)*.25f,1-(cell/4+.985f-.97f*v)*.25f);
    }
    int wornParts;
    // Another piece of the cell for every part, so that no two seats have the same scratches.
    Vector2 Piece(float width,float height,bool muddy)
    {
        wornParts++;
        return new(wornParts*.618f%1*(1-width),muddy?0:Mathf.Lerp(Mathf.Min(.2f,1-height),1-height,wornParts*.755f%1));
    }
    // Slightly inside the drawing, so that its neighbours never bleed in.
    static Vector2 On(Rect art,float u,float v)
        =>new((art.x+3+(art.width-6)*u)/SheetSize,1-(art.y+3+(art.height-6)*(1-v))/SheetSize);

    int Point(Batch batch,Vector3 p,Vector3 n,Vector2 uv)
    {
        batch.points.Add(origin+turn*p);
        batch.normals.Add(turn*n);
        batch.uv.Add(uv);
        return batch.points.Count-1;
    }
    // A flat four-sided face that looks towards the given normal.
    void Face(Batch batch,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,Vector2 ua,Vector2 ub,Vector2 uc,Vector2 ud)
    {
        int i=Point(batch,a,n,ua);
        Point(batch,b,n,ub);Point(batch,c,n,uc);Point(batch,d,n,ud);
        var seen=Vector3.Cross(b-a,c-a)+Vector3.Cross(c-a,d-a);
        batch.faces.AddRange(Vector3.Dot(seen,n)>=0?new[]{i,i+1,i+2,i,i+2,i+3}:new[]{i,i+2,i+1,i,i+3,i+2});
    }

    // ---- Solid shapes in one paint.
    internal void Box(Hue hue,Vector3 centre,Vector3 size,Coat coat=Coat.Painted)=>Box(hue,centre,size,Quaternion.identity,coat);
    internal void Box(Hue hue,Vector3 centre,Vector3 size,Quaternion rotation,Coat coat=Coat.Painted)
    {
        var batch=In(coat);
        var uv=Paint(hue);
        var x=rotation*Vector3.right*(size.x*.5f);
        var y=rotation*Vector3.up*(size.y*.5f);
        var z=rotation*Vector3.forward*(size.z*.5f);
        void Side(Vector3 n,Vector3 a,Vector3 b)
            =>Face(batch,centre+n-a-b,centre+n+a-b,centre+n+a+b,centre+n-a+b,n.normalized,uv,uv,uv,uv);
        Side(x,y,z);Side(-x,y,z);Side(y,x,z);Side(-y,x,z);Side(z,x,y);Side(-z,x,y);
    }
    // A closed skin through rings of points, with soft shading. It may start or end in one point.
    void Skin(Hue hue,Vector3[][] rings,Coat coat,bool muddy=false)
    {
        int rows=rings.Length,n=rings[0].Length;
        var middle=Vector3.zero;
        foreach(var ring in rings) foreach(var p in ring) middle+=p;
        middle/=rows*n;
        var normals=new Vector3[rows,n];
        float outward=0;
        for(int i=0;i+1<rows;i++)
            for(int j=0;j<n;j++)
            {
                int k=(j+1)%n;
                Vector3 a=rings[i][j],b=rings[i+1][j],c=rings[i+1][k],d=rings[i][k];
                var face=Vector3.Cross(c-a,d-b);
                outward+=Vector3.Dot(face,(a+b+c+d)*.25f-middle);
                normals[i,j]+=face;normals[i+1,j]+=face;normals[i+1,k]+=face;normals[i,k]+=face;
            }
        float flip=outward<0?-1:1;
        var batch=In(coat);
        // Worn paint runs along the skin, and there and back around it, so that it has no seam.
        var along=new float[rows];
        float around=0;
        Vector2 piece=default,size=default;
        if(coat==Coat.Worn)
        {
            for(int i=0;i<rows;i++)
            {
                float girth=0;
                for(int j=0;j<n;j++)
                {
                    girth+=(rings[i][(j+1)%n]-rings[i][j]).magnitude;
                    if(i>0) along[i]+=(rings[i][j]-rings[i-1][j]).magnitude/n;
                }
                if(i>0) along[i]+=along[i-1];
                around=Mathf.Max(around,girth);
            }
            size=new(Mathf.Min(1,around*.5f/WornSize),Mathf.Min(1,along[rows-1]/WornSize));
            piece=Piece(size.x,size.y,muddy);
        }
        Vector2 At(int i,int j)=>coat!=Coat.Worn?Paint(hue)
            :Wear(hue,piece.x+size.x*(1-Mathf.Abs(1-2f*j/n)),piece.y+size.y*along[i]/along[rows-1]);
        var tips=new bool[rows];
        int start=batch.points.Count;
        for(int i=0;i<rows;i++)
        {
            var whole=Vector3.zero;
            for(int j=0;j<n;j++) whole+=normals[i,j];
            tips[i]=(rings[i][0]-rings[i][n/2]).sqrMagnitude<1e-9f;
            for(int j=0;j<n;j++) Point(batch,rings[i][j],((tips[i]?whole:normals[i,j])*flip).normalized,At(i,j));
        }
        for(int i=0;i+1<rows;i++)
            for(int j=0;j<n;j++)
            {
                int k=(j+1)%n,a=start+i*n+j,b=start+(i+1)*n+j,c=start+(i+1)*n+k,d=start+i*n+k;
                // Nothing is left of the triangle that would end in a tip.
                if(!tips[i+1]) batch.faces.AddRange(flip>0?new[]{a,b,c}:new[]{a,c,b});
                if(!tips[i]) batch.faces.AddRange(flip>0?new[]{a,c,d}:new[]{a,d,c});
            }
    }
    static (Vector3 x,Vector3 z) Across(Vector3 axis)
    {
        var x=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.forward:Vector3.up).normalized;
        return (x,Vector3.Cross(x,axis).normalized);
    }
    static Vector3[] Ring(Vector3 centre,Vector3 x,Vector3 z,int sides)
    {
        var ring=new Vector3[sides];
        for(int i=0;i<sides;i++)
        {
            float a=i*2*Mathf.PI/sides;
            ring[i]=centre+x*Mathf.Cos(a)+z*Mathf.Sin(a);
        }
        return ring;
    }
    // A round bar, tapered if the ends differ, with flat ends.
    internal void Rod(Hue hue,Vector3 a,Vector3 b,float radius,float end=-1,int sides=8,Coat coat=Coat.Painted,bool ends=true)
    {
        if(end<0) end=radius;
        var axis=(b-a).normalized;
        var (x,z)=Across(axis);
        Skin(hue,new[]{Ring(a,x*radius,z*radius,sides),Ring(b,x*end,z*end,sides)},coat);
        if(!ends) return;
        Disc(hue,a,-axis,radius,sides,coat);
        Disc(hue,b,axis,end,sides,coat);
    }
    internal void Disc(Hue hue,Vector3 centre,Vector3 normal,float radius,int sides=16,Coat coat=Coat.Painted)
    {
        if(radius<.002f) return;
        var batch=In(coat);
        var uv=coat==Coat.Worn?Wear(hue,.5f,.5f):Paint(hue);
        var (x,z)=Across(normal);
        var ring=Ring(centre,x*radius,z*radius,sides);
        int start=batch.points.Count;
        foreach(var p in ring) Point(batch,p,normal,uv);
        bool front=Vector3.Dot(Vector3.Cross(ring[1]-ring[0],ring[2]-ring[0]),normal)>0;
        for(int i=2;i<sides;i++) batch.faces.AddRange(front?new[]{start,start+i-1,start+i}:new[]{start,start+i,start+i-1});
    }
    internal void Ball(Hue hue,Vector3 centre,Vector3 radii,Coat coat=Coat.Painted,int sides=8,int rows=6)
        =>Ball(hue,centre,radii,Quaternion.identity,coat,sides,rows);
    internal void Ball(Hue hue,Vector3 centre,Vector3 radii,Quaternion rotation,Coat coat=Coat.Painted,int sides=8,int rows=6)
    {
        var rings=new Vector3[rows+1][];
        for(int i=0;i<=rows;i++)
        {
            float a=i*Mathf.PI/rows,r=Mathf.Sin(a);
            rings[i]=Ring(centre+rotation*new Vector3(0,-Mathf.Cos(a)*radii.y,0),
                rotation*Vector3.right*(radii.x*r),rotation*Vector3.forward*(radii.z*r),sides);
        }
        Skin(hue,rings,coat);
    }
    // Turned around the upright axis: pairs of radius and height, from the bottom up.
    internal void Lathe(Hue hue,Vector3 foot,int sides,Coat coat,params Vector2[] outline)
    {
        var rings=new Vector3[outline.Length][];
        for(int i=0;i<rings.Length;i++)
            rings[i]=Ring(foot+Vector3.up*outline[i].y,Vector3.right*outline[i].x,Vector3.forward*outline[i].x,sides);
        Skin(hue,rings,coat);
    }
    // A moulded body: rounded rectangles stacked upwards, each (height, half width, half length, shift forward).
    internal void Hull(Hue hue,int sides,Coat coat,params (float y,float w,float l,float z)[] layers)
    {
        var rings=new Vector3[layers.Length][];
        for(int i=0;i<rings.Length;i++)
        {
            var ring=rings[i]=new Vector3[sides];
            for(int j=0;j<sides;j++)
            {
                float a=j*2*Mathf.PI/sides,c=Mathf.Cos(a),s=Mathf.Sin(a);
                ring[j]=new(layers[i].w*Mathf.Sign(c)*Mathf.Pow(Mathf.Abs(c),.62f),layers[i].y,
                    layers[i].z+layers[i].l*Mathf.Sign(s)*Mathf.Pow(Mathf.Abs(s),.62f));
            }
        }
        // Mud splashes up to what hangs low.
        Skin(hue,rings,coat,layers[0].y<.2f);
    }
    // A ring of round bar, such as a steering wheel, facing along the axis.
    internal void Hoop(Hue hue,Vector3 centre,Vector3 axis,float radius,float bar,int sides=14,Coat coat=Coat.Painted)
    {
        var (x,z)=Across(axis.normalized);
        for(int i=0;i<sides;i++)
        {
            float a=i*2*Mathf.PI/sides,b=(i+1)*2*Mathf.PI/sides;
            Rod(hue,centre+(x*Mathf.Cos(a)+z*Mathf.Sin(a))*radius,centre+(x*Mathf.Cos(b)+z*Mathf.Sin(b))*radius,bar,-1,6,coat,false);
        }
    }

    // ---- Prints.
    // Flat print. The corners go around from the lower left, as the reader sees it.
    internal void Print(Rect art,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Coat coat=Coat.Backlit,int columns=1)
        =>Board(art,columns,null,(u,v)=>Vector3.LerpUnclamped(Vector3.LerpUnclamped(a,b,u),Vector3.LerpUnclamped(d,c,u),v),coat);
    // Upright print that faces the front.
    internal void Print(Rect art,float x,float y,float z,float w,float h,Coat coat=Coat.Backlit)
        =>Print(art,new(x-w*.5f,y-h*.5f,z),new(x+w*.5f,y-h*.5f,z),new(x+w*.5f,y+h*.5f,z),new(x-w*.5f,y+h*.5f,z),coat);
    // A print on any curved or cut-out board: at gives the place of each point of the drawing, and
    // top cuts it off at a share of its height. The plain back is drawn a little behind it.
    internal void Board(Rect art,int columns,Func<float,float> top,Func<float,float,Vector3> at,Coat coat=Coat.Backlit,Hue? back=null)
    {
        var front=In(coat);
        for(int i=0;i<columns;i++)
        {
            float u0=(float)i/columns,u1=(i+1f)/columns,v0=top==null?1:top(u0),v1=top==null?1:top(u1);
            Vector3 a=at(u0,0),b=at(u1,0),c=at(u1,v1),d=at(u0,v0);
            var n=Vector3.Cross(d-a,b-a).normalized;
            Face(front,a,b,c,d,n,On(art,u0,0),On(art,u1,0),On(art,u1,v1),On(art,u0,v0));
            if(back==null) continue;
            var plain=In(Coat.Painted);
            var uv=Paint(back.Value);
            var behind=n*-.03f;
            Face(plain,a+behind,b+behind,c+behind,d+behind,-n,uv,uv,uv,uv);
            Face(plain,d,c,c+behind,d+behind,Vector3.up,uv,uv,uv,uv);
        }
    }
    // Tiles of a repeating print, about as large as asked.
    internal void Tiles(Rect art,Vector3 corner,Vector3 right,Vector3 up,float tile,Coat coat=Coat.Painted)
    {
        int columns=Mathf.Max(1,Mathf.RoundToInt(right.magnitude/tile)),rows=Mathf.Max(1,Mathf.RoundToInt(up.magnitude/tile));
        var x=right/columns;
        var y=up/rows;
        for(int i=0;i<columns;i++)
            for(int j=0;j<rows;j++)
            {
                var a=corner+x*i+y*j;
                Print(art,a,a+x,a+x+y,a+y,coat);
            }
    }
    // Thin sheet seen from both sides, such as canvas or a curtain.
    internal void Cloth(Hue hue,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Coat coat=Coat.Cloth)
    {
        var batch=In(coat);
        var uv=Paint(hue);
        var n=Vector3.Cross(d-a,b-a);
        if(n.sqrMagnitude<1e-10f) n=Vector3.Cross(d-b,c-b);
        n=n.normalized;
        Face(batch,a,b,c,d,n,uv,uv,uv,uv);
        Face(batch,a,b,c,d,-n,uv,uv,uv,uv);
    }

    // ---- Bulbs.
    int bulbs;
    internal void Bulb(Hue hue,Vector3 at,float size,bool second=false)
    {
        // One in six has burnt out. A step of seven spreads them over both groups.
        bool burnt=++bulbs*7%43%6==0;
        Ball(burnt?Hue.Dark:hue,at,Vector3.one*(size*.5f),burnt?Coat.Painted:second?Coat.LampsB:Coat.LampsA,6,size<.1f?3:4);
    }
    // A row of bulbs that take turns.
    internal void Bulbs(Hue hue,Vector3 a,Vector3 b,float gap,float size,Hue? other=null)
    {
        int n=Mathf.Max(1,Mathf.RoundToInt((b-a).magnitude/gap));
        for(int i=0;i<n;i++) Bulb(i%2==1 && other!=null?other.Value:hue,Vector3.Lerp(a,b,(i+.5f)/n),size,i%2==1);
    }
    // Follows the cut-off edge of a board.
    internal void Outline(Hue hue,Func<float,Vector3> at,float gap,float size)
    {
        const int steps=160;
        float left=gap*.5f;
        bool second=false;
        var from=at(0);
        for(int i=1;i<=steps;i++)
        {
            var to=at((float)i/steps);
            float length=(to-from).magnitude;
            while(left<=length)
            {
                Bulb(hue,Vector3.Lerp(from,to,left/length),size,second);
                second=!second;
                left+=gap;
            }
            left-=length;
            from=to;
        }
    }
    // Sagging cable with a bulb at every step.
    internal void Festoon(Vector3 a,Vector3 b,float sag,int count,Hue hue=Hue.Amber)
    {
        Vector3 At(float t)=>Vector3.Lerp(a,b,t)+Vector3.down*(4*sag*t*(1-t));
        for(int i=0;i<16;i++) Rod(Hue.Black,At(i/16f),At((i+1)/16f),.008f,-1,4,Coat.Painted,false);
        for(int i=0;i<count;i++)
        {
            var p=At((i+.5f)/count);
            Rod(Hue.Black,p,p+Vector3.down*.05f,.016f,-1,5);
            Bulb(hue,p+Vector3.down*.085f,.075f,i%2==1);
        }
    }

    // ---- Prizes. Each looks towards the front.
    internal enum Toy {Bear,Bunny,Duck,Penguin,Frog,Elephant,Octopus}
    internal void Plush(Toy toy,Hue fur,Vector3 at,float height,float yaw=0,Coat coat=Coat.Backlit)
    {
        float s=height;
        var facing=Quaternion.Euler(0,yaw,0);
        void Part(Hue hue,float x,float y,float z,float w,float h,float d,float roll=0,int sides=7,int rows=5)
            =>Ball(hue,at+facing*new Vector3(x,y,z)*s,new(w*s,h*s,d*s),facing*Quaternion.Euler(0,0,roll),coat,sides,rows);
        if(toy==Toy.Octopus)
        {
            Part(fur,0,.62f,0,.3f,.36f,.28f);
            for(int i=0;i<6;i++)
            {
                float a=(i+.5f)*Mathf.PI/3;
                Part(fur,.26f*Mathf.Cos(a),.2f,.22f*Mathf.Sin(a),.09f,.24f,.09f,22*Mathf.Cos(a),5,4);
            }
        }
        else
        {
            var belly=toy==Toy.Penguin || toy==Toy.Bear || toy==Toy.Frog;
            Part(fur,0,.3f,0,.25f,.3f,.2f);
            if(belly) Part(toy==Toy.Penguin?Hue.White:Hue.Tan,0,.29f,-.08f,.17f,.22f,.15f);
            Part(fur,0,.7f,-.01f,.24f,.23f,.21f);
            foreach(int m in new[]{-1,1})
            {
                Part(fur,m*.27f,.38f,-.04f,.08f,.18f,.08f,m*35,5,4);
                Part(toy==Toy.Duck || toy==Toy.Penguin?Hue.Orange:fur,m*.15f,.06f,-.14f,.1f,.08f,.16f,0,5,4);
                if(toy==Toy.Bear) Part(fur,m*.18f,.89f,0,.085f,.085f,.05f,0,5,4);
                if(toy==Toy.Bunny) Part(fur,m*.09f,1.05f,.02f,.06f,.21f,.045f,m*-9,5,4);
                if(toy==Toy.Elephant) Part(fur,m*.27f,.72f,.03f,.15f,.18f,.04f,0,6,4);
                if(toy==Toy.Frog) Part(fur,m*.12f,.9f,-.06f,.08f,.08f,.08f,0,5,4);
            }
            if(toy==Toy.Elephant) for(int i=0;i<3;i++) Part(fur,0,.64f-i*.1f,-.22f-i*.045f,.06f,.08f,.06f,0,5,4);
            else if(toy==Toy.Duck) Part(Hue.Orange,0,.65f,-.23f,.11f,.045f,.1f,0,6,4);
            else if(toy==Toy.Penguin) Part(Hue.Orange,0,.67f,-.22f,.05f,.04f,.08f,0,5,4);
            else if(toy!=Toy.Frog)
            {
                Part(Hue.Cream,0,.63f,-.17f,.1f,.075f,.07f,0,6,4);
                Part(Hue.Black,0,.66f,-.235f,.03f,.022f,.02f,0,4,3);
            }
        }
        float eyes=toy==Toy.Frog?.92f:.75f,front=toy==Toy.Frog?-.13f:toy==Toy.Octopus?-.25f:-.2f;
        foreach(int m in new[]{-1,1})
        {
            Part(Hue.White,m*.085f,eyes,front,.045f,.05f,.02f,0,5,4);
            Part(Hue.Black,m*.08f,eyes,front-.016f,.024f,.03f,.012f,0,4,3);
        }
    }

    internal int Triangles {get;private set;}
    // Turns everything into meshes, one for each attraction and coat.
    internal void Attach()
    {
        foreach(var pair in batches)
        {
            var part=new GameObject("Fair detail");
            part.transform.SetParent(pair.Key.Item1,false);
            var mesh=new Mesh{name="Kermis"};
            if(pair.Value.points.Count>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(pair.Value.points);
            mesh.SetNormals(pair.Value.normals);
            mesh.SetUVs(0,pair.Value.uv);
            mesh.SetTriangles(pair.Value.faces,0);
            // Rides move their transforms. The vertex buffers never change after assembly.
            mesh.UploadMeshData(true);
            part.AddComponent<MeshFilter>().sharedMesh=mesh;
            var look=part.AddComponent<MeshRenderer>();
            look.sharedMaterial=coats[(int)pair.Key.Item2];
            // Hundreds of bulbs are not worth drawing again for every shadow.
            if(pair.Key.Item2>=Coat.LampsA) look.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            Triangles+=pair.Value.faces.Count/3;
        }
        batches.Clear();
    }
}
