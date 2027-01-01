using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Netcode;

// Every window that can break. A pane is a flat piece of glass that something else draws. Its first
// hit puts a mesh with a hole just in front of it (OplooShards), so whole windows cost nothing to draw.
// Panes register in the same order on every machine, so a number is enough to name one online.
internal static class Glazing
{
    sealed class Pane
    {
        public int index;
        public Cell cell;
        // In the frame of the cell. The points are the triangles of the glass.
        public Vector3 centre,normal,right,rise;
        public Vector3[] points;
        public Vector2 size,hit,firstHit;
        // How far its corners reach, and the radius of the hole: 0 is a whole pane.
        public float reach,radius,first;
        public Vector4 room;
        public Sheet sheet;
        public int box;
        public Kind kind;
        public bool blind,placed,view,continuous;
        public bool Clear=>sheet!=null;
        // Car glass falls out at the first hit. In other glass a bullet leaves a hole with cracks.
        public float Bullet=>kind==Kind.Crumbs?Mathf.Min(reach*3.4f,6.3f):.11f;
        public bool Gone=>radius>=reach*3.3f;
        public Vector3 At(Vector2 p)=>centre+right*p.x+rise*p.y;
        public Vector2 Flat(Vector3 p)=>new(Vector3.Dot(p-centre,right),Vector3.Dot(p-centre,rise));
    }
    // The numbers are those of OplooGlass.hlsl.
    internal enum Kind {Plain,Crumbs,Windscreen}
    // Neighbouring panes under one parent share a mesh for their holes.
    sealed class Cell
    {
        public Transform parent;
        public Bounds bounds;
        public readonly List<Pane> panes=new();
        public bool stale;
        public MeshFilter holes;
    }
    // A mesh of boxes of glass you can look through. A broken box is left out of it.
    internal sealed class Sheet
    {
        internal MeshFilter filter;
        internal Mesh whole;
        internal System.Func<HashSet<int>,Mesh> build;
        internal readonly HashSet<int> gone=new();
        internal bool stale;
    }

    const float CellSize=24,Lift=.004f;
    static readonly List<Pane> panes=new(),broken=new();
    static readonly Dictionary<(Transform parent,int x,int z),Cell> cells=new();
    static readonly List<Cell> order=new();
    static readonly List<Sheet> sheets=new();
    static readonly List<(Pane pane,float distance)> passed=new();
    static readonly Dictionary<int,int> fresh=new();
    static Material shards;
    // A new match counts one up, so that guests know that all glass is whole again.
    static byte match;
    static int refresh;
    // Glass that stops walkers, but no bullets and no sight.
    internal static int Covers {get;private set;}
    internal static int Count=>panes.Count;
    internal static int Broken=>broken.Count;
    internal static System.Action<Vector3,Vector3,float> Broke;

    internal static void Begin()
    {
        panes.Clear();broken.Clear();cells.Clear();order.Clear();sheets.Clear();fresh.Clear();before.Clear();
        check=0;effects=int.MaxValue;
        shards=null;Broke=null;falling?.Clear();falling=null;
        match=0;
        refresh=Covers=0;
    }

    // ------------------------------------------------------------------ registering

    // Finds the panes in a mesh: triangles that share an edge and look the same way.
    internal static void Add(Transform parent,IReadOnlyList<Vector3> points,IReadOnlyList<int> triangles,
        System.Func<int,Vector4> room=null,Sheet sheet=null,bool car=false,bool blind=false)
    {
        int count=triangles.Count/3;
        var group=new int[count];
        var normals=new Vector3[count];
        int Root(int i){while(group[i]!=i) i=group[i]=group[group[i]];return i;}
        static Vector3Int Key(Vector3 p)=>Vector3Int.RoundToInt(p*500);
        var edges=new Dictionary<(Vector3Int,Vector3Int),List<int>>();
        for(int i=0;i<count;i++)
        {
            group[i]=i;
            Vector3 a=points[triangles[i*3]],b=points[triangles[i*3+1]],c=points[triangles[i*3+2]];
            normals[i]=Vector3.Cross(b-a,c-a);
            if(normals[i].sqrMagnitude<1e-10f) continue;
            for(int k=0;k<3;k++)
            {
                Vector3Int p=Key(points[triangles[i*3+k]]),q=Key(points[triangles[i*3+(k+1)%3]]);
                if((p.x,p.y,p.z).CompareTo((q.x,q.y,q.z))>0) (p,q)=(q,p);
                if(!edges.TryGetValue((p,q),out var list)) edges[(p,q)]=list=new(2);
                foreach(int other in list)
                    if(Vector3.Dot(normals[i].normalized,normals[other].normalized)>.93f) group[Root(i)]=Root(other);
                list.Add(i);
            }
        }
        var pieces=new Dictionary<int,List<int>>();
        var found=new List<List<int>>();
        for(int i=0;i<count;i++)
        {
            if(normals[i].sqrMagnitude<1e-10f) continue;
            int root=Root(i);
            if(!pieces.TryGetValue(root,out var list)){pieces[root]=list=new();found.Add(list);}
            list.Add(i);
        }
        var boxes=new HashSet<int>();
        foreach(var piece in found)
        {
            Vector3 sum=Vector3.zero;
            float area=0;
            foreach(int i in piece){sum+=normals[i];area+=normals[i].magnitude;}
            // Bottles, lamps and other round things, and glass that lies flat.
            if(sum.magnitude<area*.8f || area*.5f<.04f) continue;
            var n=sum.normalized;
            if(Mathf.Abs(n.y)>.95f) continue;
            var right=Vector3.Cross(Vector3.up,n).normalized;
            var rise=Vector3.Cross(n,right);
            var corners=new Vector3[piece.Count*3];
            Vector2 low=Vector2.one*float.MaxValue,high=-low;
            for(int i=0;i<corners.Length;i++)
            {
                corners[i]=points[triangles[piece[i/3]*3+i%3]];
                var flat=new Vector2(Vector3.Dot(corners[i],right),Vector3.Dot(corners[i],rise));
                low=Vector2.Min(low,flat);high=Vector2.Max(high,flat);
            }
            var size=high-low;
            if(Mathf.Min(size.x,size.y)<.09f) continue;
            int first=triangles[piece[0]*3];
            // Both sides of a box are the same pane.
            if(sheet!=null && !boxes.Add(first/24)) continue;
            var middle=(low+high)*.5f;
            var pane=new Pane{index=panes.Count,normal=n,right=right,rise=rise,size=size,points=corners,
                centre=right*middle.x+rise*middle.y+n*(Vector3.Dot(sum,Average(corners))/sum.magnitude),
                room=room!=null?room(first):Vector4.zero,sheet=sheet,box=first/24,blind=blind,
                kind=!car?Kind.Plain:Mathf.Abs(n.y)>.35f && size.x>.8f?Kind.Windscreen:Kind.Crumbs};
            foreach(var p in corners) pane.reach=Mathf.Max(pane.reach,(p-pane.centre).magnitude);
            var key=(parent,Mathf.FloorToInt(pane.centre.x/CellSize),Mathf.FloorToInt(pane.centre.z/CellSize));
            if(!cells.TryGetValue(key,out var cell))
            {
                cells[key]=cell=new Cell{parent=parent,bounds=new Bounds(corners[0],Vector3.zero)};
                order.Add(cell);
            }
            foreach(var p in corners) cell.bounds.Encapsulate(p);
            pane.cell=cell;
            cell.panes.Add(pane);
            panes.Add(pane);
        }
    }
    static Vector3 Average(Vector3[] points)
    {
        var sum=Vector3.zero;
        foreach(var p in points) sum+=p;
        return sum/points.Length;
    }
    // One flat rectangle, for a window that is made of many small pieces.
    internal static void Add(Transform parent,Vector3 centre,Vector3 normal,float width,float height,Vector4 room=default)
    {
        Vector3 x=Vector3.Cross(Vector3.up,normal)*(width*.5f),y=Vector3.up*(height*.5f);
        Add(parent,new[]{centre-x-y,centre+x-y,centre+x+y,centre-x+y},new[]{0,1,2,0,2,3},_=>room);
    }
    // Behind glass that looks out of a building.
    internal static readonly Vector4 Sky=new(-1,0,0,0);
    // The room behind a window that has none yet. OplooRoom.hlsl draws it.
    internal static Vector4 Room(Vector3 at,Vector4 given,float height)
    {
        if(given.x!=0) return given;
        float number=Mathf.Repeat(Mathf.Sin(at.x*12.9898f+at.y*37.719f+at.z*78.233f)*437.585f,1)*.98f+.01f;
        float width=3.3f+.9f*Mathf.Repeat(number*7,1);
        return new(number,width*Mathf.Lerp(.38f,.62f,Mathf.Repeat(number*13,1)),Mathf.Clamp(height*.5f+.7f,1.3f,1.6f),width);
    }
    // Glass of the old village can look out or in. Somebody under a roof looks out.
    static void Place(Pane pane)
    {
        if(pane.placed) return;
        pane.placed=true;
        if(pane.Clear || pane.kind!=Kind.Plain || pane.room.x!=0) return;
        var parent=pane.cell.parent;
        Vector3 at=parent.TransformPoint(pane.centre),ahead=parent.TransformDirection(pane.normal);
        bool Roof(Vector3 p)=>NightWatch.ShotCast(p,Vector3.up,out _,14);
        pane.room=Roof(at+ahead*.7f) && Roof(at+ahead*1.6f)?Sky:Room(at,default,pane.size.y);
    }
    // The flat glass in these outer walls shows the sky and the roofs outside to who stands inside.
    internal static void LookOut(Transform parent,Bounds house)
    {
        foreach(var pane in panes)
        {
            if(pane.cell.parent!=parent || pane.Clear || pane.kind!=Kind.Plain || pane.room.x>0 || !house.Contains(pane.centre)) continue;
            // Not table tops and jars.
            if(Mathf.Abs(pane.normal.y)>.3f || Mathf.Min(pane.size.x,pane.size.y)<.4f) continue;
            // Inwards, and close to an outer wall.
            var wall=pane.centre-pane.normal*1.3f;
            if(Vector3.Dot(house.center-pane.centre,pane.normal)<=0 || house.Contains(wall)) continue;
            pane.room=Sky;
            pane.placed=pane.view=pane.cell.stale=true;
        }
    }
    internal static void Add(Sheet sheet,Transform parent,IReadOnlyList<Vector3> points,IReadOnlyList<int> triangles,bool continuous)
    {
        int first=panes.Count;
        sheets.Add(sheet);
        Add(parent,points,triangles,null,sheet);
        // Keep both intact and damaged shelter panels on the same translucent material.
        if(continuous && panes.Count>first)
        {
            sheet.filter.GetComponent<Renderer>().enabled=false;
            for(int i=first;i<panes.Count;i++) panes[i].continuous=panes[i].cell.stale=true;
        }
        foreach(var solid in parent.GetComponents<BoxCollider>())
            for(int i=0;i+23<points.Count;i+=24)
            {
                var box=new Bounds(points[i],Vector3.zero);
                for(int k=1;k<24;k++) box.Encapsulate(points[i+k]);
                if((box.center-solid.center).sqrMagnitude>1e-4f || (box.size-solid.size).sqrMagnitude>1e-4f) continue;
                if(NightWatch.WalkingCover.Add(solid)) Covers++;
            }
    }

    // ------------------------------------------------------------------ breaking

    // Where a bullet goes through or into glass. `wall` is true when it ends in scenery, just behind most panes.
    // Returns true when that end lies behind a pane, so that the wall itself was not hit.
    internal static bool Shot(Vector3 from,Vector3 direction,float distance,bool wall,out float glass)
    {
        const float Behind=.25f,Deep=.6f;
        glass=distance;
        Pane nearest=null;
        float limit=distance+(wall?Behind:0);
        passed.Clear();
        foreach(var cell in order)
        {
            if(!cell.parent || !cell.parent.gameObject.activeInHierarchy) continue;
            Vector3 start=cell.parent.InverseTransformPoint(from),way=cell.parent.InverseTransformDirection(direction);
            var bounds=cell.bounds;
            bounds.Expand(.1f);
            if(!bounds.IntersectRay(new Ray(start,way),out float near) || near>limit) continue;
            foreach(var pane in cell.panes)
            {
                if(!Meets(pane,start,way,limit,out float t)) continue;
                // Nothing stands behind clear glass, so it has to be in front of what the bullet hits.
                if(pane.Clear){if(t<=distance+.02f) passed.Add((pane,t));}
                else if(nearest==null || t<glass){nearest=pane;glass=t;}
            }
        }
        foreach(var (pane,t) in passed)
            if(nearest==null || t<glass) Strike(pane,from+direction*t,0);
        if(nearest!=null) Strike(nearest,from+direction*glass,0);
        else glass=distance;
        return wall && nearest!=null && distance-glass<Deep;
    }
    static bool Meets(Pane pane,Vector3 from,Vector3 way,float limit,out float distance)
    {
        distance=0;
        float facing=-Vector3.Dot(way,pane.normal);
        if(pane.Clear?Mathf.Abs(facing)<.02f:facing<.02f) return false;
        var to=pane.centre-from;
        float along=Vector3.Dot(to,way);
        if(along<-pane.reach || along>limit+pane.reach || to.sqrMagnitude-along*along>pane.reach*pane.reach) return false;
        for(int i=0;i<pane.points.Length;i+=3)
        {
            Vector3 a=pane.points[i],u=pane.points[i+1]-a,v=pane.points[i+2]-a;
            var p=Vector3.Cross(way,v);
            float det=Vector3.Dot(u,p);
            if(Mathf.Abs(det)<1e-7f) continue;
            var s=from-a;
            float x=Vector3.Dot(s,p)/det;
            if(x<-1e-4f || x>1.0001f) continue;
            var q=Vector3.Cross(s,u);
            float y=Vector3.Dot(way,q)/det;
            if(y<-1e-4f || x+y>1.0001f) continue;
            distance=Vector3.Dot(v,q)/det;
            if(distance>=0 && distance<=limit) return true;
        }
        return false;
    }
    static void Strike(Pane pane,Vector3 world,float blast)
    {
        var at=pane.Flat(pane.cell.parent.InverseTransformPoint(world));
        float radius=pane.radius,wide=Mathf.Max(pane.Bullet,blast);
        var hit=radius>0?pane.hit:at;
        if(radius<=0) radius=wide;
        else
        {
            // A bullet that flies through the hole breaks nothing more.
            float away=(at-hit).magnitude;
            if(pane.Gone || blast<=0 && away<radius*.5f) return;
            // Cracked glass holds less and less.
            radius=Mathf.Max(blast>0?radius+wide*.5f:radius*2.1f+.08f,away+wide*.6f);
        }
        // What the packet can hold, so that a guest sees exactly this hole.
        hit=Unpack(pane,PackHit(pane,hit));
        radius=Mathf.Min(255,Mathf.CeilToInt(radius*40))/40f;
        if(radius<=pane.radius) return;
        fresh[pane.index]=4;
        float old=pane.radius;
        Change(pane,hit,radius);
        if(effects--<=0) return;
        Drop(pane,old);
        Broke?.Invoke(world,pane.cell.parent.TransformDirection(pane.normal),radius);
    }
    static void Change(Pane pane,Vector2 hit,float radius)
    {
        if(pane.radius<=0) broken.Add(pane);
        Place(pane);
        pane.hit=hit;
        pane.radius=radius;
        pane.cell.stale=true;
        if(pane.sheet!=null && pane.sheet.gone.Add(pane.box)) pane.sheet.stale=true;
    }

    static GlassFall falling;
    // An explosion can break dozens of panes. Only the first ones throw pieces.
    static int effects=int.MaxValue;
    static bool checking;
    // The pieces between the old hole and the new one come down, most of them on the side of the shot.
    static void Drop(Pane pane,float old)
    {
        if(pane.kind==Kind.Windscreen || checking) return;
        float radius=Mathf.Min(pane.radius,pane.reach*2);
        float area=Mathf.Min(pane.size.x*pane.size.y,Mathf.PI*(radius*radius-Mathf.Min(old*old,radius*radius)));
        bool crumbs=pane.kind==Kind.Crumbs;
        int count=Mathf.Clamp(Mathf.RoundToInt(area*(crumbs?60:26))+3,4,crumbs?60:34);
        falling??=new GlassFall(Shards());
        var parent=pane.cell.parent;
        Vector3 normal=parent.TransformDirection(pane.normal),right=parent.TransformDirection(pane.right),rise=parent.TransformDirection(pane.rise);
        var middle=parent.TransformPoint(pane.centre);
        falling.Aim(middle,normal,pane.Clear);
        var half=pane.size*.5f;
        for(int i=0;i<count;i++)
        {
            float away=Mathf.Lerp(old*.8f,radius,Mathf.Sqrt(Random.value)),turn=Random.value*Mathf.PI*2;
            var p=pane.hit+new Vector2(Mathf.Cos(turn),Mathf.Sin(turn))*away;
            p=new(Mathf.Clamp(p.x,-half.x,half.x),Mathf.Clamp(p.y,-half.y,half.y));
            float size=crumbs?Random.Range(.008f,.022f):Mathf.Lerp(.02f,Mathf.Clamp(.10f+away*.22f,.10f,.26f),Random.value*Random.value);
            falling.Add(middle+right*p.x+rise*p.y,normal,right,rise,size,pane.Clear && Random.value<.5f);
        }
    }

    // An explosion takes out the windows that it can see.
    internal static void Blast(Vector3 point,float radius)
    {
        radius*=.9f;
        effects=10;
        foreach(var cell in order)
        {
            if(!cell.parent || !cell.parent.gameObject.activeInHierarchy) continue;
            var local=cell.parent.InverseTransformPoint(point);
            if(cell.bounds.SqrDistance(local)>radius*radius) continue;
            foreach(var pane in cell.panes)
            {
                if(!pane.Clear && Vector3.Dot(local-pane.centre,pane.normal)<=0) continue;
                var flat=pane.Flat(local);
                var half=pane.size*.5f;
                var at=pane.At(new Vector2(Mathf.Clamp(flat.x,-half.x,half.x),Mathf.Clamp(flat.y,-half.y,half.y)));
                float away=(at-local).magnitude;
                if(away>radius) continue;
                var world=cell.parent.TransformPoint(at);
                var way=world-point;
                float open=away-.3f;
                if(open>0 && NightWatch.ShotCast(point,way/away,out _,open)) continue;
                Strike(pane,world,Mathf.Max(.2f,(radius-away)*.9f));
            }
        }
        effects=int.MaxValue;
    }

    // Break the pane nearest to this point of the full village from the start. It is broken again in every new match.
    internal static void Preset(Vector3 world,float radius)
    {
        Pane best=null;
        float nearest=4;
        foreach(var pane in panes)
        {
            float away=(pane.cell.parent.TransformPoint(pane.centre)-world).magnitude-pane.reach*.5f;
            if(away<nearest){nearest=away;best=pane;}
        }
        if(best==null){Debug.LogError($"No window to start broken at {world}");return;}
        var half=best.size*.4f;
        var flat=best.Flat(best.cell.parent.InverseTransformPoint(world));
        flat=new(Mathf.Clamp(flat.x,-half.x,half.x),Mathf.Clamp(flat.y,-half.y,half.y));
        best.firstHit=Unpack(best,PackHit(best,flat));
        best.first=Mathf.Clamp(Mathf.CeilToInt(radius*40),1,255)/40f;
        Change(best,best.firstHit,best.first);
    }

    internal static void Reset()
    {
        match++;
        if(broken.Exists(p=>p.radius>p.first))
        {
            before.Clear();
            foreach(var pane in broken) before.Add((pane,pane.hit,pane.radius));
        }
        Restore();
    }
    // When another player takes over as host the match goes on, with the same windows broken.
    static readonly List<(Pane pane,Vector2 hit,float radius)> before=new();
    internal static void Continue()
    {
        foreach(var (pane,hit,radius) in before) if(radius>pane.radius) Change(pane,hit,radius);
        before.Clear();
    }
    // Any other match starts without the windows of an earlier one.
    internal static void Forget()=>before.Clear();
    static void Restore()
    {
        falling?.Clear();
        fresh.Clear();
        refresh=0;
        foreach(var pane in broken)
        {
            pane.radius=0;
            pane.cell.stale=true;
            if(pane.sheet!=null && pane.sheet.gone.Remove(pane.box)) pane.sheet.stale=true;
        }
        broken.Clear();
        foreach(var pane in panes) if(pane.first>0) Change(pane,pane.firstHit,pane.first);
    }

    // ------------------------------------------------------------------ online

    static (byte x,byte y) PackHit(Pane pane,Vector2 p)=>(
        (byte)Mathf.RoundToInt(Mathf.Clamp01(p.x/pane.size.x+.5f)*255),(byte)Mathf.RoundToInt(Mathf.Clamp01(p.y/pane.size.y+.5f)*255));
    static Vector2 Unpack(Pane pane,(byte x,byte y) p)=>new((p.x/255f-.5f)*pane.size.x,(p.y/255f-.5f)*pane.size.y);

    // New holes go out in four packets, because one may get lost. Older ones take turns, for players who join later.
    const int News=12,Old=10;
    static readonly List<int> sent=new();
    // Two computers that found other panes would break the wrong ones, so then nothing is shared.
    static ushort check;
    static ushort Check()
    {
        if(check!=0) return check;
        uint sum=2166136261;
        foreach(var pane in panes) sum=(sum^(uint)(pane.points.Length+(pane.Clear?512:0)+1024*(int)pane.kind))*16777619;
        sum=(sum^(uint)panes.Count)*16777619;
        return check=(ushort)Mathf.Max(1,(int)((sum^(sum>>16))&0xffff));
    }
    static bool warned;
    internal static void Write(FastBufferWriter w)
    {
        w.WriteValueSafe(match);w.WriteValueSafe(Check());
        sent.Clear();
        foreach(int index in fresh.Keys) if(sent.Count<News) sent.Add(index);
        int news=sent.Count;
        for(int i=0;i<Old && i<broken.Count;i++) sent.Add(broken[refresh++%broken.Count].index);
        w.WriteValueSafe((byte)news);w.WriteValueSafe((byte)sent.Count);
        for(int i=0;i<sent.Count;i++)
        {
            var pane=panes[sent[i]];
            var (x,y)=PackHit(pane,pane.hit);
            w.WriteValueSafe((ushort)pane.index);w.WriteValueSafe(x);w.WriteValueSafe(y);
            w.WriteValueSafe((byte)Mathf.RoundToInt(pane.radius*40));
            if(i<news && --fresh[pane.index]<=0) fresh.Remove(pane.index);
        }
    }
    internal static void Read(FastBufferReader r)
    {
        r.ReadValueSafe(out byte now);r.ReadValueSafe(out ushort theirs);
        r.ReadValueSafe(out byte news);r.ReadValueSafe(out byte count);
        if(now!=match){match=now;Restore();}
        for(int i=0;i<count;i++)
        {
            r.ReadValueSafe(out ushort index);r.ReadValueSafe(out byte x);r.ReadValueSafe(out byte y);r.ReadValueSafe(out byte size);
            if(theirs!=Check())
            {
                if(!warned) Debug.LogWarning($"Glass differs from the host: {panes.Count} panes");
                warned=true;
                continue;
            }
            if(index>=panes.Count) continue;
            var pane=panes[index];
            float radius=size/40f;
            if(radius<=pane.radius) continue;
            var hit=Unpack(pane,(x,y));
            float old=pane.radius;
            Change(pane,hit,radius);
            if(i>=news || i>=10) continue;
            Drop(pane,old);
            Broke?.Invoke(pane.cell.parent.TransformPoint(pane.At(hit)),pane.cell.parent.TransformDirection(pane.normal),radius);
        }
    }

    // ------------------------------------------------------------------ drawing

    internal static void Draw(float dt=0)
    {
        falling?.Tick(dt);
        foreach(var sheet in sheets)
        {
            if(!sheet.stale || !sheet.filter) continue;
            sheet.stale=false;
            var old=sheet.filter.sharedMesh;
            sheet.filter.sharedMesh=sheet.gone.Count==0?sheet.whole:sheet.build(sheet.gone);
            if(old!=sheet.whole) Object.Destroy(old);
        }
        foreach(var cell in order)
        {
            if(!cell.stale || !cell.parent) continue;
            cell.stale=false;
            Cut(cell);
        }
    }
    static Material Shards()=>shards??=new Material(Resources.Load<Shader>("OplooShards")){name="Shot glass"};
    static readonly List<Vector3> at=new(),facing=new();
    static readonly List<Vector4> flat=new(),rooms=new(),shots=new(),kinds=new();
    static readonly List<int> index=new();
    static void Cut(Cell cell)
    {
        at.Clear();facing.Clear();flat.Clear();rooms.Clear();shots.Clear();kinds.Clear();index.Clear();
        foreach(var pane in cell.panes)
        {
            if(pane.radius<=0 && !pane.view && !pane.continuous) continue;
            float seed=(pane.index*.6180339f)%1*.97f+.01f;
            foreach(var p in pane.points)
            {
                var q=pane.Flat(p);
                index.Add(at.Count);
                at.Add(pane.Clear?p:p+pane.normal*Lift);
                facing.Add(pane.normal);
                flat.Add(new(q.x,q.y,pane.size.x,pane.size.y));
                rooms.Add(pane.room);
                // A whole pane has its hole far outside.
                shots.Add(pane.radius>0?new(pane.hit.x,pane.hit.y,pane.radius,seed):new(99,99,.03f,seed));
                kinds.Add(new(pane.Clear?1:0,(int)pane.kind,pane.blind?1:0,pane.view?1:0));
            }
        }
        if(!cell.holes)
        {
            if(at.Count==0) return;
            var node=new GameObject("Shot glass");
            node.transform.SetParent(cell.parent,false);
            cell.holes=node.AddComponent<MeshFilter>();
            cell.holes.sharedMesh=new Mesh{name="Shot glass"};
            var painter=node.AddComponent<MeshRenderer>();
            painter.sharedMaterial=Shards();
            painter.shadowCastingMode=ShadowCastingMode.Off;
            painter.receiveShadows=false;
        }
        cell.holes.gameObject.SetActive(at.Count>0);
        var mesh=cell.holes.sharedMesh;
        mesh.Clear();
        if(at.Count==0) return;
        mesh.indexFormat=at.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16;
        mesh.SetVertices(at);
        mesh.SetNormals(facing);
        mesh.SetUVs(0,flat);mesh.SetUVs(1,rooms);mesh.SetUVs(2,shots);mesh.SetUVs(3,kinds);
        mesh.SetTriangles(index,0);
    }

    // ------------------------------------------------------------------ checks

    // Fires at every pane that stands in this map, from just in front of it. Something may hang over the pane, but not all of it.
    // The pane nearest to a point that can be seen from this far in front of it.
    internal static bool Near(Vector3 point,float far,out Vector3 at,out Vector3 normal)
    {
        at=normal=Vector3.zero;
        float nearest=float.MaxValue;
        foreach(var pane in panes)
        {
            var parent=pane.cell.parent;
            if(!parent.gameObject.activeInHierarchy || pane.Clear || pane.size.y<.5f) continue;
            Vector3 centre=parent.TransformPoint(pane.centre),ahead=parent.TransformDirection(pane.normal);
            float away=(centre-point).sqrMagnitude;
            if(away>=nearest || Mathf.Abs(ahead.y)>.1f || NightWatch.ShotCast(centre+ahead*far,-ahead,out _,far-.4f) ||
                NightWatch.ShotCast(centre+ahead*.4f,ahead,out _,far-.4f)) continue;
            nearest=away;at=centre;normal=ahead;
        }
        return nearest<float.MaxValue;
    }
    internal static readonly List<(Vector3 at,Vector3 normal)> Hidden=new();
    internal static bool Verify()
    {
        Reset();
        checking=true;
        Hidden.Clear();
        int tried=0,missed=0,behind=0,backs=0;
        var covered=new List<(Pane pane,string cover)>();
        var clock=new System.Diagnostics.Stopwatch();
        int calls=0;
        foreach(var pane in panes)
        {
            var parent=pane.cell.parent;
            if(!parent.gameObject.activeInHierarchy) continue;
            tried++;
            bool hit=pane.radius>0,second=false;
            string cover="nothing";
            for(int k=0;k<18 && !hit && !(second && k>=9);k++)
            {
                var spot=pane.At(new Vector2((k%3-1)*.3f*pane.size.x,(k/3%3-1)*.3f*pane.size.y));
                Vector3 to=parent.TransformPoint(spot),way=-parent.TransformDirection(pane.normal);
                // A newer pane or a wall can stand more than half a metre in front of it.
                float back=k<9?.45f:.9f;
                var from=to-way*back;
                bool wall=NightWatch.ShotCast(from,way,out var end,40);
                clock.Start();
                Shot(from,way,wall?end.distance:40,wall,out float glass);
                clock.Stop();
                calls++;
                hit=pane.radius>0;
                // The village has older panes right behind newer ones. Then the one in front breaks, and that is what you see.
                second|=!hit && glass!=(wall?end.distance:40) && glass<back+.01f;
                if(wall && end.distance<back) cover=$"{end.collider.name} ({end.collider.GetType().Name}) {end.distance:F2}";
            }
            if(hit) continue;
            if(second){behind++;continue;}
            covered.Add((pane,cover));
        }
        foreach(var (pane,cover) in covered)
        {
            // The back of a pane against a wall is fine when its front breaks.
            if(pane.cell.panes.Exists(p=>p.radius>0 && Vector3.Dot(p.normal,pane.normal)<-.98f &&
                (p.centre-pane.centre).sqrMagnitude<.01f && (p.size-pane.size).sqrMagnitude<.01f)){backs++;continue;}
            missed++;
            var parent=pane.cell.parent;
            Hidden.Add((parent.TransformPoint(pane.centre),parent.TransformDirection(pane.normal)));
            if(missed<=40) Debug.Log($"Glass covered {parent.name} at {parent.TransformPoint(pane.centre)} size={pane.size} by {cover}");
        }
        checking=false;
        // A guest who joins now gets the same holes.
        var state=new Dictionary<int,(Vector2,float)>();
        foreach(var pane in broken) state[pane.index]=(pane.hit,pane.radius);
        var packets=new List<FastBufferReader>();
        fresh.Clear();
        for(int i=0;i<=broken.Count/Old;i++)
        {
            using var w=new FastBufferWriter(200,Unity.Collections.Allocator.Temp,2000);
            Write(w);
            packets.Add(new FastBufferReader(w,Unity.Collections.Allocator.Persistent));
        }
        Restore();
        bool whole=broken.Count==panes.FindAll(p=>p.first>0).Count;
        foreach(var packet in packets){Read(packet);packet.Dispose();}
        bool shared=broken.Count==state.Count;
        foreach(var pane in broken) shared&=state.TryGetValue(pane.index,out var s) && (s.Item1-pane.hit).sqrMagnitude<1e-6f && Mathf.Abs(s.Item2-pane.radius)<1e-4f;
        Debug.Log($"Glass panes={panes.Count} cells={order.Count} tried={tried} covered={missed} behind={behind} backs={backs} covers={Covers} whole={whole} shared={shared} "+
            $"shot={clock.Elapsed.TotalMilliseconds*1000/Mathf.Max(1,calls):F1}us");
        Reset();
        return tried>300 && missed*20<tried && whole && shared;
    }
}

public sealed partial class WatchView
{
    sealed partial class HouseMesh
    {
        public void Glaze(Transform parent)=>Glazing.Add(parent,vertices,triangles);
        // Glass you can look through, made of boxes only.
        public void Glaze(Transform parent,MeshFilter filter,bool continuous=false)
        {
            if(!filter) return;
            Glazing.Add(new Glazing.Sheet{filter=filter,whole=filter.sharedMesh,build=Without},parent,vertices,triangles,continuous);
        }
        Mesh Without(HashSet<int> boxes)
        {
            var kept=new List<int>(triangles.Count);
            foreach(int i in triangles) if(!boxes.Contains(i/24)) kept.Add(i);
            var mesh=new Mesh{name="Glass",indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(kept,0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }
    }

    // The windows of the baked scene. Those of the street have new panes in front of them, which BuildWindows registers.
    void GlazeVillage(CompactVillage village,Transform detail)
    {
        foreach(var (points,triangles) in village.Glass)
        {
            var parts=new Dictionary<Transform,List<int>>();
            for(int i=0;i<triangles.Length;i+=3)
            {
                Vector3 a=points[triangles[i]],b=points[triangles[i+1]],c=points[triangles[i+2]];
                var centre=(a+b+c)/3;
                // The small coloured panes of the nave get one large pane in front of them, below.
                var nave=centre-NightWatch.SurveyChurch;
                float along=Vector3.Dot(nave,NightWatch.Nave),aisle=Mathf.Abs(Vector3.Dot(nave,NightWatch.Aisle));
                if(along>3 && along<33 && aisle>4.9f && aisle<5.2f && nave.y>1.8f && nave.y<5.86f) continue;
                var parent=village.OnCutBuilding(centre)?middleWindows:centre.z<-3?lookRoot:centre.z<107?middleWindows:northWindows;
                if(!parts.TryGetValue(parent,out var list)) parts[parent]=list=new();
                for(int k=0;k<3;k++) list.Add(triangles[i+k]);
            }
            foreach(var parent in new[]{lookRoot,middleWindows,northWindows})
                if(parent && parts.TryGetValue(parent,out var list)) Glazing.Add(parent,points,list);
        }
        // The living room and the kitchen of the start house.
        Glazing.LookOut(lookRoot,new Bounds(new(14.2f,1.6f,-21.2f),new(10,3.2f,12.7f)));
        Glazing.LookOut(lookRoot,new Bounds(new(23.25f,1.6f,-17.95f),new(8.4f,3.2f,8.8f)));
        // The windows of the nave are many small coloured panes: see Editor/ChurchRooms.
        for(int i=0;i<12;i++)
        {
            float side=i%2==0?-1:1;
            Glazing.Add(northWindows,NightWatch.SurveyChurch+NightWatch.Nave*(5.8f+i/2*4.8f)+Vector3.up*3.86f+NightWatch.Aisle*(side*4.998f),
                -NightWatch.Aisle*side,2.59f,3.94f,Glazing.Sky);
        }
        // You can look through the window to the garden, so it gets a mesh that can change.
        var garden=detail.Find("WindowGlass");
        if(!garden) return;
        var old=garden.GetComponent<MeshRenderer>();
        var box=garden.GetComponent<MeshFilter>().sharedMesh.bounds;
        if(box.size.x>.1f) return;
        old.enabled=false;
        var pane=new HouseMesh();
        pane.Box(box.center,box.size);
        pane.Glaze(lookRoot,pane.Attach(lookRoot,"Garden window",old.sharedMaterial,false));
    }

    // The glass of a car is one of the materials of its mesh.
    static void GlazeCar(Transform body,Mesh mesh)
    {
        const int Glass=1;
        var points=mesh.vertices;
        var part=mesh.uv;
        var all=mesh.triangles;
        var panes=new List<int>();
        for(int i=0;i<all.Length;i+=3)
            if(Mathf.RoundToInt(part[all[i]].x)==Glass) for(int k=0;k<3;k++) panes.Add(all[i+k]);
        Glazing.Add(body,points,panes,car:true);
    }

    float glassHeard=-1;
    void GlassBroke(Vector3 point,Vector3 normal,float radius)
    {
        fx?.Shards(point,normal,radius);
        // One sound for all pellets of a shot.
        if(bank==null || Time.unscaledTime-glassHeard<.05f) return;
        // A bullet hole ticks, a whole window crashes.
        float much=Mathf.InverseLerp(.1f,.9f,radius);
        glassHeard=Time.unscaledTime;
        Carry(bank.Pick("glass_break"),point,Mathf.Lerp(.36f,.68f,much),Random.Range(.94f,1.08f)*Mathf.Lerp(1.32f,.94f,much),45);
    }
}
