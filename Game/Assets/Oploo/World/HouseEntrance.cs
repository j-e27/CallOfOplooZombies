using System.Collections.Generic;
using UnityEngine;

public sealed partial class WatchView
{
    // Extrude rectangular profiles along the face normal. Separate vertices at each
    // change of slope keep the bevel highlights crisp. UVs follow metres like VillageDetails.
    sealed class HouseMesh
    {
        readonly List<Vector3> vertices=new();
        readonly List<Vector2> uv=new();
        readonly List<int> triangles=new();

        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            int i=vertices.Count;
            Vector3 n=Vector3.Cross(b-a,d-a);
            void Add(Vector3 p)
            {
                vertices.Add(p);
                bool horizontal=Mathf.Abs(n.y)>Mathf.Max(Mathf.Abs(n.x),Mathf.Abs(n.z));
                uv.Add(.5f*(horizontal?new Vector2(p.x,p.z):
                    new Vector2(Mathf.Abs(n.x)>Mathf.Abs(n.z)?p.z:p.x,p.y)));
            }
            Add(a); Add(b); Add(c); Add(d);
            triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2);
            triangles.Add(i); triangles.Add(i+2); triangles.Add(i+3);
        }

        public void Profile(Vector3 origin,Vector3 normal,float width,float height,
            params (float inset,float depth)[] rings)
        {
            Vector3 right=Vector3.Cross(Vector3.up,normal);
            Vector3 Corner(int ring,int corner)
            {
                var (inset,depth)=rings[ring];
                return origin+normal*depth+right*((corner==1||corner==2?1:-1)*(width*.5f-inset))
                    +Vector3.up*((corner>=2?1:-1)*(height*.5f-inset));
            }
            int last=rings.Length-1;
            for(int j=0;j<last;j++)
                for(int k=0;k<4;k++)
                {
                    int next=(k+1)%4;
                    Quad(Corner(j,k),Corner(j,next),Corner(j+1,next),Corner(j+1,k));
                }
            Quad(Corner(last,0),Corner(last,1),Corner(last,2),Corner(last,3));
        }

        // Printed by tools/make_brick.py.
        static readonly Vector2[] faces={
            new(.166f,.975f),new(.208f,.925f),new(.250f,.874f),new(.376f,.825f),new(.499f,.775f),new(.625f,.726f),
            new(.584f,.676f),new(.624f,.625f),new(.501f,.575f),new(.874f,.525f),new(.833f,.476f),new(.334f,.375f),
            new(.292f,.324f),new(.500f,.274f),new(.251f,.175f),new(.126f,.124f),new(.543f,.026f)
        };

        public void Lintel(Vector3 bottom,Vector3 normal,float span)
        {
            int count=Mathf.RoundToInt(span/.086f);
            float pitch=span/count;
            var right=Vector3.Cross(Vector3.up,normal);
            for(int i=0;i<count;i++)
            {
                float depth=.054f+.004f*Mathf.Sin(13.7f*i);
                var centre=bottom+Vector3.up*.105f+right*(pitch*(i+.5f)-span/2);
                int start=vertices.Count;
                Profile(centre,normal,pitch-.006f,.21f,(0,0),(0,depth),(.004f,depth+.004f));
                // Rose wears village_brick with 1.6 tiling. Turn one of its bricks upright.
                var face=faces[(i*5+2)%faces.Length];
                for(int j=start;j<vertices.Count;j++)
                {
                    Vector3 local=vertices[j]-centre;
                    uv[j]=new Vector2(face.x+local.y*.72f,face.y-Vector3.Dot(local,right)*.45f)/1.6f;
                }
            }
        }

        public void Attach(Transform parent,string name,Material finish)
        {
            if(vertices.Count==0) return;
            var mesh=new Mesh{name=name};
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            var node=Group(parent,name,Vector3.zero);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=finish;
        }
    }

    void BuildEntrance(Transform detail)
    {
        Material Surface(string name) => detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        var wood=Tint(Surface("Oak"),new Color(.52f,.87f,.88f));
        wood.SetFloat("_Smoothness",.56f);
        var leaf=new HouseMesh();
        var fittings=new HouseMesh();
        var west=Vector3.left;
        // Both faces meet at the hinge plane. All heights scale with PorchDoor.SetAccess.
        foreach(var face in new[]{west,Vector3.right})
        {
            leaf.Profile(new(0,1.14f,.635f),face,1.27f,2.2f,(0,0),(0,.045f),(.005f,.05f));
            foreach(float z in new[]{.365f,.905f})
                foreach(var (y,h) in new[]{(.61f,.72f),(1.36f,.61f),(1.975f,.28f)})
                    leaf.Profile(new(0,y,z),face,.455f,h,(0,.049f),(.012f,.068f),(.025f,.068f),
                        (.036f,.054f),(.052f,.054f),(.075f,.066f));
            fittings.Profile(new(0,1.03f,1.177f),face,.061f,.22f,(0,.049f),(0,.058f),(.005f,.063f));
            fittings.Profile(new(0,1.08f,1.177f),face,.037f,.037f,(0,.06f),(0,.116f));
            fittings.Profile(new(0,1.08f,1.11f),face,.17f,.033f,(0,.104f),(0,.126f),(.007f,.133f));
            fittings.Profile(new(0,1.08f,1.11f),-face,.17f,.033f,(0,-.104f));
            fittings.Profile(new(0,1.75f,.635f),face,.344f,.095f,(0,.049f),(0,.058f),(.009f,.067f));
            leaf.Profile(new(0,1.75f,.635f),face,.3f,.048f,(0,.065f),(0,.071f));
            fittings.Profile(new(0,1.756f,.635f),face,.29f,.032f,(0,.069f),(0,.077f),(.004f,.081f));
        }
        // Replace only the generator's four cube renderers. Leave the hinge and access logic intact.
        foreach(Transform child in porch.transform)
            if(child.name=="Cube" && child.TryGetComponent<MeshRenderer>(out var renderer))
                renderer.enabled=false;
        leaf.Attach(porch.transform,"Painted oak panels",wood);
        fittings.Attach(porch.transform,"Brass lever and letter flap",Surface("Brass"));

        var trim=new HouseMesh();
        var stone=new HouseMesh();
        var brick=new HouseMesh();
        var baseCourse=new HouseMesh();
        const float doorZ=-18.77f;
        foreach(float side in new[]{-1f,1f})
        {
            float z=doorZ+side*.725f;
            trim.Profile(new(9.03f,1.445f,z),west,.114f,2.51f,(0,0),(0,.073f),(.015f,.088f),(.03f,.088f),(.042f,.08f));
            stone.Profile(new(9.03f,.232f,z),west,.14f,.205f,(0,0),(0,.098f),(.012f,.11f));
            trim.Profile(new(8.92f,2.44f,doorZ+side*.355f),west,.032f,.34f,(0,0),(0,.042f),(.005f,.047f));
        }
        trim.Profile(new(8.96f,2.24f,doorZ),west,1.38f,.072f,(0,0),(0,.085f),(.012f,.097f));
        trim.Profile(new(9.03f,2.72f,doorZ),west,1.65f,.095f,(0,0),(0,.14f),(.018f,.158f));
        stone.Profile(new(9.25f,.118f,doorZ),west,1.335f,.086f,(0,0),(0,.404f),(.015f,.419f));
        trim.Attach(lookRoot,"Porch architrave",Surface("Ivory"));
        stone.Attach(lookRoot,"Stone threshold and jamb feet",Surface("Sill"));

        // Upright brick courses over the transom and the two flat ground-floor windows.
        brick.Lintel(new(9.04f,2.773f,doorZ),west,1.63f);
        foreach(var window in HouseWindows.Layout())
            if(window.normal==west && window.centre.y<3 && window.centre.x>8.9f)
                brick.Lintel(new(9.04f,window.centre.y+window.height/2+.006f,window.centre.z),west,window.width+.16f);
        brick.Attach(lookRoot,"Soldier courses",Surface("Rose"));

        void Plinth(Vector3 a,Vector3 b)
        {
            var outward=Vector3.Cross((b-a).normalized,Vector3.up);
            baseCourse.Profile((a+b)*.5f+Vector3.up*.235f,outward,(b-a).magnitude,.45f,
                (0,-.02f),(0,.023f),(.012f,.035f));
        }
        Plinth(new(9.015f,0,-27.51f),new(9.015f,0,-23.28f));
        Plinth(new(9.015f,0,-23.28f),new(8.365f,0,-22.67f));
        Plinth(new(8.365f,0,-22.67f),new(8.365f,0,-20.65f));
        Plinth(new(8.365f,0,-20.65f),new(9.015f,0,-20.04f));
        Plinth(new(9.015f,0,-20.04f),new(9.015f,0,-19.5f));
        Plinth(new(9.015f,0,-18.04f),new(9.015f,0,-14.92f));
        baseCourse.Attach(lookRoot,"Dark brick splash course",Surface("Plinth"));
    }
}
