using System.Collections.Generic;
using UnityEngine;
using Opening = System.ValueTuple<UnityEngine.Vector3,UnityEngine.Vector3,float,float,int>;

public sealed partial class WatchView
{
    // Holes, fallen brick, cracks and climbing roots. All of it is found by looking at the colliders
    // of the buildings, with a fixed seed for each building, so every machine shows the same village.
    sealed partial class Ruins
    {
        sealed class Plot
        {
            public readonly RuinMesh holes=new();
            public readonly RootMesh wood=new();
            public readonly HouseVerge.Batch ivy=new();
            public readonly HouseMesh brick=new(),tiles=new(),timber=new();
            // Lifted stones, by what they came from. Dirty ones lie in a street with a layer of weather on it.
            public readonly Dictionary<(string surface,bool dirty),HouseMesh> slabs=new();
        }
        readonly Dictionary<(Transform parent,int x,int z),Plot> plots=new();
        readonly Material skin,bark,leaves,withered,masonry,tiling,beams;
        readonly Material[] barks;
        // What lies under a point, for the stones that come out of it. Brick where nobody says otherwise.
        public System.Func<Vector3,(string surface,bool dirty)> ground=_=>("Pavers",false);
        public Material dirt;
        // Stones that have to change with the street when the light does.
        public List<Renderer> lifted;
        // Windows and doors, and the damage that is already there.
        readonly List<Opening> taken;
        System.Random random;
        int breaches,openRoofs,cracks,climbers,giants,burnt,boarded;
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        static readonly Vector3 up=Vector3.up;

        public Ruins(IEnumerable<Opening> openings,Material masonry)
        {
            this.masonry=masonry;
            // Broken roof tiles, as weathered as the roofs they come from.
            tiling=new Material(VillageSurface("Rose")){name="Roof tiles",color=new(.40f,.32f,.29f)};
            taken=new(openings);
            skin=new Material(Resources.Load<Shader>("OplooRuin")){name="Ruin"};
            var noise=LookClouds();
            if(noise) skin.SetTexture("_Noise",noise);
            bark=new Material(VillageSurface("Bark")){name="Giant roots",color=new Color(.66f,.60f,.52f)};
            // The narrow roots crossing the road compress a full bark repeat into
            // a few pixels. Let the ridged mesh carry the relief instead of sharp highlights.
            bark.SetFloat("_Smoothness",.06f);
            bark.SetFloat("_BumpScale",.23f);
            bark.SetFloat("_SpecularHighlights",0);
            bark.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            bark.SetFloat("_EnvironmentReflections",0);
            bark.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            // The giants differ in age: brown, red, ashen and nearly black.
            barks=System.Array.ConvertAll(new Color[]{new(.66f,.60f,.52f),new(.74f,.47f,.36f),new(.98f,.93f,.84f),new(.43f,.37f,.37f)},
                tint=>new Material(bark){color=tint});
            leaves=HouseVerge.LeafMaterial(VillageSurface("OplooFoliageHedge"),0,new(.60f,.68f,.46f));
            leaves.SetFloat("_Vary",0);
            withered=new Material(leaves);
            // The giant roots still have leaves, but sick ones.
            leaves.SetColor("_BaseColor",new(.42f,.44f,.24f));
            leaves.SetFloat("_Fresh",.3f);
            beams=VillageSurface("Timber");
        }
        Plot At(Transform parent,Vector3 p)
        {
            var key=(parent,Mathf.FloorToInt(p.x/28),Mathf.FloorToInt(p.z/28));
            return plots.TryGetValue(key,out var plot)?plot:plots[key]=new Plot();
        }
        void Slab(Plot plot,Vector3 centre,Vector3 x,Vector3 y,Vector3 z)
        {
            var key=ground(centre);
            if(!plot.slabs.TryGetValue(key,out var mesh)) plot.slabs[key]=mesh=new HouseMesh();
            mesh.Box(centre,x,y,z);
        }
        // Thin things against a wall or on the road. Their shadows cost more than they show.
        static void Shadowless(Transform group)
        {
            foreach(var part in group.GetComponentsInChildren<MeshRenderer>()) part.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        public void Finish(string place)
        {
            foreach(var (key,plot) in plots)
            {
                plot.holes.Attach(key.parent,skin);
                var small=Group(key.parent,"Rubble and creepers",Vector3.zero);
                plot.wood.Attach(small,"Creeping roots",bark);
                if(plot.ivy.Count>0) plot.ivy.Attach(small,"Creeper leaves",withered);
                plot.brick.Attach(small,"Fallen brick",masonry);
                plot.tiles.Attach(small,"Loose roof tiles",tiling);
                plot.timber.Attach(small,"Broken beams",beams);
                foreach(var (from,mesh) in plot.slabs)
                {
                    var stones=mesh.Attach(small,"Lifted "+from.surface,VillageSurface(from.surface));
                    lifted?.Add(stones.GetComponent<MeshRenderer>());
                    if(!from.dirty || !dirt) continue;
                    // The same weather as on the street around them.
                    var layer=Group(small,"Weathered stones",Vector3.zero).gameObject;
                    layer.AddComponent<MeshFilter>().sharedMesh=stones.sharedMesh;
                    layer.AddComponent<MeshRenderer>().sharedMaterial=dirt;
                }
                if(small.childCount==0) continue;
                Shadowless(small);
                FadeOut(small,.25f);
            }
            plots.Clear();
            Debug.Log($"Ruins {place} holes={breaches} roofs={openRoofs} cracks={cracks} creepers={climbers} burnt={burnt} boarded={boarded} giant roots={giants} legs={legs}");
        }

        // A spot on a wall of this building that somebody at `focus` could see.
        bool Spot(Collider wall,Vector3 focus,float low,float high,out RaycastHit hit)
        {
            var b=wall.bounds;
            var aim=new Vector3(Range(b.min.x,b.max.x),Range(low,Mathf.Max(low+.1f,Mathf.Min(high,b.max.y-.3f))),Range(b.min.z,b.max.z));
            var way=focus-aim;
            way.y=0;
            way=Quaternion.Euler(0,Range(-75,75),0)*way.normalized;
            float reach=b.extents.magnitude*2+2;
            return wall.Raycast(new Ray(aim+way*reach,-way),out hit,reach*2) && Mathf.Abs(hit.normal.y)<.08f &&
                Vector3.Dot(hit.normal,way)>.35f && !Physics.Raycast(hit.point+hit.normal*.15f,hit.normal,2.1f,1);
        }
        // All four corners lie in the same plane.
        static bool Flat(Collider wall,Vector3 p,Vector3 n,Vector3 right,Vector3 rise,Vector2 half)
        {
            foreach(float x in new[]{-1f,1f})
            foreach(float y in new[]{-1f,1f})
            {
                var corner=p+right*(x*half.x)+rise*(y*half.y);
                corner.y=Mathf.Max(corner.y,.12f);
                if(!wall.Raycast(new Ray(corner+n*.5f,-n),out var hit,1) || Mathf.Abs(hit.distance-.5f)>.04f) return false;
            }
            return true;
        }
        bool Free(Vector3 p,Vector3 n,Vector2 half,float margin=.06f,bool doors=false)
        {
            var right=Vector3.Cross(up,n);
            foreach(var (centre,normal,width,height,_) in taken)
            {
                if(doors && centre.y>1.9f) continue;
                var d=centre-p;
                if(Mathf.Abs(Vector3.Dot(normal,n))>.9f && Mathf.Abs(Vector3.Dot(d,n))<.6f &&
                    Mathf.Abs(Vector3.Dot(d,right))<width*.5f+half.x+margin && Mathf.Abs(d.y)<height*.5f+half.y+margin) return false;
            }
            return true;
        }

        internal delegate bool Allowed(Vector3 p,Vector3 n,float down);
        static readonly Vector2[] sizes={new(2.5f,1.55f),new(1.75f,1.35f),new(1.35f,1.15f),new(1,1.05f),new(.78f,.85f)};

        public void Damage(Collider wall,Transform parent,Vector3 focus,Allowed allowed,int seed)
        {
            random=new System.Random(seed);
            float high=wall.bounds.max.y;
            bool shed=high<3.4f;
            int holes=shed?0:random.Next(5)<3?3:2;
            for(int i=0;i<holes;i++) Breach(wall,parent,focus,allowed,high);
            for(int i=shed?1:2;i>0;i--)
                for(int k=0;k<14;k++)
                {
                    if(!Spot(wall,focus,.8f,high,out var hit) || allowed!=null && !allowed(hit.point,hit.normal,.4f)) continue;
                    Split(wall,parent,hit.point,hit.normal,up,Range(.018f,.03f));
                    Split(wall,parent,hit.point,hit.normal,-up,Range(.018f,.03f));
                    break;
                }
            for(int i=shed || random.Next(4)>0?1:2;i>0;i--)
                for(int k=0;k<14;k++)
                    if(Spot(wall,focus,.4f,1.2f,out var hit) && Free(hit.point,hit.normal,new(.55f,.3f),.2f,true) && Climb(wall,parent,hit)) break;
        }

        // What happened to a window follows from the number of its room. OplooWindow breaks the same panes.
        public void Windows(Transform parent,Opening window,float number)
        {
            float fate=Mathf.Repeat(number*29,1);
            bool fire=fate<.17f,boards=fate>.82f;
            if(!fire && !boards) return;
            var (centre,n,width,height,_)=window;
            random=new System.Random((int)(number*1e6f));
            var right=Vector3.Cross(up,n);
            if(!Physics.Raycast(centre+n*.5f,-n,out var hit,.9f,1) || Vector3.Dot(hit.normal,n)<.99f) return;
            var plot=At(parent,centre);
            if(boards)
            {
                boarded++;
                int count=random.Next(3,6);
                for(int i=0;i<count;i++)
                {
                    float tilt=Range(-11,11)*Mathf.Deg2Rad,y=((i+.5f)/count-.5f)*height*.94f+Range(-.05f,.05f);
                    var along=right*Mathf.Cos(tilt)+up*Mathf.Sin(tilt);
                    plot.timber.Box(centre+up*y+right*Range(-.07f,.07f)+n*(.175f+.024f*(i%2)),
                        along*(width+Range(.1f,.42f)),Vector3.Cross(n,along)*Range(.13f,.21f),n*.026f);
                }
                return;
            }
            // Soot above the window, as far as the wall goes.
            var top=hit.point+up*(height*.5f)+n*.035f;
            foreach(float tall in new[]{1.5f,1.1f,.75f,.45f})
            {
                bool wall=true;
                foreach(float side in new[]{-.7f,0,.7f})
                    wall&=Physics.Raycast(top+right*(side*width)+up*(tall*1.7f)+n*.4f,-n,out var end,.6f,1) &&
                        Mathf.Abs(end.distance-.435f)<.05f;
                if(!wall) continue;
                burnt++;
                hearths.Add(new(parent,centre-up*(height*.34f),n,false));
                plot.holes.Patch(top,n,right,up,new Vector2(width*.62f,tall),Range(0,40),RuinMesh.Kind.Soot);
                return;
            }
        }

        void Breach(Collider wall,Transform parent,Vector3 focus,Allowed allowed,float high)
        {
            foreach(var size in sizes)
            for(int k=0;k<26;k++)
            {
                if(!Spot(wall,focus,.6f,high,out var hit)) continue;
                Vector3 p=hit.point,n=hit.normal,right=Vector3.Cross(up,n);
                if(p.y<size.y*.72f || allowed!=null && !allowed(p,n,size.y) || !Free(p,n,size) || !Flat(wall,p,n,right,up,size)) continue;
                taken.Add((p,n,size.x*2,size.y*2,0));
                breaches++;
                var plot=At(parent,p);
                plot.holes.Patch(p+n*.05f,n,right,up,size,Range(0,40),RuinMesh.Kind.Wall);
                for(int s=-1;s<=1;s+=2)
                    Split(wall,parent,p+right*(s*size.x*.6f)+up*(size.y*(s>0?.55f:-.45f)),n,s>0?up:-up,.035f);
                // Bricks that hang on to the lower rim, and the ones that did not.
                for(int i=0;i<7;i++)
                {
                    var turn=Quaternion.LookRotation(n)*Quaternion.Euler(Range(-20,20),Range(-30,30),Range(-25,25));
                    plot.brick.Box(p+right*Range(-.6f,.6f)*size.x-up*size.y*Range(.5f,.72f)+n*Range(.02f,.08f),
                        turn*Vector3.right*.21f,turn*Vector3.up*.065f,turn*Vector3.forward*.13f);
                }
                if(p.y<5.4f) Heap(plot,new Vector3(p.x,.04f,p.z)+n*.42f,right,n,size.x);
                for(int i=0;i<2;i++)
                {
                    var from=p+right*Range(-.55f,.55f)*size.x+up*size.y*Range(.1f,.45f)-n*.25f;
                    var to=from+n*Range(.55f,1.05f)-up*Range(.15f,.7f)+right*Range(-.5f,.5f);
                    var side=Vector3.Cross(to-from,up).normalized;
                    plot.timber.Box((from+to)*.5f,to-from,side*.09f,Vector3.Cross(side,to-from).normalized*.15f);
                }
                // Something grows out of the dark.
                for(int i=0;i<3;i++) Escape(wall,plot,p+right*Range(-.5f,.5f)*size.x-up*Range(-.2f,.45f)*size.y,n,right,i==1?1:-1);
                return;
            }
        }
        void Heap(Plot plot,Vector3 foot,Vector3 right,Vector3 n,float half)
        {
            for(int i=0;i<18;i++)
            {
                float across=Range(-1,1);
                float size=Range(.12f,.36f)*(1.15f-.5f*Mathf.Abs(across));
                plot.brick.Rock(foot+right*(across*half)+n*Range(-.32f,.62f)*(1-.4f*Mathf.Abs(across))+up*(size*.28f),
                    Quaternion.Euler(Range(0,360),Range(0,360),Range(0,360)),new Vector3(size,size*.7f,size*.85f),random);
            }
        }

        // A crack that jumps from side to side until the wall ends.
        void Split(Collider wall,Transform parent,Vector3 p,Vector3 n,Vector3 way,float width)
        {
            var right=Vector3.Cross(up,n);
            var path=new List<Vector3>{p+n*.045f};
            float lean=Range(-.6f,.6f);
            for(int i=0;i<16;i++)
            {
                p+=way*Range(.2f,.36f)+right*(lean*.24f+Range(-.16f,.16f));
                if(p.y<.12f || !wall.Raycast(new Ray(p+n*.5f,-n),out var hit,.6f) || hit.distance<.44f || Vector3.Dot(hit.normal,n)<.99f) break;
                path.Add(p+n*.045f);
            }
            if(path.Count<4) return;
            cracks++;
            At(parent,p).holes.Strip(path,n,i=>width*(1-i/(path.Count-1f)),.32f,.12f,Range(0,40),RuinMesh.Kind.Crack);
        }

        // Roots over the edge of a hole and along the wall.
        void Escape(Collider wall,Plot plot,Vector3 p,Vector3 n,Vector3 right,int side)
        {
            float girth=Range(.05f,.11f),lean=Range(-.5f,.5f),phase=Range(0,6);
            var path=new List<Vector3>{p-n*.3f,p+n*(girth*.6f+.03f)};
            for(int i=1;i<14;i++)
            {
                var q=p+up*(side*i*.27f)+right*(lean*i*.2f+.17f*Mathf.Sin(i*.9f+phase));
                if(q.y<-.1f) break;
                if(q.y>.1f && (!wall.Raycast(new Ray(q+n*.5f,-n),out var hit,.6f) || hit.distance<.4f)) break;
                path.Add(q+n*(girth*.6f));
            }
            if(path.Count<4) return;
            foreach(var ring in plot.wood.Sweep(Smooth(path,.16f),t=>Mathf.Lerp(girth,.012f,t),phase,6))
                if(random.Next(3)==0) plot.ivy.Clip(ring.centre+n*.07f,n,Range(.12f,.24f),random);
        }

        // One stem from the pavement, over the eaves and up the roof, with side roots along the wall.
        bool Climb(Collider wall,Transform parent,RaycastHit foot)
        {
            Vector3 n=foot.normal,right=Vector3.Cross(up,n),start=new(foot.point.x,0,foot.point.z);
            float girth=Range(.07f,.15f),phase=Range(0,6),top=wall.bounds.max.y;
            Vector3 Lane(float y)=>start+right*(.42f*Mathf.Sin(y*.85f+phase)-.42f*Mathf.Sin(phase)+.13f*Mathf.Sin(y*2.3f))+up*y;
            var path=new List<Vector3>{start+n*(girth*2.1f)-up*.45f,start+n*(girth*1.1f)+up*.12f};
            float y=.55f;
            for(;y<top;y+=.42f)
            {
                var q=Lane(y);
                if(!wall.Raycast(new Ray(q+n*.7f,-n),out var hit,1.2f) || hit.distance<.3f) break;
                path.Add(hit.point+n*(girth*.45f*(1-.5f*y/top)));
            }
            if(y<2.1f) return false;
            int walled=path.Count;
            for(int i=0;i<7;i++)
            {
                var q=Lane(y)-n*(.1f+i*.45f)+right*(.12f*Mathf.Sin(i+phase));
                float roof=Top(q);
                if(roof<y-1.3f || roof>path[^1].y+1.4f) break;
                q.y=roof+girth*.2f;
                path.Add(q);
            }
            climbers++;
            var plot=At(parent,start);
            var rings=plot.wood.Sweep(Smooth(path,.3f),t=>Mathf.Lerp(girth,.03f,Mathf.Pow(t,1.2f))*(1+.5f*Mathf.Exp(-t*18)),phase,10);
            foreach(var ring in rings)
                for(int i=0;i<3;i++)
                {
                    var way=(n+right*Range(-1,1)+up*Range(-.2f,.6f)).normalized;
                    var leaf=ring.centre+way*(ring.radius+Range(.02f,.1f))+right*Range(-.22f,.22f);
                    if(Free(leaf,n,new(.1f,.1f),0)) plot.ivy.Clip(leaf,n,Range(.13f,.26f),random);
                }
            for(int j=0;j<7;j++)
            {
                int from=2+j*(walled-3)/7;
                if(from>=walled) break;
                var p=path[from];
                float reach=(j%2==0?1:-1)*Range(1.1f,3),rise=Range(.2f,.9f);
                var twig=new List<Vector3>{p};
                for(int i=1;i<=8;i++)
                {
                    float t=i/8f;
                    var q=p+right*(reach*t)+up*(rise*Mathf.Sin(t*2.7f)+.12f*Mathf.Sin(t*9+j));
                    if(!wall.Raycast(new Ray(q+n*.7f,-n),out var hit,1.2f) || hit.distance<.4f || !Free(hit.point,n,new(.1f,.1f),0)) break;
                    twig.Add(hit.point+n*.05f);
                }
                if(twig.Count<4) continue;
                float thick=girth*.5f;
                foreach(var ring in plot.wood.Sweep(Smooth(twig,.22f),t=>Mathf.Lerp(thick,.012f,t),phase+j,6))
                    for(int i=0;i<4;i++)
                        plot.ivy.Clip(ring.centre+n*Range(.03f,.1f)+right*Range(-.18f,.18f)+up*Range(-.26f,.16f),n,Range(.12f,.24f),random);
            }
            return true;
        }

        // ---- Roofs
        public void OpenRoof(MeshCollider house,Transform parent,int seed,float grand=1)
        {
            random=new System.Random(seed);
            var b=house.bounds;
            for(int k=0;k<60;k++)
            {
                var above=new Vector3(Range(b.min.x,b.max.x),b.max.y+3,Range(b.min.z,b.max.z));
                if(!Physics.Raycast(above,Vector3.down,out var hit,60,1) || hit.collider!=house || hit.normal.y<.4f || hit.normal.y>.94f) continue;
                var half=new Vector2(Range(1.5f,2.6f),Range(1.1f,1.7f))*(k<20?grand:k<40?.7f*grand:.5f*grand);
                Vector3 n=hit.normal,right=Vector3.Cross(up,n).normalized,rise=Vector3.Cross(n,right);
                if(rise.y<0) rise=-rise;
                if(!Whole(hit.point,half) || !Flat(house,hit.point,n,right,rise,half*1.12f)) continue;
                Rafters(parent,hit.point,n,right,rise,half);
                return;
            }
        }
        // The same for a roof that is given as a plane.
        public void OpenRoof((Vector3 eave,Vector3 ridge,Vector3 right,float half) plane,Transform parent,int seed)
        {
            random=new System.Random(seed);
            var slope=plane.ridge-plane.eave;
            var half=new Vector2(Range(1.3f,2.3f),Mathf.Min(Range(1.1f,1.6f),slope.magnitude*.32f));
            var n=Vector3.Cross(plane.right,slope).normalized;
            if(n.y<0) n=-n;
            float room=plane.half-half.x*1.2f-.6f;
            if(room<0) return;
            float along=Range(-room,room),rise=Range(.42f,.6f);
            // Where a giant root lies on this roof, it gave way beside it and half below it.
            float nearest=float.MaxValue;
            foreach(var (p,radius) in spines)
            {
                var d=p-plane.eave;
                float side=Vector3.Dot(d,plane.right),over=Vector3.Dot(d,n),t=Vector3.Dot(d,slope)/slope.sqrMagnitude;
                if(over<-.4f || over>radius*2.2f || t<.1f || t>.95f || Mathf.Abs(side)>plane.half) continue;
                float off=Mathf.Abs(t-.5f)+Mathf.Abs(side)*.05f;
                if(off>=nearest) continue;
                nearest=off;
                along=Mathf.Clamp(side-Mathf.Sign(side)*(radius*.6f+half.x*.45f),-room,room);
                rise=Mathf.Clamp(t,.42f,.6f);
            }
            Rafters(parent,Vector3.Lerp(plane.eave,plane.ridge,rise)+plane.right*along,n,plane.right,slope.normalized,half);
        }
        void Rafters(Transform parent,Vector3 p,Vector3 n,Vector3 right,Vector3 rise,Vector2 half)
        {
            openRoofs++;
            opened.Add((p,half.magnitude));
            if(!late) hearths.Add(new(parent,p,n,true));
            var plot=At(parent,p);
            plot.holes.Patch(p+n*.05f,n,right,rise,half,Range(0,40),RuinMesh.Kind.Roof);
            for(int i=0;i<4;i++)
            {
                // Snapped rafters and battens stick out against the sky.
                var from=p+right*Range(-.8f,.8f)*half.x+rise*Range(-.6f,.5f)*half.y-n*.2f;
                var to=from+n*Range(.35f,.95f)+rise*Range(-.5f,.7f)+right*Range(-.45f,.45f);
                float thick=i<2?.1f:.045f;
                var side=Vector3.Cross(to-from,right).normalized;
                plot.timber.Box((from+to)*.5f,to-from,side*thick*1.4f,Vector3.Cross(side,to-from).normalized*thick);
            }
            for(int i=0;i<9;i++)
            {
                float a=Range(0,Mathf.PI*2);
                var turn=Quaternion.LookRotation(rise,n)*Quaternion.Euler(Range(-16,16),Range(-60,60),Range(-16,16));
                plot.tiles.Box(p+right*(Mathf.Cos(a)*half.x*1.05f)+rise*(Mathf.Sin(a)*half.y*1.05f)+n*.07f,
                    turn*Vector3.right*.23f,turn*Vector3.up*.022f,turn*Vector3.forward*.3f);
            }
        }

        // ---- Streets
        // Along the nodes, at the height of the road. The crack closes at an end that is marked.
        public void Fissure(Transform parent,float half,float seed,bool ember,bool closeStart,bool closeEnd,params Vector3[] nodes)
        {
            random=new System.Random((int)(seed*31));
            var path=Smooth(new(nodes),1.1f);
            float length=0;
            // Not one mesh for the whole street, so that each part can stay out of the picture.
            const int Part=24;
            for(int from=0;from<path.Count-1;from+=Part)
            {
                int first=from;
                var part=path.GetRange(first,Mathf.Min(Part+1,path.Count-first));
                float Open(int i)
                {
                    i+=first;
                    float open=1;
                    if(closeStart) open=Mathf.Min(open,i/4f);
                    if(closeEnd) open=Mathf.Min(open,(path.Count-1-i)/4f);
                    return half*open;
                }
                var plot=At(parent,part[part.Count/2]);
                length=plot.holes.Strip(part,up,Open,half+.8f,half*4.5f,seed,ember?RuinMesh.Kind.Ember:RuinMesh.Kind.Fissure,length);
            }
            cracks++;
            for(int i=2;i<path.Count-2;i++)
            {
                var along=(path[i+1]-path[i-1]).normalized;
                var across=Vector3.Cross(up,along);
                var plot=At(parent,path[i]);
                // Slabs that tip up at the edge of the crack. Low enough to walk over.
                for(int s=-1;s<=1;s+=2)
                {
                    if(half<.1f || random.Next(5)<2) continue;
                    float wide=Range(.35f,.8f),lift=Range(.03f,.1f),deep=Range(.3f,.55f);
                    var centre=path[i]+across*(s*(half+.52f+deep*.5f))+up*(lift*.5f-.045f)+along*Range(-.3f,.3f);
                    var turn=Quaternion.AngleAxis(Range(-14,14),up);
                    Slab(plot,centre,turn*along*wide,up*.1f,turn*across*deep-up*(s*lift));
                }
                // Side branches, thinner and quickly closing.
                if(i%4!=0) continue;
                int side=random.Next(2)*2-1;
                var branch=new List<Vector3>{path[i]};
                float bend=Range(.5f,1.3f),reach=Range(1.6f,2.9f);
                for(int k=1;k<=6;k++)
                    branch.Add(path[i]+along*(bend*reach*k/6+.2f*Mathf.Sin(k*2+seed))+across*(side*reach*k/6));
                float narrow=half*.4f,own=Range(0,40);
                plot.holes.Strip(branch,up,k=>narrow*(1-k/6f),.45f,half*2,own,RuinMesh.Kind.Fissure);
            }
        }
    }

    // Every street of the survey: its line in the middle of the road, 28 mm above the ground.
    void BuildRuins(CompactVillage village,Transform detail)
    {
        var openings=new List<Opening>();
        foreach(var (centre,normal,width,height,panes) in village.SurveyWindows) openings.Add((centre,normal,width,height,panes));
        openings.AddRange(StreetWindows.Panels(detail.Find("Door").GetComponent<MeshFilter>().sharedMesh.vertices,StreetWindows.DoorWidth,StreetWindows.DoorHeight));
        var paving=village.FullPaving;
        var ruins=new Ruins(openings,VillageSurface("Rose")){ground=p=>(paving.At(p)??"Pavers",true),dirt=streetDirt,lifted=LiftedStones};
        Physics.SyncTransforms();
        var whole=new List<(MeshCollider,Transform,int)>();
        var street=new List<Vector3>();
        for(float z=-82;z<=182;z+=4) street.Add(new(GrotestraatX(z),0,z));
        for(float x=8;x<=80;x+=6) street.Add(new(x,0,-39.6f+x*.105f));
        for(float x=28;x<=70;x+=6) street.Add(new(x,0,136-x*.2f));
        foreach(var house in Object.FindObjectsByType<MeshCollider>())
        {
            var b=house.bounds;
            if(!house.name.StartsWith("BAG ") || house.name==SurveyMill || house.name==SurveyChurch || house.name==Watermill.Survey) continue;
            // The starting house and the hall have their own look and their own rooms.
            if(b.Contains(new(14,2,-20)) || b.Contains(NightWatch.SurveyHall-NightWatch.HallFront*3+Vector3.up*2)) continue;
            var focus=street[0];
            foreach(var p in street) if((p-b.center).sqrMagnitude<(focus-b.center).sqrMagnitude) focus=p;
            if(new Vector2(focus.x-b.center.x,focus.z-b.center.z).magnitude>46) continue;
            var parent=village.RoofParent(house.transform,lookRoot,middleWindows,northWindows);
            int seed=Mathf.RoundToInt(b.center.x*7+b.center.z*131);
            ruins.Damage(house,parent,focus,null,seed);
            if(b.max.y<4.5f) continue;
            if(seed%5!=0) ruins.OpenRoof(house,parent,seed+1);
            if(b.size.x*b.size.z>190) ruins.OpenRoof(house,parent,seed+2);
            if(b.size.x*b.size.z>90 && seed%3==0 && parent!=middleWindows) whole.Add((house,parent,seed));
        }
        foreach(var window in village.SurveyWindows)
        {
            var p=window.centre;
            ruins.Windows(village.OnCutBuilding(p)?middleWindows:p.z<-3?lookRoot:p.z<107?middleWindows:northWindows,window,StreetRoom(window).x);
        }
        GrotestraatRoots(ruins);
        decline=new Decline();
        LateRuins(ruins,whole);
        ruins.Finish("village");
        decline.Ignite(ruins.hearths,middleWindows);
        BurnTower();
        decline.Settle();
    }
    // The middle of the Grotestraat.
    static readonly Vector2[] grotestraat={
        new(-82,-21),new(-74,-17.8f),new(-66,-14.4f),new(-58,-11.7f),new(-50,-9.4f),new(-42,-7),new(-34,-4.4f),new(-26,-2.4f),
        new(-18,-1.4f),new(-10,-.6f),new(-2,.4f),new(6,1.2f),new(14,2),new(22,2.8f),new(30,3.6f),new(38,4.4f),new(86,9.4f),
        new(102,11.6f),new(110,12.4f),new(126,14),new(142,16.4f),new(150,17.8f),new(158,19.2f),new(166,20.6f),new(174,22.2f),new(182,24.2f)};
    internal static float GrotestraatX(float z)
    {
        int i=1;
        while(i<grotestraat.Length-1 && grotestraat[i].x<z) i++;
        return Mathf.LerpUnclamped(grotestraat[i-1].y,grotestraat[i].y,(z-grotestraat[i-1].x)/(grotestraat[i].x-grotestraat[i-1].x));
    }
}
