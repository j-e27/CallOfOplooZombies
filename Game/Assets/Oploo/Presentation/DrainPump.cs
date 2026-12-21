using System.Collections.Generic;
using UnityEngine;

public sealed partial class WatchView
{
    Material pumpSignal;

    void BuildPump(Material steel,Material brass,Material ink,Material metal)
    {
        var cabinet=Group(district,"Drain control",NightWatch.Pump);
        cabinet.gameObject.AddComponent<BoxCollider>().size=new(.65f,2,.7f);
        pumpWheel=Group(cabinet,"Valve",new(0,-.08f,0));
        var enamel=Finish(new(.21f,.4f,.37f),"Graphite");
        var oxide=Finish(new(.68f,.18f,.08f),"Graphite");
        var face=Finish(new(.91f,.86f,.69f),"Graphite",.1f);
        pumpSignal=Finish(new(1,.51f,.11f),"Graphite");
        var box=Shape(cabinet,"Box template",Vector3.zero,Vector3.one,steel);
        var drum=Shape(cabinet,"Pipe template",Vector3.zero,Vector3.one,steel,PrimitiveType.Cylinder);
        var cube=box.GetComponent<MeshFilter>().sharedMesh;
        var pipe=drum.GetComponent<MeshFilter>().sharedMesh;
        var batches=new Dictionary<(Transform,Material),List<CombineInstance>>();
        Transform root=cabinet;
        void Part(Material mat,Vector3 p,Vector3 size,float roll=0,bool cylinder=false,float pitch=0)
        {
            if(!batches.TryGetValue((root,mat),out var list)) batches[(root,mat)]=list=new();
            if(cylinder) size.y*=.5f;
            list.Add(new CombineInstance{mesh=cylinder?pipe:cube,
                transform=Matrix4x4.TRS(p,Quaternion.Euler(pitch,0,roll),size)});
        }
        Part(steel,new(0,-.88f,0),new(.76f,.24f,.78f));
        Part(enamel,new(0,.1f,0),new(.57f,1.72f,.59f));
        Part(ink,new(0,.95f,0),new(.65f,.055f,.68f));
        Part(enamel,new(0,.99f,0),new(.69f,.04f,.72f));
        foreach(int s in new[]{-1,1})
        {
            float x=.32f*s;
            Part(steel,new(x,-.29f,0),new(.15f,1.36f,.15f),0,true);
            foreach(float y in new[]{-.72f,-.5f,.14f,.34f})
                Part(brass,new(x,y,0),new(.19f,.048f,.19f),0,true);
            Part(steel,new(x*.9f,.4f,0),new(.15f,.2f,.15f),90,true);
            Part(ink,new(0,.78f,s*.3f),new(.51f,.19f,.024f));
            var sign=Sign(cabinet,new(0,.78f,s*.317f),"DRAIN",.031f,new(1,.84f,.54f));
            sign.transform.localRotation=Quaternion.Euler(0,s==1?180:0,0);
            Part(steel,new(0,.45f,s*.31f),new(.37f,.09f,.37f),0,true,90);
            Part(brass,new(0,.45f,s*.36f),new(.326f,.025f,.326f),0,true,90);
            Part(face,new(0,.45f,s*.375f),new(.29f,.01f,.29f),0,true,90);
            for(int i=-5;i<=5;i++)
            {
                float a=i*24;
                var dir=Quaternion.Euler(0,0,a)*Vector3.up;
                Part(ink,new Vector3(0,.45f,s*.382f)+dir*.115f,new(.008f,.026f,.004f),a);
            }
            Part(oxide,new(.03f*s,.48f,s*.389f),new(.013f,.132f,.009f),-45*s);
            Part(steel,new(0,.45f,s*.397f),new(.035f,.022f,.035f),0,true,90);
            Part(ink,new(0,-.08f,s*.3f),new(.53f,.036f,.53f),0,true,90);
            Part(brass,new(0,-.08f,s*.363f),new(.15f,.14f,.15f),0,true,90);
            Part(ink,new(0,-.47f,s*.301f),new(.44f,.1f,.024f));
            Part(pumpSignal,new(0,-.47f,s*.32f),new(.36f,.05f,.023f));
            for(int i=0;i<4;i++) Part(steel,new(0,-.58f-i*.044f,s*.31f),new(.39f,.025f,.04f),0,false,-22*s);
            root=pumpWheel;
            for(int i=0;i<24;i++)
            {
                float a=i*15;
                Part(oxide,Quaternion.Euler(0,0,a)*Vector3.up*.235f+Vector3.forward*(s*.427f),
                    new(.068f,.034f,.041f),a);
            }
            for(int i=0;i<3;i++) Part(oxide,new(0,0,s*.427f),new(.46f,.029f,.03f),60*i);
            Part(metal,new(0,0,s*.451f),new(.073f,.054f,.073f),0,true,90);
            root=cabinet;
        }
        foreach(var pair in batches)
        {
            var batch=Group(pair.Key.Item1,"Pump assembly",Vector3.zero);
            var mesh=new Mesh{name="Drain pump"};
            mesh.CombineMeshes(pair.Value.ToArray());
            batch.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            batch.gameObject.AddComponent<MeshRenderer>().sharedMaterial=pair.Key.Item2;
        }
        Object.Destroy(box.gameObject);
        Object.Destroy(drum.gameObject);
    }
}
