using UnityEngine;

// Parts of the starting house that make its inside match its outside, and the barricade in the garden.
public sealed partial class WatchView
{
    void BuildRooms(Transform detail)
    {
        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        Vector3 up=Vector3.up,east=Vector3.right,north=Vector3.forward;
        HouseMesh white=new(),slats=new(),linen=new(),pane=new(),planks=new(),dark=new();

        // The three windows of the front wall, seen from the room. Their slats are closed.
        void Window(float z,float width,float low,float high,int panes)
        {
            const float wall=9.412f;
            float half=width*.5f,middle=(low+high)*.5f;
            foreach(float s in new[]{-1f,1f})
                white.Box(new(wall+.03f,middle,z+s*half),new(.06f,high-low+.09f,.09f));
            white.Box(new(wall+.03f,high,z),new(.06f,.09f,width+.09f));
            white.Box(new(wall+.06f,low-.02f,z),new(.14f,.05f,width+.22f));
            for(int i=1;i<panes;i++) white.Box(new(wall+.025f,middle,z-half+width*i/panes),new(.05f,high-low,.055f));
            dark.Face(new(wall+.004f,low,z-half),new(wall+.004f,low,z+half),new(wall+.004f,high,z+half),new(wall+.004f,high,z-half),east);
            int row=0;
            for(float y=low+.05f;y<high-.05f;y+=.058f,row++)
            for(int i=0;i<panes;i++)
            {
                float from=z-half+width*i/panes+.05f,length=width/panes-.1f;
                // A few hang down on one side.
                float droop=(row*7+i*3+(int)(-z))%23==4?.035f:0;
                var along=new Vector3(0,droop,length);
                slats.Box(new(wall+.021f,y,from+length*.5f),along,Quaternion.Euler(0,0,-62)*east*.06f,Quaternion.Euler(0,0,28)*east*.003f);
            }
        }
        Window(-16.53f,1.98f,.86f,2.72f,3);
        // The bay lies behind the bookcase, which was pushed in front of it.
        Window(-21.66f,2.3f,1.16f,2.78f,3);
        Window(-25.15f,1.09f,.98f,2.72f,2);
        // Two planks across the last one. Its glass is broken from the start.
        foreach(var (y,tilt) in new[]{(1.45f,5f),(2.12f,-7f)})
        {
            var turn=Quaternion.Euler(tilt,0,0);
            planks.Box(new(9.5f,y,-25.15f),turn*north*1.42f,turn*up*.18f,east*.028f);
        }

        // Cloth behind the pleats of the curtains, where slits of light showed between them.
        foreach(var (from,to) in new[]{(10.18f,10.62f),(12.28f,12.72f),(13.03f,13.69f),(15.27f,15.57f),(15.83f,16.25f),(17.95f,18.37f)})
            linen.Box(new((from+to)*.5f,1.41f,-27.022f),new(to-from-.01f,2.54f,.006f));

        // The light above the front door.
        foreach(float s in new[]{-1f,1f})
        {
            white.Box(new(9.02f,2.44f+s*.21f,-18.77f),new(.14f,.06f,1.34f));
            white.Box(new(9.02f,2.44f,-18.77f+s*.63f),new(.14f,.36f,.08f));
        }
        pane.Box(new(9.02f,2.44f,-18.77f),new(.014f,.37f,1.19f));

        // Upstairs windows were boarded up from the outside too.
        foreach(var w in HouseWindows.Layout())
        {
            if(w.centre.y<Upstairs.Floor) continue;
            var side=Vector3.Cross(up,w.normal);
            int seed=(int)(w.centre.x*7-w.centre.z*13);
            for(int i=0;i<3;i++)
            {
                var turn=Quaternion.AngleAxis(-8+(seed+i*5)%17,w.normal);
                planks.Box(w.centre+w.normal*(.12f+.014f*i)+up*(-.52f+i*.5f),turn*side*(w.width+.34f),turn*up*.17f,w.normal*.028f);
            }
        }

        // The hurdle in the garden became a barricade: a bench on its side, planks, and a fallen fence towards the shrubs.
        planks.Box(new(31.72f,.44f,-21.25f),Quaternion.Euler(-3,0,0)*north*1.9f,Quaternion.Euler(0,0,14)*up*.34f,Quaternion.Euler(0,0,14)*east*.045f);
        foreach(float z in new[]{-21.95f,-20.55f})
            dark.Box(new(31.86f,.3f,z),new Vector3(.34f,.05f,.05f));
        planks.Box(new(31.58f,.66f,-20.9f),Quaternion.Euler(9,0,0)*north*2.5f,up*.15f,east*.03f);
        planks.Box(new(31.60f,.26f,-21.1f),Quaternion.Euler(-5,0,0)*north*2.3f,up*.15f,east*.03f);
        Vector3 a=new(31.5f,0,-22.25f),b=new(31.06f,0,-24.75f);
        var line=(b-a).normalized;
        var across=Vector3.Cross(up,line);
        for(int i=0;i<13;i++)
        {
            var at=Vector3.Lerp(a,b,(i+.5f)/13);
            float height=.62f-.16f*Mathf.Abs(Mathf.Sin(i*2.3f));
            planks.Box(at+up*(.07f+height*.5f)+across*(.02f*(i%3)),Quaternion.AngleAxis(6*Mathf.Sin(i*1.7f),across)*up*height,line*.14f,across*.022f);
        }
        foreach(float y in new[]{.22f,.5f}) planks.Box((a+b)*.5f+up*y-across*.03f,b-a,up*.08f,across*.04f);
        var fence=Group(lookRoot,"Fallen fence",(a+b)*.5f+up*.35f);
        fence.localRotation=Quaternion.LookRotation(line);
        fence.gameObject.AddComponent<BoxCollider>().size=new(.24f,.7f,(b-a).magnitude);

        white.Attach(lookRoot,"Front windows",Tint(Surface("Ivory"),new Color(.60f,.57f,.50f)));
        slats.Attach(lookRoot,"Closed slats",Tint(Surface("Linen"),new Color(.52f,.47f,.38f)));
        linen.Attach(lookRoot,"Curtain lining",Surface("Linen"));
        pane.Attach(lookRoot,"Door light",Surface("Pane"),false);
        planks.Attach(lookRoot,"House barricades",Tint(Surface("Timber"),new Color(.62f,.56f,.50f)));
        dark.Attach(lookRoot,"Behind the slats",Surface("Graphite"));

        // The bear that was in the cot upstairs.
        new Scene(lookRoot,"Cot corner",Upstairs.Cot,Upstairs.CotYaw,61).Bear(.55f,0,.78f,140).Finish();
    }
}
