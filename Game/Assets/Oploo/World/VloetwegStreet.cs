using UnityEngine;

public sealed partial class WatchView
{
    internal sealed partial class SchoolRoute
    {
        readonly Material worn=Finish(new(.275f,.26f,.25f),"Asphalt"),
            rubber=Finish(new(.25f,.51f,.54f),"Render"),
            ochre=Finish(new(.84f,.42f,.14f),"Render");

        void Bin(float x,float z)
        {
            Block(green,new(x,.58f,z),new(.57f,1.08f,.48f));
            Batch(iron).Box(new(x,.92f,z-.25f),new(.44f,.18f,.035f));
            Batch(slate).Box(new(x,1.13f,z),new(.62f,.09f,.53f));
            Batch(cream).Box(new(x,.62f,z-.25f),new(.19f,.17f,.042f));
        }

        void StopDetails()
        {
            for(int s=-1;s<=1;s+=2)
            {
                Block(clearGlass,new(2.42f*s,1.32f,.18f),new(.045f,2.52f,1.92f));
                for(int j=0;j<7;j++)
                    Batch(cream).Box(new(2.42f*s,1.24f,j*.25f-.58f),new(.057f,.056f,.13f));
            }
            Block(iron,new(-3.16f,1.67f,.42f),new(.089f,3.33f,.089f));
            Batch(gold).Box(new(-3.16f,2.86f,.36f),new(.89f,.99f,.098f));
            Batch(blue).Box(new(-3.16f,2.94f,.29f),new(.76f,.64f,.05f));
            Name("BUS\n23",-3.16f,2.96f,.25f,.042f);
            Batch(blue).Box(new(1.54f,1.34f,1.03f),new(1.09f,1.28f,.095f));
            Batch(white).Box(new(1.54f,1.34f,.97f),new(1.02f,1.21f,.03f));
            Batch(teal).Box(new(1.54f,1.34f,.94f),new(.96f,1.15f,.03f));
            Name("OPLOO\nFIETST\n\nROUTE 23",1.54f,1.41f,.916f,.028f);
            for(int i=-12;i<=12;i++)
                Batch(tan).Box(new(.23f*i,.075f,-1.56f),new(.074f,.02f,.35f));
            Bin(3.12f,1.06f);
            Bicycle(-4.83f,1.43f,blue);
        }

        void MonumentSquare()
        {
            Batch(pave).Box(new(0,.047f,0),new(7.7f,.07f,7.86f));
            for(int i=0;i<32;i++)
            {
                float a=i*Mathf.PI/16;
                var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var edge=Vector3.Cross(Vector3.up,dir);
                Batch(i%4==0?tan:brick).Box(dir*2.88f+Vector3.up*.085f,
                    edge*.54f,Vector3.up*.014f,dir*.31f);
            }
            for(int s=-1;s<=1;s+=2)
            {
                float x=s*3.22f;
                Block(stone,new(x,.26f,.36f),new(.83f,.4f,3.2f));
                Batch(hedge).Box(new(x,.54f,.36f),new(.76f,.26f,3.11f));
                for(int i=0;i<13;i++)
                {
                    var p=new Vector3(x+.14f*(i%2),.67f,-1.03f+.23f*i);
                    Batch(i%2==0?gold:red).Tube(p,p+Vector3.up*.14f,.07f,.13f,6);
                }
                var spot=new Vector3(1.7f*s,.1f,-2.16f);
                Batch(iron).Tube(spot,spot+Vector3.up*.08f,.21f,.19f,12);
                Batch(warm).Tube(spot+Vector3.up*.08f,spot+Vector3.up*.095f,.155f,.155f,12);
                Lamp(spot+Vector3.up*.35f,4);
            }
            Block(stone,new(0,.15f,0),new(4.56f,.2f,3.77f));
            Block(slate,new(0,.43f,-1.8f),new(1.75f,.5f,.14f));
            Name("DE WIELERTROON",0,.44f,-1.88f,.032f);
            Block(rust,new(0,.56f,3.31f),new(2.5f,.12f,.58f));
            Batch(rust).Box(new(0,.93f,3.54f),new(2.5f,.38f,.085f));
            foreach(float x in new[]{-.87f,.87f})
                Batch(iron).Box(new(x,.59f,3.49f),new(.1f,1.03f,.12f));
        }

        void Drain(float x,float z,float y)
        {
            Batch(slate).Box(new(x,y,z),new(.71f,.009f,.41f));
            for(int j=-4;j<=4;j++)
                Batch(iron).Box(new(x+j*.072f,y+.006f,z),new(.039f,.007f,.34f));
        }

        void RoadWear(float length)
        {
            for(int s=-1;s<=1;s+=2)
            {
                for(int i=8;i<length-1;i+=19)
                    Drain(i,s*3.02f,.065f);
                for(int j=5;j<length-4;j+=13)
                {
                    float d=j+2*Mathf.Sin(j*3.1f+s);
                    var p=new Vector3(d,.066f,s*1.72f);
                    Batch(worn).Box(p,new(1.6f+.72f*Mathf.Cos(j),.005f,.08f));
                    for(int i=0;i<4;i++)
                    {
                        var next=p+new Vector3(.3f,.0f,.29f*Mathf.Sin(i+j));
                        Batch(worn).Box((next+p)*.5f,next-p,Vector3.up*.004f,Vector3.forward*.03f);
                        p=next;
                    }
                }
            }
        }

        void Forecourt()
        {
            for(int i=0;i<2;i++)
            {
                float x=i*5-.55f;
                Batch(concrete).Box(new(x,.14f,2.31f),new(1.84f,.12f,3.66f));
                Batch(white).Box(new(x,1.73f,1.53f),new(.82f,.35f,.036f));
                Batch(iron).Box(new(x,1.73f,1.5f),new(.78f,.3f,.032f));
                Batch(red).Box(new(x,2.33f,2),new(.69f,.47f,.18f));
                Name((i+1).ToString(),x,2.33f,1.89f,.074f);
                for(int s=-1;s<=1;s+=2)
                {
                    Batch(white).Box(new(x,3.014f,2+1.31f*s),new(2.95f,.049f,.27f));
                    var p=new Vector3(x+s*.68f,.16f,.69f);
                    Solid(p+Vector3.up*.48f,new(.19f,.96f,.19f));
                    for(int j=0;j<4;j++)
                        Batch(j%2==0?red:cream).Tube(p+Vector3.up*(j*.23f),p+Vector3.up*((j+1)*.23f),.098f,.098f,10);
                }
            }
            Batch(white).Box(new(2,1.23f,1.46f),new(.81f,.42f,.04f));
            Sign(frame,new(2,1.23f,1.43f),"PIN",.05f,Color.black);
            for(int i=-1;i<=1;i++)
                for(int s=-1;s<=1;s+=2)
                {
                    float x=2+i*5+s*.76f;
                    Batch(worn).Box(new(x,.081f,4.6f),new(.135f,.004f,4.5f+i*.54f));
                    Drain(x,7.75f,.081f);
                }
            Block(slate,new(-10.2f,.81f,2.24f),new(.85f,1.5f,.62f));
            Batch(red).Box(new(-10.2f,1.47f,2.24f),new(.96f,.57f,.72f));
            Name("LUCHT",-10.2f,1.47f,1.86f,.031f);
            Batch(iron).Ring(new(-10.2f,.75f,1.9f),Vector3.back,.38f,.32f,0,360,.11f);
        }

        void SchoolYard()
        {
            Batch(rubber).Box(new(8,.074f,-5.05f),new(6,.008f,4.8f));
            Batch(ochre).Box(new(-9,.074f,-8.25f),new(10,.008f,3.43f));
            for(int i=0;i<7;i++)
            {
                var p=new Vector3(-12.6f+1.18f*i,.08f,-8.26f+.6f*Mathf.Sin(i*2));
                Batch(i%2==0?blue:teal).Tube(p,p+Vector3.up*.01f,.51f,.51f,16);
                Batch(cream).Tube(p+Vector3.up*.01f,p+Vector3.up*.015f,.33f,.33f,16);
            }
            // Cycle shelter at the right edge of the yard.
            for(int i=0;i<3;i++)
                Block(teal,new(5.2f+4.33f*i,1.34f,-9.41f),new(.13f,2.62f,.13f));
            Block(teal,new(9.53f,2.72f,-8.81f),new(9.38f,.17f,1.95f));
            Batch(gold).Box(new(9.53f,2.72f,-9.82f),new(9.45f,.22f,.13f));
            Block(iron,new(-4.68f,1.19f,-10.65f),new(.14f,2.26f,.14f));
            Batch(teal).Box(new(-4.68f,1.81f,-10.72f),new(1.83f,1.15f,.14f));
            Name("MATTHIAS\nSCHOOLPLEIN",-4.68f,1.84f,-10.81f,.038f);
            Bin(-15.27f,-10.03f);
        }

        void PlayCourt()
        {
            Batch(rubber).Box(new(-4.5f,.072f,-4.42f),new(10,.008f,7.22f));
            Batch(ochre).Box(new(5,.072f,-4.37f),new(8.82f,.008f,7.12f));
            for(int s=-1;s<=1;s+=2)
            {
                Batch(cream).Box(new(-4.5f,.079f,-4.42f+s*3.28f),new(9.46f,.005f,.086f));
                Batch(cream).Box(new(-4.5f+s*4.68f,.079f,-4.42f),new(.086f,.005f,6.53f));
            }
            for(int i=0;i<28;i++)
            {
                float a=i*Mathf.PI/14;
                var r=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                Batch(cream).Box(new Vector3(-3,.079f,-4.55f)+r*2.16f,
                    Vector3.Cross(Vector3.up,r)*.49f,Vector3.up*.005f,r*.085f);
            }
            // Rope bridge, climbing grips and raised slide platform.
            Block(teal,new(2.48f,1.61f,-4),new(4.14f,.14f,1.43f));
            for(int s=-1;s<=1;s+=2)
            {
                float z=-4+s*.66f;
                Block(rust,new(.81f,1.51f,z),new(.13f,2.96f,.13f));
                Batch(iron).Box(new(2.36f,2.58f,z),new(3.28f,.072f,.07f));
                for(int j=0;j<8;j++)
                    Batch(cream).Tube(new(.91f+j*.42f,1.68f,z),new(.91f+j*.42f,2.58f,z),.023f,.023f);
                Batch(gold).Box(new(5.4f,1.07f,-4+.43f*s),new(2.9f,-1.44f,0),new(0,.22f,0),new(0,0,.073f));
            }
            Block(blue,new(.81f,.86f,-4),new(.12f,1.62f,1.29f));
            for(int j=0;j<7;j++)
                Batch(j%2==0?red:gold).Box(new(.68f,.29f+j*.19f,-4+.33f*Mathf.Sin(j*2)),new(.17f,.09f,.19f));
            Solid(new(2.76f,.84f,-4),new(3.92f,1.54f,1.33f));
            for(int i=0;i<5;i++)
                Solid(new(4.73f+i*.48f,.78f-i*.13f,-4),new(.49f,1.51f-i*.26f,.89f));
        }
    }
}
