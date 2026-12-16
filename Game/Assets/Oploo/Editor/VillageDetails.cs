using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class OplooBuild
{
    static readonly Dictionary<string,List<Vector3>> details = new();
    static readonly Vector3 up=Vector3.up;

    static List<Vector3> Batch(string name)
    {
        if(!details.TryGetValue(name,out var list)) details.Add(name,list=new List<Vector3>());
        return list;
    }

    static void ProjectUV(Mesh mesh)
    {
        var v=mesh.vertices;
        var normals=mesh.normals;
        var uv=new Vector2[v.Length];
        for(int i=0;i<v.Length;i++)
        {
            var n=normals[i];
            uv[i]=.5f*(Mathf.Abs(n.y)>.45f ? (Mathf.Abs(n.x)>Mathf.Abs(n.z)
                ? new Vector2(v[i].z,v[i].x) : new Vector2(v[i].x,v[i].z))
                : new Vector2(Mathf.Abs(n.x)>Mathf.Abs(n.z)?v[i].z:v[i].x,v[i].y));
        }
        mesh.uv=uv;
    }

    // Width and height are oriented vectors. Their cross product faces outward.
    static void Panel(string mat,Vector3 centre,Vector3 width,Vector3 height)
    {
        var a=centre-(width+height)*.5f;
        var list=Batch(mat);
        list.Add(a); list.Add(a+width); list.Add(a+width+height);
        list.Add(a); list.Add(a+width+height); list.Add(a+height);
    }

    static void Box(string mat,Vector3 c,Vector3 x,Vector3 y,Vector3 z)
    {
        Panel(mat,c+z/2,x,y); Panel(mat,c-z/2,-x,y);
        Panel(mat,c+x/2,y,z); Panel(mat,c-x/2,-y,z);
        Panel(mat,c+y/2,z,x); Panel(mat,c-y/2,-z,x);
    }

    static void Facade(long id,List<Vector3> v,int end)
    {
        bool church=id==1702100000004500;
        bool mill=id==1702100000003679;
        var done=new HashSet<Vector3>();
        for(int i=0;i<end;i+=3)
        {
            var normal=Vector3.Cross(v[i+1]-v[i],v[i+2]-v[i]).normalized;
            if(Mathf.Abs(normal.y)>.01f || normal.sqrMagnitude<.9f) continue;
            var axis=Vector3.Cross(up,normal);
            for(int j=0;j<3;j++)
            {
                var a=v[i+j];
                var b=v[i+(j+1)%3];
                float length=Vector3.Distance(a,b);
                if(a.y>.01f || b.y>.01f || length<2.6f || !done.Add((a+b)*.5f)) continue;
                float high=0,eave=float.MaxValue;
                for(int k=0;k<end;k++)
                    if(Mathf.Abs(Vector3.Dot(v[k]-a,normal))<.025f &&
                       Mathf.Abs(Vector3.Dot(v[k]-(a+b)*.5f,axis))<length*.5f+.01f)
                    {
                        high=Mathf.Max(high,v[k].y);
                        if(v[k].y>.1f) eave=Mathf.Min(eave,v[k].y);
                    }
                if(high<2.5f) continue;
                var origin=(a+b)*.5f;
                Panel("Plinth",origin+normal*.012f+up*.17f,axis*length,up*.34f);
                if(mill || (id==1702100000004396 && normal.x>.86f && origin.x> -3)) continue;
                if(church)
                {
                    if(eave>6 && eave<float.MaxValue && (origin.x>34 || origin.z>148))
                        Tracery(origin,normal,length,eave);
                    else if(eave>2.42f && eave<4.2f)
                    {
                        var c=origin+up*1.72f+normal*.065f;
                        Panel("Sill",c,axis*.96f,up*1.05f);
                        Panel("Glass",c+normal*.018f,axis*.8f,up*.92f);
                        Panel("Limestone",c+normal*.035f,axis*.046f,up*.92f);
                    }
                    continue;
                }
                int bays=Mathf.Max(1,Mathf.FloorToInt(length/2.5f));
                int floors=Mathf.Clamp(Mathf.FloorToInt((high+.1f)/2.95f),1,2);
                for(int row=0;row<floors;row++)
                for(int bay=0;bay<bays;bay++)
                {
                    bool door=row==0 && bay==0 && bays>=2 && Mathf.Abs(normal.x)>.7f;

                    // Leave the portion behind the waterwheel free of openings.
                    var bayCentre=origin+axis*((bay+.5f)*length/bays-length*.5f);
                    if(id==1702100000003912 && Vector3.Distance(bayCentre,new Vector3(33.02f,0,-135.97f))<3.6f)
                        continue;
                    var basePoint=bayCentre+up*(row*2.88f);
                    float height=door?2.23f:1.55f;
                    float width=door?1.04f:1.34f;
                    var c=basePoint+up*(height/2+(door?.025f:.79f));
                    Panel("Frame",c+normal*.035f,axis*width,up*height);
                    Panel(door?"Door":"Glass",c+normal*.05f,axis*(width-.14f),up*(height-.15f));
                    Panel("Frame",c+normal*.065f+up*(height*.22f),axis*width,up*.065f);
                    if(!door) Panel("Frame",c+normal*.066f,axis*.055f,up*height);
                    Box("Sill",c-up*(height*.5f)+normal*.09f,axis*(width+.17f),up*.08f,normal*.2f);
                }
            }
        }
    }

    static void Crown(Vector3 centre,float radius,string mat)
    {
        var list=Batch(mat);
        Vector3 Point(int i,int j)
        {
            float angle=i*Mathf.PI/4+j*.27f;
            float lat=j*Mathf.PI/4;
            float variation=radius<.34f || Mathf.Abs(j)==2?1:1+.16f*Mathf.Sin(3*angle+centre.x+j*3f);
            return centre+radius*variation*new Vector3(Mathf.Cos(angle)*Mathf.Cos(lat),Mathf.Sin(lat)*1.13f,Mathf.Sin(angle)*Mathf.Cos(lat));
        }
        for(int i=0;i<8;i++)
        for(int j=-2;j<2;j++)
        {
            var a=Point(i,j); var b=Point(i,j+1); var c=Point(i+1,j+1); var d=Point(i+1,j);
            if(j<1){list.Add(a);list.Add(b);list.Add(c);}
            if(j>-2){list.Add(a);list.Add(c);list.Add(d);}
        }
    }

    static void Plant(Vector3 p,float h,int seed,Transform plantRoot,bool garden=false)
    {
        if(!garden && p.x>8 && p.x<46 && p.z>-28 && p.z< -13) return;
        if(h<2){Crown(p+up*h*.46f,h*.65f,seed%2==0?"Leaf":"Hedge");return;}
        // Keep the mill green and sweep of the sails clear.
        if(Vector3.Distance(p,new Vector3(-42,0,-58))<17f || (p.x>0 && p.x<11 && p.z>154 && p.z<171)) return;
        if(h<6.3f) h=6.3f;
        var trunk = new GameObject("Trunk").AddComponent<CapsuleCollider>();
        trunk.transform.SetParent(plantRoot);
        trunk.transform.position=p+up*h*.3f;
        trunk.height=h*.6f;
        trunk.radius=.16f;
        Octagon("Timber",p,.174f,.097f,h*.7f);
        Crown(p+up*h*.84f,h*.233f,seed%3==0?"Leaf":"Hedge");
        for(int j=0;j<6;j++)
        {
            float a=seed+j*2.4f;
            var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            var tip=p+h*(radial*(.198f-.012f*j)+up*(.568f+.048f*j));
            Beam("Timber",p+up*h*(.345f+.036f*j),tip,Vector3.Cross(up,radial),.11f,.11f);
            Crown(tip,h*(.154f+.018f*(j%3)),j%3==1?"Leaf":"Hedge");
        }
    }

    static void Sails()
    {
        var x=Vector3.right;
        var hub=new Vector3(-37.45f,12,-58);
        Box("Timber",hub-x*1.2f,x*3,up*.65f,Vector3.forward*.65f);
        for(int i=0;i<4;i++)
        {
            var radial=Quaternion.AngleAxis(30+i*90,x)*up;
            var cross=Vector3.Cross(x,radial);
            Box("Door",hub+radial*5.45f,radial*11,cross*.24f,x*.24f);
            Box("Frame",hub+radial*6.4f+cross*1.32f,radial*8.9f,cross*.075f,x*.07f);
            for(int k=0;k<20;k++)
                Box("Timber",hub+radial*(2+.45f*k)+cross*.66f,radial*.07f,cross*1.42f,x*.07f);
        }
    }

    static void DressVillage()
    {
        using var r=new BinaryReader(File.OpenRead("../Build/Streets.bin"));
        int n=r.ReadInt32();
        for(int i=0;i<n;i++)
        {
            var list=Batch(r.ReadString());
            int size=r.ReadInt32();
            for(int j=0;j<size;j++) list.Add(new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()));
        }
        var plantRoot=new GameObject("Planting • approximate").transform;
        int count=r.ReadInt32();
        for(int i=0;i<count;i++) Plant(new Vector3(r.ReadSingle(),0,r.ReadSingle()),r.ReadSingle(),i,plantRoot);
        HouseAndGarden();
        MillGreen();
        StreetWrecks();
        ChurchDetail();
        Hall();

        // Church spire anchored to the surveyed high roof, with a metal cross.
        var tip=new Vector3(29.9f,32.75f,143.02f);
        Box("Door",tip+up*.76f,Vector3.right*.13f,up*1.9f,Vector3.forward*.13f);
        Box("Door",tip+up*1.16f,Vector3.right*.14f,up*.13f,Vector3.forward*1.08f);
        // Wooden wheel on the stream-facing side of the watermill.
        var wheel=new Vector3(33.02f,1.98f,-135.97f);
        var axle=new Vector3(.72f,0,.694f).normalized;
        var watermill=new GameObject("Watermolen • wheel and rail").transform;
        Barrier(watermill,"Wheel",wheel,new(3.55f,3.55f,1.06f),Quaternion.LookRotation(axle));
        Box("Timber",wheel+axle*.45f,up*.28f,Vector3.Cross(axle,up)*.28f,axle*2.7f);
        for(int i=0;i<24;i++)
        {
            var r1=Quaternion.AngleAxis(15*i,axle)*up;
            var t1=Vector3.Cross(axle,r1);
            Box("Timber",wheel+1.79f*r1,r1*.26f,t1*.08f,axle*1.1f);
            foreach(float side in new[]{-.5f,.5f})
            {
                var c=wheel+side*axle;
                Box("Door",c+r1*1.72f,r1*.15f,t1*.47f,axle*.11f);
                if(i%3==0) Box("Timber",c+r1*.87f,r1*1.75f,t1*.115f,axle*.1f);
            }
        }
        var along=Vector3.Cross(axle,up);
        // Millrace retaining beams and footbridge handrail.
        for(int i=0;i<2;i++)
        {
            var c=wheel-up*1.88f+axle*(i==0?-1.07f:.85f);
            Box("Timber",c,along*5.7f,up*.43f,-axle*.25f);
            for(int j=-2;j<=2;j++)
                Block("Timber",c+along*j,new(.31f,.8f,.31f));
        }
        var rail=new Vector3(31.3f,.21f,-137.3f);
        Barrier(watermill,"Handrail",rail+up*.44f,new(4.85f,1.2f,.15f),Quaternion.LookRotation(along));
        Box("Timber",rail+up*.97f,axle*4.85f,up*.12f,along*.14f);
        for(int j=-2;j<=2;j++) Block("Timber",rail+axle*(1.15f*j)+up*.5f,new(.13f,1.05f,.13f));
        var palette=new Dictionary<string,string>{
            {"Slate","464550"},{"Brass","d4bb7d"},{"Bronze","906747"},{"Rose","ac745f"},{"Graphite","363335"},{"Pane","526271"},{"Linen","928c7e"},{"Ink","1e2025"},{"Gold","e8c67d"},{"Ivory","eee9d9"},{"Board","d6d3bd"},{"MillBase","815344"},{"MillGreen","225539"},{"MillRoof","4a4941"},
            {"MillRed","9b3429"},{"SlateTrim","303237"},{"Copper","40434c"},{"Limestone","d4c4a4"},
            {"Amber","ffbd55"},{"Rug","ad4937"},{"Couch","245360"},{"Fabric","46828a"},
            {"Render","f4e3bf"},{"Oak","bd8451"},{"WindowGlass","86aec1"},
            {"Frame","f6edd6"},{"Glass","385667"},{"Door","214544"},{"Plinth","634b45"},{"Sill","b69c81"},
            {"Leaf","879e4a"},{"Hedge","647f3c"},{"Timber","684736"},{"Pavers","a07b69"},{"Footway","aea79b"},
            {"Parking","827978"},{"Cycle","b45243"},{"Asphalt","63666c"},{"Kerb","ded7c3"},{"Drive","afa495"},
            {"Deck","966944"},{"Soil","594738"},{"Grass","849755"},{"Water","457575"}
        };
        var root=new GameObject("Village street detail").transform;
        foreach(var pair in details)
        {
            string key=pair.Key;
            string path=Folder+key+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh)
            {
                mesh=new Mesh{name=key};
                AssetDatabase.CreateAsset(mesh,path);
            }
            mesh.Clear();
            mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(pair.Value);
            mesh.SetTriangles(Enumerable.Range(0,pair.Value.Count).ToArray(),0);
            mesh.RecalculateNormals();
            ProjectUV(mesh);
            EditorUtility.SetDirty(mesh);
            var go=new GameObject(key);
            go.transform.SetParent(root);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var material=Paint(key,palette[key]);
            if(key=="Glass" || key=="Water") material.SetFloat("_Smoothness",.68f);
            var renderer=go.AddComponent<MeshRenderer>();
            if(key=="WindowGlass")
            {
                var colour=material.color;
                colour.a=.19f;
                material.color=colour;
                material.SetFloat("_Surface",1);
                material.SetFloat("_ZWrite",0);
                material.SetFloat("_Smoothness",.82f);
                material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                material.SetOverrideTag("RenderType","Transparent");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue=(int)RenderQueue.Transparent;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
            renderer.sharedMaterial=material;
        }
        void Texture(string pattern,params string[] names)
        {
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+pattern+".png");
            foreach(string name in names)
            {
                var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+name+".mat");
                mat.mainTexture=tex;
                EditorUtility.SetDirty(mat);
            }
        }
        Texture("Brickwork","Rose","MillBase","House","Brick","Sand","Clay","Plinth");
        Texture("Roofing","Tile","Slate","MillRoof","Copper");
        Texture("Slabs","Footway","Drive");
        Texture("Paving","Pavers","Parking","Cycle");
        Texture("Grain","Asphalt","Timber","Deck","Oak");
        Texture("Lawn","Grass");
        Texture("Foliage","Leaf","Hedge");
        Debug.Log($"Street detail baked: {count} plant candidates, {details.Count} mesh batches");
    }
}
