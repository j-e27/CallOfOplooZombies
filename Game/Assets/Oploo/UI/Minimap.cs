using System.Collections.Generic;
using UnityEngine;

// The minimap for matches between players. It turns with you and shows the walls, your teammates
// and the enemies who fired a moment ago. Whoever sneaks or only uses a knife stays off it.
public partial class VillageWalk
{
    const float MapSize=200,MapInset=6,MapEdge=20;
    // Metres from the middle to a side.
    const float MapReach=23;
    const float SpotTime=2.4f;
    AreaChart chart;
    int chartFrame;
    // The last place each enemy fired from, by slot.
    readonly (Vector3 from,float at)[] spotted=new (Vector3,float)[8];

    void ResetMinimap()
    {
        chart?.Clear();
        chart=null;
        // The fences of this area appear with the first picture of the match.
        chartFrame=Time.frameCount+3;
        for(int i=0;i<spotted.Length;i++) spotted[i].at=-99;
    }
    void NoteShot(OplooParty.Member p)
    {
        if(!watch.Versus || p==party.Local || Mate(p) || p.slot>=spotted.Length) return;
        spotted[p.slot]=(p.position,Time.unscaledTime);
    }
    // On a narrow screen the signpost reaches the corner, so the map hangs below it.
    static float MinimapTop(float w)=>w<1120?112:MapEdge;
    static float MinimapBottom(float w)=>MinimapTop(w)+MapSize;

    void Minimap(float w)
    {
        if(chart==null)
        {
            if(Time.frameCount<chartFrame) return;
            Physics.SyncTransforms();
            chart=new AreaChart(watch.Area);
        }
        float top=MinimapTop(w),side=MapSize-2*MapInset,half=side*.5f,cx=MapEdge+MapSize*.5f,cy=top+MapSize*.5f;
        overlay.Board(MapEdge,top,MapSize,MapSize,Theme.Panel);
        // A capture draws only a few frames, so it does not wait.
        if(chart.Work(menuPreview?60000:1.5f)) overlay.Chart(chart,MapEdge+MapInset,top+MapInset,side,transform.position,yaw,MapReach);
        var turn=Quaternion.Euler(0,-yaw,0);
        // Someone beyond the edge is drawn on it, smaller.
        Vector2 Place(Vector3 at,out bool beyond)
        {
            const float Margin=8;
            var d=turn*(at-transform.position)*(half/MapReach);
            float over=Mathf.Max(Mathf.Abs(d.x),Mathf.Abs(d.z))/(half-Margin);
            beyond=over>1;
            if(beyond) d/=over;
            return new(cx+d.x,cy-d.z);
        }
        float now=Time.unscaledTime;
        foreach(var p in party.people)
        {
            if(p==party.Local || p.outOfPlay || p.model==null) continue;
            if(Mate(p))
            {
                var at=Place(p.model.position,out bool beyond);
                overlay.Dart(at.x,at.y,beyond?11:16,yaw-p.model.eulerAngles.y,Tint(p));
                continue;
            }
            float age=now-spotted[p.slot%spotted.Length].at;
            if(age<0 || age>SpotTime) continue;
            var spot=Place(spotted[p.slot%spotted.Length].from,out bool far);
            float alpha=Mathf.Clamp01((SpotTime-age)/.8f),size=far?9:13;
            overlay.Round(spot.x-size*.5f-2,spot.y-size*.5f-2,size+4,size+4,99,Theme.Fade(Theme.Night,.9f*alpha));
            overlay.Round(spot.x-size*.5f,spot.y-size*.5f,size,size,99,Theme.Fade(Theme.Danger,alpha));
        }
        overlay.Dart(cx,cy,19,0,Theme.Chalk);
    }
}

// A floor plan of one match area, measured from the walls themselves. That takes too long for one
// frame, so it is spread over the countdown.
internal sealed class AreaChart
{
    const float Cell=.25f,Margin=2;
    // What stops a player, also the fences that let bullets through.
    const int Solid=1|1<<3|1<<4;
    const byte Inside=1,Low=2,Tall=4,Floor=8;
    static readonly Color32 Ground=new(70,80,97,255),Wall=new(214,217,214,255),Cover=new(128,137,150,255);
    readonly NightWatch.Arena area;
    internal readonly int Wide,Deep;
    readonly Vector2 corner;
    readonly byte[] cells;
    int done;
    Texture2D picture;
    internal Texture2D Picture=>picture;

    internal AreaChart(NightWatch.Arena area)
    {
        this.area=area;
        Vector2 low=area.Outline[0],high=low;
        foreach(var p in area.Outline){low=Vector2.Min(low,p);high=Vector2.Max(high,p);}
        corner=low-Vector2.one*Margin;
        Wide=Mathf.CeilToInt((high.x-low.x+2*Margin)/Cell);
        Deep=Mathf.CeilToInt((high.y-low.y+2*Margin)/Cell);
        cells=new byte[Wide*Deep];
    }
    // True once the plan can be drawn.
    internal bool Work(float milliseconds)
    {
        if(picture) return true;
        double until=Time.realtimeSinceStartupAsDouble+milliseconds*.001;
        while(done<cells.Length)
        {
            Measure(done++);
            if(done%64==0 && Time.realtimeSinceStartupAsDouble>until) return false;
        }
        picture=new Texture2D(Wide,Deep,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        picture.SetPixels32(Paint());
        picture.Apply(false,true);
        return true;
    }
    internal void Clear(){if(picture) Object.Destroy(picture);}
    // Where a spot in the village is on the picture, from 0 to 1.
    internal Vector2 Spot(float x,float z)=>new((x-corner.x)/(Wide*Cell),(z-corner.y)/(Deep*Cell));

    // For the checks: the square metres a player can walk on, and whether a spot is part of that.
    internal float Size{get{int n=0;foreach(var c in cells) if((c&Floor)!=0) n++;return n*Cell*Cell;}}
    internal bool Open(Vector3 p)
    {
        int x=(int)((p.x-corner.x)/Cell),z=(int)((p.z-corner.y)/Cell);
        return x>=0 && z>=0 && x<Wide && z<Deep && (cells[z*Wide+x]&Floor)!=0;
    }

    void Measure(int i)
    {
        float x=corner.x+(i%Wide+.5f)*Cell,z=corner.y+(i/Wide+.5f)*Cell;
        if(VillageBoundary.Inside(area.Outline,x,z)) cells[i]=Inside;
        bool Blocked(float from,float to)=>Physics.CheckBox(new(x,(from+to)*.5f,z),new(Cell*.5f,(to-from)*.5f,Cell*.5f),
            Quaternion.identity,Solid,QueryTriggerInteraction.Ignore);
        // You can look over the low part when you stand.
        if(Blocked(1.4f,1.6f)) cells[i]|=Tall;
        else if(Blocked(.45f,1.4f)) cells[i]|=Low;
    }
    internal Color32[] Paint()
    {
        // The ground is everything a player can walk to from either end.
        var queue=new Queue<int>();
        var clear=new bool[cells.Length];
        var seen=new bool[cells.Length];
        for(int i=0;i<cells.Length;i++) clear[i]=(cells[i]&Inside)!=0 && !Near(i,1,Low|Tall);
        void Start(Vector2 end)
        {
            int x=(int)((end.x-corner.x)/Cell),z=(int)((end.y-corner.y)/Cell);
            for(int dz=-3;dz<=3;dz++)
            for(int dx=-3;dx<=3;dx++)
            {
                int i=(z+dz)*Wide+x+dx;
                if(clear[i] && !seen[i]){seen[i]=true;queue.Enqueue(i);}
            }
        }
        Start(area.West);Start(area.East);
        while(queue.Count>0)
        {
            int i=queue.Dequeue();
            for(int z=-1;z<=1;z++)
            for(int x=-1;x<=1;x++)
            {
                int k=i+z*Wide+x;
                if((cells[k]&(Low|Tall))==0) cells[k]|=Floor;
                if((x==0)==(z==0) || !clear[k] || seen[k]) continue;
                seen[k]=true;
                queue.Enqueue(k);
            }
        }
        var pixels=new Color32[cells.Length];
        for(int i=0;i<pixels.Length;i++)
        {
            // Thin things and the outside of thick ones. What is behind them stays dark.
            if((cells[i]&Floor)!=0) pixels[i]=Ground;
            else if((cells[i]&(Low|Tall))!=0 && Near(i,2,Floor)) pixels[i]=(cells[i]&Tall)!=0?Wall:Cover;
        }
        return pixels;
    }
    // Also true along the rim of the picture, which has to stay empty.
    bool Near(int i,int reach,int what)
    {
        int x=i%Wide,z=i/Wide;
        if(x<reach || z<reach || x>=Wide-reach || z>=Deep-reach) return what!=Floor;
        for(int dz=-reach;dz<=reach;dz++)
        for(int dx=-reach;dx<=reach;dx++) if((cells[i+dz*Wide+dx]&what)!=0) return true;
        return false;
    }
}

internal sealed partial class NightOverlay
{
    // The part of a floor plan around you, with the way you look at the top.
    internal void Chart(AreaChart chart,float x,float y,float size,Vector3 middle,float yaw,float reach)
    {
        float a=yaw*Mathf.Deg2Rad;
        Vector2 right=new Vector2(Mathf.Cos(a),-Mathf.Sin(a))*reach,ahead=new Vector2(Mathf.Sin(a),Mathf.Cos(a))*reach;
        Vector2 Corner(int across,int up)=>chart.Spot(middle.x+right.x*across+ahead.x*up,middle.z+right.y*across+ahead.y*up);
        var image=Take(images,art,cards++,x,y,size,size);
        image.texture=chart.Picture;
        image.color=Color.white;
        image.Corners(Corner(-1,-1),Corner(-1,1),Corner(1,1),Corner(1,-1));
    }

    static Texture2D dart;
    // An arrowhead that shows which way someone looks, on a dark rim. The angle runs anticlockwise from up.
    public void Dart(float cx,float cy,float size,float angle,Color c)
    {
        if(!dart) dart=Arrowhead();
        for(int pass=0;pass<2;pass++)
        {
            float d=pass==0?size*1.4f:size;
            var image=Take(images,art,cards++,cx,cy,d,d,new Vector2(.5f,.5f));
            image.texture=dart;
            image.uvRect=new Rect(0,0,1,1);
            image.color=pass==0?Theme.Fade(Theme.Night,.9f*c.a):c;
            image.rectTransform.localRotation=Quaternion.Euler(0,0,angle);
        }
    }
    static Texture2D Arrowhead()
    {
        const int n=64;
        var pixels=new Color32[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            float u=Mathf.Abs((x+.5f)/n*2-1),v=(y+.5f)/n*2-1;
            // The two long sides, and the notch at the back.
            float side=.9f-v-u*2.3f,notch=v+.85f-(.72f-u)*.55f;
            float a=Mathf.Clamp01(Mathf.Min(side*.4f,notch*.87f)*n*.5f+.5f);
            pixels[y*n+x]=new Color(1,1,1,a);
        }
        var t=new Texture2D(n,n,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
        t.SetPixels32(pixels);
        t.Apply(true,true);
        return t;
    }
}
