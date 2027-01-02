using System.Collections.Generic;
using UnityEngine;

// The corner of the tower that came down on the square, with its pinnacle: right of the door for who looks at the church.
// Seen from the church: x along the nave, y up, z across it.
internal static class ChurchParapet
{
    // Everything beyond all three planes goes: above the first course, and the two arms of the corner. Both
    // arms are broken off a little further back towards the top, between two of the pierced arches.
    internal const float Low=20.5f,Arm=2.28f,Lean=.14f;
    static float Beyond(Vector3 p,int plane)
    {
        float back=Arm-Lean*Mathf.Clamp(p.y-Low,0,1.5f);
        return plane switch {0=>p.y-Low,1=>-p.x-back,_=>-p.z-back};
    }

    // New corners go to the end of the lists.
    internal static int[] Cut(int[] triangles,List<Vector3> points,List<Vector3> normals,List<Vector2> uv,System.Func<Vector3,Vector3> local)
    {
        var kept=new List<int>(triangles.Length);
        List<int> left=new(),outside=new(),inside=new();
        void Keep(List<int> face)
        {
            for(int k=2;k<face.Count;k++){kept.Add(face[0]);kept.Add(face[k-1]);kept.Add(face[k]);}
        }
        int Between(int a,int b,float t)
        {
            points.Add(Vector3.Lerp(points[a],points[b],t));
            normals.Add(Vector3.Lerp(normals[a],normals[b],t).normalized);
            uv.Add(Vector2.Lerp(uv[a],uv[b],t));
            return points.Count-1;
        }
        for(int i=0;i<triangles.Length;i+=3)
        {
            left.Clear();
            for(int j=0;j<3;j++) left.Add(triangles[i+j]);
            Vector3 a=local(points[left[0]]),b=local(points[left[1]]),c=local(points[left[2]]);
            // The clock storey, which stands further back, stays whole.
            bool near=Mathf.Max(a.y,b.y,c.y)>Low &&
                Mathf.Max(Mathf.Abs(a.x+b.x+c.x),Mathf.Abs(a.z+b.z+c.z))>3*2.95f;
            for(int plane=0;plane<3 && near;plane++)
                near=Mathf.Max(Beyond(a,plane),Beyond(b,plane),Beyond(c,plane))>0;
            if(!near){Keep(left);continue;}
            for(int plane=0;plane<3 && left.Count>2;plane++)
            {
                outside.Clear();
                inside.Clear();
                for(int k=0;k<left.Count;k++)
                {
                    int p=left[k],q=left[(k+1)%left.Count];
                    float dp=Beyond(local(points[p]),plane),dq=Beyond(local(points[q]),plane);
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
        return kept.ToArray();
    }
}

public sealed partial class WatchView
{
    // Torn brick courses along both ends, and what lies on the pavement below.
    void BuildBrokenParapet()
    {
        var frame=Group(northWindows,"Broken parapet",NightWatch.SurveyChurch);
        frame.localRotation=Quaternion.LookRotation(NightWatch.Aisle);
        HouseMesh brick=new(),stone=new();
        var random=new System.Random(1888);
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        const float Middle=3.53f,Thick=.24f,Course=.105f;
        const int Courses=14;
        foreach(bool front in new[]{true,false})
        {
            Vector3 along=front?Vector3.back:Vector3.left,across=front?Vector3.left:Vector3.back;
            for(int k=0;k<Courses;k++)
            {
                float y=ChurchParapet.Low+(k+.5f)*Course,end=ChurchParapet.Arm-ChurchParapet.Lean*(y-ChurchParapet.Low);
                // Every other course keeps a whole brick, as in masonry that gave way.
                float tooth=(k%2==0?.04f:.15f)+Range(0,.07f)+.5f*Mathf.Max(0,.3f-.1f*k);
                brick.Box(across*Middle+along*(end+(tooth-.08f)*.5f)+Vector3.up*y,along*(tooth+.08f),Vector3.up*(Course-.006f),across*(Thick-.01f));
            }
            // The first course lies open there.
            brick.Box(across*Middle+along*2.95f+Vector3.up*(ChurchParapet.Low-.012f),along*1.64f,Vector3.up*.03f,across*(Thick+.004f));
            // Loose bricks on the first course, which still stands all the way to the corner.
            for(int k=0;k<4;k++)
                brick.Box(across*(Middle+Range(-.05f,.05f))+along*Range(2.75f,3.5f)+Vector3.up*(ChurchParapet.Low+.035f),
                    Quaternion.Euler(0,Range(-50,50),0)*along*.21f,Vector3.up*.068f,Quaternion.Euler(0,Range(-4,4),0)*across*.1f);
        }
        // On the square: bricks, and two pieces of the coping. All of it low enough to step over.
        for(int k=0;k<34;k++)
        {
            float away=Mathf.Sqrt(Range(.02f,1))*1.5f,turn=Range(0,6.28f);
            var at=new Vector3(-5.15f+Mathf.Cos(turn)*away,.075f,-4.5f+Mathf.Sin(turn)*away*.8f);
            var spin=Quaternion.Euler(Range(-14,14),Range(0,360),Range(-14,14));
            brick.Box(at,spin*Vector3.right*(k%3==0?.11f:.21f),spin*Vector3.up*.068f,spin*Vector3.forward*.1f);
        }
        foreach(var (x,z,yaw,wide) in new[]{(-5.5f,-4.75f,24f,.72f),(-4.75f,-5.2f,-63f,.48f)})
        {
            var spin=Quaternion.Euler(3,yaw,-5);
            stone.Box(new(x,.12f,z),spin*Vector3.right*wide,spin*Vector3.up*.17f,spin*Vector3.forward*.36f);
        }
        // The point of the pinnacle, against the foot of the tower.
        Vector3 tip=new(-4.62f,.1f,-5.55f),foot=new(-4.5f,.2f,-4.25f);
        stone.Tube(foot,Vector3.Lerp(foot,tip,.25f),.20f,.20f,4);
        stone.Tube(Vector3.Lerp(foot,tip,.25f),tip,.17f,.03f,4);
        brick.Attach(frame,"Torn brick",ChurchExterior.Finished("TowerBrick"));
        stone.Attach(frame,"Fallen coping",ChurchExterior.Finished("TowerStone"));
    }
}
