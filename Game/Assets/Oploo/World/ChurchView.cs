using UnityEngine;

public sealed partial class WatchView
{
    GameObject shrineLight;
    // Distance along the nave where the player no longer fits under the choir stair.
    internal const float StairHeadroom=5.9f;
    void BuildChurch(Material steel,Material brass,Material amber,Material mint)
    {
        BuildChurchGates(brass,amber);
        // Stagger the road barricades to leave several routes through the square.
        void Barricade(float x,float z,float yaw)
        {
            var frame=Group(root,"Church square barricade",new(x,.04f,z));
            frame.rotation=Quaternion.Euler(0,yaw,0);
            foreach(float side in new[]{-1f,1f})
            {
                Shape(frame,"Foot",new(side*.88f,.08f,0),new(.22f,.16f,.74f),steel);
                Shape(frame,"Post",new(side*.88f,.54f,0),new(.12f,1.08f,.12f),steel);
            }
            Shape(frame,"Rail",new(0,.37f,0),new(2.26f,.13f,.15f),steel);
            Shape(frame,"Warning",new(0,.87f,0),new(2.26f,.32f,.16f),amber);
            for(int i=-3;i<=3;i++)
                Shape(frame,"Stripe",new(i*.31f,.87f,0),new(.14f,.31f,.17f),steel).localRotation=Quaternion.Euler(0,0,-23);
            var box=frame.gameObject.AddComponent<BoxCollider>();
            box.center=new(0,.54f,0);
            box.size=new(2.26f,1.08f,.24f);
        }
        Barricade(11.2f,37.8f,25);
        Barricade(14.4f,46.6f,-34);
        Barricade(8.9f,51.4f,12);
        // The narrow strip between the south tower wall and the perimeter has no through route.
        // Match the iron railings on the square and close both ends, including the buttress gap.
        void Railing(float x,float start,float end)
        {
            var frame=Group(root,"South church railing",new(x,0,start));
            frame.rotation=Quaternion.Euler(0,-90,0);
            var section=new Stretch(frame,end-start,73);
            ChurchRailing(section,EdgeFinishes(),true);
            section.Finish("Churchyard railing");
            var wall=frame.gameObject.AddComponent<BoxCollider>();
            wall.center=new((end-start)*.5f,1.1f,0);
            wall.size=new(end-start,2.2f,.4f);
        }
        Railing(16.2f,25.9f,29.1f);
        Railing(26.2f,25.2f,29.3f);
        // Keep spawn searches and dropped items out of the fenced strip.
        var strip=Group(root,"Closed church verge",new(21.2f,0,27.05f)).gameObject.AddComponent<BoxCollider>();
        strip.center=Vector3.up*.4f;
        strip.size=new(10,.8f,3.8f);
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
        // Overlap the two one-sided returns behind the chancel, clear of the doorway.
        Seal("chancel return",32.86f,35.28f,0,2.6f,-3.85f,-3.38f);
        Seal("rear jamb",34.93f,35.29f,0,2.55f,-3.73f,1.21f);
        Seal("gallery back",-2.85f,-2.58f,5.35f,8.7f,-2.68f,2.68f);
        Seal("gallery south",-2.66f,1.04f,5.45f,7.45f,1.89f,2.63f);
        Seal("gallery north",-2.66f,1.04f,5.45f,7.45f,-2.65f,-2.41f);
        Vector3 p=NightWatch.Sites[(int)NightWatch.Site.Shrine];
        var machine=Group(root,"Quick Revive",p);
        machine.rotation=Quaternion.LookRotation(Vector3.right);
        var cabinet=machine.gameObject.AddComponent<BoxCollider>();
        cabinet.center=new(0,-.17f,.39f);
        cabinet.size=new(1.09f,2.1f,.68f);
        shrineLight=DrinkMachine(machine,"QUICK REVIVE",new Color(.14f,.62f,.85f),
            new Color(.015f,.13f,.24f),NightWatch.ShrineCost.ToString(),mint);
        // Enamel first-aid emblems on the sides face the two cemetery approaches.
        var enamel=Tint(steel,new Color(.92f,.98f,1f),.16f);
        foreach(float side in new[]{-1f,1f})
        {
            var badge=Group(machine,"First aid",new(side*.55f,.15f,.36f));
            Shape(badge,"Vertical",Vector3.zero,new(.012f,.32f,.11f),enamel);
            Shape(badge,"Horizontal",Vector3.zero,new(.014f,.11f,.32f),enamel);
        }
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
        shrineLight.SetActive(state.Powered && !state.Ward && !state.ReviveSoldOut);
    }
}
