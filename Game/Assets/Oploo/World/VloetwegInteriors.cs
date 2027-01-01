using UnityEngine;

public sealed partial class WatchView
{
    internal sealed partial class SchoolRoute
    {
        readonly Material clearGlass=Resources.Load<Material>("Arms/Glass"),
            warm=Finish(new(1,.73f,.32f),"Graphite"),
            white=Finish(new(.83f,.93f,1),"Graphite"),
            beacon=Finish(new(1,.07f,.035f),"Graphite"),
            tumbler=Finish(new(.40f,.46f,.45f),"Graphite"),dregs=Finish(new(.17f,.09f,.04f),"Graphite");

        // Two separate wall runs at each end leave a clear central escape route.
        void OpenShop(float depth,float height,bool garage)
        {
            float ceiling=garage?3.7f:3;
            float door=garage?3.7f:2.16f;
            float lintel=garage?3.14f:2.54f;
            Block(brick,new(0,(height+ceiling)/2,depth/2),new(10,height-ceiling,depth));
            Batch(cream).Box(new(0,ceiling,depth/2),new(9.8f,.06f,depth-.2f));
            Batch(garage?workshopFloor:oakDark).Box(new(0,.026f,depth/2),new(10,.052f,depth));
            if(!garage) CafeWoodwork(depth);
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
                    // The snack bar stands against the front nine metres of the café.
                    if(garage || s<0 || z>9) Glazing(new(5*s,1.77f,z),Vector3.right*s,1.52f,1.5f);
                    if(!garage) Glazing(new(5*s,4.22f,z),Vector3.right*s,1.24f,1.48f);
                }
                if(garage)
                {
                    WorkshopLining(s);
                    Block(brick,new(s*3.43f,lintel/2,.1f),new(3.14f,lintel,.2f));
                    DisplayFrame(s*3.35f,1.74f,2.34f,1.72f,-.2f);
                    Batch(panes).Box(new(s*3.35f,1.74f,-.1f),new(2.34f,1.72f,.06f));
                    windows.Add((frame.TransformPoint(s*3.35f,1.74f,-.09f),-frame.forward,2.24f,1.62f,0));
                    if(s==1)
                        for(int i=0;i<4;i++)
                            Batch(cream).Box(new(0,3.2f+i*.12f,-.12f),new(3.8f,.095f,.19f));
                    Workbench(s);
                    for(int j=0;j<5;j++)
                    {
                        var p=new Vector3(3.7f*s,1.15f,4.2f+j*.52f);
                        Batch(j%2==0?liftPaint:toolRed).Box(p+Vector3.up*.21f,new(.34f,.42f,.24f));
                        Batch(iron).Box(p+new Vector3(0,.45f,-.065f),new(.106f,.067f,.083f));
                        var label=p+new Vector3(-s*.173f,.21f,0);
                        Batch(wallPaint).Box(label,new(.009f,.196f,.174f));
                        Batch(graphite).Box(label+new Vector3(-s*.006f,.049f,0),new(.005f,.035f,.138f));
                        Batch(safetyYellow).Box(label+new Vector3(-s*.006f,-.048f,0),new(.005f,.046f,.138f));
                    }
                    // Shadow board and graduated spanners above the workbench.
                    ToolBoard(s);
                    Batch(safetyYellow).Box(new(s*1.12f,.07f,5),new(.07f,.008f,6.6f));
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
                        Booth(3*s,z);
                        Batch(iron).Tube(new(3*s,2.35f,z),new(3*s,3,z),.018f,.018f);
                        Batch(warm).Tube(new(3*s,2.18f,z),new(3*s,2.42f,z),.32f,.1f,12);
                        Drinks(new(3*s,.925f,z));
                        // Framed cycling jerseys on the wall over each booth.
                        Batch(iron).Box(new(4.74f*s,1.98f,z),new(.09f,1.44f,1.2f));
                        Batch(cream).Box(new(4.68f*s,1.98f,z),new(.04f,1.32f,1.08f));
                        var jersey=Batch(j==0?gold:blue);
                        jersey.Box(new(4.64f*s,1.95f,z),new(.048f,.93f,.57f));
                        jersey.Box(new(4.64f*s,2.23f,z),new(.048f,.31f,.96f));
                        Batch(red).Box(new(4.6f*s,2.12f,z),new(.037f,.105f,.58f));
                    }
                }
            }
            if(garage) Batch(wallPaint).Box(new(0,3.11f,depth-.22f),new(2.06f,1.15f,.052f));
            Batch(green).Box(new(0,2.77f,depth-.25f),new(1.57f,.38f,.12f));
            Sign(frame,new(0,2.77f,depth-.32f),"UITGANG",.047f,Color.white,.45f);
            Batch(white).Box(new(0,2.99f,depth-.32f),new(1.7f,.06f,.25f));
            Lamp(new(0,2.47f,depth*.69f),8,garage);
            if(!garage)
                for(int s=-1;s<=1;s+=2)
                    Lamp(new(s*3,2.04f,6.8f),4);
            Batch(pave).Box(new(0,.034f,depth+1.23f),new(2,.048f,2.46f));
        }

        // What is left on a table: a dried up beer, an empty glass on its side, or nothing at all.
        void Drinks(Vector3 p)
        {
            int kind=Mathf.Abs(Mathf.RoundToInt(p.x*3+p.z*5))%3;
            if(kind!=1)
            {
                var glass=p+new Vector3(-.49f,0,-.16f);
                Batch(dregs).Tube(glass,glass+Vector3.up*.03f,.067f,.071f,10);
                Batch(tumbler).Tube(glass+Vector3.up*.03f,glass+Vector3.up*.2f,.068f,.084f,10);
                Batch(dregs).Tube(glass+Vector3.up*.2f,glass+Vector3.up*.201f,.072f,.072f,10);
            }
            if(kind!=0)
            {
                var foot=p+new Vector3(.3f,.072f,.1f);
                var along=new Vector3(.14f,.013f,-.14f);
                Batch(tumbler).Tube(foot,foot+along,.065f,.084f,10);
                Batch(dregs).Tube(foot+along,foot+along*1.005f,.07f,.07f,10);
                Batch(dregs).Tube(p+new Vector3(.52f,0,-.13f),p+new Vector3(.52f,.002f,-.13f),.11f,.1f,9);
            }
        }

        void Takeaway()
        {
            Batch(warm).Box(new(0,2.82f,-.32f),new(8.42f,.045f,.09f));
            // One empty cup on the counter.
            var cup=new Vector3(1.5f,1.16f,-.55f);
            Batch(red).Tube(cup,cup+new Vector3(.2f,.05f,-.09f),.096f,.15f,6);
            Batch(dregs).Tube(cup+new Vector3(.2f,.05f,-.09f),cup+new Vector3(.202f,.0505f,-.091f),.13f,.13f,6);
            Bin(4,-3.6f);
        }
    }
}
