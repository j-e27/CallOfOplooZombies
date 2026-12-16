using UnityEngine;

public sealed partial class WatchView
{
    GameObject northGate,graveGate,shrineLight;
    void BuildChurch(Material steel,Material brass,Material amber,Material mint)
    {
        GameObject Gate(Vector3 at,float yaw,float width)
        {
            var g=new GameObject("Sint Matthias gate");
            g.transform.SetParent(root,false);
            g.transform.SetPositionAndRotation(at,Quaternion.Euler(0,yaw,0));
            g.layer=3;
            var wall=g.AddComponent<BoxCollider>();
            wall.center=Vector3.up*1.35f;
            wall.size=new(width,2.7f,.17f);
            for(int i=-5;i<=5;i++)
                Shape(g.transform,"Picket",new(i*width/11,1.05f,0),new(.082f,2.1f-.024f*i*i,.09f),steel);
            foreach(float y in new[]{.41f,1.38f})
                Shape(g.transform,"Crossbar",new(0,y,0),new(width,.11f,.15f),brass);
            foreach(float side in new[]{-1f,1f})
                Shape(g.transform,"Mark",new(side*.18f,1.22f,-.11f),new(.53f,.091f,.35f),amber)
                    .localRotation=Quaternion.Euler(0,0,-side*36);
            return g;
        }
        northGate=Gate(new(1,0,-12.6f),0,4);
        graveGate=Gate(new(65,0,158.5f),90,3);
        Vector3 p=NightWatch.Sites[(int)NightWatch.Site.Shrine];
        Shape(root,"Sanctuary",p+new Vector3(.35f,-.43f,0),new(.55f,1.61f,.93f),steel);
        Shape(root,"Crown",p+new Vector3(.33f,.43f,0),new(.69f,.17f,1.08f),brass);
        shrineLight=new GameObject("Sanctuary ready");
        shrineLight.transform.SetParent(root,false);
        Shape(shrineLight.transform,"Beacon",p,new(.09f,.47f,.47f),mint).localRotation=Quaternion.Euler(45,0,0);
        void Glow(Vector3 point,float range,float intensity,Color color)
        {
            var l=new GameObject("Votive").AddComponent<Light>();
            l.transform.SetParent(root,false);
            l.transform.position=point;
            l.range=range;l.color=color;l.intensity=intensity;
        }
        foreach(float side in new[]{-1f,1f})
            Glow(NightWatch.ChurchPoint(29,1.96f,side*2.14f),6,4,new Color(1,.41f,.12f));
        for(int i=0;i<4;i++)
            Glow(NightWatch.ChurchPoint(2+i*7,4.1f,i%2==0?1:-1),10,4,
                i%2==0?new Color(1,.6f,.26f):new Color(.25f,.51f,1));
    }

    void DrawChurch(NightWatch state)
    {
        northGate.SetActive(!state.ChurchOpen);
        graveGate.SetActive(!state.ShortcutOpen);
        shrineLight.SetActive(state.Powered && !state.Ward);
    }
}
