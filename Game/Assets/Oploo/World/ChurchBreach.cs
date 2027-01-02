using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

internal static class ChurchHole
{
    // The hole that a root tore through the roof and the ceiling, seen from the church: along the nave and
    // across it. It lies between two oak beams. The points go around in one direction.
    internal static readonly Vector2 Middle=new(15.55f,-2.15f);
    internal static readonly Vector2[] Rim=
    {
        new(17.62f,-1.72f),new(17.02f,-.62f),new(15.86f,-.22f),new(14.52f,-.48f),new(13.58f,-1.24f),
        new(13.42f,-2.62f),new(14.12f,-3.72f),new(15.32f,-4.18f),new(16.62f,-3.86f),new(17.42f,-2.98f)
    };
    static float Side(Vector2 p,Vector2 a,Vector2 b)=>(b.x-a.x)*(p.y-a.y)-(b.y-a.y)*(p.x-a.x);

    // Cuts the hole straight down through everything above `low`. `local` turns a point into the frame of the church.
    // New corners go to the end of the lists. Lists that do not belong to every point have to be empty.
    internal static List<int> Cut(List<int> triangles,List<Vector3> points,List<Vector3> normals,List<Vector2> uv,List<Vector4> tangents,
        System.Func<Vector3,Vector3> local,float low)
    {
        var kept=new List<int>(triangles.Count);
        List<int> left=new(),outside=new(),inside=new();
        int Between(int a,int b,float t)
        {
            points.Add(Vector3.Lerp(points[a],points[b],t));
            if(normals.Count>0) normals.Add(Vector3.Lerp(normals[a],normals[b],t).normalized);
            if(uv.Count>0) uv.Add(Vector2.Lerp(uv[a],uv[b],t));
            if(tangents.Count>0) tangents.Add(tangents[a]);
            return points.Count-1;
        }
        void Keep(List<int> face)
        {
            for(int k=2;k<face.Count;k++){kept.Add(face[0]);kept.Add(face[k-1]);kept.Add(face[k]);}
        }
        // Which way around do the points go?
        float turn=Mathf.Sign(Side(Middle,Rim[0],Rim[1]));
        for(int i=0;i<triangles.Count;i+=3)
        {
            Vector2 min=Vector2.positiveInfinity,max=Vector2.negativeInfinity;
            float top=float.MinValue;
            for(int j=0;j<3;j++)
            {
                var q=local(points[triangles[i+j]]);
                min=Vector2.Min(min,new(q.x,q.z));
                max=Vector2.Max(max,new(q.x,q.z));
                top=Mathf.Max(top,q.y);
            }
            left.Clear();
            for(int j=0;j<3;j++) left.Add(triangles[i+j]);
            if(top<low || max.x<13.4f || min.x>17.7f || max.y< -4.2f || min.y> -.2f){Keep(left);continue;}
            for(int e=0;e<Rim.Length && left.Count>2;e++)
            {
                Vector2 a=Rim[e],b=Rim[(e+1)%Rim.Length];
                float Depth(int index){var q=local(points[index]);return turn*Side(new(q.x,q.z),a,b);}
                outside.Clear();
                inside.Clear();
                for(int k=0;k<left.Count;k++)
                {
                    int p=left[k],q=left[(k+1)%left.Count];
                    float dp=Depth(p),dq=Depth(q);
                    (dp>=0?inside:outside).Add(p);
                    if(dp>=0==dq>=0) continue;
                    int cut=Between(p,q,dp/(dp-dq));
                    inside.Add(cut);
                    outside.Add(cut);
                }
                if(outside.Count>2) Keep(outside);
                (left,inside)=(inside,left);
            }
        }
        return kept;
    }
}

public sealed partial class WatchView
{
    // The root, what came down with it, and the pews that people pushed together afterwards.
    void BuildChurchBreach()
    {
        BuildChurchGlass();
        var frame=Group(northWindows,"Church breach",NightWatch.SurveyChurch);
        frame.localRotation=Quaternion.LookRotation(NightWatch.Aisle);
        var random=new System.Random(1512);
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        HouseMesh oak=new(),timber=new(),brick=new(),slate=new(),pews=new();
        var rim=ChurchHole.Rim;
        var middle=new Vector3(ChurchHole.Middle.x,0,ChurchHole.Middle.y);

        // Snapped boards around the edge of the ceiling. Some hang down.
        for(int i=0;i<rim.Length*4;i++)
        {
            var p=Vector2.Lerp(rim[i/4],rim[(i/4+1)%rim.Length],(i%4+.5f)/4);
            var edge=new Vector3(p.x,9.3f,p.y);
            var inward=(new Vector3(middle.x,9.3f,middle.z)-edge).normalized;
            float length=Range(.25f,.85f),sag=i%5==0?Range(.7f,1.6f):Range(.02f,.3f);
            var way=(inward-Vector3.up*sag).normalized;
            var side=Vector3.Cross(Vector3.up,inward).normalized;
            var turn=Quaternion.AngleAxis(Range(-14,14),inward);
            oak.Box(edge+way*(length*.5f-.12f),way*length,turn*side*Range(.14f,.24f),Vector3.Cross(way,turn*side)*.035f);
        }
        // Rafters of the roof above, broken off at different lengths.
        for(int i=0;i<6;i++)
        {
            var p=rim[i*rim.Length/6];
            float roof=Mathf.Lerp(14.2f,9.8f,Mathf.Clamp01(Mathf.Abs(p.y)/5.1f));
            var from=new Vector3(p.x,roof-.25f,p.y);
            var to=new Vector3(Mathf.Lerp(p.x,middle.x,Range(.25f,.6f)),roof-Range(.5f,1.7f),Mathf.Lerp(p.y,middle.z,Range(.25f,.6f)));
            from+=(from-to).normalized*.5f;
            var side=Vector3.Cross(to-from,Vector3.up).normalized;
            timber.Box((from+to)*.5f,to-from,side*.12f,Vector3.Cross(side,to-from).normalized*.17f);
        }
        // Down on the pews: brick, slates, boards and one long beam that leans against the wall.
        var heap=new Vector3(16.5f,0,-2.5f);
        for(int i=0;i<95;i++)
        {
            float a=Range(0,Mathf.PI*2),r=Mathf.Sqrt(Range(0,1)),size=Range(.14f,.44f)*(1.2f-.5f*r);
            var p=heap+new Vector3(Mathf.Cos(a)*r*1.25f,0,Mathf.Sin(a)*r*1.2f);
            p.y=.95f*(1-r*r)*Range(.55f,1)+size*.3f;
            brick.Rock(p,Quaternion.Euler(Range(0,360),Range(0,360),Range(0,360)),new Vector3(size,size*.62f,size*.8f),random);
        }
        for(int i=0;i<46;i++)
        {
            float a=Range(0,Mathf.PI*2),r=Mathf.Sqrt(Range(0,1));
            var p=heap+new Vector3(Mathf.Cos(a)*r*1.35f,0,Mathf.Sin(a)*r*1.25f);
            p.y=.95f*(1-r*r)+Range(.06f,.16f);
            var turn=Quaternion.Euler(Range(-32,32),Range(0,360),Range(-32,32));
            slate.Box(p,turn*Vector3.right*.24f,turn*Vector3.up*.014f,turn*Vector3.forward*.34f);
        }
        void Beam(Vector3 a,Vector3 b,float thick)
        {
            var side=Vector3.Cross(b-a,Vector3.up).normalized;
            timber.Box((a+b)*.5f,b-a,side*thick,Vector3.Cross(side,b-a).normalized*thick*1.35f);
        }
        Beam(new(17.1f,.55f,-1.75f),new(14.9f,5.1f,-4.78f),.17f);
        Beam(new(15.7f,.4f,-3.3f),new(17.4f,1.7f,-1.45f),.13f);
        Beam(new(16.05f,.25f,-1.4f),new(16.95f,1.15f,-3.5f),.11f);
        for(int i=0;i<9;i++)
        {
            float a=Range(0,Mathf.PI*2);
            var p=heap+new Vector3(Mathf.Cos(a)*.75f,Range(.5f,.9f),Mathf.Sin(a)*.8f);
            var turn=Quaternion.Euler(Range(-26,26),Range(0,360),Range(-14,14));
            oak.Box(p,turn*Vector3.right*Range(.6f,1.3f),turn*Vector3.up*.03f,turn*Vector3.forward*.18f);
        }
        // Nobody can walk or climb over it. It fills the gap between two pews, so no path changes.
        Block(new(16.55f,.525f,-2.52f),new(1.42f,1.05f,2.46f));
        PlayerBlock(frame,new(16.55f,2.4f,-2.52f),new(1.42f,2.7f,2.46f));

        // Pews on their side and on top of each other, across a gap in the other half.
        void Pew(Vector3 p,Quaternion turn)
        {
            void Part(Vector3 at,Vector3 size,float tilt=0)
            {
                var own=turn*Quaternion.Euler(0,0,tilt);
                pews.Box(p+turn*at,own*Vector3.right*size.x,own*Vector3.up*size.y,own*Vector3.forward*size.z);
            }
            Part(new(0,.45f,0),new(.40f,.045f,2.3f));
            Part(new(-.24f,.78f,0),new(.035f,.56f,2.3f),9);
            Part(new(.02f,.10f,0),new(.10f,.07f,2.3f));
            foreach(float s in new[]{-1f,1f}) Part(new(-.05f,.48f,s*1.17f),new(.50f,.96f,.06f));
        }
        Pew(new(12.05f,.42f,2.45f),Quaternion.Euler(0,4,83));
        Pew(new(12.35f,.92f,2.55f),Quaternion.Euler(4,-7,-14));
        Pew(new(11.75f,1.30f,2.35f),Quaternion.Euler(-9,12,104));
        Block(new(12.1f,.8f,2.52f),new(1.38f,1.6f,2.46f));
        PlayerBlock(frame,new(12.1f,2.7f,2.52f),new(1.38f,2.2f,2.46f));

        oak.Attach(frame,"Broken ceiling",VillageSurface("Oak"));
        timber.Attach(frame,"Broken rafters",VillageSurface("Timber"));
        brick.Attach(frame,"Fallen brick",VillageSurface("Rose"));
        slate.Attach(frame,"Fallen slates",VillageSurface("Slate"));
        pews.Attach(frame,"Stacked pews",VillageSurface("Oak"));

        // The root itself comes in over the edge and goes down into the floor.
        var wood=new RootMesh();
        void Grow(float thick,float thin,float seed,params Vector3[] nodes)
        {
            var path=Ruins.Curve(new List<Vector3>(nodes),.24f);
            wood.Sweep(path,t=>Mathf.Lerp(thick,thin,t),seed,12);
        }
        Grow(.44f,.27f,3.1f,new(18.4f,15.2f,-5.4f),new(17.5f,13.4f,-4.3f),new(16.6f,10.6f,-3.2f),new(16.05f,8.2f,-2.5f),new(16.5f,5.4f,-2.0f),
            new(16.95f,3,-2.5f),new(16.5f,1.1f,-2.9f),new(16.3f,-.5f,-2.6f));
        Grow(.17f,.02f,5.7f,new(16.4f,9.9f,-2.9f),new(15.1f,8.9f,-2.3f),new(14.2f,7.4f,-1.9f),new(13.9f,5.7f,-2.2f),new(14.1f,4.5f,-2.1f));
        Grow(.13f,.015f,8.2f,new(16.6f,10.4f,-3.1f),new(15.9f,8.7f,-1.3f),new(16.2f,7.2f,-.7f),new(15.9f,5.9f,-.9f),new(16.05f,5,-.7f));
        // Along the underside of the ceiling and the wall.
        Grow(.16f,.02f,1.4f,new(16.7f,9.8f,-3.3f),new(17.1f,9.06f,-4.1f),new(18.6f,9.05f,-4.7f),new(20.2f,8.6f,-4.86f),new(21.3f,7.4f,-4.88f),new(21.6f,5.9f,-4.86f));
        Grow(.12f,.015f,9.9f,new(15.9f,9.6f,-3.4f),new(14.6f,9.05f,-4.2f),new(13.7f,8.3f,-4.8f),new(13.3f,6.6f,-4.87f),new(13.6f,5.3f,-4.85f));
        Grow(.20f,.03f,4.4f,new(16.6f,1.5f,-2.7f),new(15.5f,.55f,-2.2f),new(14.9f,.10f,-1.1f),new(14.1f,.05f,-.2f),new(13.2f,.03f,.3f),new(12.4f,-.05f,.1f));
        wood.Attach(frame,"Church root",new Material(VillageSurface("Bark")){name="Church root",color=new(.60f,.53f,.45f)});

        // The light that falls in.
        var points=new List<Vector3>();
        var normals=new List<Vector3>();
        var uv=new List<Vector2>();
        var indices=new List<int>();
        const int Sides=28;
        for(int i=0;i<=Sides;i++)
        {
            float a=i%Sides*Mathf.PI*2/Sides;
            var way=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            for(int k=0;k<2;k++)
            {
                points.Add(new Vector3(k==0?15.0f:middle.x,k==0?.04f:9.4f,k==0?-2.1f:middle.z)+Vector3.Scale(way,k==0?new(2.5f,0,2.1f):new(1.9f,0,1.75f)));
                normals.Add(way);
                uv.Add(new(i/(float)Sides,k));
            }
            if(i==Sides) continue;
            int at=i*2;
            indices.AddRange(new[]{at,at+1,at+3,at,at+3,at+2});
        }
        var cone=new Mesh{name="Shaft"};
        cone.SetVertices(points);
        cone.SetNormals(normals);
        cone.SetUVs(0,uv);
        cone.SetTriangles(indices,0);
        var shaft=Group(frame,"Light shaft",Vector3.zero).gameObject;
        shaft.AddComponent<MeshFilter>().sharedMesh=cone;
        var renderer=shaft.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.receiveShadows=false;
        renderer.sharedMaterial=new Material(Resources.Load<Shader>("OplooShaft")){name="Shaft"};
        renderer.sharedMaterial.SetTexture("_Clouds",LookClouds());
        var lamp=Group(frame,"Roof light",new(15.8f,12.4f,-2.2f)).gameObject.AddComponent<Light>();
        lamp.transform.localRotation=Quaternion.LookRotation(new Vector3(-.055f,-1,.01f),Vector3.forward);
        lamp.type=LightType.Spot;
        lamp.shadows=LightShadows.None;
        lamp.range=17;
        lamp.spotAngle=34;
        lamp.innerSpotAngle=16;
        lamp.color=new(1,.56f,.34f);
        lamp.intensity=85;

        // Some of the windows did not survive either. They are open from the start of every match.
        foreach(var (u,w,high,size) in new[]{(5.8f,5.1f,4.6f,1.6f),(10.6f,-5.1f,5.2f,.7f),(15.4f,-5.1f,5.4f,3.2f),(20.2f,5.1f,4.4f,3.2f),(25,-5.1f,3.9f,1.1f),(29.8f,5.1f,5,.6f)})
            Glazing.Preset(NightWatch.SurveyChurch+u*NightWatch.Nave+w*NightWatch.Aisle+high*Vector3.up,size);

        void Block(Vector3 centre,Vector3 size)
        {
            var node=Group(frame,"Church rubble",centre).gameObject;
            node.AddComponent<BoxCollider>().size=size;
        }
    }
    sealed partial class Ruins
    {
        internal static List<Vector3> Curve(List<Vector3> nodes,float step)=>Smooth(nodes,step);
    }
}
