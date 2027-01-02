using UnityEngine;

public sealed partial class WatchView
{
    internal sealed partial class SchoolRoute
    {
        Transform evacuation;

        void Blauwstraat()
        {
            // The western plots sit beyond the Survival hedge. Leave the chapel
            // and the school crossing visible from the full length of the road.
            foreach(int z in new[]{-214,-237,-253})
            {
                Frame("Blauwstraat homes",new(-262,0,z),-90);
                Building(11,9,5.6f,z==-237?cream:brick);
                Roof(11,9,5.6f,z==-253?slate:clay);
                Home(-z-194,9);
                Batch(pave).Box(new(0,.044f,-3.3f),new(1.63f,.05f,6.6f));
                for(int s=-1;s<=1;s+=2)
                {
                    Window(3.35f*s,1.46f,2.38f,1.77f);
                    Window(3.35f*s,4.27f,1.39f,1.58f);
                    Hedge(new(3.45f*s,.48f,-3.24f),new(4.44f,.9f,.68f));
                    Flowers(3.45f*s,.21f,-3.96f,2.7f);
                }
                Window(0,4.27f,1.42f,1.58f);
            }
            Frame("Blauwstraat verges",Vector3.zero);
            foreach(int z in new[]{-202,-226,-245,-263,-281})
            {
                Tree(-267,z);
                Tree(-257,z);
                for(int j=-2;j<=2;j++)
                {
                    float h=.46f+.11f*(j+2);
                    Bush(new(-257.15f,.03f,z+j*.56f),new(.46f,h,.42f),.12f);
                }
            }
            // Stagger the hedgerows to keep side routes around the school open.
            for(int i=0;i<4;i++)
            {
                Hedge(new(-244,.46f,-204-i*6),new(.72f,.88f,3.8f));
                Flowers(-242.53f,.25f,-205-i*6,1.64f);
            }
            Shed(-263,-285);
            Fence(-266,-288,13);
            Frame("Parish meadow",new(-141,0,-243),143.13f);
            for(int i=0;i<4;i++)
            {
                Fence(i*10,3*Mathf.Sin(i),7.4f);
                Tree(i*10+2,5);
            }
        }

        void Evacuation()
        {
            Frame("Vloetweg evacuation",LocalStart,143.13f);
            evacuation=frame;
            Faults(FaultSites);
            Park(55.8f,11.3f,68,new(.31f,.37f,.41f),true,abandoned:true);
            Park(91.4f,8.35f,-55,new(.54f,.56f,.59f),abandoned:true);
            // Both came off the road and stopped against the hedge of a front garden.
            foreach(float x in new[]{60.3f,86.9f}) Hedge(new(x,.62f,8.7f),new(2.44f,1.24f,.6f));
            // A dropped medical kit and scattered dressings outside the practice.
            Block(red,new(130,.27f,7.88f),new(.65f,.4f,.42f));
            Batch(cream).Box(new(130,.27f,7.65f),new(.23f,.065f,.02f));
            Batch(cream).Box(new(130,.27f,7.65f),new(.065f,.24f,.02f));
            for(int i=0;i<12;i++)
            {
                float a=i*2.39f;
                Batch(cream).Box(new(129.4f+Mathf.Sin(a),.081f,8.4f+i*.41f),
                    new(.18f*Mathf.Cos(a),0,.18f*Mathf.Sin(a)),Vector3.up*.005f,
                    new(-.086f*Mathf.Sin(a),0,.086f*Mathf.Cos(a)));
            }
            // Halfway down the bare lane, as cover. Both sides stay wide enough to pass.
            Frame("Blauwstraat wreck",new(-246.6f,0,-232));
            frame.SetParent(evacuation,true);
            Park(0,0,163,new(.36f,.41f,.45f),abandoned:true);
            Frame("Deken upheaval",LocalAlong(46.67f,-17),180);
            frame.SetParent(evacuation,true);
            Faults(new (int,int)[]{(7,1),(16,-1),(25,1),(34,-1),(43,1),(52,-1),(62,1),(72,-1)});
        }
    }
}
