using UnityEngine;

public sealed partial class WatchView
{
    internal sealed partial class SchoolRoute
    {
        readonly Material worn=Finish(new(.275f,.26f,.25f),"Asphalt"),
            rubber=Finish(new(.27f,.36f,.36f),"Asphalt"),
            ochre=Finish(new(.50f,.34f,.23f),"Asphalt");

        // Play floor that has torn loose, down to the asphalt below it.
        void Torn(float x,float z,float size,float top)
        {
            for(int i=0;i<3;i++)
            {
                var p=new Vector3(x+size*.55f*Mathf.Cos(x+i*2.3f),top-.01f,z+size*.5f*Mathf.Sin(z+i*2.3f));
                Batch(worn).Tube(p,p+Vector3.up*(.0115f+i*.0007f),size*(.8f-.14f*i),size*(.8f-.14f*i),7);
            }
        }

        void Bin(float x,float z)
        {
            Block(green,new(x,.58f,z),new(.57f,1.08f,.48f));
            Batch(iron).Box(new(x,.92f,z-.25f),new(.44f,.18f,.035f));
            Batch(slate).Box(new(x,1.13f,z),new(.62f,.09f,.53f));
            Batch(cream).Box(new(x,.62f,z-.25f),new(.19f,.17f,.042f));
        }

        readonly Material lampGreen=Finish(new(.105f,.23f,.19f),"Graphite");

        void Beech(Vector3 centre,float width,float height,float depth)
        {
            var rng=new System.Random(135);
            var leaves=new HouseVerge.Batch();
            Block(hedge,centre,new(width,height,depth));
            for(int i=0;i<Mathf.Max(width,depth)*125;i++)
            {
                float t=(float)rng.NextDouble()-.5f;
                float u=(float)rng.NextDouble()-.5f;
                var n=i%3==0?Vector3.up:i%3==1?Vector3.forward:Vector3.back;
                var p=n==Vector3.up?new Vector3(t*width,height/2,u*depth):new Vector3(t*width,u*height,n.z*depth/2);
                if(depth>width && n!=Vector3.up)
                {
                    p=new Vector3(n.z*width/2,u*height,t*depth);
                    n=Vector3.right*n.z;
                }
                if(i%9==4)
                {
                    // And the two ends.
                    float s=i%2==0?1:-1;
                    n=depth>width?Vector3.forward*s:Vector3.right*s;
                    p=depth>width?new(t*width,u*height,s*depth/2):new(s*width/2,u*height,t*depth);
                }
                leaves.Clip(centre+p,n,.19f,rng);
            }
            var foliage=VillageSurface("OplooFoliageHedge");
            leaves.Attach(frame,"Beech",HouseVerge.LeafMaterial(foliage,3,new(1.23f,.84f,.55f)));
        }

        void VloetwegVerge()
        {
            Frame("Vloetweg verge",LocalStart,143.13f);
            foreach(int x in new[]{26,34,39,50,57,62,74,84,93,112,119,145})
            {
                Planting(new(x,.069f,4.18f),3.08f,.91f,x);
                Tree(x,4.18f,.76f);
                for(int j=0;j<3;j++)
                {
                    float a=j*Mathf.PI*2/3;
                    var p=new Vector3(x+.31f*Mathf.Cos(a),0,4.18f+.31f*Mathf.Sin(a));
                    Batch(plank).Tube(p,p+Vector3.up*1.42f,.032f,.03f);
                    Batch(iron).Tube(p+Vector3.up*1.3f,new(x,1.3f,4.18f),.014f,.014f);
                }
            }
            Frame("Deken Schmerlingstraat lantern",LocalAlong(28.3f,-4.76f),-36.87f);
            var pole=Batch(lampGreen);
            void Stem(float lo,float hi,float r,float end)=>pole.Tube(Vector3.up*lo,Vector3.up*hi,r,end,12);
            Stem(0,.64f,.125f,.093f);
            Stem(.64f,3.37f,.074f,.052f);
            Solid(new(0,1.7f,0),new(.16f,3.4f,.16f));
            Stem(3.21f,3.4f,.09f,.23f);
            Batch(warm).Tube(Vector3.up*3.4f,Vector3.up*4.04f,.206f,.35f,6);
            Stem(4.04f,4.1f,.42f,.42f);
            Stem(4.1f,4.31f,.42f,.07f);
            Stem(4.31f,4.43f,.064f,.021f);
            for(int i=0;i<6;i++)
            {
                var v=Quaternion.Euler(0,60*i,0)*Vector3.right;
                pole.Tube(Vector3.up*3.4f+v*.206f,Vector3.up*4.04f+v*.35f,.018f,.018f);
            }
            Lamp(new(0,3.62f,0),8);
            var enamel=Finish(new(.07f,.21f,.44f),"Render");
            void Board(string title,float y,float width,float height,float yaw)
            {
                Frame(title,LocalAlong(28.3f,-4.76f),yaw);
                float x=width*.5f+.045f;
                Batch(cream).Box(new(x,y,0),new(width,height,.062f));
                foreach(int s in new[]{-1,1})
                {
                    Batch(enamel).Box(new(x,y,s*.035f),new(width-.047f,height-.047f,.018f));
                    var label=Sign(frame,new(x,y,s*.05f),title,.028f,Color.white);
                    if(s>0) label.transform.localRotation=Quaternion.Euler(0,180,0);
                }
            }
            Board("Deken\nSchmerlingstraat",2.84f,1.69f,.48f,-36.87f);
            Board("Vloetweg",2.42f,1.01f,.31f,53.13f);
        }

        void MonumentSquare()
        {
            Batch(pave).Box(new(0,.049f,0),new(7.6f,.054f,7.77f));
            // Follow the curved walk with a pair of planted borders.
            for(int i=0;i<8;i++)
            {
                float z=-3.48f+i*.91f;
                float bend=.38f*Mathf.Sin(i*.86f);
                const float inner=2.28f;
                for(int s=-1;s<=1;s+=2)
                {
                    float edge=inner+s*bend;
                    Planting(new(s*(3.52f+edge)*.5f,.088f,z),3.52f-edge,.916f,123+2*i+s);
                }
            }
            Tree(-3.04f,1.82f,.92f);
            Tree(2.96f,2.49f,.92f);
            Lamp(new(.55f,.75f,-2.05f),6);
            // Round lights in the pavement.
            foreach(var (x,z) in new[]{(-1.75f,-1.3f),(1.75f,-1.3f),(0,2.1f)})
            {
                Batch(iron).Tube(new(x,.076f,z),new(x,.083f,z),.12f,.12f,16);
                Batch(stone).Tube(new(x,.083f,z),new(x,.086f,z),.088f,.088f,16);
            }
            // The name stands beside the step, so that the throne itself stays in view.
            Block(slate,new(-1.24f,.235f,-1.82f),new(1.06f,.32f,.07f));
            Name("DE WIELERTROON",-1.24f,.29f,-1.858f,.018f);
            Name("JAN, PIET EN FONS VAN KATWIJK",-1.24f,.165f,-1.858f,.0096f);
        }

        void Drain(float x,float z,float y)
        {
            Batch(slate).Box(new(x,y,z),new(.71f,.009f,.41f));
            for(int j=-4;j<=4;j++)
                Batch(iron).Box(new(x+j*.072f,y+.006f,z),new(.039f,.007f,.34f));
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
            Torn(6.4f,-3.7f,.8f,.078f);
            Torn(9.9f,-6.5f,.95f,.078f);
            Torn(-6.1f,-9.1f,.7f,.078f);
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
            Bin(-15.27f,-10.03f);
        }

        void PlayCourt()
        {
            Batch(rubber).Box(new(-4.5f,.072f,-4.42f),new(10,.008f,7.22f));
            Batch(ochre).Box(new(5,.072f,-4.37f),new(8.82f,.008f,7.12f));
            Torn(-7.3f,-2.2f,.9f,.076f);
            Torn(-1.6f,-6.4f,1.1f,.076f);
            Torn(7.4f,-3.9f,.85f,.076f);
            Torn(3.1f,-6.9f,.7f,.076f);
            for(int s=-1;s<=1;s+=2)
            {
                Batch(cream).Box(new(-4.5f,.079f,-4.42f+s*3.28f),new(9.46f,.005f,.086f));
                Batch(cream).Box(new(-4.5f+s*4.68f,.079f,-4.42f),new(.086f,.005f,6.53f));
            }
            for(int i=0;i<28;i++)
            {
                float a=i*Mathf.PI/14;
                var r=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                Batch(cream).Box(new Vector3(-4.5f,.079f,-4.42f)+r*2.16f,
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
