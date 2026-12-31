using UnityEngine;
using System.Collections.Generic;

// Survey metres, east and north. Both chains run from the left to the right
// shoulder of the mill checkpoint. Their shared chord contains the gate.
internal static class VillageBoundary
{
    internal static readonly Vector2[] Bank={
        new(-3,-37.4f),new(-7,-38),new(-10.8f,-41),new(-12.4f,-44.8f),
        new(-15,-48),new(-20,-49.2f),new(-25,-48),new(-30,-48.9f),
        new(-36,-47.6f),new(-42,-46.5f),new(-48,-46.8f),new(-52,-48),
        new(-54.5f,-50.5f),new(-55.8f,-56),new(-55,-62),new(-54.7f,-68),
        new(-53,-72),new(-49,-73.8f),new(-44,-72.6f),new(-39,-70),
        new(-35,-71),new(-30,-73),new(-26,-72.5f),new(-21,-74),
        new(-18,-75),new(-14,Weir),new(-10,Weir),new(-6,-73.5f),new(1,-72),
        new(4.5f,-69),new(5,-62),new(3.2f,-57),new(2.4f,-52),
        new(4.5f,-44),new(4,-37.4f)
    };
    // The gate behind the windmill is the level edge of Bank between x -14 and -10.
    internal const float Weir=-74.4f,WeirX=-12;
    // From that gate past the mill pond to the bench at the Watermolen, and back along the pond.
    internal static readonly Vector2[] Meadow={
        new(-14,Weir),new(-14.5f,-80),new(-10.5f,-88),new(-8,-97),
        new(-12,-102),new(-15,-110),new(-17,-120),new(-17,-132),
        new(-13,-142),new(-5,-149),new(4,-150.5f),new(14.5f,-145),
        new(18.6f,-143),new(22.5f,-140.6f),new(27,-136.5f),new(29.5f,-132),
        new(30.5f,-127),new(29,-123),new(27,-122.5f),new(21,-122),
        new(18.5f,-117),new(16,-111),new(10,-107.5f),new(4.5f,-104),
        new(1.2f,-101.5f),new(1,-97.5f),new(-.8f,-92),new(-3.5f,-84.5f),
        new(-7,-78.5f),new(-10,Weir)
    };
    // Dry Grotestraat between the mill gate and Vloetweg. The two edges meet
    // the outer dike at x=-79 and continue to the gap in the school hedge.
    internal static readonly Vector2[] West={
        new(-18,-75),new(-24,-80),new(-29,-88),new(-34,-98),new(-40,-108),
        new(-47,-119),new(-54,-128),new(-63,-138),new(-73,-148),
        new(-79,-154),new(-94,-166),new(-107,-175),new(-122,-184.5f)
    };
    internal static readonly Vector2[] East={
        new(-14,Weir),new(-15,-80),new(-19,-88),new(-24,-98),new(-30,-108),
        new(-36,-119),new(-43,-128),new(-50,-138),new(-59,-148),
        new(-68,-158),new(-79,-168),new(-93,-179),new(-106,-186),new(-122,-196.5f)
    };
    static Vector2[] RoadOutline()
    {
        var path=new List<Vector2>(West);
        for(int i=East.Length-1;i>=0;i--) path.Add(East[i]);
        path.Add(new(-14,-72));
        path.Add(new(-18,-72));
        return path.ToArray();
    }
    internal static readonly Vector2[] Grotestraat=RoadOutline();
    internal static bool OnRoad(Vector3 p)=>p.z<=-72 && p.z>=-198 && p.x<=-14 && p.x>=-124 &&
        (p.x<=-121 && p.z< -186 && p.z> -195 || Inside(Grotestraat,p.x,p.z,.52f));

    // Bank and Meadow as one outline, for the flood water around both.
    internal static List<Vector2> Shore()
    {
        var shore=new List<Vector2>(Bank);
        int gate=shore.IndexOf(Meadow[0]);
        shore.RemoveRange(gate,2);
        shore.InsertRange(gate,Meadow);
        return shore;
    }
    internal static readonly Vector2[] Street={
        new(-3,-37.4f),new(-4.3f,-33),new(-3,-26),new(-4.6f,-21),
        new(-3,-12.6f),new(-2,-6),new(-3.8f,1),new(-2.2f,9),
        new(-3,16),new(-1,23),new(2,27),new(3,34),
        new(.5f,40),new(-19,43),new(-20,63),new(-6,64),new(7,56),new(16,60),new(24,61),
        new(34,58),new(42,59),new(49,62),new(56,64),new(65,63),
        new(72,61.5f),new(76.5f,58),new(78,51),new(76.5f,44),
        new(78,38),new(75,32),new(70,28),new(62,26),new(54,26),
        new(47,27.5f),new(39,26),new(32,27),new(24,25),new(16,26),
        new(11,24),new(9,18),new(7,14),new(6,7),new(8,0),
        new(6.6f,-7),new(7,-12.6f),new(17,-13.1f),new(25,-12.6f),
        new(36,-12.8f),new(46,-12.8f),new(46,-19.6f),new(42,-26),
        new(43,-31),new(41,-35.7f),new(36,-37.35f),new(27,-37.1f),
        new(19,-37.4f),new(12,-36.8f),new(4,-37.4f)
    };
    internal static readonly Vector2[] Shallows={
        new(-30.8f,-57),new(-28,-54.4f),new(-25,-54.8f),new(-21,-53.1f),
        new(-17,-54),new(-13,-53.4f),new(-10,-55.3f),new(-9.8f,-58),
        new(-12,-60.6f),new(-16,-61.1f),new(-18,-62.7f),new(-22,-63),
        new(-25,-61.4f),new(-28,-62),new(-30,-60)
    };
    internal static readonly Vector2[] Deep={
        new(-22.4f,-61.9f),new(-18.5f,-61.5f),new(-16.9f,-64),
        new(-17.2f,-68),new(-19,-72.8f),new(-22,-73),new(-23.3f,-69),new(-23.2f,-65)
    };

    internal static bool Inside(Vector2[] outline,float x,float z,float clearance=0)
    {
        bool inside=false;
        for(int i=0,j=outline.Length-1;i<outline.Length;j=i++)
        {
            var a=outline[j];var b=outline[i];
            if((a.y>z)!=(b.y>z) && x<a.x+(b.x-a.x)*(z-a.y)/(b.y-a.y)) inside=!inside;
            // The closing edge is the shared checkpoint, not a wall.
            if(i==0 || clearance==0 || z<Mathf.Min(a.y,b.y)-clearance || z>Mathf.Max(a.y,b.y)+clearance) continue;
            var edge=b-a;
            var offset=new Vector2(x,z)-a;
            float t=Mathf.Clamp01(Vector2.Dot(offset,edge)/edge.sqrMagnitude);
            if((offset-t*edge).sqrMagnitude<clearance*clearance) return false;
        }
        return inside;
    }

    // Split at each bend so concave banks can be filled without spanning dry land.
    internal static Mesh Surface(Vector2[] outline,float height)
    {
        var levels=new SortedSet<float>();
        foreach(var p in outline) levels.Add(p.y);
        var points=new List<Vector3>();
        var indices=new List<int>();
        var spans=new List<Vector2>();
        float low=levels.Min;
        foreach(float high in levels)
        {
            if(high==low) continue;
            spans.Clear();
            for(int i=0,j=outline.Length-1;i<outline.Length;j=i++)
            {
                var a=outline[j];var b=outline[i];
                if(Mathf.Min(a.y,b.y)>low || Mathf.Max(a.y,b.y)<high) continue;
                float slope=(b.x-a.x)/(b.y-a.y);
                spans.Add(new(a.x+slope*(low-a.y),a.x+slope*(high-a.y)));
            }
            spans.Sort((a,b)=>(a.x+a.y).CompareTo(b.x+b.y));
            for(int i=0;i<spans.Count;i+=2)
            {
                var left=spans[i];var right=spans[i+1];
                int n=points.Count;
                points.Add(new(left.x,height,low));points.Add(new(left.y,height,high));
                points.Add(new(right.y,height,high));points.Add(new(right.x,height,low));
                indices.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            low=high;
        }
        var mesh=new Mesh{name="Flood margin"};
        mesh.SetVertices(points);
        mesh.SetTriangles(indices,0);
        return mesh;
    }
}
