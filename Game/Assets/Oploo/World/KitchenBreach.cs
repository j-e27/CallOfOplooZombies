using UnityEngine;

// The two windows of the kitchen and two of the living room are real holes. Walkers stand outside, pull the
// boards off and climb in.
public sealed partial class WatchView
{
    static readonly float[] kitchenWindows={21.6f,24.7f},livingWindows={11.45f,17.1f};
    const float HoleLow=.73f,HoleHigh=2.53f,HoleHalf=1.04f,KitchenWall=-22.23f,LivingWall=-27.42f;

    // The baked wall is one box of brick and plaster. Only its collider is cut here, StripHouse takes the faces out.
    internal static void OpenKitchen()
    {
        var rooms=GameObject.Find("House \u2022 living room and kitchen");
        if(!rooms) return;
        var home=CutWall(rooms,KitchenWall,23.25f,19.08f,27.42f,kitchenWindows);
        CutWall(rooms,LivingWall,14.25f,9.25f,19.25f,livingWindows);
        if(!home) return;
        // Match the movement-only layer of the kitchen window. Fire can pass over the counters.
        void Counter(float x,float z,float width,float depth)
        {
            var guard=new GameObject("Kitchen worktop"){layer=3}.AddComponent<BoxCollider>();
            guard.transform.SetParent(home,false);
            guard.center=new(x,1.15f,z);
            guard.size=new(width,2.3f,depth);
        }
        Counter(23.25f,-14.25f,6.72f,.97f);
        Counter(23,-16.3f,3.8f,1.14f);
    }
    static Transform CutWall(GameObject rooms,float z,float middle,float west,float east,float[] windows)
    {
        BoxCollider wall=null;
        foreach(var box in rooms.GetComponentsInChildren<BoxCollider>())
            if(Mathf.Abs(box.center.z-z)<.02f && Mathf.Abs(box.center.x-middle)<.02f && box.size.x>8 && box.size.y>3) wall=box;
        if(!wall) return null;
        var home=wall.transform.parent;
        Object.DestroyImmediate(wall);
        void Part(float x0,float x1,float y0,float y1,int layer=0)
        {
            var piece=new GameObject(layer==3?"Window hole":"Render").AddComponent<BoxCollider>();
            piece.transform.SetParent(home,false);
            piece.center=new((x0+x1)*.5f,(y0+y1)*.5f,z);
            piece.size=new(x1-x0,y1-y0,.25f);
            piece.gameObject.layer=layer;
        }
        Part(west,east,0,HoleLow);
        Part(west,east,HoleHigh,3.12f);
        float from=west;
        foreach(float x in windows)
        {
            Part(from,x-HoleHalf,HoleLow,HoleHigh);
            // Players stay inside. Shots and walkers pass.
            Part(x-HoleHalf,x+HoleHalf,HoleLow,HoleHigh,3);
            from=x+HoleHalf;
        }
        Part(from,east,HoleLow,HoleHigh);
        return home;
    }

    void BuildKitchenBreach(Transform detail)
    {
        BuildBreach(detail,"Kitchen",19.08f,27.42f,-22.36f,-22.105f,kitchenWindows);
        BuildBreach(detail,"Living room",9.25f,19.25f,-27.66f,-27.295f,livingWindows);
    }
    void BuildBreach(Transform detail,string room,float west,float east,float outside,float inside,float[] windows)
    {
        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        HouseMesh brick=new(),plaster=new(),frame=new(),glass=new(),sill=new();
        void Wall(float x0,float x1,float y0,float y1)
        {
            brick.Face(new(x0,y0,outside),new(x1,y0,outside),new(x1,y1,outside),new(x0,y1,outside),Vector3.back);
            plaster.Face(new(x0,y0,inside),new(x1,y0,inside),new(x1,y1,inside),new(x0,y1,inside),Vector3.forward);
        }
        Wall(west,east,0,HoleLow);
        Wall(west,east,HoleHigh,3.12f);
        float from=west;
        var random=new System.Random(windows==kitchenWindows?41:57);
        float R(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        foreach(float x in windows)
        {
            float x0=x-HoleHalf,x1=x+HoleHalf;
            Wall(from,x0,HoleLow,HoleHigh);
            from=x1;
            // The reveal, then a casing that is still in it.
            float middle=(outside+inside)*.5f,deep=inside-outside;
            foreach(float s in new[]{-1f,1f})
            {
                plaster.Face(new(x+s*HoleHalf,HoleLow,outside),new(x+s*HoleHalf,HoleLow,inside),new(x+s*HoleHalf,HoleHigh,inside),
                    new(x+s*HoleHalf,HoleHigh,outside),Vector3.left*s);
                frame.Box(new(x+s*(HoleHalf-.035f),(HoleLow+HoleHigh)*.5f,middle-.02f),new(.07f,HoleHigh-HoleLow,deep+.10f));
            }
            frame.Box(new(x,HoleHigh-.035f,middle-.02f),new(2*HoleHalf,.07f,deep+.10f));
            sill.Box(new(x,HoleLow-.012f,middle),new(2*HoleHalf,.03f,deep));
            // What is left of the crossbars.
            frame.Box(new(x+.35f,2.07f,outside+.09f),Quaternion.Euler(0,0,-7)*Vector3.right*1.3f,Vector3.up*.05f,Vector3.forward*.04f);
            frame.Box(new(x-.02f,2.29f,outside+.09f),Quaternion.Euler(0,0,3)*Vector3.right*.05f,Vector3.up*.40f,Vector3.forward*.04f);
            // Splinters stay in the rebate all around, longest in the corners.
            float z=outside+.10f;
            void Splinter(Vector3 a,Vector3 along,Vector3 inwards,float wide,float reach)
            {
                Vector3 tip=a+along*(wide*R(.25f,.75f))+inwards*reach,b=a+along*wide;
                glass.Face(a,b,tip,tip,Vector3.back);
                glass.Face(a,b,tip,tip,Vector3.forward);
            }
            for(int i=0;i<9;i++)
            {
                float t=i/9f,corner=.06f+.30f*Mathf.Pow(Mathf.Abs(t*2-.89f),3);
                Splinter(new(x0+.07f+t*1.94f,HoleLow,z),Vector3.right,Vector3.up,.215f,corner*R(.5f,1.2f));
                Splinter(new(x0+.07f+t*1.94f,HoleHigh-.07f,z),Vector3.right,Vector3.down,.215f,(corner+.06f)*R(.5f,1.5f));
                Splinter(new(x0+.07f,HoleLow+t*1.72f,z),Vector3.up,Vector3.right,.19f,corner*R(.6f,1.3f));
                Splinter(new(x1-.07f,HoleLow+t*1.72f,z),Vector3.up,Vector3.left,.19f,corner*R(.6f,1.3f));
            }
        }
        Wall(from,east,HoleLow,HoleHigh);
        brick.Attach(lookRoot,room+" wall",Surface("House"));
        plaster.Attach(lookRoot,room+" plaster",Surface("Render"));
        frame.Attach(lookRoot,room+" casings",Surface("Frame"));
        sill.Attach(lookRoot,room+" rebates",Surface("Sill"));
        glass.Attach(lookRoot,room+" splinters",Leftover.glass,false);
        // The glass fell inwards, on the sill and the floor below it.
        var scene=new Scene(lookRoot,room+" glass",new(0,0,0),180,42);
        foreach(float x in windows)
            scene.Shards(-x,.735f,-inside-.125f,.95f,.16f,16).Shards(-x,.078f,-inside-.405f,1.1f,1.1f,34);
        scene.Finish(.05f);
    }
}
