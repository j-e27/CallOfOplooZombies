using System.Collections.Generic;
using UnityEngine;

// The tiled roofs of Sint Matthias. The laser survey left torn points there, so they are drawn again over the same
// walls: one long roof over the nave, two across it with a five-sided end, and lean-to roofs in between.
// Everything is in metres along the nave, up, and across it.
public sealed partial class WatchView
{
    const float ChurchRidge=13.40f,ChurchEave=9.24f,ChurchHalf=5.75f;

    sealed class RoofBody
    {
        // Half-planes of the outline (x*u+y*v<=z) and the height of each slope (x*u+y*v+z).
        internal readonly List<Vector3> edges=new(),slopes=new();
    }

    static Vector3 RoofPlane(Vector3 a,Vector3 b,Vector3 c)
    {
        var n=Vector3.Cross(b-a,c-a);
        return new(-n.x/n.y,-n.z/n.y,Vector3.Dot(n,a)/n.y);
    }

    static float RoofHeight(Vector3 plane,Vector2 p)=>plane.x*p.x+plane.y*p.y+plane.z;

    // The part of a shape where the line is not positive, and optionally the rest of it.
    static List<Vector2> RoofCut(List<Vector2> shape,Vector3 line,List<Vector2> rest=null)
    {
        var kept=new List<Vector2>();
        for(int i=0;i<shape.Count;i++)
        {
            Vector2 p=shape[i],q=shape[(i+1)%shape.Count];
            float a=RoofHeight(line,p),b=RoofHeight(line,q);
            if(a<=0) kept.Add(p); else rest?.Add(p);
            if(a<=0==b<=0) continue;
            var cut=Vector2.Lerp(p,q,a/(a-b));
            kept.Add(cut);
            rest?.Add(cut);
        }
        return kept;
    }

    static float RoofArea(List<Vector2> shape)
    {
        float sum=0;
        for(int i=0;i<shape.Count;i++)
        {
            Vector2 p=shape[i],q=shape[(i+1)%shape.Count];
            sum+=p.x*q.y-p.y*q.x;
        }
        return Mathf.Abs(sum)*.5f;
    }

    void BuildChurchRoof(Material tiles,Material brick,Material stone,Material lead)
    {
        var frame=Group(root,"Church nave roof",NightWatch.ChurchPoint(0,0,0));
        frame.localRotation=Quaternion.LookRotation(NightWatch.Aisle);
        HouseMesh walls=new(),band=new(),metal=new(),caps=new();
        var bodies=new List<RoofBody>();
        const float Over=.22f,West=2.95f,East=29.4f;

        // A strip along an edge of the wall: a stone band, and the gutter below the tiles.
        void Eaves(Vector3 a,Vector3 b,Vector3 outward)
        {
            var along=b-a;
            var ends=along.normalized*.3f;
            band.Box((a+b)*.5f-Vector3.up*.24f,along+ends,Vector3.up*.34f,outward*.34f);
            metal.Box((a+b)*.5f+outward*(Over+.03f)-Vector3.up*(Over*.9f+.06f),along+ends*1.3f,Vector3.up*.11f,outward*.13f);
        }
        void Cap(Vector3 a,Vector3 b)=>caps.Tube(a+Vector3.up*.02f,b+Vector3.up*.02f,.11f,.11f,6);
        void Valley(Vector3 a,Vector3 b,Vector3 flat)
            =>metal.Box((a+b)*.5f+Vector3.up*.03f,b-a,flat*.34f,Vector3.Cross(b-a,flat).normalized*.03f);

        // Nave. It continues as the choir roof of BuildChurchEnd.
        var nave=new RoofBody();
        foreach(float s in new[]{-1f,1f})
        {
            nave.edges.Add(new(0,s,ChurchHalf));
            nave.slopes.Add(new(0,-s*(ChurchRidge-ChurchEave)/ChurchHalf,ChurchRidge));
            Eaves(new(West,ChurchEave+.2f,s*(ChurchHalf-Over)),new(East+5.6f,ChurchEave+.2f,s*(ChurchHalf-Over)),Vector3.forward*s);
        }
        nave.edges.Add(new(-1,0,-West));
        nave.edges.Add(new(1,0,East));
        bodies.Add(nave);
        Cap(new(West,ChurchRidge,0),new(East+5.8f,ChurchRidge,0));
        // The end wall on both sides of the tower.
        foreach(float s in new[]{-1f,1f})
            walls.Face(new(West,7.6f,0),new(West,7.6f,s*ChurchHalf*.985f),new(West,ChurchEave+.02f,s*ChurchHalf*.985f),new(West,ChurchRidge-.03f,0),Vector3.left);

        // A roof with its ridge across the nave.
        void Cross(Vector3 ridge0,Vector3 ridge1,float eave,params Vector2[] outline)
        {
            var body=new RoofBody();
            var top=new List<Vector3>();
            var middle=(ridge0+ridge1)*.5f;
            for(int i=0;i<outline.Length;i++)
            {
                Vector3 a=new(outline[i].x,eave,outline[i].y),b=new(outline[(i+1)%outline.Length].x,eave,outline[(i+1)%outline.Length].y);
                var outward=Vector3.Cross(Vector3.up,b-a).normalized;
                if(Vector3.Dot(outward,a-middle)<0) outward=-outward;
                body.edges.Add(new(outward.x,outward.z,Vector3.Dot(outward,a)+Over));
                // The long sides end in the whole ridge, the others in its nearest end.
                body.slopes.Add(RoofPlane(a,b,(a.z+b.z)*.5f<middle.z?ridge0:ridge1));
                Eaves(a,b,outward);
                Cap(a+(a-middle).normalized*Over,a.z<middle.z?ridge0:ridge1);
            }
            bodies.Add(body);
            Cap(ridge0,ridge1);
            // Lead where its long sides meet the nave.
            foreach(int side in new[]{-1,1})
            {
                float wall=side<0?float.MaxValue:float.MinValue;
                foreach(var p in outline) wall=side<0?Mathf.Min(wall,p.x):Mathf.Max(wall,p.x);
                float At(float height)=>Mathf.Lerp(wall,ridge0.x,(height-eave)/(ridge0.y-eave));
                foreach(float s in new[]{-1f,1f})
                    Valley(new(At(ChurchRidge),ChurchRidge,0),new(At(ChurchEave),ChurchEave,s*ChurchHalf),new Vector3(1,0,0));
            }
        }
        Cross(new(9.87f,13.62f,-7.5f),new(9.87f,13.62f,8.0f),7.6f,
            new(5.92f,-7.5f),new(8.0f,-10.68f),new(11.65f,-10.7f),new(13.85f,-7.5f),new(13.85f,8.2f),new(11.6f,11.45f),new(7.95f,11.42f),new(5.92f,8.3f));
        Cross(new(20.72f,13.62f,-7.25f),new(20.72f,13.62f,8.45f),7.6f,
            new(16.65f,-7.6f),new(18.9f,-10.55f),new(22.75f,-10.55f),new(24.93f,-7.55f),new(24.93f,7.6f),new(22.6f,11.9f),new(18.4f,11.85f),new(16.65f,8.9f));

        // The lower strips against the wall of the nave.
        void Low(float from,float to,float edge,float height,float rise)
        {
            float s=Mathf.Sign(edge);
            var body=new RoofBody();
            body.edges.Add(new(0,s,Mathf.Abs(edge)+Over));
            body.edges.Add(new(0,-s,-5.4f));
            body.edges.Add(new(-1,0,-from));
            body.edges.Add(new(1,0,to));
            body.slopes.Add(new(0,-s*rise,height+rise*Mathf.Abs(edge)));
            bodies.Add(body);
            Eaves(new(from,height,edge),new(to,height,edge),Vector3.forward*s);
            if(from>West+.1f) return;
            float inner=height+rise*(Mathf.Abs(edge)-5.4f);
            walls.Face(new(from,height-.9f,edge),new(from,height-.9f,s*5.4f),new(from,inner,s*5.4f),new(from,height,edge),Vector3.left);
        }
        Low(West,5.95f,-5.78f,7.3f,.95f);
        Low(West,5.95f,6.34f,7.16f,.95f);
        Low(13.8f,16.7f,-6.42f,6.84f,.95f);
        Low(13.8f,16.7f,7.28f,6.84f,.95f);

        // The tower has split near two of its corners.
        var split=new HouseMesh();
        var random=new System.Random(53);
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        void Crack(System.Func<float,float,Vector3> face,Vector3 outward,float x,float y,float top,float wide,float drift,int branches)
        {
            float start=y,before=wide*.1f;
            while(y<top)
            {
                // It follows the joints: up a few courses, then along.
                float up=Range(.16f,.5f),next=x+Range(-.20f,.20f)+drift*up,t=(y+up-start)/(top-start);
                float now=wide*Mathf.Sin(Mathf.Clamp01(t)*Mathf.PI*.9f+.2f)*Range(.5f,1);
                if(y+up>=top) now=.004f;
                split.Face(face(x-before*.5f,y),face(x+before*.5f,y),face(next+now*.5f,y+up),face(next-now*.5f,y+up),outward);
                if(branches>0 && random.Next(5)==0) Crack(face,outward,next,y+up,Mathf.Min(top,y+up+Range(.7f,1.7f)),wide*.45f,Range(-.9f,.9f),0);
                x=next;y+=up;before=now;
            }
        }
        Crack((x,y)=>new(-3.562f,y,x),Vector3.left,2.35f,9.6f,22.6f,.15f,.02f,1);
        Crack((x,y)=>new(x,y,3.562f),Vector3.forward,-1.9f,11.2f,22.4f,.13f,-.03f,1);
        Crack((x,y)=>new(x,y,-3.562f),Vector3.back,1.6f,12.5f,21.8f,.12f,.04f,1);
        split.Attach(frame,"Tower cracks",VillageSurface("Ink"),false);

        // Every slope, minus what another roof covers.
        List<Vector3> points=new(),normals=new();
        List<Vector2> uv=new();
        var corners=new List<int>();
        foreach(var body in bodies)
            foreach(var slope in body.slopes)
            {
                var face=new List<Vector2>{new(-5,-20),new(45,-20),new(45,20),new(-5,20)};
                foreach(var e in body.edges) face=RoofCut(face,new(e.x,e.y,-e.z));
                foreach(var other in body.slopes)
                    if(other!=slope) face=RoofCut(face,slope-other);
                if(face.Count<3) continue;
                var parts=new List<List<Vector2>>{face};
                foreach(var cover in bodies)
                {
                    if(cover==body) continue;
                    var left=new List<List<Vector2>>();
                    foreach(var part in parts)
                    {
                        var inside=part;
                        void Trim(Vector3 line)
                        {
                            if(inside.Count<3) return;
                            var rest=new List<Vector2>();
                            inside=RoofCut(inside,line,rest);
                            if(rest.Count>2 && RoofArea(rest)>.0005f) left.Add(rest);
                        }
                        foreach(var e in cover.edges) Trim(new(e.x,e.y,-e.z));
                        foreach(var other in cover.slopes) Trim(slope-other);
                    }
                    parts=left;
                }
                var n=new Vector3(-slope.x,1,-slope.y).normalized;
                var along=Vector3.Cross(Vector3.up,n).normalized;
                var rise=Vector3.Cross(n,along);
                foreach(var part in parts)
                    foreach(int way in new[]{1,-1})
                    {
                        int start=points.Count;
                        foreach(var p in part)
                        {
                            var at=new Vector3(p.x,RoofHeight(slope,p)-(way<0?.07f:0),p.y);
                            points.Add(at);
                            normals.Add(n*way);
                            uv.Add(new(Vector3.Dot(at,along)/1.2f,Vector3.Dot(at,rise)/1.36f));
                        }
                        for(int i=2;i<part.Count;i++)
                        {
                            int a=start,b=start+i-1,c=start+i;
                            if(Vector3.Dot(Vector3.Cross(points[b]-points[a],points[c]-points[a]),n)*way<0) (b,c)=(c,b);
                            corners.Add(a);corners.Add(b);corners.Add(c);
                        }
                    }
            }
        corners=ChurchHole.Cut(corners,points,normals,uv,new(),p=>p,8.9f);
        var mesh=new Mesh{name="Church nave tiles"};
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetUVs(0,uv);
        mesh.SetTriangles(corners,0);
        mesh.RecalculateTangents();
        mesh.UploadMeshData(true);
        var node=Group(frame,"Tiles",Vector3.zero).gameObject;
        node.AddComponent<MeshFilter>().sharedMesh=mesh;
        node.AddComponent<MeshRenderer>().sharedMaterial=tiles;
        walls.Attach(frame,"Nave end wall",brick);
        band.Attach(frame,"Nave eaves",stone);
        metal.Attach(frame,"Nave gutters",lead);
        caps.Attach(frame,"Nave ridges",tiles);
    }
}
