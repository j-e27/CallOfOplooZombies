using UnityEngine;

public sealed partial class WatchView
{
    internal sealed partial class SchoolRoute
    {
        readonly Material buff=Finish(new(.80f,.72f,.55f),"MillBase"),
            chestnut=Finish(new(.68f,.50f,.39f),"MillBase"),
            forest=Finish(new(.15f,.31f,.24f),"Graphite"),
            ivory=Finish(new(.80f,.77f,.69f),"Graphite"),
            salmon=Finish(new(.60f,.30f,.25f),"Render");

        void MatthiasEntrance()
        {
            // Seven bays, with the entrance canopy beside the projecting wall.
            const float centre=-9.16f, bay=1.48f;
            for(int i=-3;i<=3;i++)
            {
                float x=centre+i*bay;
                for(int j=0;j<3;j++)
                    Batch((i+j)%2==0?chestnut:buff).Box(new(x,.81f+1.62f*j,-.74f),new(bay,1.62f,1.48f));
                if(Mathf.Abs(i)!=1) continue;
                Batch(teal).Box(new(x,2.4f,-1.51f),new(1.46f,1.59f,.14f));
                Batch(panes).Box(new(x,2.4f,-1.59f),new(1.2f,1.31f,.04f));
                windows.Add((frame.TransformPoint(x,2.4f,-1.54f),-frame.forward,1.2f,1.31f,0));
                Batch(tan).Box(new(x,1.59f,-1.57f),new(1.53f,.076f,.34f));
            }
            Solid(new(centre,2.43f,-.74f),new(7*bay,4.86f,1.48f));
            Batch(cream).Box(new(centre,4.89f,-.75f),new(10.49f,.077f,1.59f));
            Batch(slate).Box(new(centre,.14f,-1.493f),new(7*bay,.16f,.053f));
            Sign(frame,new(centre,3.98f,-1.55f),"BASISSCHOOL MATTHIAS",.087f,Color.black).fontStyle=FontStyle.Bold;
            Batch(red).Box(new(-4.84f,4.07f,-1.54f),new(.09f,.12f,.1f));
            foreach(float y in new[]{2.37f,2.67f})
                Batch(stone).Box(new(-4.56f,y,-1.52f),new(.31f,.155f,.07f));
            EntranceDoor(-2.87f,1.85f,2.69f,teal);
            Batch(iron).Box(new(-3.85f,1.44f,-.27f),new(.16f,.38f,.11f));
            Batch(stone).Box(new(-1.16f,1.07f,-.23f),new(1.42f,.059f,.1f));

            var lantern=new Vector3(-3.1f,6.1f,2.01f);
            Block(cream,lantern,new(3.2f,3.02f,3.2f));
            for(int s=-1;s<=1;s+=2)
            {
                foreach(var normal in new[]{Vector3.back,Vector3.left})
                {
                    var p=lantern+normal*1.624f+Vector3.Cross(Vector3.up,normal)*(.88f*s);
                    Batch(panes).Box(p,Vector3.Cross(Vector3.up,normal)*1.17f,Vector3.up*2.67f,normal*.06f);
                    windows.Add((frame.TransformPoint(p),frame.TransformDirection(normal),1.16f,2.66f,0));
                }
            }
            Batch(cream).Box(new(-3.1f,7.69f,2.01f),new(3.92f,.27f,3.92f));
            Batch(slate).Box(new(-3.1f,7.85f,2.01f),new(3.96f,.065f,3.96f));
            Batch(iron).Tube(new(-3.1f,7.88f,2),new(-3.1f,9.37f,2),.034f,.034f);
            Batch(gold).Box(new(-3.48f,9.16f,2),new(.76f,.31f,.04f));
        }

        void Shutter(float x,float y,float width,float height)
        {
            Batch(ivory).Box(new(x,y,-.13f),new(width,height,.19f));
            Batch(cream).Box(new(x,y+height/2,-.18f),new(width+.12f,.18f,.31f));
            for(int j=1;j<18;j++)
                Batch(stone).Box(new(x,y-height/2+height*j/18,-.235f),new(width,.015f,.024f));
            Batch(stone).Box(new(x,y-height/2,-.2f),new(width+.08f,.062f,.18f));
        }

        void Canopy()
        {
            Block(ivory,new(2,3.21f,2),new(9.78f,.41f,4.52f));
            for(int s=-1;s<=1;s+=2)
            {
                Batch(beacon).Box(new(2,3.19f+s*.114f,-.28f),new(9.78f,.096f,.043f));
                Batch(red).Box(new(2+4.9f*s,3.19f,2),new(.035f,.2f,4.5f));
                Batch(cream).Box(new(2+.85f*s,1.59f,1.54f),new(.09f,2.92f,.13f));
            }
            Batch(white).Box(new(.24f,3.21f,-.35f),new(4.37f,.55f,.08f));
            Batch(blue).Box(new(1.41f,3.21f,-.405f),new(1.94f,.48f,.04f));
            Sign(frame,new(-.69f,3.21f,-.42f),"AVIA",.095f,Color.red).fontStyle=FontStyle.BoldAndItalic;
            Sign(frame,new(1.41f,3.21f,-.44f),"XPress",.078f,Color.white).fontStyle=FontStyle.BoldAndItalic;
        }

        void JoostenHouse()
        {
            Building(9,11,6.48f,chestnut,pitched:true);
            for(int s=-1;s<=1;s+=2) Shutter(s*1.63f,5.06f,1.34f,1.71f);
            Window(1.63f,2.03f,2.71f,2.49f);
            Batch(cream).Box(new(-2.21f,1.75f,-.1f),new(1.44f,3.34f,.19f));
            // A panelled door with a light above it.
            Batch(forest).Box(new(-2.21f,1.29f,-.22f),new(1.21f,2.18f,.075f));
            foreach(float y in new[]{.72f,1.72f}) Batch(lampGreen).Box(new(-2.21f,y,-.262f),new(.86f,.76f,.02f));
            Batch(panes).Box(new(-2.21f,2.9f,-.22f),new(1.21f,.88f,.075f));
            windows.Add((frame.TransformPoint(-2.21f,2.9f,-.21f),-frame.forward,1.15f,.82f,0));
            Batch(iron).Box(new(-2.21f,.3f,-.27f),new(1.18f,.2f,.03f));
            Batch(stone).Box(new(-1.72f,1.22f,-.29f),new(.05f,.3f,.07f));
            Block(stone,new(-2.21f,.13f,-.36f),new(1.76f,.16f,.67f));
            Block(brick,new(1.42f,.33f,-.46f),new(5.42f,.58f,.78f));
            foreach(float x in new[]{-.65f,3.51f})
            {
                Batch(rust).Tube(new(x,.57f,-.47f),new(x,1.58f,-.47f),.048f,.036f);
                // Clipped into a ball, with a core that closes the gaps.
                Batch(hedge).Tube(new(x,1.38f,-.47f),new(x,1.72f,-.47f),.18f,.33f,10);
                Batch(hedge).Tube(new(x,1.72f,-.47f),new(x,2.03f,-.47f),.33f,.14f,10);
                Bush(new(x,1.71f,-.47f),Vector3.one*.42f,.075f,-1);
            }
            // Low tiled link behind the pumps between house and workshop.
            Block(brick,new(-7.45f,1.68f,6.98f),new(5.9f,3.36f,5.56f));
            Batch(clay).Slope(new(-10.49f,3.34f,3.94f),new(-4.5f,3.34f,3.94f),
                new(-4.5f,4.33f,9.78f),new(-10.49f,4.33f,9.78f));
            Batch(cream).Box(new(-7.45f,3.37f,3.96f),new(6,.17f,.19f));
            Gable(9,11,6.48f,3.68f,roundWindow:false);
        }
    }
}
