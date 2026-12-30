using UnityEngine;

public sealed partial class WatchView
{
    internal sealed partial class SchoolRoute
    {
        readonly Material clearGlass=Resources.Load<Material>("Arms/Glass"),
            warm=Finish(new(1,.73f,.32f),"Graphite"),
            white=Finish(new(.83f,.93f,1),"Graphite"),
            beacon=Finish(new(1,.07f,.035f),"Graphite");

        // Two separate wall runs at each end leave a clear central escape route.
        void OpenShop(float depth,float height,bool garage)
        {
            float ceiling=garage?3.7f:3;
            float door=garage?3.7f:2.16f;
            float lintel=garage?3.14f:2.54f;
            Block(brick,new(0,(height+ceiling)/2,depth/2),new(10,height-ceiling,depth));
            Batch(cream).Box(new(0,ceiling,depth/2),new(9.8f,.06f,depth-.2f));
            Batch(garage?concrete:rust).Box(new(0,.032f,depth/2),new(10,.064f,depth));
            Batch(slate).Box(new(0,height,depth/2),new(10.3f,.21f,depth+.34f));
            Block(brick,new(0,(ceiling+lintel)/2,.1f),new(10,ceiling-lintel,.2f));
            Block(brick,new(0,(ceiling+2.52f)/2,depth-.1f),new(10,ceiling-2.52f,.2f));
            foreach(int s in new[]{-1,1})
            {
                Block(brick,new(4.9f*s,ceiling/2,depth/2),new(.2f,ceiling,depth));
                Block(brick,new(3*s,1.26f,depth-.1f),new(4,2.52f,.2f));
                Batch(green).Box(new(1.02f*s,1.28f,depth-.12f),new(.12f,2.56f,.34f));
                Batch(iron).Box(new(door*.5f*s,lintel/2,0),new(.13f,lintel,.35f));
                for(float z=1.6f;z<depth-1;z+=3)
                {
                    Glazing(new(5*s,1.77f,z),Vector3.right*s,1.52f,1.5f);
                    if(!garage) Glazing(new(5*s,4.22f,z),Vector3.right*s,1.24f,1.48f);
                }
                if(garage)
                {
                    Block(brick,new(s*3.43f,lintel/2,.1f),new(3.14f,lintel,.2f));
                    DisplayFrame(s*3.35f,1.74f,2.34f,1.72f,-.2f);
                    Batch(panes).Box(new(s*3.35f,1.74f,-.1f),new(2.34f,1.72f,.06f));
                    if(s==1)
                        for(int i=0;i<4;i++)
                            Batch(cream).Box(new(0,3.2f+i*.12f,-.12f),new(3.8f,.095f,.19f));
                    Block(slate,new(3.65f*s,.54f,5.5f),new(1.8f,1.04f,3.8f));
                    Batch(stone).Box(new(3.65f*s,1.1f,5.5f),new(1.9f,.09f,3.94f));
                    for(int j=0;j<5;j++)
                    {
                        var p=new Vector3(3.7f*s,1.15f,4.2f+j*.52f);
                        Batch(j%2==0?blue:red).Box(p+Vector3.up*.21f,new(.34f,.42f,.24f));
                        Batch(iron).Box(p+Vector3.up*.45f,new(.13f,.08f,.13f));
                    }
                    // Shadow board and graduated spanners above the workbench.
                    Batch(blue).Box(new(4.76f*s,2.1f,5.5f),new(.09f,1.54f,3.8f));
                    for(int i=0;i<8;i++)
                    {
                        var hook=new Vector3(4.67f*s,2.61f,4.05f+i*.41f);
                        Batch(stone).Tube(hook,hook-Vector3.up*(.42f+i*.084f),.035f,.055f);
                        Batch(stone).Ring(hook,Vector3.left*s,.116f,.065f,0,360,.045f);
                    }
                    Batch(gold).Box(new(s*1.12f,.07f,5),new(.07f,.008f,6.6f));
                    Batch(white).Box(new(2*s,ceiling-.08f,5),new(.28f,.09f,4.5f));
                }
                else
                {
                    Block(brick,new(4.62f*s,1.29f,.08f),new(.76f,2.58f,.18f));
                    Block(brick,new(1.22f*s,1.29f,.08f),new(.34f,2.58f,.18f));
                    Block(brick,new(2.8f*s,.3f,.08f),new(2.84f,.6f,.18f));
                    Block(clearGlass,new(2.8f*s,1.57f,0),new(2.82f,1.94f,.035f));
                    for(int j=0;j<2;j++)
                    {
                        float z=5.1f+3.45f*j;
                        Block(rust,new(s*3,.86f,z),new(2,.13f,1.12f));
                        Batch(iron).Box(new(3*s,.46f,z),new(.32f,.86f,.32f));
                        foreach(float end in new[]{-1f,1f})
                        {
                            Block(teal,new(3*s,.32f,z+end),new(2,.56f,.54f));
                            Batch(teal).Box(new(3*s,.88f,z+end*1.21f),new(2,.66f,.13f));
                        }
                        Batch(iron).Tube(new(3*s,2.35f,z),new(3*s,3,z),.018f,.018f);
                        Batch(warm).Tube(new(3*s,2.18f,z),new(3*s,2.42f,z),.32f,.1f,12);
                        Drinks(new(3*s,.925f,z));
                        // Framed cycling jerseys on the wall over each booth.
                        Batch(iron).Box(new(4.74f*s,1.98f,z),new(.09f,1.44f,1.2f));
                        Batch(cream).Box(new(4.68f*s,1.98f,z),new(.04f,1.32f,1.08f));
                        var jersey=Batch(j==0?gold:teal);
                        jersey.Box(new(4.64f*s,1.95f,z),new(.048f,.93f,.57f));
                        jersey.Box(new(4.64f*s,2.23f,z),new(.048f,.31f,.96f));
                        Batch(red).Box(new(4.6f*s,2.12f,z),new(.037f,.105f,.58f));
                    }
                }
            }
            Batch(green).Box(new(0,2.77f,depth-.25f),new(1.57f,.38f,.12f));
            Name("UITGANG",0,2.77f,depth-.32f,.047f);
            Batch(white).Box(new(0,2.99f,depth-.32f),new(1.7f,.06f,.25f));
            Lamp(new(0,2.47f,depth*.69f),8,garage);
            if(!garage)
                for(int s=-1;s<=1;s+=2)
                    Lamp(new(s*3,2.04f,6.8f),4);
            Batch(pave).Box(new(0,.034f,depth+1.23f),new(2,.048f,2.46f));
        }

        void Drinks(Vector3 p)
        {
            for(int i=-1;i<=1;i+=2)
            {
                var glass=p+new Vector3(i*.49f,0,i*.16f);
                Batch(gold).Tube(glass,glass+Vector3.up*.19f,.065f,.084f,10);
                Batch(cream).Tube(glass+Vector3.up*.19f,glass+Vector3.up*.22f,.084f,.082f,10);
            }
        }

        void Terrace()
        {
            Lamp(new(0,2.66f,-3.43f),7);
            foreach(float x in new[]{-3.4f,3.4f,6.8f,10.2f})
            {
                var p=new Vector3(x,0,-2.84f);
                Drinks(p+Vector3.up*.905f);
                for(int s=-1;s<=1;s+=2)
                {
                    Batch(rust).Box(p+new Vector3(0,.82f,s*1.04f),new(1.97f,.21f,.09f));
                    for(int j=-1;j<=1;j+=2)
                        Batch(iron).Box(p+new Vector3(j*.78f,.62f,s*1.04f),new(.058f,.58f,.06f));
                }
                if(x>4) continue;
                // Alternating cloth panels and scalloped valance.
                Vector3 Edge(int i)
                {
                    float a=i*Mathf.PI/6;
                    return p+new Vector3(Mathf.Cos(a)*1.51f,2.34f,Mathf.Sin(a)*1.51f);
                }
                for(int j=0;j<12;j++)
                {
                    var panel=Batch(j%2==0?teal:cream);
                    var a=Edge(j);
                    var b=Edge(j+1);
                    var top=p+Vector3.up*2.85f;
                    panel.Face(a,b,top,top,Vector3.up);
                    panel.Face(a,top,top,b,Vector3.down);
                    panel.Face(a,b,b-Vector3.up*.17f,a-Vector3.up*.17f,a-p);
                    Batch(iron).Tube(a,top,.019f,.019f);
                }
                Flowers(x,.94f,-5,2.8f);
            }
            Block(iron,new(-1.32f,.69f,-4.21f),new(.69f,1.25f,.19f));
            Batch(rust).Box(new(-1.32f,1.35f,-4.21f),new(.8f,.1f,.24f));
            Name("BIER\nVAN DE\nTAP",-1.32f,.84f,-4.32f,.03f);
        }

        void Takeaway()
        {
            Batch(beacon).Box(new(0,3.84f,-.41f),new(9.65f,.076f,.22f));
            Batch(warm).Box(new(0,2.53f,-1.62f),new(8.42f,.045f,.09f));
            for(int j=0;j<3;j++)
            {
                var p=new Vector3(1.15f+j*.46f,1.06f,-.51f);
                Batch(red).Tube(p,p+Vector3.up*.23f,.096f,.16f,6);
                for(int i=-2;i<=2;i++)
                    Batch(gold).Box(p+new Vector3(i*.042f,.29f,i%2*.04f),
                        new(.036f,0,0),new(i*.028f,.2f+.044f*(i%2),0),new(0,0,.041f));
            }
            var cone=new Vector3(4.13f,2.56f,-2.12f);
            Batch(red).Tube(cone,cone+Vector3.up*.89f,.085f,.43f,12);
            for(int i=-3;i<=3;i++)
                Batch(gold).Box(cone+new Vector3(i*.099f,1.04f,0),
                    new(.08f,0,0),new(i*.068f,.66f+.105f*(i%2),0),new(0,0,.105f));
            Bin(4,-3.6f);
        }
    }
}
