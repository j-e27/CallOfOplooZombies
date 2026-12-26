using System.Collections.Generic;
using UnityEngine;

// Wounds where something came off, loose limbs, and scraps of flesh.
internal static class Gore
{
    static Material flesh;
    static Mesh stump,scrap;

    internal static Material Flesh
    {
        get
        {
            if(flesh) return flesh;
            // Raw meat, fat along the rim (top row of the picture) and bone (the last columns).
            const int N=64;
            var texture=new Texture2D(N,N,TextureFormat.RGBA32,true){name="Flesh",wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color[N*N];
            for(int y=0;y<N;y++)
            for(int x=0;x<N;x++)
            {
                float grain=Mathf.PerlinNoise(x*.21f+3,y*.21f+7)*.6f+Mathf.PerlinNoise(x*.55f+31,y*.5f+11)*.4f;
                var meat=Color.Lerp(new Color(.075f,.006f,.006f),new Color(.36f,.035f,.028f),grain);
                meat=Color.Lerp(meat,new Color(.42f,.20f,.12f),Mathf.Clamp01((y/(float)N-.84f)*5)*grain*.8f);
                var bone=Color.Lerp(new Color(.42f,.24f,.17f),new Color(.62f,.52f,.40f),grain);
                pixels[y*N+x]=x>=56?bone:meat;
            }
            texture.SetPixels(pixels);
            texture.Apply(true,true);
            flesh=new Material(Resources.Load<Material>("Enamel")){name="Flesh",color=Color.white};
            flesh.SetTexture("_BaseMap",texture);
            flesh.SetTextureScale("_BaseMap",Vector2.one);
            flesh.SetFloat("_Smoothness",.72f);
            flesh.SetFloat("_Metallic",0);
            return flesh;
        }
    }

    // A ragged end with a splinter of bone, pointing down from the joint. One metre is one radius.
    static Mesh StumpMesh
    {
        get
        {
            if(stump) return stump;
            var at=new List<Vector3>();var uv=new List<Vector2>();var index=new List<int>();
            const int Round=14;
            void Rings(int seed,int from,(float r,float y)[] rings,float rough,float left,float width)
            {
                for(int k=0;k<rings.Length;k++)
                for(int i=0;i<=Round;i++)
                {
                    float a=i%Round/(float)Round*Mathf.PI*2;
                    float n=Mathf.PerlinNoise(seed+Mathf.Cos(a)*1.7f+k*.9f,seed+Mathf.Sin(a)*1.7f)-.5f;
                    float r=rings[k].r*(1+rough*n);
                    at.Add(new(Mathf.Cos(a)*r,rings[k].y+rough*n*.5f*Mathf.Min(1,rings[k].r*1.6f),Mathf.Sin(a)*r));
                    uv.Add(new(left+width*(.5f+.5f*Mathf.Cos(a)*rings[k].r),1-k/(float)(rings.Length-1)));
                }
                for(int k=0;k<rings.Length-1;k++)
                for(int i=0;i<Round;i++)
                {
                    int a=from+k*(Round+1)+i,b=a+Round+1;
                    index.Add(a);index.Add(a+1);index.Add(b);
                    index.Add(a+1);index.Add(b+1);index.Add(b);
                }
            }
            Rings(3,0,new[]{(1.0f,.55f),(1.04f,.1f),(.92f,-.22f),(.66f,-.30f),(.38f,-.16f),(0f,-.2f)},.45f,.02f,.8f);
            Rings(9,at.Count,new[]{(.26f,0f),(.24f,-.42f),(.16f,-.58f),(0f,-.50f)},.7f,.90f,.08f);
            stump=Finish(at,uv,index,"Stump");
            return stump;
        }
    }
    internal static Mesh ScrapMesh
    {
        get
        {
            if(scrap) return scrap;
            var at=new List<Vector3>();var uv=new List<Vector2>();var index=new List<int>();
            const int Round=8,Rows=5;
            for(int k=0;k<=Rows;k++)
            for(int i=0;i<=Round;i++)
            {
                float a=i%Round/(float)Round*Mathf.PI*2,b=k/(float)Rows*Mathf.PI;
                var d=new Vector3(Mathf.Sin(b)*Mathf.Cos(a),Mathf.Cos(b),Mathf.Sin(b)*Mathf.Sin(a));
                float n=Mathf.PerlinNoise(5+d.x*1.6f+d.y,8+d.z*1.6f-d.y*.7f);
                at.Add(Vector3.Scale(d*(.55f+.9f*n),new(1,.6f,.8f)));
                uv.Add(new(.8f*i/Round,k/(float)Rows));
            }
            for(int k=0;k<Rows;k++)
            for(int i=0;i<Round;i++)
            {
                int a=k*(Round+1)+i,b=a+Round+1;
                index.Add(a);index.Add(a+1);index.Add(b);
                index.Add(a+1);index.Add(b+1);index.Add(b);
            }
            scrap=Finish(at,uv,index,"Scrap");
            return scrap;
        }
    }
    static Mesh Finish(List<Vector3> at,List<Vector2> uv,List<int> index,string name)
    {
        var mesh=new Mesh{name=name};
        mesh.SetVertices(at);mesh.SetUVs(0,uv);mesh.SetTriangles(index,0);
        mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
        return mesh;
    }

    // How thick the body is where each part comes off.
    static float Width(int joint)=>(joint>=HollowMesh.Collar+HollowMesh.Side?joint-HollowMesh.Side:joint) switch {
        HollowMesh.Head=>.056f,HollowMesh.Upper=>.062f,HollowMesh.Fore=>.044f,_=>.060f};
    static GameObject Part(Transform parent,string name,Mesh mesh,Material material)
    {
        var part=new GameObject(name);
        part.transform.SetParent(parent,false);
        part.AddComponent<MeshFilter>().sharedMesh=mesh;
        part.AddComponent<MeshRenderer>().sharedMaterial=material;
        return part;
    }
    // On the body. `joint` is what has gone; the wound hangs from the joint before it.
    internal static GameObject Stump(Transform parent,int joint)
    {
        var wound=Part(parent,"Wound",StumpMesh,Flesh);
        wound.transform.localScale=Vector3.one*Width(joint);
        // The neck ends upwards, and an arm that is gone at the shoulder leaves a wound on the side.
        bool right=joint>=HollowMesh.Collar+HollowMesh.Side;
        int kind=right?joint-HollowMesh.Side:joint;
        wound.transform.localRotation=kind==HollowMesh.Head?Quaternion.Euler(180,0,0):
            kind==HollowMesh.Upper?Quaternion.Euler(0,0,right?62:-62):Quaternion.identity;
        return wound;
    }

    // Something that came off. Limbs are a stick of two points, scraps a single one.
    internal sealed class Bit
    {
        readonly Transform body,cap;
        readonly MeshFilter shape;
        readonly MeshRenderer skin;
        readonly Ragdoll stick=new(2),dot=new(1);
        Ragdoll rag;
        Vector3 spin;
        float bleed,sinking;
        internal bool Free {get;private set;}=true;
        internal float Age=>rag==null?0:rag.Age;
        internal bool Limb=>rag==stick;
        internal float Left;
        internal Vector3 Position=>body.position;

        internal Bit(Transform parent)
        {
            body=Part(parent,"Loose part",null,null).transform;
            shape=body.GetComponent<MeshFilter>();
            skin=body.GetComponent<MeshRenderer>();
            cap=Part(body,"Wound",StumpMesh,Flesh).transform;
            cap.localRotation=Quaternion.Euler(180,0,0);
            body.gameObject.SetActive(false);
        }
        internal void Tear(HollowMesh look,int joint,Transform from,float scale,Vector3 velocity,Vector3 turn,float ground)
        {
            int side=joint>=HollowMesh.Collar+HollowMesh.Side?HollowMesh.Side:0;
            int end=joint-side==HollowMesh.Calf?HollowMesh.Foot:HollowMesh.Hand;
            float length=look.local[end].magnitude;
            if(joint-side==HollowMesh.Upper) length+=look.local[HollowMesh.Fore].magnitude;
            shape.sharedMesh=look.Loose(joint);
            skin.sharedMaterial=look.materials[0];
            cap.gameObject.SetActive(true);
            cap.localScale=Vector3.one*Width(joint);
            body.localScale=Vector3.one*scale;
            body.SetPositionAndRotation(from.position,from.rotation);
            rag=stick;
            rag.Clear();
            rag.p[0]=from.position;
            rag.p[1]=from.position+from.rotation*Vector3.down*(length*scale);
            rag.radius[0]=rag.radius[1]=.045f*scale;
            rag.Tie(0,1,length*scale,length*scale);
            rag.Begin(velocity,ground);
            // It turns end over end.
            rag.Push(1,Vector3.Cross(turn,rag.p[1]-rag.p[0]));
            Begin(20);
        }
        internal void Chip(Vector3 at,float size,Vector3 velocity,Vector3 turn,float ground)
        {
            shape.sharedMesh=ScrapMesh;
            skin.sharedMaterial=Flesh;
            cap.gameObject.SetActive(false);
            body.localScale=Vector3.one*size;
            body.SetPositionAndRotation(at,Random.rotationUniform);
            spin=turn;
            rag=dot;
            rag.Clear();
            rag.p[0]=at;
            rag.radius[0]=size*.4f;
            rag.Begin(velocity,ground);
            Begin(6);
        }
        void Begin(float left)
        {
            Free=false;
            Left=left;
            bleed=sinking=0;
            skin.enabled=true;
            body.gameObject.SetActive(true);
        }
        internal void Hide()
        {
            Free=true;
            body.gameObject.SetActive(false);
        }
        // Returns whether a drop falls from it now.
        internal bool Move(float dt)
        {
            Left-=dt;
            if(Left<0)
            {
                sinking+=dt;
                body.position+=Vector3.down*(dt*.25f);
                if(sinking>.6f) Hide();
                return false;
            }
            if(rag.Asleep) return false;
            rag.Advance(dt);
            if(rag==stick)
            {
                var way=rag.At(1)-rag.At(0);
                body.rotation=(Quaternion.FromToRotation(body.rotation*Vector3.down,way)*body.rotation).normalized;
            }
            else
            {
                float speed=rag.Speed(0).magnitude;
                body.rotation=Quaternion.AngleAxis(spin.magnitude*Mathf.Min(1,speed*.4f)*dt,spin)*body.rotation;
            }
            body.position=rag.At(0);
            bleed+=dt*Mathf.Min(1,rag.Speed(0).sqrMagnitude*.2f);
            if(bleed<(rag==stick?.045f:.09f)) return false;
            bleed=0;
            return true;
        }
        internal Vector3 Speed=>rag.Speed(0);
        internal bool Landed
        {
            get{if(rag.Thud<1.4f) return false;rag.Thud=0;return true;}
        }
    }
}
