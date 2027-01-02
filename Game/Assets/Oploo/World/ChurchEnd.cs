using System.Collections.Generic;
using UnityEngine;

// The graveyard side of Sint Matthias: a gable with a broken window where the survey left a flat slab, and the
// two corners above the altar that stood open to the sky.
public sealed partial class WatchView
{
    void BuildChurchEnd()
    {
        var detail=GameObject.Find("Village street detail").transform;
        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        // Seen from the graves: x to the right, z towards the viewer, both in metres from the tower.
        var end=Group(root,"Church east end",NightWatch.ChurchPoint(0,0,0));
        end.localRotation=Quaternion.LookRotation(NightWatch.Nave);
        HouseMesh brick=new(),stone=new(),glass=new(),dark=new(),oak=new(),roof=new();
        Vector3 up=Vector3.up,right=Vector3.right,ahead=Vector3.forward;
        const float Half=5.55f,Eave=9.3f,Top=13.35f,Lower=35.40f,Face=35.53f,Glass=35.30f,Course=3.32f;
        // The back door of the baked wall.
        const float Door0=-3.36f,Door1=-1.21f,DoorTop=3.14f;
        float Roof(float x)=>Top-(Top-Eave)*Mathf.Abs(x)/Half;
        void Wall(float x0,float x1,float low0,float low1,float high0,float high1,float z)
            =>brick.Face(new(x0,low0,z),new(x1,low1,z),new(x1,high1,z),new(x0,high0,z),ahead);

        // Below the course the wall stays close to the collision. Above it the gable stands a little forward.
        Wall(-Half,Door0,0,0,Course,Course,Lower);
        Wall(Door0,Door1,DoorTop,DoorTop,Course,Course,Lower);
        Wall(Door1,Half,0,0,Course,Course,Lower);
        foreach(float x in new[]{Door0,Door1})
            brick.Box(new(x+(x==Door0?-.02f:.02f),DoorTop*.5f,Lower-.07f),new(.04f,DoorTop,.14f));
        stone.Box(new(0,Course+.07f,Lower+.05f),new(Half*2+.1f,.17f,.36f));
        stone.Box(new(-Half*.5f+Door0*.5f,.22f,Lower),new(Door0+Half,.44f,.1f));
        stone.Box(new(Half*.5f+Door1*.5f,.22f,Lower),new(Half-Door1,.44f,.1f));

        // One pointed window: straight up to the spring, then two arcs that meet.
        const float Wide=1.5f,Sill=4.35f,Spring=7.5f;
        var arch=new List<Vector2>();
        const int Steps=7;
        for(int i=-Steps;i<=Steps;i++)
        {
            // Both arcs have their centre at the foot of the other side.
            float a=Mathf.Lerp(60,0,Mathf.Abs(i)/(float)Steps)*Mathf.Deg2Rad;
            arch.Add(new(Mathf.Sign(i)*(Mathf.Cos(a)*2*Wide-Wide),Spring+Mathf.Sin(a)*2*Wide));
        }
        arch[Steps]=new(0,Spring+Mathf.Sqrt(3)*Wide);
        Wall(-Half,-Wide,Course,Course,Roof(Half),Roof(Wide),Face);
        Wall(Wide,Half,Course,Course,Roof(Wide),Roof(Half),Face);
        Wall(-Wide,Wide,Course,Course,Sill,Sill,Face);
        void Strip(Vector2 a,Vector2 b)
        {
            Wall(a.x,b.x,a.y,b.y,Roof(a.x),Roof(b.x),Face);
            var inward=new Vector3(-(a.x+b.x),-.8f,0);
            brick.Face(new(a.x,a.y,Face),new(b.x,b.y,Face),new(b.x,b.y,Glass),new(a.x,a.y,Glass),inward);
            glass.Face(new(a.x,Spring,Glass),new(b.x,Spring,Glass),new(b.x,b.y,Glass),new(a.x,a.y,Glass),ahead);
            // A stone band around the arch.
            Vector3 p=new(a.x,a.y,Face+.02f),q=new(b.x,b.y,Face+.02f),out_=Vector3.Cross(ahead,q-p).normalized;
            stone.Box((p+q)*.5f+out_*.11f,(q-p)*1.05f,out_*.22f,ahead*.12f);
        }
        for(int i=1;i<arch.Count;i++) Strip(arch[i-1],arch[i]);
        glass.Face(new(-Wide,Sill,Glass),new(Wide,Sill,Glass),new(Wide,Spring,Glass),new(-Wide,Spring,Glass),ahead);
        foreach(float s in new[]{-1f,1f})
        {
            brick.Face(new(s*Wide,Sill,Face),new(s*Wide,Spring,Face),new(s*Wide,Spring,Glass),new(s*Wide,Sill,Glass),-right*s);
            stone.Box(new(s*(Wide+.11f),(Sill+Spring)*.5f,Face+.02f),new(.22f,Spring-Sill,.12f));
        }
        stone.Box(new(0,Sill-.02f,Face-.06f),new(Wide*2+.5f,.16f,.44f));
        // Tracery: two mullions, a lancet over each light and a ring in the head.
        const float Bars=Glass+.07f;
        foreach(float s in new[]{-.5f,.5f}) stone.Box(new(s,(Sill+Spring)*.5f+.1f,Bars),new(.11f,Spring-Sill+.3f,.13f));
        for(int light=-1;light<=1;light++)
            for(int i=-4;i<4;i++)
            {
                Vector3 P(int k)
                {
                    float a=Mathf.Lerp(60,0,Mathf.Abs(k)/4f)*Mathf.Deg2Rad;
                    return new(light+(k==0?0:Mathf.Sign(k)*(Mathf.Cos(a)-.5f)),Spring+.15f+(k==0?.866f:Mathf.Sin(a)),Bars);
                }
                var along=P(i+1)-P(i);
                stone.Box((P(i)+P(i+1))*.5f,along*1.08f,Vector3.Cross(ahead,along).normalized*.09f,ahead*.12f);
            }
        stone.Ring(new(0,Spring+1.62f,Glass),ahead,.44f,.34f,0,360,.13f);
        for(float y=Sill+.62f;y<Spring;y+=.63f) dark.Box(new(0,y,Glass+.03f),new(Wide*2,.03f,.03f));
        // Panes that are gone, and the boards that came too late.
        foreach(var (x,y,w,h) in new[]{(-1.02f,5.3f,.8f,.56f),(-.9f,5.94f,.5f,.5f),(.06f,6.6f,.78f,.54f),(1f,4.7f,.82f,.55f),(.98f,6.58f,.6f,.52f),(-.2f,5.3f,.42f,.5f),(.9f,7.5f,.55f,.5f)})
        {
            var middle=new Vector3(x,y,Glass+.008f);
            dark.Face(middle+new Vector3(-w*.5f,-h*.42f),middle+new Vector3(w*.34f,-h*.5f),middle+new Vector3(w*.5f,h*.3f),middle+new Vector3(-w*.28f,h*.5f),ahead);
        }
        foreach(var (x,y,long_,lean) in new[]{(-.45f,4.85f,2.3f,4f),(.25f,5.5f,2.7f,-7f),(-.75f,6.25f,1.5f,15f)})
        {
            var turn=Quaternion.Euler(0,0,lean);
            oak.Box(new(x,y,Face+.045f),turn*right*long_,turn*up*.2f,ahead*.04f);
        }

        // A pointed hood over the door.
        const float DoorMiddle=(Door0+Door1)*.5f,Reach=(Door1-Door0)*.5f+.12f;
        foreach(float s in new[]{-1f,1f})
        {
            stone.Box(new(DoorMiddle+s*(Reach+.02f),1.52f,Lower+.02f),new(.22f,3.04f,.14f));
            Vector3 foot=new(DoorMiddle+s*(Reach+.12f),3.10f,Lower+.06f),tip=new(DoorMiddle,3.94f,Face+.05f);
            stone.Box((foot+tip)*.5f,tip-foot,Vector3.Cross(ahead,tip-foot).normalized*.19f,ahead*.2f);
        }
        stone.Box(new(DoorMiddle,DoorTop+.02f,Lower),new(Reach*2,.2f,.16f));

        // Gable: stone coping with a foot on each side and a cross on top.
        foreach(float s in new[]{-1f,1f})
        {
            Vector3 low=new(s*(Half+.12f),Eave+.02f,Face-.14f),high=new(0,Top+.12f,Face-.14f);
            stone.Box((low+high)*.5f,high-low,Vector3.Cross(ahead,high-low).normalized*.17f,ahead*.46f);
            stone.Box(new(s*(Half+.02f),Eave-.1f,Face-.12f),new(.42f,.5f,.5f));
            // The tiles run back to the ridge that the survey measured.
            Vector3 a=new(s*(Half+.2f),Eave-.06f,Face-.3f),b=new(s*(Half+.2f),Eave-.06f,29.4f);
            roof.Slope(a,b,new(0,Top+.05f,29.4f),new(0,Top+.05f,Face-.3f));
            // Side walls of the choir up to the eaves, which also close the two open corners above the altar.
            brick.Box(new(s*4.86f,8.64f,34.0f),new(1.32f,1.34f,2.5f));
            brick.Box(new(s*(Half-.07f),4.65f,34.15f),new(.14f,Eave,2.6f));
            // Stepped buttresses on the corners. Each has its own block, so that nobody walks through it.
            const float Broad=.78f;
            float x=s*(Half-Broad*.5f);
            brick.Box(new(x,2.7f,Lower+.24f),new(Broad,5.4f,.52f));
            brick.Box(new(x,6.9f,Face+.09f),new(Broad,3f,.26f));
            var slant=Quaternion.Euler(38,0,0);
            stone.Box(new(x,5.47f,Lower+.28f),right*(Broad+.08f),slant*up*.1f,slant*ahead*.66f);
            stone.Box(new(x,8.45f,Face+.10f),right*(Broad+.08f),slant*up*.1f,slant*ahead*.42f);
            var block=new GameObject("Church buttress").AddComponent<BoxCollider>();
            block.transform.SetParent(end,false);
            block.transform.localPosition=new(x,1.6f,Lower+.24f);
            block.size=new(Broad,3.2f,.52f);
        }
        stone.Box(new(0,Top+.62f,Face-.14f),new(.15f,.95f,.15f));
        stone.Box(new(0,Top+.74f,Face-.14f),new(.56f,.15f,.15f));

        brick.Attach(end,"Gable brick",Tint(Surface("MillBase"),new Color(.80f,.73f,.62f)));
        stone.Attach(end,"Gable stone",Tint(Surface("Render"),new Color(.98f,.94f,.86f)));
        glass.Attach(end,"Leaded glass",Tint(Surface("Glass"),new Color(.13f,.17f,.20f)));
        dark.Attach(end,"Broken panes",Surface("Ink"));
        oak.Attach(end,"Window boards",Leftover.wood);
        var nave=GameObject.Find("BAG 1702100000004500").GetComponent<MeshRenderer>().sharedMaterials;
        roof.Attach(end,"Choir roof",nave[nave.Length-1]);
        BuildChurchRoof(nave[nave.Length-1],nave[0],Tint(Surface("Render"),new Color(.98f,.94f,.86f)),Tint(Surface("Render"),new Color(.42f,.43f,.43f)));
    }
}
