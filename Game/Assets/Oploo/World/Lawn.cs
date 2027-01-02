using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

// Blades of grass on every lawn near the player. The ground is one big lawn with roads, paths
// and yards laid on top, so grass grows where nothing covers it and nothing stands on it.
internal sealed class Lawn
{
    // The mask covers Across cells around the player and wraps, so walking only updates its rim.
    const float Cell=8,Step=.125f,Tile=4,Close=6,Ground=.016f;
    const int Side=64,Across=8,Texels=Side*Across,Dense=7000,Sparse=1300;

    [StructLayout(LayoutKind.Sequential)]
    struct Corner{public Vector3 root;public ushort x,height,z,chance;public sbyte side,along,a,b;}
    static readonly VertexAttributeDescriptor[] format=
    {
        new(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
        new(VertexAttribute.Tangent,VertexAttributeFormat.Float16,4),
        new(VertexAttribute.TexCoord0,VertexAttributeFormat.SNorm8,4)
    };

    readonly MeshFilter[] layers;
    readonly Dictionary<(int,int),List<Vector2>> cover=new();
    readonly Texture2D mask;
    readonly byte[] ground=new byte[Texels*Texels];
    readonly (int x,int z)?[] cells=new (int,int)?[Across*Across];
    // Whether anything grows in each square of four metres. Bare ones are never drawn.
    const int Plots=(int)(Cell/Tile)*Across;
    readonly bool[] green=new bool[Plots*Plots];
    readonly bool[] bare=new bool[Side*Side];
    readonly bool[] blocked=new bool[17*17];
    // The cell being looked at, and how many rows of it are done.
    (int x,int z)? work;
    int row;
    bool lawn;
    readonly List<(MeshFilter filter,MeshRenderer painter)> tiles=new();
    readonly Transform root;
    readonly Material material;
    readonly Mesh near,far;
    // How far the blades reach at this quality level. None are drawn at zero.
    static float Reach=>GraphicsLevel.Current.Grass;
    float drawnReach=-1;
    Vector3 lastEye;
    bool settled;

    static Lawn current;
    internal Lawn(Transform parent,Transform detail)
    {
        current=this;
        root=new GameObject("Lawn").transform;
        root.SetParent(parent,false);
        layers=detail.GetComponentsInChildren<MeshFilter>();
        var lawn=detail.Find("Grass").GetComponent<MeshRenderer>().sharedMaterial;
        material=new Material(Resources.Load<Shader>("OplooLawn")){name="Oploo lawn"};
        if(RenderSettings.skybox && RenderSettings.skybox.HasProperty("_Clouds"))
            material.SetTexture("_Noise",RenderSettings.skybox.GetTexture("_Clouds"));
        material.SetTexture("_BaseMap",lawn.GetTexture("_BaseMap"));
        material.SetTextureScale("_BaseMap",lawn.GetTextureScale("_BaseMap"));
        material.SetColor("_BaseColor",lawn.GetColor("_BaseColor"));
        mask=new Texture2D(Texels,Texels,TextureFormat.R8,false,true){name="Lawn mask",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Repeat};
        material.SetTexture("_Mask",mask);
        (near,far)=Blades();
        Survey();
    }

    // One square of blades for close by, and the same square with only the longest lasting ones.
    static (Mesh,Mesh) Blades()
    {
        var random=new System.Random(5113);
        float R(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        var points=new Corner[Dense*5];
        var tufts=new Vector2[Dense/6];
        for(int i=0;i<tufts.Length;i++) tufts[i]=new(R(0,Tile),R(0,Tile));
        for(int i=0;i<Dense;i++)
        {
            float turn=R(0,6.283f),spread=R(0,.05f),lean=R(.2f,1);
            var tuft=tufts[random.Next(tufts.Length)];
            var p=new Vector3(Mathf.Repeat(tuft.x+Mathf.Cos(turn)*spread,Tile),0,Mathf.Repeat(tuft.y+Mathf.Sin(turn)*spread,Tile));
            turn+=R(-.9f,.9f);
            var blade=new Corner
            {
                root=p,x=Mathf.FloatToHalf(Mathf.Cos(turn)*lean),z=Mathf.FloatToHalf(Mathf.Sin(turn)*lean),
                height=Mathf.FloatToHalf(R(.05f,.125f)*(i%29==0?1.6f:1)),chance=Mathf.FloatToHalf((i+.5f)/Dense)
            };
            // Two corners at the root, two halfway and the tip.
            for(int j=0;j<5;j++)
            {
                blade.side=(sbyte)(j==4?0:j%2==0?-127:127);
                blade.along=(sbyte)(j<2?0:j<4?70:127);
                points[i*5+j]=blade;
            }
        }
        // Bent blades close by, plain triangles further out.
        Mesh Make(int count,int[] shape)
        {
            var indices=new ushort[count*shape.Length];
            for(int i=0,k=0;i<count;i++)
                foreach(int j in shape) indices[k++]=(ushort)(i*5+j);
            var mesh=new Mesh{name="Lawn blades"};
            mesh.SetVertexBufferParams(count*5,format);
            mesh.SetVertexBufferData(points,0,0,count*5);
            mesh.SetIndices(indices,MeshTopology.Triangles,0,false);
            mesh.bounds=new Bounds(new(Tile/2,.3f,Tile/2),new(Tile+.4f,.8f,Tile+.4f));
            mesh.UploadMeshData(true);
            return mesh;
        }
        return (Make(Dense,new[]{0,2,1,1,2,3,2,4,3}),Make(Sparse,new[]{0,4,1}));
    }

    // Call when the village changes between the full and the short map.
    internal void Reset()
    {
        System.Array.Clear(cells,0,cells.Length);
        work=null;
        settled=false;
        Survey();
    }

    static int At(float v)=>Mathf.FloorToInt(v/Cell);
    static int Wrap(int v)=>(v%Across+Across)%Across;

    // Turf that lies above the lawn: blades start on top of it. Three corners each, in the squares of `cover`.
    readonly Dictionary<(int,int),List<Vector3>> turf=new();
    readonly byte[] lift=new byte[Side*Side];
    // One step in the mask is this much higher. Zero is bare, so grass on the lawn itself is one.
    const float Rise=.002f;
    // The turf of the dike, and the object that shows whether it is there.
    internal static readonly List<Vector3> Dike=new();
    internal static GameObject DikeRoot;
    bool withDike;
    static bool HasDike=>DikeRoot && DikeRoot.activeInHierarchy;

    // Triangles of low mud, where the wheels of the tractor tore up the grass.
    internal static readonly List<Vector3> Trampled=new();

    // Everything that lies flat on the lawn, sorted by cell.
    void Survey()
    {
        cover.Clear();
        turf.Clear();
        withDike=HasDike;
        void Raise(Vector3 a,Vector3 b,Vector3 c)
        {
            int x1=At(Mathf.Max(a.x,Mathf.Max(b.x,c.x))),z1=At(Mathf.Max(a.z,Mathf.Max(b.z,c.z)));
            for(int x=At(Mathf.Min(a.x,Mathf.Min(b.x,c.x)));x<=x1;x++)
            for(int z=At(Mathf.Min(a.z,Mathf.Min(b.z,c.z)));z<=z1;z++)
            {
                if(!turf.TryGetValue((x,z),out var list)) turf[(x,z)]=list=new();
                var corner=new Vector3(x*Cell,0,z*Cell);
                list.Add(a-corner);list.Add(b-corner);list.Add(c-corner);
            }
        }
        void Lie(Vector3 a,Vector3 b,Vector3 c)
        {
            int x1=At(Mathf.Max(a.x,Mathf.Max(b.x,c.x))),z1=At(Mathf.Max(a.z,Mathf.Max(b.z,c.z)));
            for(int x=At(Mathf.Min(a.x,Mathf.Min(b.x,c.x)));x<=x1;x++)
            for(int z=At(Mathf.Min(a.z,Mathf.Min(b.z,c.z)));z<=z1;z++)
            {
                if(!cover.TryGetValue((x,z),out var list)) cover[(x,z)]=list=new();
                list.Add(new(a.x-x*Cell,a.z-z*Cell));
                list.Add(new(b.x-x*Cell,b.z-z*Cell));
                list.Add(new(c.x-x*Cell,c.z-z*Cell));
            }
        }
        foreach(var layer in layers)
        {
            var mesh=layer.sharedMesh;
            if(!mesh || !mesh.isReadable || layer.name.StartsWith("Oploo")) continue;
            var v=mesh.vertices;
            var t=mesh.triangles;
            for(int i=0;i<t.Length;i+=3)
            {
                Vector3 a=v[t[i]],b=v[t[i+1]],c=v[t[i+2]];
                float y=(a.y+b.y+c.y)/3;
                if(y<.024f || y>.6f) continue;
                var n=Vector3.Cross(b-a,c-a);
                if(n.y<=.8f*n.magnitude) continue;
                // The lawn of the garden is a slab of turf a little above the ground.
                if(layer.name=="Grass" && y<.13f) Raise(a,b,c);
                else Lie(a,b,c);
            }
        }
        for(int i=0;i+2<Trampled.Count;i+=3) Lie(Trampled[i],Trampled[i+1],Trampled[i+2]);
        if(withDike) for(int i=0;i+2<Dike.Count;i+=3) Raise(Dike[i],Dike[i+1],Dike[i+2]);
    }

    // Whether the ground is bare lawn here, for the sound of a step.
    internal static bool Grows(Vector3 p)
    {
        if(current==null || p.y>.35f) return false;
        int x=At(p.x),z=At(p.z);
        if(!current.cover.TryGetValue((x,z),out var flat)) return true;
        var spot=new Vector2(p.x-x*Cell,p.z-z*Cell);
        static float Side(Vector2 u,Vector2 v,Vector2 p)=>(v.x-u.x)*(p.y-u.y)-(v.y-u.y)*(p.x-u.x);
        for(int i=0;i<flat.Count;i+=3)
        {
            float a=Side(flat[i],flat[i+1],spot),b=Side(flat[i+1],flat[i+2],spot),c=Side(flat[i+2],flat[i],spot);
            if(a>=0 && b>=0 && c>=0 || a<=0 && b<=0 && c<=0) return false;
        }
        return true;
    }

    // Metres between a point and a square on the ground.
    static float Gap(Vector3 eye,float x,float z,float size)
    {
        float dx=Mathf.Max(Mathf.Max(x-eye.x,eye.x-x-size),0),dz=Mathf.Max(Mathf.Max(z-eye.z,eye.z-z-size),0);
        return Mathf.Sqrt(dx*dx+dz*dz);
    }

    internal void Tick(Vector3 eye,bool all=false)
    {
        if(withDike!=HasDike) Reset();
        if(settled && !all && drawnReach==Reach && (Reach==0 || (eye-lastEye).sqrMagnitude<.04f)) return;
        lastEye=eye;
        if(drawnReach!=Reach)
        {
            drawnReach=Reach;
            material.SetVector("_Reach",new(Reach,Close,(float)Sparse/Dense,Cell*Across));
        }
        settled=Reach==0 || Explore(eye,all);
        // Lay the squares out around the player. They always lie on the same grid.
        int used=0,reach=Mathf.CeilToInt(Reach/Tile),cx=Mathf.FloorToInt(eye.x/Tile),cz=Mathf.FloorToInt(eye.z/Tile);
        for(int x=cx-reach;x<=cx+reach;x++)
        for(int z=cz-reach;z<=cz+reach;z++)
        {
            float gap=Gap(eye,x*Tile,z*Tile,Tile);
            if(gap>=Reach || !Green(x,z)) continue;
            if(used==tiles.Count) tiles.Add(NewTile());
            var (filter,painter)=tiles[used++];
            var mesh=gap<Close?near:far;
            if(filter.sharedMesh!=mesh) filter.sharedMesh=mesh;
            var at=new Vector3(x*Tile,Ground,z*Tile);
            if(filter.transform.position!=at) filter.transform.position=at;
            if(!painter.enabled) painter.enabled=true;
        }
        for(;used<tiles.Count;used++) if(tiles[used].painter.enabled) tiles[used].painter.enabled=false;
    }

    bool Green(int x,int z)
    {
        int cx=At(x*Tile+.1f),cz=At(z*Tile+.1f);
        return cells[Wrap(cx)*Across+Wrap(cz)]==(cx,cz) && green[(x%Plots+Plots)%Plots*Plots+(z%Plots+Plots)%Plots];
    }

    (MeshFilter,MeshRenderer) NewTile()
    {
        var tile=new GameObject("Lawn square");
        tile.transform.SetParent(root,false);
        var filter=tile.AddComponent<MeshFilter>();
        var painter=tile.AddComponent<MeshRenderer>();
        painter.sharedMaterial=material;
        painter.shadowCastingMode=ShadowCastingMode.Off;
        painter.lightProbeUsage=LightProbeUsage.Off;
        painter.reflectionProbeUsage=ReflectionProbeUsage.Off;
        return (filter,painter);
    }

    // Looks where grass can grow in the nearest unknown cells, a few rows per frame.
    bool Explore(Vector3 eye,bool all)
    {
        long end=System.Diagnostics.Stopwatch.GetTimestamp()+System.Diagnostics.Stopwatch.Frequency/5000;
        bool changed=false;
        while(work!=null || Next(eye))
        {
            if(Look(work.Value.x,work.Value.z))
            {
                work=null;
                changed=true;
                if(!all) break;
            }
            if(!all && System.Diagnostics.Stopwatch.GetTimestamp()>=end) break;
        }
        if(changed)
        {
            mask.SetPixelData(ground,0);
            mask.Apply(false);
        }
        return work==null && (!changed || all);
    }

    // Picks the nearest unknown cell.
    bool Next(Vector3 eye)
    {
        int cx=At(eye.x),cz=At(eye.z),rings=Mathf.CeilToInt(Reach/Cell);
        for(int ring=0;ring<=rings;ring++)
        for(int x=cx-ring;x<=cx+ring;x++)
        for(int z=cz-ring;z<=cz+ring;z++)
        {
            if(Mathf.Max(Mathf.Abs(x-cx),Mathf.Abs(z-cz))!=ring || Gap(eye,x*Cell,z*Cell,Cell)>=Reach) continue;
            if(cells[Wrap(x)*Across+Wrap(z)]==(x,z)) continue;
            work=(x,z);
            row=-1;
            return true;
        }
        return false;
    }

    // Does the next bit of work on a cell. True once the cell is known.
    bool Look(int x,int z)
    {
        if(row<0)
        {
            System.Array.Clear(bare,0,bare.Length);
            if(cover.TryGetValue((x,z),out var flat))
                for(int i=0;i<flat.Count;i+=3) Fill(flat[i],flat[i+1],flat[i+2]);
            System.Array.Clear(lift,0,lift.Length);
            if(turf.TryGetValue((x,z),out var high))
                for(int i=0;i<high.Count;i+=3) Cover(high[i],high[i+1],high[i+2]);
            // The dead wore a path from the gap in the garden hedge to the house.
            if(x*Cell<45.4f && x*Cell+Cell>27.4f && z*Cell<-20 && z*Cell+Cell>-22)
                for(int i=0;i<Side;i++)
                for(int j=0;j<Side;j++)
                {
                    float u=x*Cell+(i+.5f)*Step,v=z*Cell+(j+.5f)*Step;
                    float edge=.34f+.3f*(Mathf.PerlinNoise(u*.9f,v*2+5)-.5f)+.22f*(Mathf.PerlinNoise(u*4.1f+9,v*4.3f)-.5f);
                    if(u>27.4f && u<45.4f && Mathf.Abs(v+21)<edge) bare[i*Side+j]=true;
                }
            lawn=System.Array.IndexOf(bare,false)>=0;
            row=0;
            return false;
        }
        // Buildings, walls and furniture, on a coarser grid seen from above.
        if(lawn && row<17)
        {
            for(int j=0;j<17;j++) blocked[row*17+j]=Occupied(new Vector3(x*Cell+row*.5f,0,z*Cell+j*.5f));
            row++;
            return false;
        }
        cells[Wrap(x)*Across+Wrap(z)]=(x,z);
        int left=Wrap(x)*Side,low=Wrap(z)*Side;
        const int plot=(int)(Tile/Step);
        for(int i=0;i<Side;i+=plot)
        for(int j=0;j<Side;j+=plot) green[(left+i)/plot*Plots+(low+j)/plot]=false;
        for(int i=0;i<Side;i++)
        for(int j=0;j<Side;j++)
        {
            bool grows=!bare[i*Side+j] && !blocked[(i+2)/4*17+(j+2)/4];
            ground[(low+j)*Texels+left+i]=(byte)(grows?1+lift[i*Side+j]:0);
            if(grows) green[(left+i)/plot*Plots+(low+j)/plot]=true;
        }
        return true;
    }

    static bool Occupied(Vector3 p)
    {
        // Ground colliders lie below this height. The bus drives on, so it leaves no bare patch.
        const float low=.13f;
        float from=40;
        for(int i=0;i<4;i++)
        {
            if(!Physics.Raycast(new Vector3(p.x,from,p.z),Vector3.down,out var hit,from-low,~(1<<4),QueryTriggerInteraction.Ignore)) return false;
            if(!hit.rigidbody && hit.collider is not CharacterController) return true;
            from=hit.point.y-.02f;
            if(from<=low) return false;
        }
        return false;
    }

    // The height of a piece of turf in every square below it. High turf hides the paving underneath.
    void Cover(Vector3 a,Vector3 b,Vector3 c)
    {
        float turn=(b.x-a.x)*(c.z-a.z)-(b.z-a.z)*(c.x-a.x);
        if(Mathf.Abs(turn)<1e-5f) return;
        const float edge=-.02f;
        int x0=Mathf.Max(0,(int)(Mathf.Min(a.x,Mathf.Min(b.x,c.x))/Step)),x1=Mathf.Min(Side-1,(int)(Mathf.Max(a.x,Mathf.Max(b.x,c.x))/Step));
        int z0=Mathf.Max(0,(int)(Mathf.Min(a.z,Mathf.Min(b.z,c.z))/Step)),z1=Mathf.Min(Side-1,(int)(Mathf.Max(a.z,Mathf.Max(b.z,c.z))/Step));
        for(int x=x0;x<=x1;x++)
        for(int z=z0;z<=z1;z++)
        {
            float px=(x+.5f)*Step,pz=(z+.5f)*Step;
            float v=((px-a.x)*(c.z-a.z)-(pz-a.z)*(c.x-a.x))/turn,w=((b.x-a.x)*(pz-a.z)-(b.z-a.z)*(px-a.x))/turn;
            if(v<edge || w<edge || v+w>1-edge) continue;
            float high=a.y+v*(b.y-a.y)+w*(c.y-a.y)-Ground;
            if(high<=0) continue;
            int i=x*Side+z;
            if(high>.12f) bare[i]=false;
            lift[i]=(byte)Mathf.Max(lift[i],Mathf.Min(254,Mathf.RoundToInt(high/Rise)));
        }
    }

    // Marks every square of the grid whose middle lies in the triangle or just beside it.
    void Fill(Vector2 a,Vector2 b,Vector2 c)
    {
        const float rim=.06f;
        int x0=Mathf.Max(0,(int)((Mathf.Min(a.x,Mathf.Min(b.x,c.x))-rim)/Step)),x1=Mathf.Min(Side-1,(int)((Mathf.Max(a.x,Mathf.Max(b.x,c.x))+rim)/Step));
        int z0=Mathf.Max(0,(int)((Mathf.Min(a.y,Mathf.Min(b.y,c.y))-rim)/Step)),z1=Mathf.Min(Side-1,(int)((Mathf.Max(a.y,Mathf.Max(b.y,c.y))+rim)/Step));
        static float Edge(Vector2 u,Vector2 v,Vector2 p)=>((v.x-u.x)*(p.y-u.y)-(v.y-u.y)*(p.x-u.x))/Mathf.Max(1e-4f,(v-u).magnitude);
        float turn=Edge(a,b,c)<0?-1:1;
        for(int x=x0;x<=x1;x++)
        for(int z=z0;z<=z1;z++)
        {
            if(bare[x*Side+z]) continue;
            var p=new Vector2((x+.5f)*Step,(z+.5f)*Step);
            bare[x*Side+z]=Edge(a,b,p)*turn>-rim && Edge(b,c,p)*turn>-rim && Edge(c,a,p)*turn>-rim;
        }
    }
}
