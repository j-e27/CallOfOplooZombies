using System.Collections.Generic;
using System.Threading.Tasks;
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
        // What you have in front of you, on a map that turns along.
        overlay.Sight(cx,cy,side);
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
        var way=turn*Vector3.forward;
        way*=(half-9)/Mathf.Max(Mathf.Abs(way.x),Mathf.Abs(way.z));
        overlay.Round(cx+way.x-9,cy-way.z-9,18,18,9,Theme.Fade(Theme.Night,.85f));
        Caption(cx+way.x-12,cy-way.z-13,24,24,"N",16,Theme.Haze,true);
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
            // A fresh shot jumps out for a moment.
            float alpha=Mathf.Clamp01((SpotTime-age)/.8f),size=(far?9:13)*(1+.6f*Mathf.Clamp01(1-age/.18f));
            overlay.Round(spot.x-size,spot.y-size,2*size,2*size,99,Theme.Fade(Theme.Danger,.28f*alpha));
            overlay.Round(spot.x-size*.5f-2,spot.y-size*.5f-2,size+4,size+4,99,Theme.Fade(Theme.Night,.9f*alpha));
            overlay.Round(spot.x-size*.5f,spot.y-size*.5f,size,size,99,Theme.Fade(Theme.Danger,alpha));
        }
        overlay.Dart(cx,cy,19,0,Theme.Chalk);
    }
}

// A floor plan of one match area, measured from the walls themselves. The measuring is spread over
// the countdown, and the painting happens beside the game, so neither holds up a frame.
internal sealed class AreaChart
{
    const float Cell=.125f,Margin=2;
    // Pixels of the picture for each measured cell, both ways.
    const int Fine=2,Block=8;
    // What stops a player, also the fences that let bullets through.
    const int Solid=1|1<<3|1<<4;
    const byte Low=2,Tall=4,Floor=8;
    readonly NightWatch.Arena area;
    readonly int wide,deep;
    readonly Vector2 corner;
    readonly byte[] cells;
    int done;
    Task<Color32[]> painting;
    Texture2D picture;
    internal Texture2D Picture=>picture;
    internal int Across=>wide*Fine;
    internal int Down=>deep*Fine;

    internal AreaChart(NightWatch.Arena area)
    {
        this.area=area;
        Vector2 low=area.Outline[0],high=low;
        foreach(var p in area.Outline){low=Vector2.Min(low,p);high=Vector2.Max(high,p);}
        corner=low-Vector2.one*Margin;
        wide=Mathf.CeilToInt((high.x-low.x+2*Margin)/(Cell*Block))*Block;
        deep=Mathf.CeilToInt((high.y-low.y+2*Margin)/(Cell*Block))*Block;
        cells=new byte[wide*deep];
    }
    // True once the plan can be drawn. With enough time it is finished at once.
    internal bool Work(float milliseconds)
    {
        if(picture) return true;
        double until=Time.realtimeSinceStartupAsDouble+milliseconds*.001;
        int across=wide/Block,blocks=across*(deep/Block);
        while(done<blocks)
        {
            Measure(done%across*Block,done/across*Block,Block);
            done++;
            if(Time.realtimeSinceStartupAsDouble>until) return false;
        }
        painting??=Task.Run(Paint);
        if(milliseconds<1000 && !painting.IsCompleted || painting.IsFaulted) return false;
        // Smaller copies keep it calm on a screen that shows fewer pixels than it has.
        picture=new Texture2D(Across,Down,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,mipMapBias=-.4f};
        picture.SetPixels32(painting.Result);
        picture.Apply(true,true);
        return true;
    }
    internal void Clear(){if(picture) Object.Destroy(picture);}
    // Where a spot in the village is on the picture, from 0 to 1.
    internal Vector2 Spot(float x,float z)=>new((x-corner.x)/(wide*Cell),(z-corner.y)/(deep*Cell));

    // For the checks: the square metres a player can walk on, and whether a spot is part of that.
    internal float Size{get{int n=0;foreach(var c in cells) if((c&Floor)!=0) n++;return n*Cell*Cell;}}
    internal bool Open(Vector3 p)
    {
        int x=(int)((p.x-corner.x)/Cell),z=(int)((p.z-corner.y)/Cell);
        return x>=0 && z>=0 && x<wide && z<deep && (cells[z*wide+x]&Floor)!=0;
    }

    // Open ground takes one question for a whole square metre. Only where something stands does it go into detail.
    void Measure(int x,int z,int size)
    {
        float half=size*Cell*.5f,east=corner.x+x*Cell+half,north=corner.y+z*Cell+half;
        bool Blocked(float from,float to)=>Physics.CheckBox(new(east,(from+to)*.5f,north),new(half,(to-from)*.5f,half),
            Quaternion.identity,Solid,QueryTriggerInteraction.Ignore);
        if(size==Block || Blocked(.45f,1.6f))
        {
            // You can look over the low part when you stand.
            if(size==1){cells[z*wide+x]|=Blocked(1.4f,1.6f)?Tall:Low;return;}
            size/=2;
            Measure(x,z,size);Measure(x+size,z,size);Measure(x,z+size,size);Measure(x+size,z+size,size);
        }
    }

    // The ground is everything a player can walk to from either end.
    void Explore()
    {
        const int Room=2;
        var queue=new Queue<int>();
        var clear=new bool[cells.Length];
        var solid=new bool[cells.Length];
        for(int i=0;i<cells.Length;i++){cells[i]&=Low|Tall;solid[i]=(cells[i]&(Low|Tall))!=0;}
        var away=Distance(solid);
        for(int z=Room;z<deep-Room;z++)
        for(int x=Room;x<wide-Room;x++)
            // Three free cells side by side: the narrowest gap that a player fits through.
            clear[z*wide+x]=away[z*wide+x]>=Room && VillageBoundary.Inside(area.Outline,corner.x+(x+.5f)*Cell,corner.y+(z+.5f)*Cell);
        void Visit(int i){if(clear[i]){clear[i]=false;queue.Enqueue(i);}}
        foreach(var end in new[]{area.West,area.East})
        {
            int x=(int)((end.x-corner.x)/Cell),z=(int)((end.y-corner.y)/Cell);
            for(int dz=-5;dz<=5;dz++) for(int dx=-5;dx<=5;dx++) Visit((z+dz)*wide+x+dx);
        }
        while(queue.Count>0)
        {
            int i=queue.Dequeue();
            for(int z=-Room;z<=Room;z++) for(int x=-Room;x<=Room;x++) if(!solid[i+z*wide+x]) cells[i+z*wide+x]|=Floor;
            Visit(i-1);Visit(i+1);Visit(i-wide);Visit(i+wide);
        }
    }
    // Every colour comes from the distance to an edge, so edges stay smooth at any size.
    internal Color32[] Paint()
    {
        Explore();
        int n=cells.Length;
        bool[] floor=new bool[n],tall=new bool[n],low=new bool[n],block=new bool[n],core=new bool[n],thin=new bool[n];
        for(int i=0;i<n;i++){floor[i]=(cells[i]&Floor)!=0;tall[i]=(cells[i]&Tall)!=0;low[i]=(cells[i]&Low)!=0;}
        var beyond=Beyond(floor);
        var near=Distance(floor);
        // Buildings and other things in the area. Of what stands around it only the edge.
        for(int i=0;i<n;i++) block[i]=!floor[i] && (!beyond[i] || (tall[i] || low[i]) && near[i]<.6f/Cell);
        for(int i=0;i<n;i++) low[i]&=block[i];
        // Whatever is nowhere thicker than a wall is drawn as one solid line.
        for(int i=0;i<n;i++) core[i]=!floor[i] && near[i]>.42f/Cell;
        var middle=Distance(core);
        for(int i=0;i<n;i++) thin[i]=tall[i] && block[i] && middle[i]>.6f/Cell;
        float[] ground=Edge(floor),wall=Edge(tall),cover=Edge(low),mass=Edge(block),sheet=Edge(thin),roof=new float[n];
        for(int i=0;i<n;i++) roof[i]=UnderRoof(new(corner.x+(i%wide+.5f)*Cell,.1f,corner.y+(i/wide+.5f)*Cell))?1:0;
        Soften(roof);
        var pixels=new Color32[n*Fine*Fine];
        for(int j=0;j<Down;j++)
        for(int i=0;i<Across;i++)
        {
            // Between the middles of the four cells around this pixel.
            float u=Mathf.Clamp((i+.5f)/Fine-.5f,0,wide-1.001f),v=Mathf.Clamp((j+.5f)/Fine-.5f,0,deep-1.001f);
            int x=(int)u,z=(int)v,k=z*wide+x;
            u-=x;v-=z;
            float At(float[] f)=>(f[k]*(1-u)+f[k+1]*u)*(1-v)+(f[k+wide]*(1-u)+f[k+wide+1]*u)*v;
            float g=At(ground),w=At(wall),c=At(cover);
            // How much of the pixel lies within an edge, from metres.
            static float Within(float inside)=>Mathf.Clamp01(inside*Fine/Cell+.5f);
            var paint=Tone(Mass);
            float alpha=Within(.04f-At(mass));
            // Walls throw a soft shadow over the ground, and so does cover.
            float shade=1-.42f*Mathf.Exp(-w*w*2.6f)-.22f*Mathf.Exp(-c*c*9);
            var open=Mix(Tone(Outdoors),Tone(Indoors),Mathf.Clamp01((At(roof)-.3f)*2.5f))*shade;
            float a=Within(.04f-g);
            paint=Mix(paint,open,a);alpha=Mathf.Max(alpha,a);
            a=Within(.03f-c);
            paint=Mix(paint,Tone(Cover),a);alpha=Mathf.Max(alpha,a);
            // A line along every wall that you can walk up to.
            a=Mathf.Max(Within(.05f-At(sheet)),Within(.13f-Mathf.Abs(g))*Mathf.Clamp01((.3f-w)*8));
            paint=Mix(paint,Tone(Wall),a);alpha=Mathf.Max(alpha,a);
            pixels[j*Across+i]=new Color32((byte)paint.x,(byte)paint.y,(byte)paint.z,(byte)(alpha*255));
        }
        return pixels;
    }
    static readonly Color32 Outdoors=new(88,101,120,255),Indoors=new(124,121,112,255),Mass=new(33,39,49,255),Cover=new(146,155,167,255),Wall=new(236,238,232,255);
    static Vector3 Tone(Color32 c)=>new(c.r,c.g,c.b);
    static Vector3 Mix(Vector3 a,Vector3 b,float t)=>a+(b-a)*t;

    // The windmill is round and the tower is narrower than the nave, while the sounds use plain boxes.
    static bool UnderRoof(Vector3 p)
    {
        float mill=(p-NightWatch.MillPoint(0,.1f,0)).magnitude;
        var church=p-NightWatch.ChurchOrigin;
        bool beside=Vector3.Dot(church,NightWatch.Nave)<3 && Mathf.Abs(Vector3.Dot(church,NightWatch.Aisle))>3;
        return WatchView.Indoors(p) && (mill<3.8f || mill>8) && (!beside || church.magnitude>12);
    }
    // Everything that hangs together with the rim of the picture without crossing the ground.
    bool[] Beyond(bool[] floor)
    {
        var outside=new bool[cells.Length];
        var queue=new Queue<int>();
        void Visit(int x,int z)
        {
            int i=z*wide+x;
            if(x<0 || z<0 || x>=wide || z>=deep || floor[i] || outside[i]) return;
            outside[i]=true;
            queue.Enqueue(i);
        }
        Visit(0,0);
        while(queue.Count>0)
        {
            int i=queue.Dequeue(),x=i%wide,z=i/wide;
            Visit(x-1,z);Visit(x+1,z);Visit(x,z-1);Visit(x,z+1);
        }
        return outside;
    }
    // Metres to the edge of a shape: negative inside, and a little smoothed against the steps of the cells.
    float[] Edge(bool[] shape)
    {
        var rest=System.Array.ConvertAll(shape,s=>!s);
        float[] outside=Distance(shape),inside=Distance(rest);
        for(int i=0;i<outside.Length;i++) outside[i]=(shape[i]?.5f-inside[i]:outside[i]-.5f)*Cell;
        Soften(outside);Soften(outside);
        return outside;
    }
    void Soften(float[] field)
    {
        void Line(int from,int step,int count)
        {
            float before=field[from];
            for(int i=0;i<count;i++)
            {
                int k=from+i*step;
                float here=field[k],after=i+1<count?field[k+step]:here;
                field[k]=(before+2*here+after)*.25f;
                before=here;
            }
        }
        for(int z=0;z<deep;z++) Line(z*wide,1,wide);
        for(int x=0;x<wide;x++) Line(x,wide,deep);
    }
    // Cells to the nearest cell of a shape, in a straight line. Felzenszwalb and Huttenlocher's method.
    float[] Distance(bool[] shape)
    {
        const float Far=1e6f;
        var field=new float[shape.Length];
        for(int i=0;i<field.Length;i++) field[i]=shape[i]?0:Far;
        int longest=Mathf.Max(wide,deep);
        var line=new float[longest];
        var from=new int[longest];
        var limit=new float[longest+1];
        void Pass(int start,int step,int count)
        {
            for(int i=0;i<count;i++) line[i]=field[start+i*step];
            int last=0;
            from[0]=0;limit[0]=-Far*Far;limit[1]=Far*Far;
            for(int q=1;q<count;q++)
            {
                float cross;
                while(true)
                {
                    int p=from[last];
                    cross=(line[q]-line[p]+(float)(q*q-p*p))/(2*(q-p));
                    if(cross>limit[last]) break;
                    last--;
                }
                from[++last]=q;limit[last]=cross;limit[last+1]=Far*Far;
            }
            for(int q=0,k=0;q<count;q++)
            {
                while(limit[k+1]<q) k++;
                field[start+q*step]=(q-from[k])*(q-from[k])+line[from[k]];
            }
        }
        for(int z=0;z<deep;z++) Pass(z*wide,1,wide);
        for(int x=0;x<wide;x++) Pass(x,wide,deep);
        for(int i=0;i<field.Length;i++) field[i]=Mathf.Sqrt(field[i]);
        return field;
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
        var image=Take(images,art,cards++,x,y,size,size,customShape:true);
        image.texture=chart.Picture;
        image.color=Color.white;
        image.Corners(Corner(-1,-1),Corner(-1,1),Corner(1,1),Corner(1,-1));
    }

    static Texture2D sight;
    // The cone of view, fading out towards the edge of the map.
    internal void Sight(float cx,float cy,float size)
    {
        if(!sight)
        {
            const int n=256;
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)
            for(int x=0;x<n;x++)
            {
                float u=(x+.5f)/n*2-1,v=(y+.5f)/n*2-1,r=Mathf.Sqrt(u*u+v*v);
                float side=Mathf.Clamp01((v*.62f-Mathf.Abs(u)*.785f)*n*.25f+.5f);
                pixels[y*n+x]=new Color(1,1,1,side*.3f*Mathf.Pow(Mathf.Clamp01(1-r),.8f));
            }
            sight=new Texture2D(n,n,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
            sight.SetPixels32(pixels);
            sight.Apply(true,true);
        }
        Stamp(sight,cx-size*.5f,cy-size*.5f,size,size,0,Color.white);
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
