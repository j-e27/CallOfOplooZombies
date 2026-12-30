using UnityEngine;

public sealed partial class WatchView
{
    internal sealed partial class SchoolRoute
    {
        // Keep the footprint solid for navigation. Set the lower wall back to make
        // space for real display furniture, visible from both ends of the street.
        void DisplayShell(float w,float d,float h,Material wall)
        {
            Solid(new(0,h/2,d/2),new(w,h,d));
            Batch(wall).Box(new(0,h/2,(d+3)/2),new(w,h,d-3));
            Batch(wall).Box(new(0,(h+3)/2,1.5f),new(w,h-3,3));
            Batch(concrete).Box(new(0,1.5f,2.95f),new(w-.1f,3,.08f));
            Batch(slate).Box(new(0,.1f,1.5f),new(w,.2f,3));
            foreach(int s in new[]{-1,1})
                Batch(wall).Box(new(s*(w/2-.09f),1.5f,1.5f),new(.18f,3,3));
        }

        void DisplayFrame(float x,float y,float w,float h,float z=-.1f)
        {
            foreach(int s in new[]{-1,1})
            {
                Batch(cream).Box(new(x+s*w/2,y,z),new(.1f,h,.14f));
                Batch(cream).Box(new(x,y+s*h/2,z),new(w+.1f,.1f,.16f));
            }
            Batch(iron).Box(new(x,y+h*.29f,z),new(w,.055f,.09f));
        }

        void BikeDisplay(float x,int i)
        {
            var paint=i%3==0?blue:i%2==0?red:gold;
            Batch(slate).Box(new(x,.44f,-.41f),new(1.9f,.56f,.44f));
            Bicycle(x,-.43f,paint,.68f);
            for(int j=-1;j<=1;j++)
            {
                var hub=new Vector3(x+j*.57f,2.19f,-.37f);
                Batch(cream).Ring(hub,Vector3.back,.249f,.219f,0,360,.034f);
                Batch(paint).Tube(hub,hub+Vector3.up*.63f,.012f,.012f);
            }
        }

        void Bar()
        {
            Batch(brick).Box(new(0,1.52f,0),new(2.7f,3.04f,.16f));
            Batch(cream).Box(new(0,.37f,0),new(10,.5f,.14f));
            Batch(cream).Box(new(0,2.8f,0),new(10,.46f,.14f));
            for(int s=-1;s<=1;s+=2)
            {
                Batch(brick).Box(new(s*4.6f,1.5f,0),new(.8f,3,.14f));
                float x=s*2.8f;
                Batch(rust).Box(new(x,.64f,1.22f),new(3.4f,1,.62f));
                Batch(tan).Box(new(x,1.16f,1.22f),new(3.5f,.09f,.76f));
                Batch(gold).Tube(new(x,1.19f,1),new(x,1.61f,1),.061f,.05f);
                Batch(gold).Box(new(x,1.57f,1),new(.44f,.07f,.11f));
                for(int row=0;row<3;row++)
                {
                    float y=1.22f+row*.43f;
                    Batch(rust).Box(new(x,y,2.65f),new(3.5f,.06f,.46f));
                    for(int j=-6;j<=6;j++)
                    {
                        var p=new Vector3(x+j*.225f,y+.03f,2.5f);
                        var glass=Batch((j+row)%3==0?green:rust);
                        glass.Tube(p,p+Vector3.up*.23f,.077f,.066f);
                        glass.Tube(p+Vector3.up*.23f,p+Vector3.up*.34f,.038f,.032f);
                        Batch(tan).Box(p+new Vector3(0,.125f,-.07f),new(.092f,.094f,.012f));
                    }
                }
                foreach(float dx in new[]{-.86f,.86f})
                {
                    Batch(iron).Tube(new(x+dx,.18f,.42f),new(x+dx,.84f,.42f),.055f,.04f);
                    Batch(red).Tube(new(x+dx,.84f,.42f),new(x+dx,.95f,.42f),.23f,.23f,12);
                    Batch(gold).Tube(new(x+dx,2.12f,.85f),new(x+dx,2.38f,.85f),.27f,.07f,12);
                    Batch(iron).Tube(new(x+dx,2.38f,.85f),new(x+dx,3,.85f),.02f,.02f);
                }
            }
        }

        void SnackCounter()
        {
            Batch(red).Box(new(0,.59f,.69f),new(9.8f,1,.95f));
            Batch(stone).Box(new(0,1.12f,.69f),new(9.8f,.1f,1.1f));
            Batch(cream).Box(new(0,2.84f,0),new(10,.36f,.18f));
            foreach(int s in new[]{-1,1})
            {
                Batch(cream).Box(new(4.73f*s,1.5f,0),new(.54f,3,.18f));
                Batch(iron).Box(new(2.5f*s,1.93f,2.52f),new(3.8f,1.32f,.11f));
                Name(s<0?"FRIET   2,50\nSPECIAAL   3,50":"KROKET   2,25\nFRIKANDEL   2,25",2.5f*s,1.96f,2.43f,.048f);
                for(int j=0;j<4;j++)
                {
                    var p=new Vector3(s*(2.9f+.29f*j),1.17f,.56f);
                    Batch(j%2==0?gold:red).Tube(p,p+Vector3.up*.32f,.081f,.058f);
                    Batch(cream).Tube(p+Vector3.up*.32f,p+Vector3.up*.4f,.052f,.015f);
                }
                Batch(slate).Box(new(s*1.6f,1.38f,.62f),new(.65f,.43f,.25f));
                Batch(teal).Box(new(s*1.6f,1.4f,.48f),new(.57f,.31f,.04f));
            }
        }

        void Workshop()
        {
            foreach(int s in new[]{-1,1})
            {
                Batch(brick).Box(new(s*4.33f,1.5f,0),new(1.34f,3,.17f));
                Batch(blue).Box(new(s*1.33f,1.56f,1.42f),new(.23f,2.84f,.31f));
                Batch(gold).Box(new(s*.94f,.87f,1.42f),new(.92f,.14f,.22f));
            }
            Batch(red).Box(new(-2.39f,1,1.78f),new(1.32f,1.6f,.63f));
            for(int i=0;i<6;i++) Batch(cream).Box(new(-2.39f,.64f+i*.21f,1.45f),new(1.16f,.04f,.07f));
            for(int i=0;i<5;i++) Batch(iron).Tube(new(2.36f,.21f+i*.25f,1.4f),new(2.36f,.44f+i*.25f,1.4f),.54f,.54f,16);
            Batch(blue).Box(new(0,2.51f,1.42f),new(2.5f,.21f,.31f));
            Name("JOOSTEN",0,2.51f,1.25f,.044f);
        }

        void WaitingRoom()
        {
            Batch(tan).Box(new(-5.46f,1.5f,0),new(6.08f,3,.18f));
            Batch(tan).Box(new(3,.45f,0),new(11,.63f,.18f));
            Batch(tan).Box(new(8.13f,1.5f,0),new(.74f,3,.18f));
            Batch(cream).Box(new(-.74f,.79f,1),new(3.2f,1.16f,.74f));
            Batch(teal).Box(new(-.74f,1.18f,1),new(3.22f,.13f,.78f));
            Batch(iron).Box(new(-.74f,1.56f,1.16f),new(.64f,.41f,.1f));
            Batch(teal).Box(new(-.74f,2,2.78f),new(2.84f,.58f,.08f));
            Name("BALIE",-.74f,2,2.72f,.06f);
            for(int i=0;i<6;i++)
            {
                float x=1.55f+i*1.02f;
                Batch(teal).Box(new(x,.72f,1.54f),new(.78f,.11f,.68f));
                Batch(teal).Box(new(x,1.09f,1.83f),new(.78f,.76f,.11f));
                Batch(iron).Box(new(x,.43f,1.54f),new(.09f,.5f,.09f));
                if(i%2==0) Batch(i==2?blue:green).Box(new(x,2,2.78f),new(.92f,.65f,.06f));
            }
        }
    }
}
