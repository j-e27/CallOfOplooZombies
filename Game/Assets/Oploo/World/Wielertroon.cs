using UnityEngine;

// The cycling throne for the Van Katwijk brothers, after photographs: three steel seats back to back between
// rusted legs, a gold racing helmet, railings bent from racing bikes, and a spire with their silhouettes.
public sealed partial class WatchView
{
    internal sealed partial class SchoolRoute
    {
        readonly Material brushed=Finish(new(.66f,.67f,.68f),"Graphite",.05f), burnished=Finish(new(.635f,.645f,.655f),"Graphite",.05f),
            glare=Finish(new(.69f,.70f,.712f),"Graphite",.05f), brass=Finish(new(.66f,.47f,.15f),"Graphite",.12f),
            padding=Finish(new(.045f,.042f,.04f),"Graphite"), tape=Finish(new(.86f,.83f,.75f),"Render"),
            oldTape=Finish(new(.60f,.47f,.29f),"Render"), weathered=Finish(new(.39f,.215f,.14f),"Graphite");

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

        // The real one has three equal sides, one for each brother. Every side has its own frame with the
        // seat towards -z and a leg at +z, and the whole stands almost seven metres high.
        // Nobody may stand higher than .3, or the dead would look for them on the stairs of the mill.
        const float Floor=.285f;
        void Throne()
        {
            MonumentSquare();
            for(int i=0;i<3;i++)
            {
                Frame("Wielertroon",Monument-Offset,-36.87f+i*120);
                Platform();
                Batch(weathered).Tube(new(0,Floor-.01f,1),new(0,Floor+2.9f,.61f),.069f,.065f,16);
                Seat();
                Railing();
                Table();
                Lantern();
                Silhouette();
                Pinnacle();
                Ornament(i);
                if(i>0) continue;
                Helmet(new(0,Floor+1.69f,0));
                Solid(new(0,Floor+1.1f,0),new(.42f,2.2f,.36f));
                // The bell of the last lap hangs below the roof.
                var bell=Batch(iron);
                bell.Tube(new(0,Floor+2.79f,0),new(0,Floor+2.93f,0),.012f,.012f,6);
                bell.Tube(new(0,Floor+2.68f,0),new(0,Floor+2.79f,0),.088f,.045f,14);
                bell.Tube(new(0,Floor+2.60f,0),new(0,Floor+2.68f,0),.135f,.088f,14);
                Finial();
            }
        }

        void Platform()
        {
            var steel=Batch(rust);
            Vector3 P(float x,float y,float z)=>new(x,y,z);
            void Side(float ax,float az,float bx,float bz)
                =>steel.Face(P(ax,.04f,az),P(bx,.04f,bz),P(bx,Floor,bz),P(ax,Floor,az),new(ax+bx,0,az+bz));
            void Top(float ax,float az,float bx,float bz)
                =>steel.Face(P(ax,Floor,az),P(bx,Floor,bz),P(0,Floor,0),P(0,Floor,0),Vector3.up);
            Side(-.48f,-1.42f,.48f,-1.42f);Top(-.48f,-1.42f,.48f,-1.42f);
            foreach(int s in new[]{-1,1}){Side(0,1.25f,s*.989f,1.126f);Top(0,1.25f,s*.989f,1.126f);}
            Block(rust,new(0,.0975f,-1.57f),new(.96f,.115f,.30f));
            Solid(new(0,Floor/2,-.71f),new(.96f,Floor,1.42f));
            Solid(new(0,Floor/2,.565f),new(1.97f,Floor,1.13f));
            // The bicycle frames fill the corner behind the railing.
            Solid(new(0,Floor+.6f,.98f),new(1.9f,1.2f,.3f));
            // The steps of a podium.
            var pale=new Color(.78f,.62f,.50f);
            Sign(frame,new(-.36f,.215f,-1.426f),"2",.012f,pale);
            Sign(frame,new(-.36f,.108f,-1.726f),"3",.009f,pale);
        }

        void Seat()
        {
            const float High=.49f,Top=1.69f;
            void Panel(Material m,float y,float half,float upper,float above)
                =>Batch(m).Face(new(-half,Floor+y,-half*.577f),new(half,Floor+y,-half*.577f),new(above,Floor+upper,-above*.577f),new(-above,Floor+upper,-above*.577f),Vector3.back);
            // A rusted foot, narrow at the floor, carries a column of steel with three faces.
            Panel(weathered,0,.10f,High,.23f);
            Panel(brushed,High,.285f,Top,.225f);
            Batch(brushed).Face(new(-.225f,Floor+Top,-.13f),new(.225f,Floor+Top,-.13f),new(0,Floor+Top,0),new(0,Floor+Top,0),Vector3.up);
            Block(brushed,new(0,Floor+High,-.40f),new(.56f,.022f,.48f));
            foreach(int s in new[]{-1,1})
            {
                var under=new Vector3(s*.235f,Floor+High-.01f,-.56f);
                Bend(weathered,.014f,7,under,new(s*.19f,Floor+.34f,-.38f),new(s*.10f,Floor+.14f,-.17f),new(s*.06f,Floor,-.10f));
            }
            // Polished by hand in strokes that run every way.
            var tilt=Quaternion.Euler(1.66f,0,0);
            var middle=new Vector3(0,Floor+(High+Top)*.5f,-.1472f);
            var random=new System.Random(74);
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
            for(int i=0;i<60;i++)
            {
                var m=random.Next(3) switch{0=>glare,1=>burnished,_=>brushed};
                var q=tilt*Quaternion.Euler(0,0,Range(-35,35));
                var at=new Vector3((i*5%6-2.5f)*.056f+Range(-.02f,.02f),-.45f+i/6*.1f+Range(-.02f,.02f),-.001f-i*.0001f);
                Batch(m).Box(middle+tilt*at,q*Vector3.right*Range(.02f,.05f),q*Vector3.up*Range(.10f,.19f),q*Vector3.forward*.002f);
            }
        }

        void Table()
        {
            const float Low=Floor+2.88f,High=Floor+3.02f;
            var steel=Batch(rust);
            steel.Box(new(0,(Low+High)*.5f,-.40f),new(1.24f,High-Low,.03f));
            steel.Box(new(0,(Low+High)*.5f,.731f),new(.115f,High-Low,.03f));
            foreach(float y in new[]{Low+.02f,High})
            {
                var up=y>Low+.05f?Vector3.up:Vector3.down;
                steel.Face(new(-.62f,y,-.415f),new(.62f,y,-.415f),new(0,y,0),new(0,y,0),up);
                steel.Face(new(-.06f,y,.744f),new(.06f,y,.744f),new(0,y,0),new(0,y,0),up);
            }
            // Three cut arches, with points between them.
            const int Steps=36;
            Vector3 Hem(int i)
            {
                float u=i*3f/Steps;
                return new(-.60f+1.2f*i/Steps,Low-.025f-.105f*Mathf.Pow(Mathf.Abs(2*(u-i/12)-1),2.3f),-.40f);
            }
            for(int i=0;i<Steps;i++)
            {
                Vector3 a=Hem(i),b=Hem(i+1);
                if((i+1)%12==0) b.y=Low-.13f;
                foreach(int s in new[]{-1,1})
                {
                    var off=Vector3.forward*(s*.005f);
                    steel.Face(a+off,b+off,new Vector3(b.x,Low+.01f,b.z)+off,new Vector3(a.x,Low+.01f,a.z)+off,Vector3.forward*s);
                }
            }
        }

        // A pointed opening in each side of the spire. The plate around it curls outwards into a hood.
        void Lantern()
        {
            const float Base=Floor+3.02f,Arch=.66f,Neck=.97f,Tip=Floor+5.8f;
            static float Corner(float y)=>.26f+.27f*Mathf.Pow(Mathf.Clamp01(1-y/Neck),1.5f);
            static Vector3 At(int s,float y,float across)
            {
                float t=Mathf.Clamp01(y/Arch),corner=Corner(y);
                float curl=y<=Arch?.05f+.35f*t*t:.40f*Mathf.Pow(1-(y-Arch)/(Neck-Arch),2);
                return new(s*Mathf.Lerp(corner*.866f,.29f*(1-t*t),across),Base+y,-corner*.5f-curl*across*across);
            }
            const int Rows=15,Columns=5;
            static float Height(int i)=>i<=10?Arch*i/10:Arch+(Neck-Arch)*(i-10)/5;
            foreach(int s in new[]{-1,1})
            {
                for(int i=0;i<Rows;i++)
                    for(int j=0;j<Columns;j++)
                    {
                        Vector3 a=At(s,Height(i),j/5f),b=At(s,Height(i),(j+1)/5f),c=At(s,Height(i+1),(j+1)/5f),d=At(s,Height(i+1),j/5f);
                        var outward=new Vector3(s*.3f,.2f,-1);
                        Batch(rust).Face(a,b,c,d,outward);
                        Batch(weathered).Face(a+Vector3.forward*.004f,b+Vector3.forward*.004f,c+Vector3.forward*.004f,d+Vector3.forward*.004f,-outward);
                    }
                var rim=new Vector3[11];
                for(int i=0;i<rim.Length;i++) rim[i]=At(s,Height(i),1);
                Bend(rust,.010f,6,rim);
            }
            // Dark inside, so that the silhouettes stand out.
            Batch(padding).Face(new(-.225f,Base,-.13f),new(.225f,Base,-.13f),new(.225f,Base+Neck,-.13f),new(-.225f,Base+Neck,-.13f),Vector3.back);
            Batch(rust).Face(new(-.225f,Base+Neck,-.13f),new(.225f,Base+Neck,-.13f),new(.008f,Tip,-.005f),new(-.008f,Tip,-.005f),Vector3.back);
        }

        // Head and shoulders of a rider with a racing cap, cut out of bright steel.
        void Silhouette()
        {
            var edge=new (float y,float back,float front)[]{(0,-.50f,.42f),(.10f,-.50f,.40f),(.19f,-.40f,.26f),(.26f,-.23f,.13f),(.34f,-.21f,.10f),
                (.38f,-.24f,.20f),(.42f,-.28f,.28f),(.47f,-.30f,.24f),(.50f,-.31f,.28f),(.535f,-.32f,.27f),(.555f,-.33f,.345f),(.58f,-.335f,.355f),(.62f,-.34f,.30f),(.67f,-.35f,.24f),
                (.72f,-.36f,.27f),(.78f,-.36f,.26f),(.80f,-.36f,.42f),(.83f,-.35f,.30f),(.91f,-.28f,.20f),(.97f,-.17f,.08f),(1,-.07f,-.01f)};
            Vector3 P(float x,float y,float z=0)=>new(x*.40f+.01f,Floor+3.02f+y*.52f,-.262f-z);
            for(int i=1;i<edge.Length;i++)
            {
                var (y,a,b)=edge[i-1];
                var (v,c,d)=edge[i];
                Batch(glare).Face(P(a,y),P(b,y),P(d,v),P(c,v),Vector3.back);
                Batch(burnished).Face(P(a,y,-.005f),P(b,y,-.005f),P(d,v,-.005f),P(c,v,-.005f),Vector3.forward);
            }
            // Cap, eye, ear and collar are engraved.
            void Line(float ax,float ay,float bx,float by)=>Batch(iron).Tube(P(ax,ay,.001f),P(bx,by,.001f),.0035f,.0035f,4);
            Line(-.35f,.76f,.26f,.79f);
            Line(.12f,.68f,.20f,.675f);
            Line(.14f,.495f,.25f,.50f);
            Line(-.10f,.64f,-.04f,.66f);Line(-.10f,.64f,-.07f,.54f);
            Line(-.26f,.23f,.02f,.15f);Line(.02f,.15f,.16f,.23f);
        }

        void Pinnacle()
        {
            const float Foot=Floor+3.66f,Cone=Floor+3.87f;
            const float Z=-.45f;
            Batch(weathered).Tube(new(0,Foot,Z),new(0,Cone,Z),.030f,.030f,10);
            Batch(rust).Tube(new(0,Cone,Z),new(0,Cone+.014f,Z),.070f,.070f,12);
            Batch(rust).Tube(new(0,Cone+.014f,Z),new(0,Cone+.36f,Z),.060f,.007f,6);
            // A climbing piece of bicycle chain with two small sprockets.
            Batch(weathered).Tube(new(0,Cone+.34f,Z),new(0,Cone+.90f,Z),.006f,.004f,5);
            foreach(int side in new[]{-1,1})
            {
                foreach(var (x,y,r) in new[]{(.022f,.46f,.020f),(-.030f,.55f,.034f),(.030f,.64f,.034f),(-.018f,.72f,.018f),(.012f,.78f,.013f)})
                    Batch(weathered).Ring(new(x,Cone+y,Z),Vector3.forward*side,r,r*.62f,0,360,.006f);
                Batch(weathered).Tube(new(0,Cone+.36f,Z),new(side*.045f,Cone+.43f,Z),.005f,.002f,4);
            }
        }

        void Ornament(int which)
        {
            var foot=new Vector3(0,Floor+3.02f,.66f);
            switch(which)
            {
                case 0: // A hand pump.
                    Batch(weathered).Tube(foot,foot+new Vector3(.01f,.15f,.03f),.022f,.016f,8);
                    Batch(weathered).Tube(foot+new Vector3(-.065f,.16f,.03f),foot+new Vector3(.065f,.175f,.03f),.018f,.018f,8);
                    break;
                case 1: // A wheel with wings.
                    foreach(int s in new[]{-1,1}) Batch(glare).Ring(foot+Vector3.up*.10f,Vector3.right*s,.075f,.055f,0,360,.008f);
                    for(int i=0;i<4;i++)
                    {
                        var along=new Vector3(0,.55f+.28f*i,1).normalized;
                        Batch(glare).Tube(foot+new Vector3(0,.10f,.05f),foot+new Vector3(0,.10f,.05f)+along*(.25f-.025f*i),.020f,.007f,5);
                    }
                    break;
                default: // A bud of thin leaves.
                    Batch(weathered).Tube(foot,foot+Vector3.up*.22f,.012f,.004f,6);
                    foreach(int s in new[]{-1,1})
                        Bend(weathered,.009f,6,foot+Vector3.up*.05f,foot+new Vector3(s*.045f,.10f,0),foot+new Vector3(s*.035f,.17f,0),foot+new Vector3(s*.01f,.20f,0));
                    break;
            }
        }

        // Three horns below a hub, a small sprocket and a needle.
        void Finial()
        {
            var top=new Vector3(0,Floor+5.78f,0);
            Batch(weathered).Tube(top,top+Vector3.up*.07f,.018f,.052f,12);
            Batch(weathered).Tube(top+Vector3.up*.07f,top+Vector3.up*.25f,.052f,.012f,12);
            for(int i=0;i<3;i++)
            {
                var ray=Quaternion.Euler(0,i*120+35,0)*Vector3.forward;
                var end=top+ray*.25f+Vector3.up*(i==0?.13f:-.02f);
                Batch(weathered).Tube(top+Vector3.up*.05f,end,.012f,.014f,7);
                Batch(weathered).Tube(end,end+(end-top).normalized*.06f,.014f,.040f,10);
            }
            Batch(weathered).Tube(top+Vector3.up*.24f,top+Vector3.up*.68f,.008f,.003f,6);
            Batch(weathered).Tube(top+Vector3.up*.38f,top+Vector3.up*.395f,.055f,.055f,12);
            Batch(weathered).Tube(top+Vector3.up*.415f,top+Vector3.up*.43f,.034f,.034f,10);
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

        // The railing past one leg: bike tubes with a taped drop handlebar at both ends.
        void Railing()
        {
            const float High=.93f,Pipe=.0165f;
            Vector3 P(float x,float y,float z)=>new(x,Floor+y,z);
            Bend(rust,Pipe,9,P(-.93f,High,1.075f),P(-.45f,High,1.075f),P(-.15f,High,.985f),P(.15f,High,.985f),P(.45f,High,1.075f),P(.93f,High,1.075f));
            foreach(int s in new[]{-1,1})
            {
                var end=P(s*.93f,High,1.075f);
                Batch(rust).Tube(P(s*.93f,0,1.075f),end,Pipe,Pipe,9);
                Bar(end,new(s,0,-.15f));
                Frameset(end,P(0,High,1.05f));
            }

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
                var ground=new Vector3(head.x,Floor,head.z);
                Vector3 On(float along,float y,float off=0)=>ground+flat*(along*length)+Vector3.up*y+side*off;
                Vector3 from=On(0,.76f),axle=On(.62f,.20f);
                Batch(rust).Tube(from,axle,Pipe,Pipe,10);
                Batch(rust).Tube(axle,On(.76f,High),.014f,.014f,8);
                Batch(rust).Tube(axle,On(1,.19f),.012f,.012f,7);
                var slope=(axle-from).normalized;
                var lift=Vector3.Cross(slope,side);
                if(lift.y<0) lift=-lift;
                var low=from+slope*(length*.34f)+lift*.078f;
                Batch(weathered).Tube(low-slope*.115f,low+slope*.115f,.050f,.050f,14);
                Batch(weathered).Tube(low-slope*.160f,low-slope*.115f,.024f,.050f,14);
                Batch(weathered).Tube(low-slope*.195f,low-slope*.160f,.024f,.024f,12);
                Batch(weathered).Tube(low+slope*.115f,low+slope*.128f,.050f,.040f,14);
                Bend(rust,.0125f,8,Arc(On(0,0),flat*.37f,Vector3.up*.66f,0,90,9));
                Batch(glare).Tube(On(.03f,.40f),On(.35f,.05f),.005f,.005f,5);
                Batch(glare).Tube(On(.03f,.10f),On(.30f,.44f),.005f,.005f,5);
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
