using UnityEngine;
using System.Collections.Generic;

public sealed partial class WatchView
{
    readonly List<Light> signals=new();
    void Cordons(Material concrete,Material metal,Material amber,Material sack,Material water)
    {
        var anchor=Group(root,"Oploo • evacuation perimeter",Vector3.zero);
        var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
        var mesh=cube.GetComponent<MeshFilter>().sharedMesh;
        cube.SetActive(false);
        Object.Destroy(cube);
        var batches=new Dictionary<Material,List<CombineInstance>>();
        void Part(Material mat,Vector3 centre,Vector3 size,Quaternion rotation)
        {
            if(!batches.TryGetValue(mat,out var parts)) batches[mat]=parts=new();
            parts.Add(new CombineInstance{mesh=mesh,transform=Matrix4x4.TRS(centre,rotation,size)});
        }
        void Fence(float x,float z,float endX,float endZ,bool flood=false)
        {
            Vector3 a=new(x,0,z),v=new Vector3(endX,0,endZ)-a;
            var q=Quaternion.LookRotation(Vector3.Cross(v,Vector3.up));
            int count=Mathf.CeilToInt(v.magnitude/3.6f);
            float w=v.magnitude/count;
            var wall=Group(anchor,"Cordon",a+v*.5f);
            wall.rotation=q;
            wall.gameObject.layer=3;
            var block=wall.gameObject.AddComponent<BoxCollider>();
            block.size=new(v.magnitude+.06f,4,.46f);
            block.center=Vector3.up*2;
            for(int i=0;i<count;i++)
            {
                var p=a+v*((i+.5f)/count);
                void Piece(Material m,float dx,float h,float width,float height,float depth,float tilt=0)
                    =>Part(m,p+q*new Vector3(dx,h,0),new(width,height,depth),q*Quaternion.Euler(0,0,tilt));
                if(flood)
                {
                    for(int j=0;j<4;j++)
                    for(int k=0;k<4;k++)
                        Piece((j+k)%3==0?concrete:sack,(j-1.5f)*w/4+(k%2)*.12f,.135f+.21f*k,w*.246f,.205f,.52f-.046f*k,2*Mathf.Sin(j+i));
                }
                else
                {
                    Piece(concrete,0,.24f,w-.035f,.43f,.51f);
                    Piece(concrete,0,.66f,w-.045f,.51f,.28f);
                    Piece(metal,-w*.5f,1.3f,.09f,2.6f,.09f);
                    Piece(metal,0,2.46f,w,.055f,.065f);
                    for(int j=1;j<=6;j++) Piece(metal,0,.91f+j*.225f,w,.018f,.018f);
                    for(int j=1;j<14;j++) Piece(metal,(j/14f-.5f)*w,1.69f,.018f,1.55f,.018f);
                    for(int j=-1;j<=1;j++) Piece(amber,j*.35f,.64f,.135f,.39f,.294f,-29);
                }
                if(i%4!=0) continue;
                float high=flood?1.32f:2.68f;
                Piece(metal,0,high*.5f,.126f,high,.126f);
                Piece(amber,0,high,.19f,.22f,.19f);
                var beacon=Group(anchor,"Warning",p+Vector3.up*high).gameObject.AddComponent<Light>();
                beacon.range=5;
                beacon.color=new Color(1,.17f,.028f);
                beacon.shadows=LightShadows.None;
                signals.Add(beacon);
            }
        }
        Fence(-3,-37.4f,-3,26);
        Fence(42,-37.4f,42,-12.6f);
        foreach(float z in new[]{-37.4f,-12.6f})
        {
            Fence(-3,z,-1,z);
            Fence(3,z,42,z);
        }
        Fence(7,-12.6f,7,14);Fence(7,14,10,14);Fence(10,14,10,26);
        Fence(-3,26,2,26);Fence(2,26,2,63);Fence(2,63,77,63);
        Fence(77,63,77,26);Fence(77,26,10,26);
        Fence(-10,-37.4f,-3,-37.4f,true);Fence(-10,-37.4f,-10,-48,true);
        Fence(-10,-48,-54,-48,true);Fence(-54,-48,-54,-73,true);
        Fence(-54,-73,4,-73,true);Fence(4,-73,4,-37.4f,true);
        water.shader=Resources.Load<Shader>("OplooFlood");
        water.SetTexture("_Clouds",RenderSettings.skybox.GetTexture("_Clouds"));
        Part(water,new(-25,.23f,-93),new(60,.12f,40),Quaternion.identity);
        Part(water,new(-64,.23f,-73),new(20,.12f,73),Quaternion.identity);
        Part(water,new(-32,.23f,-43),new(44,.12f,10),Quaternion.identity);
        Part(water,new(28,.23f,-76),new(46,.12f,45),Quaternion.identity);
        foreach(var pair in batches)
        {
            var t=Group(anchor,pair.Key.name,Vector3.zero);
            var result=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            result.CombineMeshes(pair.Value.ToArray());
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=result;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=pair.Key;
        }
    }
}
