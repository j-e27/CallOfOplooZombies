using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The mussenvoer of one player: a paper bag in the air, and once it has burst a heap of sunflower
// seeds, millet and cherry pits that shrinks from the edge as the hell mussen and the dead eat it.
internal sealed class FeedPile
{
    // How many of each kind lie in a full heap, and their half length, width and height in metres.
    // They are a little larger than life, or nobody would see them from ten steps away.
    static readonly (int count,Vector3 half,Color tint)[] Kinds=
    {
        (240,new(.027f,.0125f,.009f),new(.12f,.105f,.095f)),
        (170,new(.027f,.0125f,.009f),new(.71f,.64f,.51f)),
        (340,new(.012f,.011f,.010f),new(.80f,.55f,.17f)),
        (80,new(.023f,.020f,.019f),new(.48f,.20f,.10f)),
    };
    const float Radius=.46f,Height=.19f;
    // The paths of the village lie a little above the ground that the game walks on.
    const float Bed=.045f;
    static Mesh heap,sack;
    static Mesh[] left;
    static Material[] shells;
    static Material paper;

    readonly Transform root,bag;
    readonly MeshFilter pile;
    float spin;
    Vector3 last;
    // Where the grass lies flat this frame, for OplooLawn.shader: x, z and radius of every heap.
    const int Trodden=8;
    static readonly int FlatId=Shader.PropertyToID("_OplooFlat");
    static readonly Vector4[] flat=new Vector4[Trodden];
    static int laid,frame;
    // Ten heaps from almost gone to full are enough: nobody counts the seeds.
    const int Steps=10;

    // `finish` gives the shells a faint glow of their own, or the heap would be lost on a dark street.
    internal FeedPile(Transform parent,System.Func<Color,string,Material> finish)
    {
        if(!heap) Build(finish);
        root=new GameObject("Mussenvoer").transform;
        root.SetParent(parent,false);
        var seeds=new GameObject("Seeds and pits");
        seeds.transform.SetParent(root,false);
        pile=seeds.AddComponent<MeshFilter>();
        pile.sharedMesh=heap;
        var look=seeds.AddComponent<MeshRenderer>();
        look.sharedMaterials=shells;
        look.shadowCastingMode=ShadowCastingMode.Off;
        var item=new GameObject("Paper bag");
        bag=item.transform;
        bag.SetParent(root,false);
        item.AddComponent<MeshFilter>().sharedMesh=sack;
        item.AddComponent<MeshRenderer>().sharedMaterial=paper;
        root.gameObject.SetActive(false);
    }

    // `food` runs from 1 to 0 on the ground; 0 with an active bag means it is still in the air.
    internal void Draw(bool active,Vector3 position,float food)
    {
        if(root.gameObject.activeSelf!=active){root.gameObject.SetActive(active);last=position;spin=0;}
        if(frame!=Time.frameCount)
        {
            frame=Time.frameCount;
            if(laid>0)
            {
                laid=0;
                System.Array.Clear(flat,0,Trodden);
                Shader.SetGlobalVectorArray(FlatId,flat);
            }
        }
        if(!active) return;
        bool lies=food>0;
        if(lies && laid<Trodden) flat[laid++]=new Vector4(position.x,position.z,Radius+.12f,1);
        if(lies) Shader.SetGlobalVectorArray(FlatId,flat);
        pile.gameObject.SetActive(lies);
        if(lies)
        {
            root.SetPositionAndRotation(position+Vector3.down*.07f,Quaternion.Euler(0,position.x*173+position.z*91,0));
            int step=Mathf.Clamp(Mathf.CeilToInt(food*Steps),1,Steps);
            pile.sharedMesh=left[step-1];
            // Burst open and flat beside the heap.
            bag.localPosition=new Vector3(.28f,.085f,.34f);
            bag.localRotation=Quaternion.Euler(84,38,0);
            bag.localScale=new Vector3(1.12f,.95f,.42f);
            return;
        }
        spin+=(position-last).magnitude*95;
        last=position;
        root.SetPositionAndRotation(position,Quaternion.Euler(spin,40,spin*.4f));
        bag.localPosition=Vector3.down*.12f;
        bag.localRotation=Quaternion.identity;
        bag.localScale=Vector3.one;
    }

    static void Build(System.Func<Color,string,Material> finish)
    {
        shells=new Material[Kinds.Length];
        for(int k=0;k<Kinds.Length;k++) shells[k]=finish(Kinds[k].tint,"Graphite");
        paper=finish(new Color(.62f,.47f,.30f),"Limestone");
        left=new Mesh[Steps];
        for(int s=0;s<Steps;s++) left[s]=Heap((s+1f)/Steps);
        heap=left[Steps-1];
        sack=Sack();
    }

    // Every step lays the same seeds; a smaller heap leaves out the last ones and draws the rest in.
    static Mesh Heap(float food)
    {
        var rng=new System.Random(1953);
        float R()=>(float)rng.NextDouble();
        var points=new List<Vector3>();
        var normals=new List<Vector3>();
        var faces=new List<int>[Kinds.Length];
        float radius=Radius*Mathf.Lerp(.45f,1,food),height=Height*food;
        for(int k=0;k<Kinds.Length;k++)
        {
            faces[k]=new List<int>();
            for(int i=0;i<Kinds[k].count;i++)
            {
                // Thick in the middle, with strays around it. Drawn first, so every step draws the same.
                float far=Mathf.Pow(R(),.72f),angle=R()*Mathf.PI*2,deep=R(),yaw=R()*360,tip=R()*70-35,roll=R()*50-25;
                if(i>=Kinds[k].count*Mathf.Lerp(.06f,1,food)) continue;
                float top=Slope(far,height);
                var at=new Vector3(Mathf.Cos(angle)*far*radius,Bed+top+Kinds[k].half.z*Mathf.Lerp(.2f,1.1f,deep),Mathf.Sin(angle)*far*radius);
                var turn=Quaternion.Euler(0,yaw,0)*Quaternion.Euler(top>.01f?tip:tip*.15f,0,roll);
                Seed(at,turn,Kinds[k].half,points,normals,faces[k]);
            }
        }
        Mound(radius,height,points,normals,faces[2]);
        var mesh=new Mesh{name="Mussenvoer "+food,subMeshCount=Kinds.Length};
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        for(int k=0;k<Kinds.Length;k++) mesh.SetTriangles(faces[k],k);
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
    }

    // Height of the heap from the middle (0) to the edge (1).
    static float Slope(float far,float height)=>height*Mathf.Pow(Mathf.Max(0,1-far*1.2f),1.25f);
    // Millet fills the heap under the loose seeds, down into the ground.
    static void Mound(float radius,float height,List<Vector3> points,List<Vector3> normals,List<int> faces)
    {
        const int Around=18,Rings=6;
        int first=points.Count;
        for(int r=0;r<=Rings;r++)
        for(int i=0;i<Around;i++)
        {
            float far=.84f*r/Rings,a=i*Mathf.PI*2/Around,uneven=1+.10f*Mathf.Sin(a*3+1)+.06f*Mathf.Sin(a*7);
            var way=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            points.Add(way*(far*radius*uneven)+Vector3.up*(r==Rings?0:Bed+Slope(far,height)));
            normals.Add((Vector3.up+way*(r==0?0:height/radius*1.4f)).normalized);
        }
        for(int r=0;r<Rings;r++)
        for(int i=0;i<Around;i++)
        {
            int a=first+r*Around+i,b=first+r*Around+(i+1)%Around;
            faces.AddRange(new[]{a,b,a+Around,b,b+Around,a+Around});
        }
    }

    // Two pointed ends and a belt of six: enough at this size.
    static void Seed(Vector3 at,Quaternion turn,Vector3 half,List<Vector3> points,List<Vector3> normals,List<int> faces)
    {
        int first=points.Count;
        void Point(Vector3 unit)
        {
            points.Add(at+turn*new Vector3(unit.x*half.y,unit.y*half.z,unit.z*half.x));
            normals.Add(turn*new Vector3(unit.x/half.y,unit.y/half.z,unit.z/half.x).normalized);
        }
        Point(Vector3.back);
        Point(Vector3.forward);
        for(int i=0;i<6;i++)
        {
            float a=i*Mathf.PI/3;
            Point(new Vector3(Mathf.Cos(a),Mathf.Sin(a),-.12f));
        }
        for(int i=0;i<6;i++)
        {
            int a=first+2+i,b=first+2+(i+1)%6;
            faces.Add(first);faces.Add(b);faces.Add(a);
            faces.Add(first+1);faces.Add(a);faces.Add(b);
        }
    }

    // A square paper bag, creased all over and folded shut at the top.
    static Mesh Sack()
    {
        const int Around=16,Rings=9;
        var rng=new System.Random(7);
        var points=new Vector3[Around*Rings+2];
        for(int r=0;r<Rings;r++)
        for(int i=0;i<Around;i++)
        {
            float up=r/(float)(Rings-1),a=i*Mathf.PI*2/Around,c=Mathf.Cos(a),s=Mathf.Sin(a);
            // From a rounded square at the bottom to a flat fold at the top.
            float square=1/Mathf.Max(.0001f,Mathf.Pow(Mathf.Pow(Mathf.Abs(c),5)+Mathf.Pow(Mathf.Abs(s),5),.2f));
            float shut=Mathf.SmoothStep(0,1,(up-.55f)/.45f),belly=1+.10f*Mathf.Sin(up*Mathf.PI);
            float crease=1+((float)rng.NextDouble()-.5f)*.13f*(1-.5f*shut);
            points[r*Around+i]=new Vector3(c*square*.085f*belly*(1+.12f*shut),up*.27f,s*square*.06f*belly*Mathf.Lerp(1,.07f,shut))*crease;
        }
        points[Around*Rings]=Vector3.zero;
        points[Around*Rings+1]=Vector3.up*.27f;
        var faces=new List<int>();
        for(int i=0;i<Around;i++)
        {
            int n=(i+1)%Around;
            for(int r=0;r<Rings-1;r++)
            {
                int a=r*Around+i,b=r*Around+n;
                faces.AddRange(new[]{a,a+Around,b,b,a+Around,b+Around});
            }
            faces.AddRange(new[]{Around*Rings,i,n,Around*Rings+1,(Rings-1)*Around+n,(Rings-1)*Around+i});
        }
        // Every face its own corners, so that the creases stay sharp.
        var corners=new Vector3[faces.Count];
        var order=new int[faces.Count];
        for(int i=0;i<order.Length;i++){corners[i]=points[faces[i]];order[i]=i;}
        var mesh=new Mesh{name="Paper bag",vertices=corners,triangles=order};
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
    }
}
