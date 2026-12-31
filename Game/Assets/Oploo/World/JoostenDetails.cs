using UnityEngine;

public sealed partial class WatchView
{
    internal sealed partial class SchoolRoute
    {
        readonly Material liftPaint=Finish(new(.19f,.32f,.425f),"Graphite"),
            toolRed=Finish(new(.58f,.185f,.13f),"Graphite"),
            safetyYellow=Finish(new(.82f,.62f,.22f),"Render"),
            workshopFloor=Finish(new(.49f,.5f,.49f),"Render"),
            wallPaint=Finish(new(.82f,.81f,.75f),"MillBase"),
            graphite=Finish(new(.19f,.21f,.226f),"Graphite"),
            lcd=Finish(new(.085f,.218f,.27f),"Graphite",.58f);

        void WorkshopLining(float side)
        {
            // Painted blockwork with a washable dado and a narrow petrol-blue stripe.
            void Course(Material m,float y,float h)
            {
                Batch(m).Box(new(4.775f*side,y,4.5f),new(.048f,h,8.62f));
                Batch(m).Box(new(2.89f*side,y,8.78f),new(3.75f,h,.052f));
            }
            Course(wallPaint,2.52f,2.34f);
            Course(liftPaint,1.295f,.11f);
            Course(workshopFloor,.72f,1.04f);
            Course(graphite,.129f,.14f);
            for(int i=1;i<5;i++)
                Batch(slate).Box(new(side*2.9f,.066f,i*1.74f),new(3.68f,.003f,.019f));
            // Worn twin tyre tracks alongside the inspection lane.
            for(int j=0;j<4;j++)
                Batch(worn).Box(new(side*.79f,.067f,1.52f+1.61f*j),new(.155f,.003f,1.27f+.04f*j));
            Lamp(new(2*side,3.43f,5.6f),5,true,3.8f);
        }

        void PaymentIsland()
        {
            Block(graphite,new(1.64f,.824f,2.47f),new(1.46f,1.49f,1.85f));
            Batch(toolRed).Box(new(1.64f,1.58f,2.47f),new(1.51f,.086f,1.91f));
            for(int i=0;i<22;i++)
                Batch(alloyTrim).Box(new(1.64f,.22f+i*.059f,1.53f),new(1.31f,.047f,.057f));
            foreach(float x in new[]{.94f,2.34f})
                foreach(float z in new[]{1.55f,3.35f})
                    Block(graphite,new(x,1.62f,z),new(.069f,3.06f,.069f));
            Batch(clearGlass).Box(new(1.64f,2.35f,1.56f),new(1.38f,1.41f,.026f));
            Batch(cream).Box(new(1.63f,1.78f,2.66f),new(1.04f,.32f,.77f));
            Block(cream,new(2.74f,.71f,1.92f),new(.63f,1.23f,.69f));
            Block(iron,new(2.74f,1.57f,1.94f),new(.62f,.72f,.62f));
            Batch(cream).Box(new(2.74f,1.94f,1.56f),new(.68f,.13f,.29f));
            Sign(frame,new(2.74f,1.94f,1.41f),"Betaalautomaat",.012f,Color.black);
            for(int i=0;i<3;i++)
            {
                Batch(toolRed).Box(new(2.74f,1.1f-i*.24f,1.564f),new(.31f,.045f,.017f));
                for(int j=0;j<3;j++)
                    Batch(slate).Box(new(2.74f,1.04f-i*.24f-j*.036f,1.564f),new(.252f,.011f,.017f));
            }
        }

        void PaymentTerminal()
        {
            // Faceplate coordinates are scaled together on the narrow pedestal.
            void Part(Material surface,float x,float y,float z,float width,float height,float depth)
                =>Batch(surface).Box(new(2+x,y,z),new(width,height,depth));
            Part(graphite,0,1.32f,1.465f,1.08f,1.38f,.12f);
            Part(alloy,0,1.325f,1.394f,1.016f,1.305f,.035f);
            Part(iron,0,1.948f,1.289f,1.13f,.069f,.39f);
            Part(white,0,1.906f,1.19f,.89f,.012f,.056f);
            foreach(int s in new[]{-1,1})
            {
                Part(graphite,s*.515f,1.55f,1.32f,.036f,.79f,.21f);
                for(int j=0;j<3;j++)
                {
                    var p=new Vector3(2+s*.464f,.749f+j*.537f,1.379f);
                    Batch(slate).Tube(p,p-Vector3.forward*.018f,.012f,.012f);
                }
            }

            Part(iron,0,1.647f,1.364f,.832f,.411f,.038f);
            Part(lcd,0,1.647f,1.339f,.77f,.35f,.018f);
            Sign(frame,new(2,1.717f,1.322f),"KIES UW POMP",.0134f,Color.white,.72f);
            for(int s=-1;s<=1;s+=2)
            {
                Part(liftPaint,s*.174f,1.575f,1.319f,.275f,.115f,.014f);
                Sign(frame,new(2+s*.174f,1.579f,1.304f),s<0?"1":"2",.018f,Color.white,.72f);
            }

            // Recessed keypad, shaped privacy shields and coloured function keys.
            Part(graphite,-.17f,1.177f,1.336f,.465f,.445f,.081f);
            foreach(float x in new[]{-.398f,.057f})
                Part(iron,x,1.176f,1.253f,.028f,.444f,.201f);
            for(int row=0;row<4;row++)
            {
                float y=1.327f-row*.099f;
                for(int col=0;col<4;col++)
                {
                    float x=-.318f+col*.098f;
                    var m=col<3?stone:row==0?toolRed:row==1?safetyYellow:row==2?slate:green;
                    Part(m,x,y,1.277f,.081f,.079f,.043f);
                    if(col<3 && (row<3 || col==1))
                        Sign(frame,new(2+x,y,1.25f),row==3?"0":(row*3+col+1).ToString(),.009f,Color.black);
                }
            }
            Part(iron,.273f,1.235f,1.34f,.318f,.314f,.086f);
            for(int i=0;i<4;i++)
                Batch(ivory).Ring(new(2.18f,1.24f,1.289f),Vector3.back,.066f+i*.049f,.052f+i*.049f,-34,34,.007f);
            Part(graphite,.27f,1.002f,1.321f,.335f,.117f,.124f);
            Part(bikeTyre,.27f,1.006f,1.25f,.265f,.035f,.023f);
            Part(green,.27f,1.039f,1.25f,.238f,.012f,.024f);
            Part(iron,0,.794f,1.328f,.516f,.076f,.108f);
            Part(bikeTyre,0,.804f,1.267f,.442f,.027f,.025f);
            Part(ivory,-.371f,.798f,1.367f,.198f,.095f,.012f);
            Sign(frame,new(1.629f,.798f,1.355f),"BON",.011f,Color.black);
            for(int j=0;j<5;j++)
                Part(slate,0,.459f+j*.032f,1.501f,.7f,.012f,.025f);
        }
    }
}
