using UnityEngine;

public sealed partial class WatchView
{
    GameObject shrineLight;
    // Distance along the nave where the player no longer fits under the choir stair.
    internal const float StairHeadroom=5.9f;
    void BuildChurch(Material steel,Material brass,Material amber,Material mint)
    {
        BuildChurchGates(brass,amber);
        // The low end of the choir stair and the gallery's sloping roof leave wedges where the
        // character controller jams (it needs 1.92 m with skin width). Seal the dead space.
        void Seal(string name,float u0,float u1,float y0,float y1,float v0,float v1)
        {
            var g=new GameObject("Church seal • "+name);
            g.transform.SetParent(root,false);
            g.transform.SetPositionAndRotation(NightWatch.ChurchPoint((u0+u1)*.5f,(y0+y1)*.5f,(v0+v1)*.5f),
                Quaternion.LookRotation(NightWatch.Aisle,Vector3.up));
            g.layer=3;
            g.AddComponent<BoxCollider>().size=new Vector3(u1-u0,y1-y0,v1-v0);
        }
        // The space below the stair is open up to where the soffit drops to head height.
        // This block ends below the treads, so it never shows on the stair itself.
        Seal("choir stair",StairHeadroom,6.60f,0,1.45f,-2.60f,-.99f);
        // The stair turret's surveyed wall bulges into the tower here. It only collides from one
        // side, so without this block the player can step into it and not get back out.
        Seal("tower foot",-2.30f,.89f,0,2.0f,-2.65f,-2.12f);
        Seal("gallery back",-2.85f,-2.58f,5.35f,8.7f,-2.68f,2.68f);
        Seal("gallery south",-2.66f,1.04f,5.45f,7.45f,1.89f,2.63f);
        Seal("gallery north",-2.66f,1.04f,5.45f,7.45f,-2.65f,-2.41f);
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
            l.shadows=LightShadows.None;
        }
        foreach(float side in new[]{-1f,1f})
            Glow(NightWatch.ChurchPoint(29,1.96f,side*2.14f),6,4,new Color(1,.41f,.12f));
        for(int i=0;i<4;i++)
            Glow(NightWatch.ChurchPoint(2+i*7,4.1f,i%2==0?1:-1),10,4,
                i%2==0?new Color(1,.6f,.26f):new Color(.25f,.51f,1));
    }

    void DrawChurch(NightWatch state)
    {
        northGate.Draw(state.ChurchOpen);
        graveGate.Draw(state.ShortcutOpen);
        shrineLight.SetActive(state.Powered && !state.Ward);
    }
}
