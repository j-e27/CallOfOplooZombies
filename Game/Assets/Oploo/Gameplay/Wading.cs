using UnityEngine;

// The stream around the island at the Watermolen has a bed. The ground everybody walks on is flat, so
// routes and steps stay as they are, and whoever stands in the water is drawn, seen and hit lower.
internal static class Wading
{
    // Metres from the bank to the bed, and how far from the bank the bed is reached.
    internal const float Bed=.34f,Slope=1;
    // The shares of walking speed that are left in shallow water and on the bed of the stream.
    const float ShallowPace=.58f,BedPace=.5f;

    // The shores along the meadow, from the survey. The ring closes far outside the sandbags.
    internal static readonly Vector2[] Stream={
        new(3.18f,-153.32f),new(10.05f,-148.21f),new(14.49f,-144.78f),new(15.32f,-144.03f),new(14.86f,-143.38f),
        new(17.58f,-141.81f),new(17.43f,-141.56f),new(18.66f,-140.84f),new(18.82f,-141.12f),new(21.67f,-139.32f),
        new(22.67f,-140),new(28.69f,-135.39f),new(29.87f,-134.43f),new(31.24f,-132.88f),new(35.37f,-128.18f),
        new(35.73f,-125.19f),new(34.88f,-122.27f),new(33.51f,-121.55f),new(31.65f,-121.8f),new(17.82f,-132.44f),
        new(16.89f,-134.13f),new(15.41f,-135.27f),new(17.83f,-139.42f),new(16.6f,-140.14f),new(14.33f,-136.26f),
        new(13.25f,-136.99f),new(12.11f,-131.8f),new(12.49f,-130.88f),new(13.03f,-130.3f),new(19.85f,-125.34f),
        new(20.8f,-124.08f),new(20.9f,-122.82f),new(16.43f,-111.8f),new(15.94f,-111.1f),new(14.61f,-110.25f),
        new(5.66f,-104.07f),new(3.16f,-101.79f),new(3.02f,-101.53f),new(7.29f,-98.06f),new(21.17f,-95.04f),
        new(43.65f,-121.05f),new(37.02f,-129.1f),new(32.34f,-133.95f),new(34.1f,-135.64f),new(32.92f,-137.98f),
        new(23.6f,-147.83f),new(11.55f,-156.25f)
    };

    // The part of it inside the sandbags, measured once.
    const float West=2,South=-152,Cell=.25f;
    const int Across=124,Along=212;
    static readonly float[] depth=Measure();
    static float[] Measure()
    {
        var grid=new float[Across*Along];
        for(int z=0;z<Along;z++)
        for(int x=0;x<Across;x++)
            grid[z*Across+x]=Bed*Mathf.SmoothStep(0,1,Inward(Stream,West+x*Cell,South+z*Cell)/Slope);
        return grid;
    }

    // Metres to the nearest edge of an outline: positive inside, negative outside.
    internal static float Inward(Vector2[] outline,float x,float z)
    {
        bool inside=false;
        float near=float.MaxValue;
        for(int i=0,j=outline.Length-1;i<outline.Length;j=i++)
        {
            Vector2 a=outline[j],b=outline[i];
            if((a.y>z)!=(b.y>z) && x<a.x+(b.x-a.x)*(z-a.y)/(b.y-a.y)) inside=!inside;
            float ex=b.x-a.x,ez=b.y-a.y,px=x-a.x,pz=z-a.y;
            float t=Mathf.Clamp01((px*ex+pz*ez)/(ex*ex+ez*ez));
            px-=t*ex;pz-=t*ez;
            near=Mathf.Min(near,px*px+pz*pz);
        }
        return inside?Mathf.Sqrt(near):-Mathf.Sqrt(near);
    }

    // How far the bed lies below the ground here. Nothing for feet that are well above it.
    internal static float Depth(Vector3 feet)
    {
        float x=(feet.x-West)/Cell,z=(feet.z-South)/Cell;
        if(!(x>=0 && z>=0 && x<Across-1 && z<Along-1) || feet.y>.5f) return 0;
        int i=(int)x,k=(int)z,at=k*Across+i;
        x-=i;z-=k;
        float bed=(depth[at]*(1-x)+depth[at+1]*x)*(1-z)+(depth[at+Across]*(1-x)+depth[at+Across+1]*x)*z;
        return bed*Mathf.Clamp01((.5f-feet.y)/.38f);
    }

    // The dry centre lane links the church stop to both hall entrances.
    internal static readonly Vector2[][] SquarePools={
        new Vector2[]{new(-6,45),new(-4,43),new(.6f,43.5f),new(2.4f,46),new(2,48),new(-1,48),new(-2,46),new(-5,47)},
        new Vector2[]{new(8,45),new(10,42),new(13,42.5f),new(15,46),new(13,49),new(11,48),new(10,46)},
        new Vector2[]{new(-4,55),new(0,53),new(3,54),new(4,57),new(1,59),new(-3,58)}
    };
    static bool SquareWet(Vector3 p)
    {
        if(p.y>.35f || p.z<42 || p.z>59 || p.x< -6 || p.x>15) return false;
        foreach(var pool in SquarePools) if(VillageBoundary.Inside(pool,p.x,p.z)) return true;
        return false;
    }

    // Splashes, loud steps and slow legs.
    internal static bool Wet(Vector3 feet)=>NightWatch.Shallows(feet) || SquareWet(feet) || Depth(feet)>.1f;
    internal static float Pace(Vector3 feet)
        =>SquareWet(feet)?.68f:NightWatch.Shallows(feet)?ShallowPace:Mathf.Lerp(1,BedPace,Depth(feet)/Bed);
}
