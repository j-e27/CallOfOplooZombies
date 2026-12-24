using UnityEngine;

internal sealed partial class HouseVerge
{
    void Residential(Material canopy)
    {
        // The small paving remnants stop along the southern edge of the road.
        // Follow the bend rather than carrying a straight path across the asphalt.
        var paving=new Batch();
        var edging=new Batch();
        var weeds=new Batch();
        var hedge=new Batch();
        var sparse=new Batch();
        void Strip(Batch batch,Vector3 start,Vector3 end,float width,float y)
        {
            var half=Vector3.Cross(up,(end-start).normalized)*width*.5f;
            start.y=end.y=y;
            if(batch==edging)
            {
                var side=half.normalized;
                batch.Quad(start+half,end+half,end+half-up*y,start+half-up*y,side,side,(end-start).magnitude,.12f);
                batch.Quad(end-half,start-half,start-half-up*y,end-half-up*y,-side,-side,(end-start).magnitude,.12f);
            }
            batch.Quad(start-half,end-half,end+half,start+half,up,up,
                Vector3.Distance(start,end)*.65f,width*.65f);
        }
        void Border(Vector3 a,Vector3 b)
        {
            var along=(b-a).normalized;
            var side=Vector3.Cross(up,along);
            for(float t=.12f;t<(b-a).magnitude;t+=.19f)
            {
                var point=a+along*t;
                float height=.62f+.09f*Mathf.Sin(3*t)+Range(-.04f,.05f);
                for(int i=0;i<6;i++)
                {
                    var n=i%2==0?side:-side;
                    Spray(hedge,point+n*.115f+up*(height*(.18f+.13f*i)),(n+up*.5f).normalized,.26f);
                }
                sparse.Card(point+up*.34f,along*.37f,up*.36f,up);
                Spray(sparse,point+up*.34f,up,.34f);
            }
            Leaves("Front gardens",hedge,sparse,Surface("OplooFoliageHedge"));
            hedge=new Batch();
            sparse=new Batch();
        }
        var a=new Vector3(17,0,-41.51f);
        var b=new Vector3(81,0,-34.85f);
        var dir=(b-a).normalized;
        var edge=Vector3.Cross(up,dir);
        Strip(paving,a,b,1.58f,.119f);
        Strip(edging,a-edge*.79f,b-edge*.79f,.14f,.126f);
        Strip(edging,a+edge*.79f,b+edge*.79f,.085f,.123f);
        for(int i=0;i<175;i++)
        {
            var p=Vector3.Lerp(a,b,Range(0,1))+edge*Range(.87f,1.16f);
            float h=Range(.085f,.24f);
            for(int j=0;j<3;j++) weeds.Card(p+up*h*.53f,Radial(j*1.04f)*h*.64f,up*h*.57f,up);
        }
        foreach(var (x,z) in new[]{(19f,-49f),(46f,-46.8f),(52f,-48f),(68f,-48f)})
        {
            var start=a+dir*Vector3.Dot(new Vector3(x,0,z)-a,dir);
            Strip(paving,start+edge*.8f,new(x,0,z),1.14f,.087f);
        }
        Border(new(30,0,-43.1f),new(40,0,-42.1f));
        Border(new(54,0,-40.7f),new(64,0,-39.7f));
        Border(new(-38,0,-27),new(-32,0,-26.4f));
        Border(new(55,0,-25),new(61,0,-25.6f));
        paving.Attach(root,"Residential paving",Surface("Footway"));
        edging.Attach(root,"Pavement edging",Surface("Kerb"));
        var grass=new Material(Surface("OplooFoliageGrass"));
        grass.SetColor("_BaseColor",new Color(.44f,.49f,.41f));
        weeds.Attach(root,"Grass at paving",grass);
        foreach(var p in new[]{new Vector3(27,0,-43.7f),new Vector3(42,0,-42.2f),
            new Vector3(62,0,-40),new Vector3(50,0,-26),new Vector3(-39,0,-28)})
            Tree(p,canopy);

        // Three shared trees follow the existing trunk colliders when Survival moves the
        // north district or removes the central strip.
        var templates=new GameObject[3];
        for(int k=0;k<templates.Length;k++)
        {
            Batch bark=new(),near=new(),far=new(),wide=new(),pole=new();
            Grow(Vector3.zero,bark,near,far,wide);
            pole.Branch(Vector3.zero,up*5.2f,.17f,.05f,5);
            var tree=templates[k]=new GameObject("Village tree");
            var wood=Surface("Bark");
            var limbs=bark.Attach(tree.transform,"Limbs",wood);
            var dense=near.Attach(tree.transform,"Leaf clusters",canopy);
            var outer=far.Attach(tree.transform,"Outer leaves",canopy);
            var trunk=pole.Attach(tree.transform,"Distant trunk",wood);
            var distant=wide.Attach(tree.transform,"Distant leaves",canopy);
            trunk.shadowCastingMode=distant.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var group=tree.AddComponent<LODGroup>();
            group.SetLODs(new[]{new LOD(.42f,new Renderer[]{limbs,dense}),new LOD(.16f,new Renderer[]{limbs,outer}),
                new LOD(.004f,new Renderer[]{trunk,distant})});
            group.RecalculateBounds();
        }
        int count=0;
        foreach(var trunk in Object.FindObjectsByType<CapsuleCollider>())
        {
            if(trunk.name!="Trunk") continue;
            var p=trunk.transform.position;
            p.y=0;
            if((p-north).sqrMagnitude<1 || (p-south).sqrMagnitude<1) continue;
            var tree=Object.Instantiate(templates[count%templates.Length],trunk.transform).transform;
            tree.position=p;
            tree.localScale=Vector3.one*(trunk.height/3.78f);
            tree.localRotation=Quaternion.Euler(0,Range(0,360),0);
            count++;
        }
        foreach(var template in templates) Object.Destroy(template);
        Debug.Log($"Village trees={count}");
    }
}
