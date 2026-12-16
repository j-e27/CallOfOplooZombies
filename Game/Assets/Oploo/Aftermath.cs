using UnityEngine;
using System.Collections.Generic;

// Static dressing has no colliders. The original surveyed geometry still owns navigation.
internal sealed class Aftermath
{
    readonly GameObject root=new("Aftermath");
    readonly Light[] pools=new Light[3];
    readonly Mesh ash;
    const int Count=440;
    readonly Vector3[] seeds=new Vector3[Count],corners=new Vector3[Count*4];

    readonly Rainfall weather;
    public Aftermath(Material source,Camera camera)
    {
        weather=new Rainfall(root.transform,camera);
        var random=new System.Random(35);
        float R(float min,float max)=>Mathf.Lerp(min,max,(float)random.NextDouble());
        var vertices=new List<Vector3>();
        var uv=new List<Vector2>();
        var triangles=new List<int>();
        void Block(Vector3 p,Vector3 size,Quaternion rotation,int tile)
        {
            void Face(Vector3 normal,Vector3 right,Vector3 up)
            {
                int first=vertices.Count;
                for(int i=0;i<4;i++)
                {
                    float x=i%2,y=i/2;
                    vertices.Add(p+rotation*Vector3.Scale(size,normal*.5f+right*(x-.5f)+up*(y-.5f)));
                    uv.Add(new Vector2(tile%4+.05f+.9f*x,tile/4+.05f+.9f*y)*.25f);
                }
                triangles.AddRange(new[]{first,first+1,first+2,first+2,first+1,first+3});
            }
            for(int s=-1;s<=1;s+=2)
            {
                Face(Vector3.forward*s,Vector3.right*s,Vector3.up);
                Face(Vector3.right*s,Vector3.back*s,Vector3.up);
                Face(Vector3.up*s,Vector3.right*s,Vector3.back);
            }
        }
        foreach(float x in new[]{11.45f,14.3f,17.1f,21.6f,24.7f})
        {
            float z=x<19?-27.42f:-22.23f;
            for(int j=0;j<3;j++)
            {
                var angle=Quaternion.Euler(0,0,R(-17,17));
                var p=new Vector3(x,1.05f+j*.52f,z+.27f+j*.045f);
                Block(p,new(2.42f,R(.13f,.23f),.044f),angle,j);
                for(int s=-1;s<=1;s+=2)
                    Block(p+angle*new Vector3(s*1.065f,0,.026f),new(.025f,.025f,.01f),angle,4);
            }
        }
        for(int i=0;i<490;i++)
        {
            bool indoor=i<120;
            float x=indoor?R(9.6f,18.9f):R(-4,7);
            float z=indoor?R(-20.6f,-15.4f):R(-42,30);
            float a=R(.02f,.135f);
            Block(new(x,indoor?.078f:.047f,z),new(a,R(.008f,.041f),a*.68f),
                Quaternion.Euler(R(-18,18),R(0,360),R(-18,18)),random.Next(8));
        }
        for(int i=0;i<28;i++)
        {
            float x=R(10,18);
            Block(new(x,.089f,-18.5f+R(-2.2f,2.2f)),new(.154f,.003f,.214f),Quaternion.Euler(0,R(-170,170),0),8+i%2);
        }
        // Split timber edging around the entrance.
        for(int s=-1;s<=1;s+=2)
        {
            float z=-18.77f+s*.75f;
            Block(new(9.46f,1.27f,z),new(.09f,2.53f,.126f),Quaternion.identity,1);
            for(int i=0;i<3;i++)
                Block(new(9.536f,1.1f+.24f*i,z+s*R(.12f,.33f)),new(.047f,.105f,.58f),Quaternion.Euler(R(-32,32),0,0),i);
        }
        // The patio cable is fixed to the kitchen and the old tree.
        for(int i=1;i<=16;i++)
        {
            var a=Rainfall.Cable(i-1);
            var b=Rainfall.Cable(i);
            Block((a+b)*.5f,new((b-a).magnitude,.018f,.018f),Quaternion.FromToRotation(Vector3.right,b-a),4);
            if(i==16) break;
            Block(b-Vector3.up*.039f,new(.05f,.08f,.05f),Quaternion.identity,4);
            Block(b-Vector3.up*.098f,new(.062f,.072f,.062f),Quaternion.identity,10);
        }
        for(int i=0;i<48;i++)
        {
            float z=R(-37,18);
            var c=new Vector3(R(-1,4),.051f,z);
            var rot=Quaternion.Euler(0,R(0,360),0);
            Block(c,new(.29f,.003f,.38f),rot,8);
            Block(c+rot*new Vector3(0,.003f,.12f),new(.25f,.002f,.044f),rot,4);
            for(int j=0;j<4;j++)
                Block(c+rot*new Vector3(-.06f,.003f,.051f-j*.038f),new(.108f,.002f,.013f),rot,7);
        }
        var mesh=new Mesh{name="Broken boards and street debris"};
        mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();
        root.AddComponent<MeshFilter>().sharedMesh=mesh;
        root.AddComponent<MeshRenderer>().sharedMaterial=WeatheredMesh.Finish(source,
            new[]{"685040","48382C","856348","624536","372F2B","4D4338","766349","7B7162","AE9F80","8A7B61","FFE5A1"},.16f);
        Vector3[] positions={new(10.2f,1.32f,-17.35f),new(6,.9f,-20),new(30,1.36f,-20)};
        for(int i=0;i<pools.Length;i++)
        {
            var l=pools[i]=new GameObject("Firelight").AddComponent<Light>();
            l.transform.SetParent(root.transform,false);
            l.transform.position=positions[i];
            l.range=i==0?4.7f:8;
            l.color=new Color(1,.38f,.12f);
            l.shadows=LightShadows.None;
        }
        var flecks=new GameObject("Cinders");
        flecks.transform.SetParent(root.transform,false);
        ash=flecks.AddComponent<MeshFilter>().mesh;
        ash.MarkDynamic();
        var material=new Material(source){color=new Color(7,2,.52f)};
        var renderer=flecks.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=material;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        var indices=new int[Count*6];
        for(int i=0;i<Count;i++)
        {
            seeds[i]=new Vector3(R(-1,1),R(0,1),R(-1,1));
            int k=i*4,t=i*6;
            indices[t]=k;indices[t+1]=k+2;indices[t+2]=k+1;
            indices[t+3]=k+1;indices[t+4]=k+2;indices[t+5]=k+3;
        }
        ash.vertices=corners;
        ash.triangles=indices;
        ash.normals=System.Array.ConvertAll(corners,_=>Vector3.up);
    }

    public float Dusk {get;set;}=1;
    public void Show(bool visible)=>root.SetActive(visible);

    public void Animate(Transform view,float time)
    {
        if(!root.activeSelf) return;
        weather.Animate(time,Dusk);
        for(int i=0;i<pools.Length;i++)
            pools[i].intensity=Dusk*(i==0?1.7f:5)*(.76f+.12f*Mathf.Sin(7*time+i)+.09f*Mathf.Sin(18*time+i));
        var right=view.right;
        var up=view.up;
        for(int i=0;i<Count;i++)
        {
            var seed=seeds[i];
            float phase=Mathf.Repeat(seed.y+time*(.055f+.026f*seed.x),1);
            float size=Dusk*(.006f+.004f*seed.z)*Mathf.Sin(phase*Mathf.PI);
            var centre=view.position;
            float region=i<120?4:12;
            centre.x+=Mathf.Repeat(seed.x*region-centre.x+time*.32f+region,2*region)-region;
            centre.z+=Mathf.Repeat(seed.z*region-centre.z+region,2*region)-region;
            centre.y=phase*5;
            centre.x+=Mathf.Sin(time+seed.z*23)*.3f;
            if((centre-view.position).sqrMagnitude<1) size=0;
            var a=right*size;
            var b=up*size*1.45f;
            int k=4*i;
            corners[k]=centre-a-b;corners[k+1]=centre+a-b;
            corners[k+2]=centre-a+b;corners[k+3]=centre+a+b;
        }
        ash.vertices=corners;
        ash.bounds=new Bounds(view.position,new Vector3(30,40,30));
    }
}
