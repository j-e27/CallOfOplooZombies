using System.Collections.Generic;
using UnityEngine;

// What closes off the village. Every part of the map has its own kind of edge, along the line of
// VillageBoundary.Street. The line itself, and so every walking route, is the same for all of them.
public sealed partial class WatchView
{
    internal enum Edge { Mesh, Brick, Railing, Churchyard, Hedge, Planks, Site, Farm }
    // One kind for each stretch of VillageBoundary.Street, in the same order.
    internal static readonly Edge[] StreetEdges={
        // The street in front of House, up to the north road.
        Edge.Mesh,Edge.Mesh,Edge.Mesh,Edge.Mesh,
        Edge.Brick,Edge.Brick,Edge.Brick,Edge.Brick,Edge.Brick,Edge.Brick,
        // The square in front of the church, the road out of the village and the lawn.
        Edge.Railing,Edge.Railing,Edge.Railing,Edge.Brick,Edge.Brick,Edge.Railing,
        Edge.Farm,Edge.Hedge,Edge.Hedge,Edge.Hedge,
        Edge.Churchyard,Edge.Churchyard,Edge.Churchyard,Edge.Churchyard,Edge.Churchyard,Edge.Churchyard,Edge.Churchyard,
        Edge.Churchyard,Edge.Churchyard,Edge.Churchyard,Edge.Churchyard,Edge.Churchyard,Edge.Churchyard,
        // South of the church, and back along the north road.
        Edge.Site,Edge.Site,Edge.Site,Edge.Farm,Edge.Brick,
        Edge.Hedge,Edge.Hedge,Edge.Hedge,Edge.Hedge,Edge.Hedge,Edge.Hedge,
        // Behind House, past the garage and along the road south of it.
        Edge.Planks,Edge.Planks,Edge.Planks,Edge.Hedge,Edge.Hedge,Edge.Planks,
        Edge.Site,Edge.Site,Edge.Site,Edge.Site,Edge.Site,Edge.Site,Edge.Site
    };
    // How high each kind stops bullets and sight. Mesh and railings let both through.
    static float Solid(Edge edge)=>edge switch {
        Edge.Brick=>1.95f,Edge.Railing=>.76f,Edge.Churchyard=>2,Edge.Hedge=>2.05f,Edge.Planks=>1.85f,Edge.Farm=>1.9f,_=>0};
    static float LampHeight(Edge edge)=>edge switch {
        Edge.Brick=>2.17f,Edge.Railing=>2.3f,Edge.Churchyard=>2.27f,Edge.Hedge=>2.3f,Edge.Planks=>2.12f,Edge.Site=>2.14f,_=>2.3f};

    // The finishes of all edges. They wear the surfaces of the village.
    sealed class EdgeFinish
    {
        public Material[] garden,paint,fence,sheet,hedge,plastic,tin;
        public Material old,yard,verdigris,stone,iron,zinc,timber,straw,twine,kerb,core,rubber,red,lamp;
    }
    EdgeFinish edgeFinish;
    static Material VillageSurface(string name)=>GameObject.Find("Village street detail/"+name).GetComponent<Renderer>().sharedMaterial;
    EdgeFinish EdgeFinishes()
    {
        if(edgeFinish!=null) return edgeFinish;
        Material Wear(string name,float r,float g,float b)=>Tint(VillageSurface(name),new Color(r,g,b));
        Material Leaves(float r,float g,float b)
        {
            return HouseVerge.LeafMaterial(VillageSurface("OplooFoliageHedge"),3,new Color(r,g,b));
        }
        Material Straw()
        {
            // Cloth, drawn out sideways until its weave reads as stalks.
            var m=Wear("Linen",.74f,.60f,.33f);
            m.mainTextureScale=new Vector2(.32f,5.5f);
            return m;
        }
        return edgeFinish=new EdgeFinish{
            red=Tint(boots,new Color(.56f,.12f,.09f)),lamp=Tint(boots,new Color(1,.30f,.05f),.5f),
            plastic=new[]{Tint(boots,new Color(.68f,.19f,.105f)),Tint(boots,new Color(.76f,.735f,.66f))},
            tin=new[]{Wear("Copper",.62f,.45f,.36f),Tint(boots,new Color(.44f,.47f,.48f)),Tint(boots,new Color(.20f,.29f,.25f)),Tint(boots,new Color(.36f,.38f,.38f))},
            yard=Wear("MillBase",.64f,.56f,.47f),verdigris=Tint(boots,new Color(.07f,.105f,.09f)),
            // Clay and Brick are the same bricks in another colour, but the scene has no surface with their name.
            garden=new[]{VillageSurface("Rose"),Wear("Rose",.890f,.757f,.659f),Wear("Rose",.937f,.855f,.8f)},
            paint=new[]{Wear("Timber",.17f,.30f,.21f),Wear("Timber",.20f,.29f,.38f),Wear("Timber",.42f,.15f,.11f)},
            fence=new[]{Wear("Timber",.52f,.40f,.29f),Wear("Timber",.47f,.47f,.44f),Wear("Timber",.24f,.21f,.19f)},
            sheet=new[]{Wear("Linen",.27f,.34f,.27f),Wear("Linen",.66f,.64f,.58f),Wear("Linen",.27f,.32f,.39f)},
            hedge=new[]{Leaves(1.1f,1.1f,.8f),Leaves(1.3f,.86f,.62f)},
            old=VillageSurface("MillBase"),stone=VillageSurface("Limestone"),kerb=VillageSurface("Kerb"),
            iron=Tint(boots,new Color(.075f,.085f,.08f)),zinc=Tint(boots,new Color(.52f,.55f,.56f)),
            timber=VillageSurface("Timber"),straw=Straw(),twine=Tint(boots,new Color(.16f,.27f,.42f)),
            core=VillageSurface("Hedge"),rubber=Tint(boots,new Color(.05f,.05f,.052f))};
    }

    sealed partial class HouseMesh
    {
        // A board with its grain from top to bottom. Every board shows another part of the wood.
        public void Upright(Vector3 centre,Vector3 size)
        {
            int start=vertices.Count;
            Box(centre,size);
            float shift=.37f*start;
            for(int i=start;i<uv.Count;i++) uv[i]=new(uv[i].y+shift,uv[i].x+shift*.61f);
        }
    }

    sealed partial class HouseMesh
    {
        // A bar without ends, for iron that disappears in something else on both sides.
        public void Bar(Vector3 a,Vector3 b,float radius,int sides=5)
        {
            var axis=(b-a).normalized;
            var x=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized*radius;
            var y=Vector3.Cross(axis,x);
            Vector3 P(int i)=>x*Mathf.Cos(i*Mathf.PI*2/sides)+y*Mathf.Sin(i*Mathf.PI*2/sides);
            for(int i=0;i<sides;i++) Face(a+P(i),a+P(i+1),b+P(i+1),b+P(i),P(i)+P(i+1));
        }
        // Half of a spear head, with four sides and no ends.
        public void Point(Vector3 a,Vector3 b,float start,float end)
        {
            var x=Vector3.Cross((b-a).normalized,Vector3.forward).normalized;
            var z=Vector3.Cross((b-a).normalized,x);
            Vector3 P(int i)=>(i%4)switch{0=>x,1=>z,2=>-x,_=>-z};
            for(int i=0;i<4;i++) Face(a+P(i)*start,a+P(i+1)*start,b+P(i+1)*end,b+P(i)*end,P(i)+P(i+1));
        }
        // A chipped middle ridge between two smaller, uneven fracture surfaces.
        public void Rock(Vector3 centre,Quaternion turn,Vector3 size,System.Random random)
        {
            const int sides=6;
            var ring=new Vector3[sides*3];
            float Sample()=>(float)random.NextDouble();
            float offset=Sample();
            for(int i=0;i<sides;i++)
            {
                float angle=(i+offset+.32f*Sample())*Mathf.PI*2/sides;
                float r=.45f+.12f*Sample();
                var ray=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*r;
                Vector3 At(float radius,float y)=>centre+turn*Vector3.Scale(size,ray*radius+Vector3.up*y);
                ring[i]=At(.52f+.34f*Sample(),-.46f+.12f*Sample());
                ring[i+sides]=At(1,.32f*Sample()-.16f);
                ring[i+2*sides]=At(.48f+.31f*Sample(),.48f-.1f*Sample());
            }
            for(int i=0;i<2*sides;i++)
            {
                int next=i%sides==sides-1?i-sides+1:i+1;
                Face(ring[i],ring[next],ring[next+sides],ring[i+sides],ring[i]+ring[next]-centre*2);
            }
            foreach(int k in new[]{0,2*sides})
            {
                var up=turn*Vector3.up*(k==0?-1:1);
                Face(ring[k],ring[k+1],ring[k+2],ring[k+3],up);
                Face(ring[k+3],ring[k+4],ring[k+5],ring[k],up);
            }
        }
        // Everything of another mesh, moved from its own frame to that of this one.
        public void Join(HouseMesh other,Transform frame)
        {
            int start=vertices.Count;
            foreach(var p in other.vertices) vertices.Add(frame.TransformPoint(p));
            uv.AddRange(other.uv);
            foreach(int i in other.triangles) triangles.Add(start+i);
        }
    }

    // Stretches next to each other share one mesh for each material, so that they take few draw calls.
    sealed class EdgePool
    {
        readonly Dictionary<Material,HouseMesh> parts=new();
        public readonly HouseVerge.Batch ivy=new();
        public HouseMesh this[Material m]=>parts.TryGetValue(m,out var mesh)?mesh:parts[m]=new HouseMesh();
        public void Attach(Transform parent,Material leaf)
        {
            foreach(var part in parts) part.Value.Attach(parent,"Village edge",part.Key);
            if(ivy.Count>0) ivy.Attach(parent,"Ivy",leaf);
        }
    }
    const int EdgesTogether=7;

    // One straight stretch. It has its own frame: x along the line, y up and z towards the players.
    sealed class Stretch
    {
        readonly Dictionary<Material,HouseMesh> parts=new();
        public readonly System.Random random;
        public readonly float length;
        public readonly Transform frame;
        public Stretch(Transform frame,float length,int seed)
        {
            this.frame=frame;this.length=length;
            random=new System.Random(seed*977+31);
        }
        public float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        public HouseMesh this[Material m]=>parts.TryGetValue(m,out var mesh)?mesh:parts[m]=new HouseMesh();
        // Between two points of this frame, for anything that leans.
        public void Beam(Material m,Vector3 a,Vector3 b,float height,float depth)
        {
            var along=b-a;
            var side=Vector3.forward;
            this[m].Box((a+b)*.5f,along,Vector3.Cross(side,along).normalized*height,side*depth);
        }
        // A stone slab with a roof of four sides.
        public void Cap(Material m,Vector3 at,float half,float slab,float rise)
        {
            var mesh=this[m];
            mesh.Box(at+Vector3.up*slab*.5f,new Vector3(half*2,slab,half*2));
            var peak=at+Vector3.up*(slab+rise);
            for(int k=0;k<4;k++)
            {
                var turn=Quaternion.Euler(0,k*90,0);
                Vector3 a=at+Vector3.up*slab+turn*new Vector3(-half,0,half),b=at+Vector3.up*slab+turn*new Vector3(half,0,half);
                mesh.Face(a,b,peak,peak,turn*Vector3.forward+Vector3.up);
            }
        }
        public void Finish(EdgePool pool)
        {
            foreach(var part in parts) pool[part.Key].Join(part.Value,frame);
        }
        public void Finish(string name,bool cover=false)
        {
            foreach(var part in parts) part.Value.Attach(frame,name,part.Key,cover:cover);
        }
    }

    // `last` closes the run with a pillar, where another kind of edge takes over.
    void BuildEdge(Edge edge,Transform frame,float length,int seed,bool last,EdgePool pool)
    {
        var finish=EdgeFinishes();
        var s=new Stretch(frame,length,seed);
        switch(edge)
        {
            case Edge.Brick: GardenWall(s,finish,seed,last,pool);break;
            case Edge.Railing: ChurchRailing(s,finish,last);break;
            case Edge.Churchyard: ChurchyardWall(s,finish,pool);break;
            case Edge.Hedge: TallHedge(s,finish,frame.position.z>30?1:0);break;
            case Edge.Planks: GardenFence(s,finish,seed);break;
            case Edge.Site: SiteFence(s,finish,seed);break;
            case Edge.Farm: FarmBlock(s,finish);break;
        }
        s.Finish(pool);
    }

    // The garage stands across the line. Whatever would end up inside is left out.
    static bool InGarage(Vector3 p)=>p.x>40.2f && p.x<45.9f && p.z>-27.7f && p.z<-19.5f;

    // ---- Back gardens: brick between pillars, with garden doors, and gaps closed with planks.
    void GardenWall(Stretch s,EdgeFinish f,int seed,bool last,EdgePool pool)
    {
        var brick=f.garden[seed/2%f.garden.Length];
        var paint=f.paint[seed%f.paint.Length];
        float high=1.86f+.07f*(seed%3);
        int bays=Mathf.Max(1,Mathf.RoundToInt(s.length/2.5f));
        float w=s.length/bays;
        void Pillar(float x)
        {
            s[brick].Box(new(x,high*.5f+.05f,0),new(.36f,high+.1f,.36f));
            s.Cap(f.stone,new(x,high+.1f,0),.225f,.06f,.07f);
        }
        void Wall(float a,float b)
        {
            s[brick].Box(new((a+b)*.5f,high*.5f,0),new(b-a,high,.21f));
            s[brick].Box(new((a+b)*.5f,.15f,0),new(b-a,.3f,.27f));
            int slabs=Mathf.Max(1,Mathf.RoundToInt((b-a)/.8f));
            for(int k=0;k<slabs;k++)
            {
                float step=(b-a)/slabs;
                s[f.stone].Box(new(a+(k+.5f)*step,high+.03f+s.Range(-.004f,.004f),s.Range(-.006f,.006f)),new(step-.012f,.06f,.31f));
            }
        }
        for(int i=0;i<bays;i++)
        {
            float a=i*w,b=a+w,middle=(a+b)*.5f;
            int kind=(seed*5+i*3)%7;
            if(kind==2)
            {
                // Hit by something heavy. The bricks lie at the foot and planks close the gap.
                const float Column=.21f;
                int columns=Mathf.RoundToInt(w/Column);
                for(int k=0;k<columns;k++)
                {
                    float t=Mathf.Abs((k+.5f)/columns*2-1);
                    float top=Mathf.Round((.72f+(high-.72f)*Mathf.Pow(t,1.6f)+s.Range(-.1f,.05f))/.066f)*.066f;
                    s[brick].Box(new(a+(k+.5f)*w/columns,top*.5f,0),new(w/columns,top,.21f));
                }
                for(int k=0;k<18;k++)
                {
                    var turn=Quaternion.Euler(s.Range(-25,25),s.Range(0,180),s.Range(-20,20));
                    s[brick].Box(new(middle+s.Range(-.85f,.85f),.035f+(k%5==0?.06f:0),s.Range(.16f,.62f)),
                        turn*Vector3.right*.2f,turn*Vector3.up*.06f,turn*Vector3.forward*.1f);
                }
                for(int k=0;k<7;k++)
                {
                    float y=.62f+k*.205f;
                    s.Beam(f.timber,new(a-.05f,y+s.Range(-.02f,.02f),-.135f),new(b+.05f,y+s.Range(-.02f,.02f),-.135f),.215f,.035f);
                }
                foreach(float x in new[]{middle-.7f,middle+.7f}) s[f.timber].Box(new(x,1.05f,-.18f),new(.09f,2.1f,.06f));
            }
            else if(kind==5)
            {
                const float Half=.46f;
                Wall(a,middle-Half);Wall(middle+Half,b);
                foreach(float side in new[]{-1f,1f}) s[f.timber].Box(new(middle+side*(Half-.035f),high*.5f,0),new(.07f,high,.13f));
                for(int k=0;k<6;k++)
                    s[paint].Upright(new(middle+(k-2.5f)*.141f,high*.5f-.01f,.01f),new(.132f,high-.1f,.035f));
                foreach(float y in new[]{.32f,1.02f,1.62f})
                {
                    s[paint].Box(new(middle,y,.043f),new(.82f,.11f,.03f));
                    if(y!=1.02f) s[f.iron].Box(new(middle-.13f,y,.063f),new(.54f,.035f,.012f));
                }
                s[f.iron].Box(new(middle+.32f,1.02f,.066f),new(.05f,.16f,.015f));
                s[f.iron].Tube(new(middle+.32f,1.05f,.07f),new(middle+.32f,1.05f,.12f),.01f,.01f,6);
                s[f.iron].Tube(new(middle+.34f,1.05f,.115f),new(middle+.23f,1.05f,.115f),.011f,.009f,6);
                s[f.stone].Box(new(middle,.03f,0),new(.95f,.06f,.34f));
            }
            else Wall(a,b);
            Pillar(b);
        }
        if(last) Pillar(0);
        Ivy(s,pool.ivy,high,.115f,s.length*.28f);
    }

    // ---- The church square: iron spears on a low brick wall.
    void ChurchRailing(Stretch s,EdgeFinish f,bool last)
    {
        const float Low=.68f,Top=1.92f;
        s[f.old].Box(new(s.length*.5f,Low*.5f,0),new(s.length,Low,.28f));
        int slabs=Mathf.RoundToInt(s.length/.95f);
        for(int k=0;k<slabs;k++)
            s[f.stone].Box(new((k+.5f)*s.length/slabs,Low+.04f,0),new(s.length/slabs-.01f,.08f,.36f));
        int bays=Mathf.Max(1,Mathf.RoundToInt(s.length/3.1f));
        float w=s.length/bays;
        void Pillar(float x)
        {
            s[f.old].Box(new(x,1.02f,0),new(.42f,2.04f,.42f));
            s[f.stone].Box(new(x,.12f,0),new(.5f,.24f,.5f));
            s.Cap(f.stone,new(x,2.04f,0),.27f,.08f,.13f);
        }
        for(int i=0;i<bays;i++)
        {
            float a=i*w+.21f,b=(i+1)*w-.21f;
            foreach(float y in new[]{.9f,Top-.22f}) s[f.iron].Box(new((a+b)*.5f,y,0),new(b-a,.045f,.022f));
            int bars=Mathf.RoundToInt((b-a)/.135f);
            int bent=s.random.Next(bars*2);
            for(int k=0;k<bars;k++)
            {
                float x=a+(k+.5f)*(b-a)/bars,lean=k==bent?.07f:0;
                Spear(s[f.iron],new(x,Low+.07f,0),new(x+lean,Top+(k%2==0?.1f:0),lean),.0115f);
            }
            Pillar((i+1)*w);
        }
        if(last) Pillar(0);
    }
    static void Spear(HouseMesh iron,Vector3 foot,Vector3 top,float radius)
    {
        var up=(top-foot).normalized;
        iron.Bar(foot,top,radius);
        iron.Point(top,top+up*.035f,radius,radius*2.3f);
        iron.Point(top+up*.035f,top+up*.15f,radius*2.3f,.001f);
    }

    // ---- Around the graves: a thick old wall under a stone saddle.
    void ChurchyardWall(Stretch s,EdgeFinish f,EdgePool pool)
    {
        const float High=1.9f,Half=.17f;
        s[f.yard].Box(new(s.length*.5f,High*.5f,0),new(s.length+.1f,High,Half*2));
        s[f.yard].Box(new(s.length*.5f,.2f,0),new(s.length+.1f,.4f,Half*2+.08f));
        int stones=Mathf.RoundToInt(s.length/.7f);
        float step=s.length/stones;
        for(int k=0;k<stones;k++)
        {
            float a=k*step+.006f,b=(k+1)*step-.006f,sink=s.Range(-.014f,.012f);
            var saddle=s[f.stone];
            Vector3 P(float x,float y,float z)=>new(x,High+y+sink,z);
            const float Wide=.25f;
            foreach(float side in new[]{-1f,1f})
            {
                saddle.Face(P(a,0,side*Wide),P(b,0,side*Wide),P(b,.06f,side*Wide),P(a,.06f,side*Wide),Vector3.forward*side);
                saddle.Face(P(a,.06f,side*Wide),P(b,.06f,side*Wide),P(b,.2f,0),P(a,.2f,0),new(0,1,side));
                saddle.Face(P(a,0,side*Wide),P(b,0,side*Wide),P(b,0,0),P(a,0,0),Vector3.down);
                foreach(float end in new[]{a,b})
                    saddle.Face(P(end,0,0),P(end,0,side*Wide),P(end,.06f,side*Wide),P(end,.2f,0),end==a?Vector3.left:Vector3.right);
            }
        }
        // Buttresses with a sloping stone.
        int props=Mathf.Max(1,Mathf.RoundToInt(s.length/3.7f));
        for(int k=0;k<props;k++)
        {
            float x=(k+.5f)*s.length/props;
            s[f.yard].Box(new(x,.72f,.245f),new(.44f,1.44f,.17f));
            Vector3 P(float dx,float y,float z)=>new(x+dx*.25f,y,z);
            s[f.stone].Face(P(-1,1.44f,.36f),P(1,1.44f,.36f),P(1,1.74f,.16f),P(-1,1.74f,.16f),new(0,1,1));
            s[f.stone].Face(P(-1,1.39f,.36f),P(1,1.39f,.36f),P(1,1.44f,.36f),P(-1,1.44f,.36f),Vector3.forward);
            foreach(float side in new[]{-1f,1f})
                s[f.stone].Face(P(side,1.39f,.36f),P(side,1.44f,.36f),P(side,1.74f,.16f),P(side,1.39f,.16f),Vector3.right*side);
        }
        Ivy(s,pool.ivy,High+.12f,.18f,s.length*.42f);
    }

    // Ivy that hangs from the top in a few thick patches.
    static void Ivy(Stretch s,HouseVerge.Batch cards,float top,float face,float metres)
    {
        int patches=Mathf.Max(1,Mathf.RoundToInt(metres/1.5f));
        for(int i=0;i<patches;i++)
        {
            float middle=s.Range(.3f,s.length-.3f),half=s.Range(.45f,1.05f),drop=s.Range(.5f,1.5f);
            int count=Mathf.RoundToInt(half*drop*260);
            for(int k=0;k<count;k++)
            {
                float across=s.Range(-1,1),down=s.Range(0,1);
                down*=down;
                if(down>1-across*across*.9f) continue;
                bool crown=k%6==0;
                var p=new Vector3(Mathf.Clamp(middle+across*half,0,s.length),crown?top+s.Range(.02f,.1f):top-down*drop,crown?s.Range(-face,face):face+s.Range(.01f,.08f));
                var turn=Quaternion.Euler(s.Range(-28,28),s.Range(-35,35),s.Range(0,360));
                float size=s.Range(.055f,.11f);
                cards.Card(s.frame.TransformPoint(p),s.frame.rotation*(turn*Vector3.right)*size,s.frame.rotation*(turn*Vector3.up)*size,s.frame.rotation*new Vector3(0,crown?1:.35f,1).normalized);
            }
        }
    }

    // ---- Beech and privet, clipped at two metres.
    static void TallHedge(Stretch s,EdgeFinish f,int kind)
    {
        const float High=2.12f,Deep=.5f;
        s[f.core].Box(new(s.length*.5f,High*.5f-.04f,0),new(s.length+.1f,High-.08f,Deep-.12f));
        HouseVerge.Batch near=new(),far=new();
        int count=Mathf.RoundToInt(s.length*(High*2+Deep)*27);
        for(int i=0;i<count;i++)
        {
            // Over the front, the top and the back in one go.
            float round=s.Range(-1,1)*(High+Deep*.5f),x=s.Range(-.1f,s.length+.1f);
            bool top=Mathf.Abs(round)<Deep*.5f;
            float sign=Mathf.Sign(round),bulge=.03f*Mathf.Sin(x*2.3f+s.length);
            var p=new Vector3(x,top?High+bulge:High+Deep*.5f-Mathf.Abs(round),top?round:sign*(Deep*.5f+bulge));
            var n=top?Vector3.up:Vector3.forward*sign;
            p+=n*s.Range(-.06f,.05f);
            near.Clip(p,n,s.Range(.19f,.28f),s.random);
            if(i%4==0) far.Clip(p,n,.46f,s.random);
        }
        var group=Group(s.frame,"Hedge leaves",Vector3.zero).gameObject.AddComponent<LODGroup>();
        var dense=near.Attach(group.transform,"Near leaves",f.hedge[kind]);
        var sparse=far.Attach(group.transform,"Distant leaves",f.hedge[kind]);
        group.SetLODs(new[]{new LOD(.28f,new Renderer[]{dense}),new LOD(.02f,new Renderer[]{sparse})});
        group.RecalculateBounds();
        // A long hedge would otherwise keep every leaf across the whole village.
        group.size=Mathf.Min(group.size,9);
    }

    // ---- The neighbours' wooden fences. Each has its own colour and boards.
    static void GardenFence(Stretch s,EdgeFinish f,int seed)
    {
        var wood=f.fence[seed%f.fence.Length];
        var post=f.fence[(seed+1)%f.fence.Length];
        int bays=Mathf.Max(1,Mathf.RoundToInt(s.length/1.85f));
        float w=s.length/bays;
        bool flat=seed%2==0;
        for(int i=0;i<=bays;i++)
        {
            float x=i*w;
            if(InGarage(s.frame.TransformPoint(new(x,0,0)))) continue;
            s[post].Upright(new(x,1,0),new(.095f,2,.095f));
            s.Cap(post,new(x,2,0),.06f,.02f,.035f);
            if(i==bays || InGarage(s.frame.TransformPoint(new(x+w,0,0)))) continue;
            float a=x+.05f,b=x+w-.05f,middle=(a+b)*.5f;
            s[f.kerb].Box(new(middle,.11f,0),new(b-a,.22f,.05f));
            int lost=s.random.Next(70);
            if(flat)
            {
                for(int k=0;k<11;k++)
                    if(k!=lost) s[wood].Box(new(middle,.31f+k*.148f,k%2==0?.012f:-.012f),new(b-a,.14f,.022f));
            }
            else
            {
                int boards=Mathf.RoundToInt((b-a)/.125f);
                for(int k=0;k<boards;k++)
                {
                    if(k==lost) continue;
                    s[wood].Upright(new(a+(k+.5f)*(b-a)/boards,.96f,k%2==0?.016f:-.016f),new((b-a)/boards+.012f,1.45f,.02f));
                }
                // Trellis above the boards.
                foreach(float y in new[]{1.7f,1.93f}) s[post].Box(new(middle,y,0),new(b-a,.04f,.05f));
                for(int k=0;k<13;k++)
                {
                    float at=a+(k+.5f)*(b-a)/13;
                    s.Beam(post,new(at-.09f,1.71f,.008f),new(at+.09f,1.92f,.008f),.018f,.01f);
                    s.Beam(post,new(at+.09f,1.71f,-.008f),new(at-.09f,1.92f,-.008f),.018f,.01f);
                }
            }
            foreach(float y in new[]{.42f,1.46f}) s[post].Box(new(middle,y,-.045f),new(b-a,.085f,.035f));
        }
    }

    // ---- Building-site panels on concrete feet, with torn sheets.
    void SiteFence(Stretch s,EdgeFinish f,int seed)
    {
        int panels=Mathf.Max(1,Mathf.RoundToInt(s.length/3.4f));
        float w=s.length/panels;
        const float Low=.14f,High=2.05f;
        for(int i=0;i<=panels;i++)
        {
            float x=i*w;
            if(!InGarage(s.frame.TransformPoint(new(x,0,0))))
            {
                // Feet run across the line, with their ends bevelled.
                s[f.kerb].Box(new(x,.055f,0),new(.24f,.11f,.72f));
                s[f.kerb].Box(new(x,.13f,0),new(.2f,.05f,.56f));
                s[f.zinc].Box(new(x,1.55f,0),new(.13f,.05f,.075f));
            }
            if(i==panels || InGarage(s.frame.TransformPoint(new(x+w*.5f,0,0)))) continue;
            float a=x+.035f,b=x+w-.035f,middle=(a+b)*.5f;
            var zinc=s[f.zinc];
            foreach(float at in new[]{a,b}) zinc.Bar(new(at,.05f,0),new(at,High,0),.021f,6);
            foreach(float y in new[]{Low,High}) zinc.Bar(new(a,y,0),new(b,y,0),.019f,6);
            int wires=Mathf.RoundToInt((b-a)/.115f);
            for(int k=1;k<wires;k++) zinc.Box(new(a+k*(b-a)/wires,(Low+High)*.5f,0),new(.008f,High-Low,.008f));
            for(int k=1;k<8;k++) zinc.Box(new(middle,Low+k*(High-Low)/8,.007f),new(b-a,.008f,.008f));
            int dressed=(seed*3+i*2)%5;
            if(dressed<2) Sheet(s,f.sheet[(seed+i)%f.sheet.Length],a+.05f,b-.05f,High-.03f,dressed==1);
            else if(dressed==3)
            {
                s[f.sheet[1]].Box(new(middle,1.42f,.03f),new(.86f,.58f,.008f));
                foreach(var (y,size,text) in new[]{(1.53f,.0175f,"BOUWTERREIN"),(1.37f,.0125f,"VERBODEN TOEGANG")})
                    Sign(s.frame,new(middle,y,.037f),text,size,new Color(.62f,.07f,.05f)).transform.localRotation=Quaternion.Euler(0,180,0);
            }
        }
    }
    // Cloth tied to a panel. The wind has torn it from below, and sometimes from one corner.
    static readonly System.Collections.Generic.Dictionary<Material,Material> soiled=new();
    static Material Muddy(Material cloth)
    {
        var dirty=new Material(cloth){name=cloth.name+" muddy"};
        dirty.SetColor("_BaseColor",cloth.GetColor("_BaseColor")*new Color(.58f,.54f,.48f));
        return dirty;
    }
    static void Sheet(Stretch s,Material cloth,float a,float b,float top,bool loose)
    {
        const int Across=24,Down=9;
        float seed=s.Range(0,9),folds=s.Range(2.1f,3.3f);
        Vector3 P(int i,int j)
        {
            float u=i/(float)Across,v=j/(float)Down;
            float hem=.38f+.08f*Mathf.Sin(u*9+seed)+.06f*Mathf.Sin(u*31+seed*3);
            // From the last tie the loose corner hangs in a straight line.
            float droop=loose?Mathf.Max(0,u-.52f)/.48f*.85f:0;
            float y=Mathf.Lerp(top-droop+.018f*Mathf.Cos(u*Mathf.PI*10),hem,v);
            float fold=.1f*Mathf.Sin(u*Mathf.PI*2*folds+seed+v*.7f)*(.25f+.75f*v)+.02f*Mathf.Sin(u*41+seed);
            return new(Mathf.Lerp(a,b,u)-droop*.2f,y,.115f+fold+droop*.07f);
        }
        // Mud splashed up against the lowest part.
        if(!soiled.TryGetValue(cloth,out var dirty) || !dirty) soiled[cloth]=dirty=Muddy(cloth);
        for(int i=0;i<Across;i++)
        for(int j=0;j<Down;j++)
        {
            var mesh=s[j+.9f*Mathf.Sin(i*.8f+seed)>Down*.64f?dirty:cloth];
            Vector3 p=P(i,j),q=P(i+1,j),r=P(i+1,j+1),t=P(i,j+1);
            mesh.Face(p,q,r,t,Vector3.forward);
            var back=Vector3.back*.006f;
            mesh.Face(p+back,q+back,r+back,t+back,Vector3.back);
        }
    }

    // ---- Straw bales with a farm trailer among them.
    static void FarmBlock(Stretch s,EdgeFinish f)
    {
        const float Long=.98f,High=.43f,Deep=.5f;
        void Bale(Vector3 at,float yaw,float part=1)
        {
            var turn=Quaternion.Euler(0,yaw,0);
            Vector3 x=turn*Vector3.right,y=turn*Vector3.up,z=turn*Vector3.forward;
            s[f.straw].Box(at,x*(Long*part-.03f),y*(High-.012f),z*Deep);
            // Broken stalks project from both cut faces.
            foreach(float side in new[]{-1f,1f})
            for(int k=0;k<12;k++)
            {
                Vector3 p=at+x*s.Range(-.47f,.47f)*part+y*s.Range(-.2f,.2f)+z*(side*Deep*.5f),q=x*s.Range(-.12f,.12f)+y*s.Range(-.06f,.06f)+z*(side*.043f);
                s[f.straw].Box(p,q,y*.007f,z*.007f);
            }
            foreach(float k in new[]{-.24f,.24f}) s[f.twine].Box(at+x*k*part,x*.012f,y*High,z*(Deep+.012f));
        }
        void Stack(float a,float b,int rows)
        {
            for(int row=0;row<rows;row++)
            {
                // Every other row begins and ends with half a bale.
                int count=Mathf.Max(1,Mathf.RoundToInt((b-a)/Long));
                float w=(b-a)/count,x=a;
                bool shifted=row%2==1 && count>1;
                for(int k=0;k<count+(shifted?1:0);k++)
                {
                    float wide=shifted && (k==0 || k==count)?w*.5f:w;
                    Bale(new(x+wide*.5f,(row+.5f)*High,s.Range(-.04f,.04f)),s.Range(-3,3),wide/Long);
                    x+=wide;
                }
            }
        }
        const float Bed=4.6f;
        float from=(s.length-Bed)*.5f,to=from+Bed,middle=s.length*.5f;
        Stack(0,from-.05f,5);Stack(to+.05f,s.length,5);
        // The trailer stands on the far side of the line, with its near side on it.
        const float Floor=1.02f,Back=-1.95f;
        s[f.timber].Box(new(middle,Floor-.04f,Back*.5f+.05f),new(Bed,.08f,-Back));
        foreach(float z in new[]{.02f,Back+.08f})
        {
            s[f.paint[2]].Box(new(middle,Floor-.13f,z),new(Bed,.14f,.07f));
            for(int k=0;k<2;k++) s[f.paint[0]].Box(new(middle,Floor+.13f+k*.2f,z),new(Bed-.06f,.185f,.03f));
            for(int k=0;k<=4;k++)
            {
                float x=from+.06f+k*(Bed-.12f)/4;
                s[f.iron].Box(new(x,Floor+.14f,z+.025f),new(.055f,.53f,.026f));
                s[f.zinc].Tube(new(x-.085f,Floor,z+.05f),new(x+.085f,Floor,z+.05f),.032f,.032f,8);
                foreach(float h in new[]{.13f,.33f})
                    s[f.zinc].Tube(new(x,Floor+h,z+.035f),new(x,Floor+h,z+.052f),.018f,.018f,6);
                if(k==0 || k==4) s[f.red].Box(new(x+(k==0?.17f:-.17f),Floor-.13f,z+.04f),new(.18f,.085f,.024f));
            }
        }
        foreach(float x in new[]{from+.85f,to-.85f})
        {
            s[f.iron].Tube(new(x,.42f,Back+.2f),new(x,.42f,-.12f),.045f,.045f);
            s[f.iron].Box(new(x,.68f,Back*.5f),new(.12f,.42f,1.2f));
            foreach(float z in new[]{-.12f,Back+.24f})
            {
                for(int n=0;n<24;n++)
                {
                    var r=Quaternion.Euler(0,0,n*15);
                    s[f.rubber].Box(new Vector3(x,.42f,z)+r*Vector3.up*.414f,r*Vector3.right*.068f,r*Vector3.up*.038f,Vector3.forward*.206f);
                }
                s[f.rubber].Tube(new(x,.42f,z-.1f),new(x,.42f,z+.1f),.42f,.42f,20);
                s[f.paint[2]].Tube(new(x,.42f,z-.112f),new(x,.42f,z+.112f),.22f,.22f,14);
                s[f.iron].Tube(new(x,.42f,z-.13f),new(x,.42f,z+.13f),.07f,.07f,8);
            }
        }
        for(int row=0;row<2;row++)
        for(int k=0;k<4;k++)
            foreach(float z in new[]{-.4f,-.95f,-1.5f})
                if(row==0 || k!=2 || z< -1)
                    Bale(new(from+.62f+k*1.12f,Floor+(row+.5f)*High,z),s.Range(-3,3));
        // Two that rolled off lie under the bed and close the gap.
        Bale(new(middle-.55f,High*.5f,-.3f),6);
        Bale(new(middle+.6f,High*.5f,-.24f),-9);
        for(int k=0;k<90;k++)
        {
            var turn=Quaternion.Euler(s.Range(-8,8),s.Range(0,360),0);
            s[f.straw].Box(new(s.Range(.1f,s.length-.1f),.014f,s.Range(.26f,.75f)),turn*Vector3.right*s.Range(.1f,.25f),Vector3.up*.006f,turn*Vector3.forward*.012f);
        }
    }
}
