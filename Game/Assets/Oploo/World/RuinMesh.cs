using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class WatchView
{
    // Bark that bends smoothly. The section has ridges that turn slowly around the root.
    sealed class RootMesh
    {
        readonly List<Vector3> vertices=new(),normals=new();
        readonly List<Vector2> uv=new();
        readonly List<int> triangles=new();

        // Centre and both directions across the root, for whatever grows on it.
        internal readonly struct Ring
        {
            public readonly Vector3 centre,x,y;
            public readonly float radius;
            public Ring(Vector3 centre,Vector3 x,Vector3 y,float radius){this.centre=centre;this.x=x;this.y=y;this.radius=radius;}
            public Vector3 Out(float angle)=>x*Mathf.Cos(angle)+y*Mathf.Sin(angle);
        }

        public Ring[] Sweep(List<Vector3> path,System.Func<float,float> girth,float seed,int sides)
        {
            int count=path.Count;
            var rings=new Ring[count];
            if(count<2) return rings;
            var first=(path[1]-path[0]).normalized;
            var x=Vector3.Cross(first,Mathf.Abs(first.y)>.8f?Vector3.right:Vector3.up).normalized;
            float thickest=0;
            for(int i=0;i<count;i++)
            {
                var along=(path[Mathf.Min(count-1,i+1)]-path[Mathf.Max(0,i-1)]).normalized;
                x=(x-along*Vector3.Dot(x,along)).normalized;
                float radius=girth(i/(count-1f));
                thickest=Mathf.Max(thickest,radius);
                rings[i]=new(path[i],x,Vector3.Cross(along,x),radius);
            }
            int start=vertices.Count,wide=sides+1;
            float turns=Mathf.Max(1,Mathf.Round(Mathf.PI*thickest)),length=0;
            for(int i=0;i<count;i++)
            {
                if(i>0) length+=(path[i]-path[i-1]).magnitude;
                for(int j=0;j<=sides;j++)
                {
                    float a=j%sides*Mathf.PI*2/sides;
                    float ridge=1+.15f*Mathf.Sin(3*a+seed+length*.42f)+.08f*Mathf.Sin(5*a-length*.7f+seed*2)
                        +.06f*Mathf.Sin(2*a+length*1.6f+seed);
                    vertices.Add(path[i]+rings[i].Out(a)*(rings[i].radius*ridge));
                    uv.Add(new(turns*j/sides,length*.45f));
                }
            }
            for(int i=0;i<count;i++)
            for(int j=0;j<=sides;j++)
            {
                Vector3 P(int ring,int side)=>vertices[start+Mathf.Clamp(ring,0,count-1)*wide+(side+sides)%sides];
                var n=Vector3.Cross(P(i,j%sides+1)-P(i,j%sides-1),P(i+1,j%sides)-P(i-1,j%sides)).normalized;
                normals.Add(n);
                if(i==count-1 || j==sides) continue;
                int k=start+i*wide+j;
                triangles.Add(k);triangles.Add(k+1);triangles.Add(k+wide+1);
                triangles.Add(k);triangles.Add(k+wide+1);triangles.Add(k+wide);
            }
            return rings;
        }

        public void Attach(Transform parent,string name,Material bark,bool cover=false)
        {
            if(triangles.Count==0) return;
            var mesh=new Mesh{name=name,indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateTangents();
            var node=Group(parent,name,Vector3.zero);
            // Stops bullets and sight. Walkers and players only meet the legs.
            if(cover) ShotSurface(Group(node,"Shots",Vector3.zero).gameObject,mesh);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=bark;
        }
    }

    // Flat patches for Oploo/Ruin, which shows the depth behind them.
    sealed class RuinMesh
    {
        internal enum Kind { Fissure, Ember, Wall, Roof, Crack, Soot, Blood }
        readonly List<Vector3> vertices=new(),normals=new();
        readonly List<Vector4> tangents=new(),shape=new();
        readonly List<Vector2> uv=new();
        readonly List<int> triangles=new();

        void Corner(Vector3 p,Vector3 n,Vector3 right,Vector3 up,Vector2 at,Vector4 form)
        {
            vertices.Add(p);
            normals.Add(n);
            tangents.Add(new(right.x,right.y,right.z,Vector3.Dot(Vector3.Cross(n,right),up)<0?-1:1));
            uv.Add(at);
            shape.Add(form);
        }
        // Corners in order around the face.
        void Close(Vector3 n)
        {
            int k=vertices.Count-4;
            bool turned=Vector3.Dot(Vector3.Cross(vertices[k+1]-vertices[k],vertices[k+3]-vertices[k]),n)<0;
            foreach(int i in turned?new[]{0,2,1,0,3,2}:new[]{0,1,2,0,2,3}) triangles.Add(k+i);
        }
        public void Patch(Vector3 centre,Vector3 n,Vector3 right,Vector3 up,Vector2 half,float seed,Kind kind)
        {
            var form=new Vector4(half.x,half.y,seed,(int)kind);
            foreach(var (x,y) in new[]{(-1.5f,-1.75f),(1.5f,-1.75f),(1.5f,1.75f),(-1.5f,1.75f)})
            {
                var at=new Vector2(x*half.x,y*half.y);
                Corner(centre+right*at.x+up*at.y,n,right,up,at,form);
            }
            Close(n);
        }
        // `width` gives half the opening for every point. `start` continues the pattern of an earlier strip.
        public float Strip(List<Vector3> path,Vector3 n,System.Func<int,float> width,float reach,float depth,float seed,Kind kind,float start=0)
        {
            for(int i=0;i<path.Count-1;i++)
            {
                Vector3 a=path[i],b=path[i+1];
                float next=start+(b-a).magnitude;
                Vector3 Along(int k)=>(path[Mathf.Min(path.Count-1,k+1)]-path[Mathf.Max(0,k-1)]).normalized;
                foreach(var (k,side) in new[]{(i,-1),(i+1,-1),(i+1,1),(i,1)})
                {
                    var along=Along(k);
                    var across=Vector3.Cross(n,along).normalized;
                    Corner(path[k]+across*(side*reach),n,along,across,new(k==i?start:next,side*reach),new(width(k),depth,seed,(int)kind));
                }
                Close(n);
                start=next;
            }
            return start;
        }
        public void Attach(Transform parent,Material finish)
        {
            if(triangles.Count==0) return;
            var mesh=new Mesh{name="Ruin",indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
            mesh.SetUVs(0,uv);
            mesh.SetUVs(1,shape);
            mesh.SetTriangles(triangles,0);
            mesh.UploadMeshData(true);
            var node=Group(parent,"Holes and cracks",Vector3.zero).gameObject;
            node.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=node.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=finish;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
        }
    }
}
