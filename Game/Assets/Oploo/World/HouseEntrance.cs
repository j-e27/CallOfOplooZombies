using System.Collections.Generic;
using UnityEngine;

public sealed partial class WatchView
{
    // Extrude rectangular profiles along the face normal. Separate vertices at each
    // change of slope keep the bevel highlights crisp. UVs follow metres like VillageDetails.
    sealed partial class HouseMesh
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
                float depth=.014f+.003f*Mathf.Sin(13.7f*i);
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

        public MeshFilter Attach(Transform parent,string name,Material finish,bool shadow=true,bool cover=false)
        {
            if(vertices.Count==0) return null;
            var mesh=new Mesh{name=name};
            if(vertices.Count>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            var node=Group(parent,name,Vector3.zero);
            if(cover) ShotSurface(node.gameObject,mesh);
            var filter=node.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh=mesh;
            var renderer=node.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=finish;
            if(!shadow) renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            if(Thin.On && name is "Soldier bands" or "Wrought iron") Thin.Show(filter,mesh);
            mesh.UploadMeshData(true);
            return filter;
        }
    }

    // The same door, cut in two at hip height.
    void BuildHalfDoor(GameObject whole,Material paint,Material steel,Material glass)
    {
        const float Cut=.93f,Top=2.24f;
        var lower=Group(porch.transform,"Lower half",Vector3.zero);
        var upper=Group(porch.transform.parent,"Upper half",Vector3.zero);
        upper.SetPositionAndRotation(porch.transform.position,porch.transform.rotation*Quaternion.Euler(0,-104,0));
        HouseMesh low=new(),high=new(),bolts=new(),latch=new(),light=new();
        foreach(var face in new[]{Vector3.left,Vector3.right})
        {
            low.Profile(new(0,(.04f+Cut)*.5f,.635f),face,1.27f,Cut-.04f,(0,0),(0,.045f),(.005f,.05f));
            low.Profile(new(0,.5f,.6f),face,.86f,.56f,(0,.049f),(.012f,.066f),(.03f,.066f),(.042f,.052f));
            bolts.Profile(new(0,.84f,1.13f),face,.17f,.045f,(0,.049f),(0,.058f),(.004f,.062f));
            bolts.Profile(new(0,.84f,1.17f),face,.13f,.018f,(0,.06f),(0,.078f),(.004f,.082f));
            high.Profile(new(0,(Cut+.012f+Top)*.5f,.635f),face,1.27f,Top-Cut-.012f,(0,0),(0,.045f),(.005f,.05f));
            high.Profile(new(0,1.59f,.6f),face,.86f,1.02f,(0,.049f),(.012f,.066f),(.03f,.066f),(.042f,.052f));
            high.Profile(new(0,1.6f,.635f),face,.25f,.66f,(0,.049f),(0,.068f),(.012f,.074f),(.03f,.074f),(.036f,.06f));
            light.Profile(new(0,1.6f,.635f),face,.178f,.588f,(0,.06f),(0,.062f));
            latch.Profile(new(0,1.08f,1.177f),face,.061f,.2f,(0,.049f),(0,.058f),(.005f,.063f));
            latch.Profile(new(0,1.1f,1.11f),face,.17f,.033f,(0,.104f),(0,.126f),(.007f,.133f));
        }
        // A narrow shelf over the cut.
        low.Box(new(0,Cut+.012f,.635f),new(.15f,.024f,1.27f));
        low.Attach(lower,"Lower leaf",paint);
        bolts.Attach(lower,"Bolt",steel);
        high.Attach(upper,"Upper leaf",paint);
        latch.Attach(upper,"Latch",steel);
        light.Attach(upper,"Door light",glass);
        light.Glaze(upper);
        porch.whole=whole;porch.lower=lower.gameObject;porch.upper=upper.gameObject;
        lower.gameObject.SetActive(false);
        upper.gameObject.SetActive(false);
    }

    void BuildEntrance(Transform detail)
    {
        Material Surface(string name) => detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        var grey=Tint(Surface("Ivory"),new Color(.17f,.175f,.19f));
        grey.SetFloat("_Smoothness",.5f);
        var white=Tint(Surface("Ivory"),new Color(.60f,.56f,.48f));
        var pane=new HouseMesh();
        var leaf=new HouseMesh();
        var fittings=new HouseMesh();
        var west=Vector3.left;
        // Both faces meet at the hinge plane. In survival the halves below take the place of this leaf.
        foreach(var face in new[]{west,Vector3.right})
        {
            leaf.Profile(new(0,1.14f,.635f),face,1.27f,2.2f,(0,0),(0,.045f),(.005f,.05f));
            // Two flat panels with a narrow light in the upper one.
            foreach(var (y,h) in new[]{(.5f,.56f),(1.46f,1.14f)})
                leaf.Profile(new(0,y,.6f),face,.86f,h,(0,.049f),(.012f,.066f),(.03f,.066f),(.042f,.052f));
            leaf.Profile(new(0,1.5f,.635f),face,.25f,.66f,(0,.049f),(0,.068f),(.012f,.074f),(.03f,.074f),(.036f,.06f));
            pane.Profile(new(0,1.5f,.635f),face,.178f,.588f,(0,.06f),(0,.062f));
            fittings.Profile(new(0,1.03f,1.177f),face,.061f,.22f,(0,.049f),(0,.058f),(.005f,.063f));
            fittings.Profile(new(0,1.08f,1.177f),face,.037f,.037f,(0,.06f),(0,.116f));
            fittings.Profile(new(0,1.08f,1.11f),face,.17f,.033f,(0,.104f),(0,.126f),(.007f,.133f));
            fittings.Profile(new(0,1.08f,1.11f),-face,.17f,.033f,(0,-.104f));
            fittings.Profile(new(0,.95f,.6f),face,.31f,.06f,(0,.049f),(0,.064f),(.007f,.07f));
        }
        // Replace only the generator's four cube renderers. Leave the hinge and access logic intact.
        foreach(Transform child in porch.transform)
            if(child.name=="Cube" && child.TryGetComponent<MeshRenderer>(out var renderer))
                renderer.enabled=false;
        var steel=Tint(Surface("Brass"),new Color(.74f,.75f,.77f));
        var whole=Group(porch.transform,"Whole door",Vector3.zero);
        leaf.Attach(whole,"Painted door leaf",grey);
        pane.Attach(whole,"Door light",Surface("Pane"));
        pane.Glaze(whole);
        fittings.Attach(whole,"Steel lever and letter flap",steel);
        BuildHalfDoor(whole.gameObject,grey,steel,Surface("Pane"));

        var trim=new HouseMesh();
        var stone=new HouseMesh();
        var baseCourse=new HouseMesh();
        const float doorZ=-18.77f;
        foreach(float side in new[]{-1f,1f})
        {
            float z=doorZ+side*.725f;
            trim.Profile(new(9.03f,1.445f,z),west,.114f,2.51f,(0,0),(0,.073f),(.015f,.088f),(.03f,.088f),(.042f,.08f));
        }
        trim.Profile(new(8.96f,2.24f,doorZ),west,1.38f,.072f,(0,0),(0,.085f),(.012f,.097f));
        trim.Profile(new(9.03f,2.735f,doorZ),west,1.564f,.114f,(0,0),(0,.073f),(.015f,.088f),(.03f,.088f),(.042f,.08f));
        stone.Profile(new(9.25f,.118f,doorZ),west,1.335f,.086f,(0,0),(0,.404f),(.015f,.419f));
        trim.Attach(lookRoot,"Porch architrave",white);
        stone.Attach(lookRoot,"Stone threshold and jamb feet",Surface("Sill"));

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
        baseCourse.Attach(lookRoot,"Brick splash course",Surface("Rose"));
    }
}
