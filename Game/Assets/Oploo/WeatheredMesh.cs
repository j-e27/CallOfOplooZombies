using UnityEngine;
using System.Collections.Generic;

// A shared, mottled paint and fabric atlas. Each surface samples one padded tile.
internal sealed class WeatheredMesh
{
    internal static Material Finish(Material source,string[] colours,float smooth,float wear=1,int villager=-1)
    {
        const int size=512;
        var pixels=new Color32[size*size];
        var random=new System.Random(77);
        for(int tile=0;tile<colours.Length;tile++)
        {
            ColorUtility.TryParseHtmlString("#"+colours[tile],out Color colour);
            for(int y=0;y<128;y++)
            for(int x=0;x<128;x++)
            {
                float a=x+tile*137,b=y+37;
                float patch=Mathf.PerlinNoise(a*.054f,b*.054f);
                float speck=Mathf.PerlinNoise(a*.22f,b*.22f);
                float tone=.58f+.53f*patch+.32f*speck+.22f*((float)random.NextDouble()-.5f);
                var c=colour*tone;
                if(patch+.34f*speck<.44f) c=Color.Lerp(c,new Color(.19f,.085f,.06f),.65f);
                c=Color.Lerp(colour,c,wear);
                if(villager>=0 && tile==15)
                {
                    float u=(x-64)/56f,v=(y-64)/43f+7.26f;
                    float spot=Mathf.Abs(u)-.325f;
                    float socket=spot*spot*14+(v-7.26f)*(v-7.26f)*28;
                    float mouth=u*u*6+(v-6.64f)*(v-6.64f)*49;
                    float hollow=(Mathf.Abs(u)-.48f)*4;
                    float bruise=Mathf.Clamp01(1.25f-socket*.6f)+Mathf.Clamp01(1-mouth)
                        +.6f*Mathf.Clamp01(1-hollow*hollow-12*(v-6.78f)*(v-6.78f));
                    c=Color.Lerp(c,new Color(.12f,.09f,.1f),Mathf.Clamp01(bruise)*.88f);
                    float scar=Mathf.PerlinNoise(u*6+villager*9,v*4);
                    if(scar+.21f*speck<.38f || (v<6.65f && Mathf.Abs(u)<.14f+patch*.25f))
                        c=Color.Lerp(c,new Color(.25f,.043f,.037f),.48f+.43f*speck);
                    if(v>7.72f+patch*.22f && villager==2) c*=.36f;
                }
                if(villager>=0 && tile==5)
                {
                    if(villager==1 && (x%26<4 || y%24<4)) c*=.48f;
                    if(villager==0 && y>64 && y<74) c=Color.Lerp(c,new Color(.84f,.78f,.56f),tone*.74f);
                    if(patch+speck*.21f<.41f) c=Color.Lerp(c,new Color(.16f,.055f,.04f),.79f);
                }
                if(villager>=0 && (tile==5 || tile==7))
                {
                    float weave=((x+y)%4==0?.86f:1f)*(x%3==0?.94f:1f);
                    float crease=Mathf.Sin(.36f*y+patch*4+.052f*x);
                    c*=weave*(1-.26f*Mathf.Pow(Mathf.Max(0,crease),6));
                    if(x<7 || x>120 || y<9) c*=.64f;
                    if(tile==7 && y<40) c=Color.Lerp(c,new Color(.24f,.17f,.11f),patch*.6f);
                    if(tile==5 && villager==2 && (x%37<2 || y%41<2)) c*=1.24f;
                }
                c.a=1;
                pixels[(tile/4*128+y)*size+tile%4*128+x]=c;
            }
        }
        var tex=new Texture2D(size,size,TextureFormat.RGBA32,true){name="Oploo patina"};
        tex.SetPixels32(pixels);
        tex.Apply(true,true);
        var mat=new Material(source){color=Color.white,mainTexture=tex};
        mat.mainTextureScale=Vector2.one;
        mat.mainTextureOffset=Vector2.zero;
        mat.SetFloat("_Smoothness",smooth);
        return mat;
    }

    readonly List<Vector3> vertices=new();
    readonly List<Vector2> uv=new();
    readonly List<BoneWeight> weights=new();
    readonly List<int> surface=new(),light=new();
    public int bone;
    public Vector3 pivot;
    public Quaternion rotation=Quaternion.identity;
    public float roundness=1;

    // Each row describes height, horizontal radius, depth and forward offset.
    public void Loft(int tile,Vector3 centre,int sides,params Vector4[] rows)
    {
        var tris=tile<0?light:surface;
        tile=Mathf.Max(tile,0);
        for(int j=0;j<rows.Length;j++)
        {
            Vector4 row=rows[j];
            for(int k=0;k<sides;k++)
            {
                float a=k*2*Mathf.PI/sides;
                float Bend(float v)=>roundness==1?v:Mathf.Sign(v)*Mathf.Pow(Mathf.Abs(v),roundness);
                Vector3 p=new(row.y*Bend(Mathf.Sin(a)),row.x,row.w+row.z*Bend(Mathf.Cos(a)));
                vertices.Add(pivot+rotation*(centre+p));
                weights.Add(new BoneWeight{boneIndex0=bone,weight0=1});
                uv.Add(new Vector2(tile%4+.05f+.9f*Mathf.Abs(1-2f*k/sides),tile/4+.05f+.9f*j/(rows.Length-1))*.25f);
                if(j==0) continue;
                int v=vertices.Count-1, n=k==sides-1?v-k:v+1;
                tris.Add(v-sides);tris.Add(n-sides);tris.Add(v);
                tris.Add(v);tris.Add(n-sides);tris.Add(n);
            }
        }
    }

    public void Oval(int tile,Vector3 c,float x,float y,float z,float roll=0,int sides=10)
    {
        var saved=rotation;
        var origin=pivot;
        pivot+=rotation*c;
        rotation*=Quaternion.Euler(0,0,roll);
        Loft(tile,Vector3.zero,sides,new(-y,0,0,0),new(-y*.68f,x*.76f,z*.76f,0),
            new(0,x,z,0),new(y*.68f,x*.76f,z*.76f,0),new(y,0,0,0));
        pivot=origin;
        rotation=saved;
    }

    // The source is in decimetres. Bind the lower face progressively to the next joint (jaw).
    public void Eye(Vector3 centre,float sign)
    {
        int start=vertices.Count;
        for(int i=0;i<4;i++)
        {
            Vector2 corner=new(i%2,i/2);
            var p=corner-Vector2.one*.5f;
            vertices.Add(pivot+centre+new Vector3(p.x*.122f,p.y*.099f+p.x*.013f*sign,0));
            weights.Add(new BoneWeight{boneIndex0=bone,weight0=1});
            uv.Add(corner);
        }
        light.AddRange(new[]{start,start+1,start+2,start+2,start+1,start+3});
    }

    public void Head(TextAsset data,int style)
    {
        using var reader=new System.IO.BinaryReader(new System.IO.MemoryStream(data.bytes));
        int offset=vertices.Count,count=reader.ReadInt32();
        for(int i=0;i<count;i++)
        {
            float x=reader.ReadSingle(),y=reader.ReadSingle(),z=reader.ReadSingle();
            float cheek=Mathf.Clamp01(1-10*(y-6.87f)*(y-6.87f))*Mathf.Clamp01((Mathf.Abs(x)-.24f)*4);
            var p=new Vector3(x*(.119f-.005f*style)-.014f*cheek*Mathf.Sign(x),
                (y-7.26f)*.109f,(z-.54f)*.113f-.009f*cheek);
            vertices.Add(pivot+p);
            float lower=Mathf.InverseLerp(6.65f,6.615f,y)*Mathf.InverseLerp(.25f,1.21f,z);
            weights.Add(new BoneWeight{boneIndex0=bone,weight0=1-lower,boneIndex1=bone+1,weight1=lower});
            uv.Add(new Vector2(448+x*56,448+(y-7.26f)*43)/512);
        }
        while(reader.BaseStream.Position<reader.BaseStream.Length)
            surface.Add(offset+reader.ReadUInt16());
    }

    public Mesh FinishMesh(string name,Matrix4x4[] bind=null)
    {
        var mesh=new Mesh{name=name,subMeshCount=2};
        mesh.SetVertices(vertices);
        mesh.SetUVs(0,uv);
        mesh.SetTriangles(surface,0);
        mesh.SetTriangles(light,1);
        if(bind!=null){mesh.bindposes=bind;mesh.boneWeights=weights.ToArray();}
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
