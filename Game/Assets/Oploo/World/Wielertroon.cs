using UnityEngine;

// The cycling throne for the Van Katwijk brothers: a seat of brushed steel between three heavy rusted
// legs, a gold racing helmet above it and railings bent from racing bikes. In metres; visitors look from -z.
public sealed partial class WatchView
{
    internal sealed partial class SchoolRoute
    {
        readonly Material brushed=Finish(new(.66f,.67f,.68f),"Graphite",.05f), burnished=Finish(new(.635f,.645f,.655f),"Graphite",.05f),
            glare=Finish(new(.69f,.70f,.712f),"Graphite",.05f), brass=Finish(new(.66f,.47f,.15f),"Graphite",.12f),
            padding=Finish(new(.045f,.042f,.04f),"Graphite"), tape=Finish(new(.86f,.83f,.75f),"Render"),
            oldTape=Finish(new(.60f,.47f,.29f),"Render"), weathered=Finish(new(.33f,.19f,.13f),"Graphite");

        // A bent tube. The ends of neighbouring pieces overlap, so no gaps show in a bend.
        void Bend(Material m,float radius,int sides,params Vector3[] points)
        {
            for(int i=1;i<points.Length;i++)
            {
                var along=(points[i]-points[i-1]).normalized*(radius*.3f);
                Batch(m).Tube(points[i-1]-along,points[i]+along,radius,radius,sides);
            }
        }
        static Vector3[] Arc(Vector3 centre,Vector3 x,Vector3 y,float from,float to,int steps)
        {
            var points=new Vector3[steps+1];
            for(int i=0;i<=steps;i++)
            {
                float angle=Mathf.Lerp(from,to,(float)i/steps)*Mathf.Deg2Rad;
                points[i]=centre+x*Mathf.Cos(angle)+y*Mathf.Sin(angle);
            }
            return points;
        }

        void Throne()
        {
            MonumentSquare();
            Block(rust,new(0,.22f,0),new(4.2f,.34f,3.42f));
            var steel=Batch(rust);
            var peak=Vector3.up*9.5f;
            steel.Tube(Vector3.up*4.38f,Vector3.up*7.52f,.82f,.02f,4);
            steel.Tube(Vector3.up*7.45f,Vector3.up*7.94f,.054f,.026f);
            for(int i=0;i<3;i++)
            {
                float a=i*Mathf.PI*2/3;
                var foot=new Vector3(Mathf.Sin(a)*2,.3f,Mathf.Cos(a)*2);
                var shoulder=Vector3.Lerp(new(foot.x,0,foot.z),peak,.43f);
                Batch(weathered).Tube(foot,shoulder,.158f,.118f,16);
                steel.Tube(shoulder,Vector3.up*4.78f,.1f,.13f,10);
                steel.Tube(shoulder,shoulder+Vector3.up*1.14f,.155f,.014f,4);
                Solid(new(foot.x,1,foot.z),new(.3f,2,.3f));
            }
            Wheel(new(0,4.3f,-.87f),.37f,rust);
            Frame("Wielertroon seat",Monument-Offset,-36.87f);
            const float Floor=.25f;
            Seat(Floor);
            Helmet(new(0,Floor+1.68f,.33f));
            foreach(int s in new[]{-1,1}) Railing(s,Floor);
        }

        void Seat(float floor)
        {
            // A rusted box carries the seat.
            for(int i=0;i<4;i++)
            {
                var turn=Quaternion.Euler(0,i*90,0);
                Vector3 Edge(float x,float y,float half)=>new Vector3(0,floor+y,.05f)+turn*new Vector3(x*half,0,-half);
                Batch(weathered).Face(Edge(-1,0,.125f),Edge(1,0,.125f),Edge(1,.445f,.185f),Edge(-1,.445f,.185f),turn*Vector3.back);
            }
            Block(brushed,new(0,floor+.455f,.03f),new(.64f,.022f,.54f));
            foreach(int s in new[]{-1,1})
            {
                Batch(weathered).Tube(new(s*.28f,floor+.44f,-.17f),new(s*.46f,floor,.02f),.016f,.016f);
                Batch(weathered).Tube(new(s*.28f,floor+.44f,.22f),new(s*.40f,floor,.44f),.016f,.016f);
            }
            // The back: one tall plate, polished by hand in strokes that run every way.
            var tilt=Quaternion.Euler(4,0,0);
            var middle=new Vector3(0,floor+1.07f,.335f);
            void Plate(Material m,float x,float y,float z,float w,float h,float d,float roll)
            {
                var q=tilt*Quaternion.Euler(0,0,roll);
                Batch(m).Box(middle+tilt*new Vector3(x,y,z),q*Vector3.right*w,q*Vector3.up*h,q*Vector3.forward*d);
            }
            Plate(brushed,0,0,0,.66f,1.2f,.022f,0);
            var random=new System.Random(74);
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
            for(int i=0;i<60;i++)
                Plate(random.Next(3) switch{0=>glare,1=>burnished,_=>brushed},(i*5%6-2.5f)*.08f+Range(-.03f,.03f),-.45f+i/6*.1f+Range(-.02f,.02f),
                    -.0125f-i*.0002f,Range(.025f,.06f),Range(.12f,.22f),.002f,Range(-35,35));
            Solid(middle,new(.66f,1.2f,.1f));
        }

        // The leather ring helmet that racers wore, on a stand with its chin strap hanging down.
        void Helmet(Vector3 foot)
        {
            Batch(brass).Tube(foot,foot+Vector3.up*.10f,.030f,.017f,10);
            var tilt=Quaternion.Euler(-6,18,-11);
            var head=foot+new Vector3(0,.43f,0);
            Vector3 On(float x,float y,float z)=>head+tilt*new Vector3(x,y,z);
            Vector3 X=tilt*Vector3.right,Y=tilt*Vector3.up,Z=tilt*Vector3.forward;
            Bend(brass,.021f,10,Arc(head,X*.150f,Z*.185f,0,360,22));
            Bend(padding,.019f,8,Arc(On(0,-.018f,0),X*.136f,Z*.170f,0,360,18));
            // Five padded ribs from the forehead to the neck.
            for(int i=-2;i<=2;i++)
            {
                float x=i*.056f,reach=.185f*Mathf.Sqrt(1-Mathf.Pow(x/.150f,2));
                float high=.125f-.022f*Mathf.Abs(i);
                Bend(brass,.019f,8,Arc(On(x,0,0),Z*reach,Y*high+X*(x*.25f),0,180,12));
            }
            // Two straps on each side meet below the chin.
            var chin=foot+Vector3.up*.10f;
            foreach(int s in new[]{-1,1})
                foreach(float z in new[]{-.075f,.095f})
                {
                    var from=On(s*.140f,0,z);
                    var points=new Vector3[10];
                    for(int i=0;i<points.Length;i++)
                    {
                        float t=i/9f;
                        var side=Vector3.Lerp(from,chin,t);
                        // Nearly straight down at first, then round below the chin.
                        float keep=Mathf.Sqrt(1-t*t);
                        points[i]=new(chin.x+(from.x-chin.x)*keep,side.y,chin.z+(from.z-chin.z)*keep);
                    }
                    Bend(brass,.0095f,7,points);
                }
        }

        // One side of the railing: bike tubes around a leg, with a taped drop handlebar at both ends.
        void Railing(int s,float floor)
        {
            const float High=.88f,Pipe=.0185f;
            Vector3 P(float x,float y,float z)=>new(s*x,floor+y,z);
            Vector3 a=P(.50f,High,-.98f),b=P(1.24f,High+.03f,-.96f),c=P(1.28f,High,.34f);
            Bend(rust,Pipe,10,a,P(1.17f,High+.03f,-.965f),b,P(1.255f,High+.03f,-.88f),c);
            foreach(var top in new[]{a,b,c})
                Batch(rust).Tube(new(top.x,floor,top.z),top,Pipe,Pipe,10);
            Bar(a,new(-s*.25f,0,-1));
            Bar(c,new(s*.35f,0,1));
            Frameset(a,b);
            Frameset(c,b);

            // A racing handlebar: forward, down and back again, in white tape that has yellowed.
            void Bar(Vector3 top,Vector3 ahead)
            {
                ahead=ahead.normalized;
                var bow=Arc(top-Vector3.up*.10f,ahead*.105f,Vector3.up*.10f,90,-112,15);
                for(int i=1;i<bow.Length;i++)
                {
                    Batch(tape).Tube(bow[i-1],bow[i],.0215f,.0215f,10);
                    if(i%2==0) Batch(oldTape).Tube(Vector3.Lerp(bow[i-1],bow[i],.38f),Vector3.Lerp(bow[i-1],bow[i],.62f),.0223f,.0223f,10);
                }
            }
            // Below it: a sloping down tube with a water bottle, a mudguard, and a crank with its pedals.
            void Frameset(Vector3 head,Vector3 tail)
            {
                var flat=new Vector3(tail.x-head.x,0,tail.z-head.z);
                float length=flat.magnitude;
                flat/=length;
                var side=Vector3.Cross(Vector3.up,flat);
                var ground=new Vector3(head.x,floor,head.z);
                Vector3 On(float along,float y,float off=0)=>ground+flat*(along*length)+Vector3.up*y+side*off;
                Vector3 from=On(0,.58f),axle=On(.56f,.15f);
                Batch(rust).Tube(from,axle,Pipe,Pipe,10);
                Batch(rust).Tube(axle,On(1,.52f),.014f,.014f,8);
                var slope=(axle-from).normalized;
                var lift=Vector3.Cross(slope,side);
                if(lift.y<0) lift=-lift;
                var low=from+slope*(length*.30f)+lift*.078f;
                Batch(weathered).Tube(low-slope*.115f,low+slope*.115f,.050f,.050f,14);
                Batch(weathered).Tube(low-slope*.160f,low-slope*.115f,.024f,.050f,14);
                Batch(weathered).Tube(low-slope*.195f,low-slope*.160f,.024f,.024f,12);
                Batch(weathered).Tube(low+slope*.115f,low+slope*.128f,.050f,.040f,14);
                Bend(rust,.0125f,8,Arc(On(0,0),flat*(length*.36f),Vector3.up*.36f,0,90,9));
                // Chainring, crank and pedals still shine.
                Batch(iron).Tube(axle-side*.05f,axle+side*.05f,.024f,.024f,10);
                foreach(int turn in new[]{-1,1}) Batch(iron).Ring(axle+side*.042f,side*turn,.088f,.070f,0,360,.006f);
                for(int i=0;i<5;i++)
                {
                    float angle=i*Mathf.PI*2/5;
                    Batch(iron).Tube(axle+side*.042f,axle+side*.042f+(flat*Mathf.Cos(angle)+Vector3.up*Mathf.Sin(angle))*.078f,.007f,.006f,5);
                }
                foreach(int end in new[]{-1,1})
                {
                    var foot=axle+side*(end*.055f);
                    var pedal=foot+(flat*.80f+Vector3.up*.60f)*(end*.13f);
                    Batch(glare).Tube(foot,pedal,.0115f,.0085f,7);
                    var outer=side*end;
                    Batch(glare).Tube(pedal,pedal+outer*.10f,.008f,.006f,7);
                    foreach(int edge in new[]{-1,1})
                    {
                        Batch(glare).Box(pedal+outer*.058f+flat*(edge*.033f),outer*.082f,Vector3.up*.020f,flat*.005f);
                        Batch(glare).Box(pedal+outer*(.058f+edge*.038f),outer*.006f,Vector3.up*.018f,flat*.066f);
                    }
                }
            }
        }
    }
}
