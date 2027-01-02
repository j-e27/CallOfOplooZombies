using System.Collections.Generic;
using UnityEngine;

public sealed partial class WatchView
{
    sealed partial class Ruins
    {
        // For the height of a node: under the ground, or on whatever stands there. Other values are metres.
        internal const float Dive=-1,Rest=0;
        static readonly RaycastHit[] tops=new RaycastHit[48];
        int legs;

        // The highest roof or wall at this spot. Trees, lamps, hedges and the border of the map do not count.
        static float Top(Vector3 p)
        {
            float top=0;
            for(int i=Physics.RaycastNonAlloc(new Vector3(p.x,60,p.z),Vector3.down,tops,62,1)-1;i>=0;i--)
            {
                var size=tops[i].collider.bounds.size;
                if(size.x*size.z>22 && size.y<45) top=Mathf.Max(top,tops[i].point.y);
            }
            // The tiles of the church lie above what the survey measured, see BuildChurchRoof.
            p-=NightWatch.SurveyChurch;
            float along=Vector3.Dot(p,NightWatch.Nave),side=Mathf.Abs(Vector3.Dot(p,NightWatch.Aisle));
            if(along>2.95f && along<35 && side<ChurchHalf) top=Mathf.Max(top,Mathf.Lerp(ChurchRidge,ChurchEave,side/ChurchHalf));
            return top;
        }
        static List<Vector3> Evenly(List<Vector3> path,float step)
        {
            var even=new List<Vector3>{path[0]};
            float left=step;
            for(int i=1;i<path.Count;i++)
            {
                Vector3 a=path[i-1],b=path[i];
                float length=(b-a).magnitude,at=left;
                for(;at<length;at+=step) even.Add(Vector3.Lerp(a,b,at/length));
                left=at-length;
            }
            if((even[^1]-path[^1]).sqrMagnitude>step*step*.1f) even.Add(path[^1]);
            return even;
        }
        // A smooth line through all points.
        static List<Vector3> Smooth(List<Vector3> nodes,float step)
        {
            var path=new List<Vector3>();
            for(int i=0;i<nodes.Count-1;i++)
            {
                Vector3 b=nodes[i],c=nodes[i+1],a=i>0?nodes[i-1]:2*b-c,d=i+2<nodes.Count?nodes[i+2]:2*c-b;
                // Tangents no longer than the stretch itself, so that uneven nodes do not overshoot.
                float length=(c-b).magnitude;
                Vector3 m=Vector3.ClampMagnitude((c-a)*.5f,length),n=Vector3.ClampMagnitude((d-b)*.5f,length);
                int parts=Mathf.Max(1,Mathf.CeilToInt(length/step*2));
                for(int k=0;k<parts;k++)
                {
                    float t=k/(float)parts,t2=t*t,t3=t2*t;
                    path.Add((2*t3-3*t2+1)*b+(t3-2*t2+t)*m+(3*t2-2*t3)*c+(t3-t2)*n);
                }
            }
            path.Add(nodes[^1]);
            return Evenly(path,step);
        }

        // Over streets and roofs. Between two nodes it hangs free, but never through a building.
        public void Giant(Transform parent,float radius,float tip,float seed,params Vector3[] nodes)
        {
            random=new System.Random((int)(seed*97));
            var way=new List<Vector3>();
            foreach(var node in nodes)
                way.Add(new(node.x,node.y<0?-radius-.5f:node.y>0?node.y:Top(node)+radius*.6f,node.z));
            var path=Smooth(way,.55f);
            for(int i=1;i<path.Count-1;i++)
            {
                var along=path[i+1]-path[i-1];
                var across=new Vector3(along.z,0,-along.x).normalized;
                float loose=Mathf.Min(1,Mathf.Min(i,path.Count-1-i)*.2f);
                var p=path[i]+across*(loose*(.42f*Mathf.Sin(i*.23f+seed)+.2f*Mathf.Sin(i*.61f+seed*2)));
                float t=i/(path.Count-1f),roof=0;
                along=new Vector3(along.x,0,along.z).normalized;
                for(int k=-1;k<=1;k++) roof=Mathf.Max(roof,Top(p+along*(k*.6f)));
                if(roof>1.6f) p.y=Mathf.Max(p.y,roof+Mathf.Lerp(radius,tip,t)*.55f);
                path[i]=p;
            }
            // Just past a gable it would dive and climb again, which pinches it. Fill such dips.
            const int Reach=7;
            var level=path.ConvertAll(p=>p.y);
            for(int i=Reach;i<path.Count-Reach;i++)
            {
                float before=0,after=0,low=float.MaxValue;
                for(int k=0;k<=Reach;k++)
                {
                    before=Mathf.Max(before,level[i-k]);
                    after=Mathf.Max(after,level[i+k]);
                    low=Mathf.Min(low,level[i-k],level[i+k]);
                }
                if(low<4) continue;
                var p=path[i];
                p.y=Mathf.Max(p.y,Mathf.Min(before,after));
                path[i]=p;
            }
            path=Evenly(path,.5f);
            for(int pass=0;pass<5;pass++)
                for(int i=1;i<path.Count-1;i++) path[i]=(path[i-1]+path[i]*2+path[i+1])*.25f;
            Grow(parent,path,radius,tip,seed);
        }

        // Around the church tower: from the ground at `foot`, past the front and then over the nave.
        // The tower that shows has no colliders above the doors, so its measurements are given here.
        public void Coil(Transform parent,Vector3 foot,Vector3 axis,Vector3 along,Vector3 aside,float turn,float high,float radius,float tip,float seed)
        {
            const float Half=3.72f,OverNave=270,Ridge=14.5f;
            random=new System.Random((int)(seed*97));
            var path=new List<Vector3>{foot-up*(radius+.5f),foot+up*radius*.6f};
            float from=Quaternion.LookRotation(-aside).eulerAngles.y;
            int steps=Mathf.CeilToInt(turn/9);
            for(int i=0;i<=steps;i++)
            {
                float angle=turn*i/steps,girth=Mathf.Lerp(radius,tip,i/(float)steps);
                float height=angle<OverNave?Mathf.Lerp(3,Ridge,angle/OverNave):Mathf.Lerp(Ridge,high,(angle-OverNave)/(turn-OverNave));
                var way=Quaternion.Euler(0,from+angle,0)*Vector3.forward;
                float u=Vector3.Dot(way,along),w=Vector3.Dot(way,aside);
                // A square with rounded corners.
                float wall=Half/Mathf.Pow(Mathf.Pow(Mathf.Abs(u),6)+Mathf.Pow(Mathf.Abs(w),6),1/6f);
                // The stair turret leans against the south side.
                float middle=1.08f*u-4*w,off=1.7f*1.7f-(1.08f*1.08f+16-middle*middle);
                if(height<16 && middle>0 && off>0) wall=Mathf.Max(wall,middle+Mathf.Sqrt(off));
                // Porch and buttresses.
                if(height<9 && Physics.Raycast(axis+up*height+way*8.5f,-way,out var hit,5,1)) wall=Mathf.Max(wall,8.5f-hit.distance);
                path.Add(axis+up*height+way*(wall+girth*.6f+.25f));
            }
            path=Smooth(path,.5f);
            for(int pass=0;pass<9;pass++)
                for(int i=1;i<path.Count-1;i++) path[i]=(path[i-1]+path[i]*2+path[i+1])*.25f;
            Grow(parent,path,radius,tip,seed);
        }

        void Grow(Transform parent,List<Vector3> path,float radius,float tip,float seed)
        {
            var kind=(Kind)(giants%4);
            var bark=barks[giants%4];
            giants++;
            int last=path.Count-1;
            bool ends=path[last].y>0;
            float Girth(float t)
            {
                float left=(1-t)*last*.5f;
                // Knots in the old ones, and a slimmer heart where strands wind around it.
                float shape=kind==Kind.Knotted?.90f+.13f*Mathf.Sin(t*last*.31f+seed)*Mathf.Sin(t*last*.12f+seed*2):kind==Kind.Braided?.76f:1;
                return shape*Mathf.Lerp(radius,tip,Mathf.Pow(t,1.15f))*(1+.55f*Mathf.Exp(-t*last*.28f))*(ends?Mathf.Sqrt(Mathf.Clamp01(left/3+.004f)):1);
            }
            var wood=new RootMesh();
            var ivy=new HouseVerge.Batch();
            var rings=wood.Sweep(path,Girth,seed,14);
            var node=Group(parent,"Giant root",Vector3.zero);
            if(kind==Kind.Braided)
                for(int k=0;k<3;k++)
                {
                    var strand=new List<Vector3>();
                    foreach(var ring in rings) strand.Add(ring.centre+ring.Out(k*2.094f+strand.Count*.17f)*(ring.radius*.72f));
                    wood.Sweep(strand,t=>Girth(t)*.62f,seed+k*3,9);
                }
            // Only the thick one stops bullets.
            wood.Attach(node,"Root",bark,true);
            var small=new RootMesh();
            if(kind==Kind.Thorned) Thorns(small,rings,seed);
            // Younger roots wind around the old one.
            for(int k=0;k<3;k++)
            {
                int from=random.Next(Mathf.Max(1,last/3)),to=Mathf.Min(last-1,from+last*(2+k)/5+8);
                var twine=new List<Vector3>();
                float turn=Range(0,6),pace=(k%2==0?1:-1)*Range(.09f,.2f);
                for(int i=from;i<=to;i++)
                {
                    var ring=rings[i];
                    float off=Mathf.Clamp01(Mathf.Min(i-from,to-i)*.25f);
                    twine.Add(ring.centre+ring.Out(turn+i*pace)*(ring.radius*Mathf.Lerp(.5f,1.06f,off)));
                }
                float thick=radius*Range(.16f,.3f);
                if(twine.Count>5) small.Sweep(twine,t=>thick*Mathf.Lerp(1,.35f,t),seed+k,7);
            }
            for(int i=2;i<last-1;i++)
            {
                var ring=rings[i];
                float clear=ring.centre.y-ring.radius-(i%3==0?Top(ring.centre):0);
                if(i%3==0 && clear>4.4f)
                {
                    // Fine roots hang down, above everybody's head.
                    float length=Mathf.Min(Range(.7f,3.4f),clear-3.2f),sway=Range(0,6);
                    var from=ring.centre+ring.Out(Range(0,6))*ring.radius*.5f;
                    var hang=new List<Vector3>();
                    for(int k=0;k<=7;k++)
                        hang.Add(from-up*(length*k/7+ring.radius*.5f)+new Vector3(Mathf.Sin(sway+k*.8f),0,Mathf.Cos(sway*2+k*.7f))*(.045f*k));
                    float thin=Range(.025f,.06f);
                    small.Sweep(hang,t=>Mathf.Lerp(thin,.006f,t),sway,5);
                    foreach(var q in hang)
                        if(random.Next(3)>0) ivy.Clip(q,new Vector3(Mathf.Sin(sway+q.y*5),.2f,Mathf.Cos(sway+q.y*5)).normalized,Range(.1f,.2f),random);
                }
                if(ring.centre.y+ring.radius<.1f || kind==Kind.Thorned && i%4>0) continue;
                for(int k=0;k<5;k++)
                {
                    float angle=Range(0,Mathf.PI*2);
                    var way=ring.Out(angle);
                    // Growth in patches, on top more than below.
                    if(way.y<Range(-.7f,.5f) || Mathf.Sin(i*.31f+seed*3)+Mathf.Sin(i*.13f+seed)<Range(-1.2f,.6f)) continue;
                    ivy.Clip(ring.centre+way*(ring.radius*1.08f+.03f),way,Range(.15f,.36f),random);
                }
            }
            var young=Group(node,"Growth",Vector3.zero);
            small.Attach(young,"Young roots",bark);
            if(ivy.Count>0) ivy.Attach(young,"Root leaves",leaves);
            Shadowless(young);
            if(young.childCount>0) FadeOut(young,.3f);
            for(int i=0;i+3<=last;i+=3)
            {
                Vector3 a=path[i],b=path[i+3];
                float r=Mathf.Min(rings[i].radius,rings[i+3].radius)*.92f;
                if(Mathf.Min(a.y,b.y)-r>2.15f || Mathf.Max(a.y,b.y)+r<.3f) continue;
                var leg=Group(node,"Root leg",(a+b)*.5f);
                leg.localRotation=Quaternion.FromToRotation(up,b-a);
                var shape=leg.gameObject.AddComponent<CapsuleCollider>();
                shape.radius=r;
                shape.height=(b-a).magnitude+2*r;
                legs++;
            }
            // The ground bursts where it comes up.
            for(int i=1;i<=last;i++)
                if(path[i-1].y<0!=path[i].y<0)
                    Burst(parent,(path[i-1]+path[i])*.5f,rings[i].radius);
        }
        enum Kind { Smooth, Braided, Knotted, Thorned }
        // Hooked thorns as long as an arm, above everybody's head.
        void Thorns(RootMesh small,RootMesh.Ring[] rings,float seed)
        {
            for(int i=3;i<rings.Length-4;i++)
            {
                var ring=rings[i];
                if(ring.centre.y-ring.radius<2.7f) continue;
                for(int k=random.Next(3);k>0;k--)
                {
                    var way=ring.Out(Range(0,Mathf.PI*2));
                    var along=(rings[i+1].centre-ring.centre).normalized;
                    float length=Range(.3f,.75f),thick=length*.15f;
                    var root=ring.centre+way*(ring.radius*.82f);
                    small.Sweep(new List<Vector3>{root,root+way*(length*.42f),root+way*(length*.74f)+along*(length*.16f),root+way*(length*.94f)+along*(length*.44f)},
                        t=>Mathf.Lerp(thick,.006f,Mathf.Pow(t,.8f)),seed+i,6);
                }
            }
        }
        void Burst(Transform parent,Vector3 p,float radius)
        {
            var plot=At(parent,p);
            for(int i=0;i<15;i++)
            {
                float a=(i+Range(-.3f,.3f))*Mathf.PI*2/15,size=Range(.3f,.75f)*(.6f+radius*.6f);
                var way=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                // Slabs lean outwards on the root.
                var turn=Quaternion.LookRotation(way)*Quaternion.Euler(Range(-48,-14),Range(-20,20),Range(-9,9));
                Slab(plot,new Vector3(p.x,.02f+size*.2f,p.z)+way*(radius*1.1f+size*.42f),turn*Vector3.right*size,turn*Vector3.up*.09f,turn*Vector3.forward*size);
            }
        }

        // The back of a root that crosses just under the road. It lifts the paving by a hand.
        public void Vein(Transform parent,Vector3 a,Vector3 b,float radius,float road,float seed)
        {
            random=new System.Random((int)(seed*53));
            var across=Vector3.Cross(up,(b-a).normalized);
            var path=new List<Vector3>();
            int count=Mathf.CeilToInt((b-a).magnitude/.4f);
            for(int i=0;i<=count;i++)
            {
                float t=i/(float)count,rise=Mathf.Min(1,Mathf.Min(t,1-t)*5);
                var p=Vector3.Lerp(a,b,t)+across*(.55f*Mathf.Sin(t*5+seed)+.16f*Mathf.Sin(t*17+seed));
                p.y=road+.12f*rise-.2f*(1-rise)-radius*.94f+.025f*Mathf.Sin(t*21+seed*3);
                path.Add(p);
            }
            var plot=At(parent,(a+b)*.5f);
            plot.wood.Sweep(path,t=>radius,seed,16);
            for(int k=0;k<2;k++)
            {
                float side=k==0?1:-1,thin=radius*.5f;
                var twin=new List<Vector3>();
                for(int i=count/5;i<=count*(4-k)/5;i++)
                {
                    float t=i/(float)count;
                    var p=path[i]+across*(side*radius*(.75f+.8f*Mathf.Sin(t*9+k)));
                    p.y=road+.07f*Mathf.Sin((t-.2f)*Mathf.PI/.65f)-thin*.95f;
                    twin.Add(p);
                }
                if(twin.Count>3) plot.wood.Sweep(twin,t=>thin,seed+k+1,12);
            }
            for(int i=2;i<count-1;i++)
                for(int s=-1;s<=1;s+=2)
                {
                    if(random.Next(3)==0) continue;
                    var along=(path[i+1]-path[i-1]).normalized;
                    float wide=Range(.25f,.5f),lift=Range(.03f,.09f);
                    var turn=Quaternion.AngleAxis(Range(-18,18),up);
                    var centre=new Vector3(path[i].x,road+lift*.5f-.045f,path[i].z)+across*(s*(radius*.62f+wide*.5f));
                    Slab(plot,centre,turn*along*Range(.25f,.45f),up*.1f,turn*across*wide-up*(s*lift));
                }
        }
    }

    const float Dive=Ruins.Dive,Rest=Ruins.Rest;
    // Survey metres. North of 107 the village moves along when the map is shortened, and what lies in
    // between disappears, so no root crosses those lines.
    void GrotestraatRoots(Ruins ruins)
    {
        const float Road=.036f;
        Transform south=lookRoot,middle=middleWindows,north=northWindows;
        Vector3[] Street(float from,float to,float sway,float seed)
        {
            var nodes=new List<Vector3>();
            int parts=Mathf.Max(3,Mathf.RoundToInt((to-from)/5));
            for(int i=0;i<=parts;i++)
            {
                float z=Mathf.Lerp(from,to,i/(float)parts);
                // Straight on at the seams, where another part of the map can follow.
                float loose=Mathf.Min(1,Mathf.Min(i,parts-i)*.5f);
                nodes.Add(new(GrotestraatX(z)+loose*sway*Mathf.Sin(z*.17f+seed),Road,z));
            }
            return nodes.ToArray();
        }
        // One fissure from the bridge to the end of the village, and a finer one that wanders beside it.
        foreach(var (parent,from,to) in new[]{(south,-81f,-3f),(middle,-3f,107f),(north,107f,182f)})
        {
            ruins.Fissure(parent,.17f,3.7f,true,parent==south,parent==north,Street(from,to,1.5f,0));
            ruins.Fissure(parent,.055f,9.1f,false,true,true,System.Array.ConvertAll(Street(from,to,1.1f,2),p=>p+Vector3.right*1.3f));
        }
        ruins.Fissure(south,.15f,5.3f,true,true,true,new(1,Road,-39),new(8,Road,-39.4f),new(17,Road,-37),new(26,Road,-38),
            new(35,Road,-35.2f),new(44,Road,-35.8f),new(54,Road,-33.2f),new(66,Road,-33.4f),new(78,Road,-30.8f),new(90,Road,-30.4f));
        ruins.Fissure(south,.13f,6.1f,false,true,true,new(-9,Road,-60),new(-2,Road,-62),new(5,Road,-66),new(12,Road,-73),new(20,Road,-80),new(29,Road,-90));
        ruins.Fissure(north,.13f,7.9f,false,true,true,new(17,Road,132),new(26,Road,131.4f),new(36,Road,128.6f),new(46,Road,127.6f),new(58,Road,124),new(70,Road,122.6f),new(84,Road,119.4f));

        // Across the Grotestraat, from roof to roof.
        ruins.Giant(south,.85f,.42f,1.3f,new(-13,Dive,-10),new(-10,5.5f,-9.6f),new(-3,9.6f,-8.6f),new(5,10.4f,-7.6f),
            new(11,Rest,-6.6f),new(20,Rest,-6),new(28,Rest,-5.6f),new(33.5f,Dive,-5));
        ruins.Giant(south,1,.5f,2.1f,new(-17,Dive,-32),new(-13.5f,5.6f,-34.5f),new(-5,10.8f,-40),new(4,10.6f,-46),
            new(12,Rest,-51),new(19,Rest,-56),new(27,Rest,-61),new(33,Dive,-70));
        ruins.Giant(south,.8f,.34f,3.3f,new(33,Dive,-62),new(36,Rest,-55),new(40,Rest,-50),new(43,9.8f,-42),new(47,11.2f,-32),
            new(53,10,-23),new(58,Rest,-18),new(62,Rest,-12),new(67,Dive,-5));
        // Onto the starting house, away from the corner that fell down.
        ruins.Giant(south,.55f,.2f,4.4f,new(31,Dive,-3.6f),new(27,Rest,-5),new(21,Rest,-6.4f),new(17.4f,9.4f,-11),new(15,Rest,-15.4f),new(14.4f,Rest,-19),new(15.6f,Rest,-22));
        ruins.Giant(south,.7f,.3f,5.2f,new(49,Dive,-44),new(57,Rest,-50),new(66,9,-49),new(75,Rest,-47),new(84,Rest,-46),new(93,Dive,-45));
        ruins.Giant(south,.65f,.3f,6.6f,new(23,Rest,-60),new(16,Rest,-58.5f),new(10,9.4f,-67),new(4.5f,7.6f,-76),new(2.4f,Dive,-83.5f));
        // Behind the flood around the mill and beside the meadow they rise from the water like snakes.
        ruins.Giant(south,.9f,.5f,7.1f,new(-61,Dive,-40),new(-60.5f,4.8f,-46),new(-61.5f,Dive,-53),new(-61,6,-60),new(-60,Dive,-67),new(-57,4.4f,-72),new(-54,Dive,-77));
        ruins.Giant(south,.75f,.4f,8.2f,new(-19,Dive,-44),new(-25.5f,4.6f,-44),new(-33,Dive,-42.6f),new(-41,5.4f,-41.6f),new(-50,Dive,-42.5f));
        ruins.Giant(south,.8f,.4f,9.4f,new(-21,Dive,-96),new(-21.5f,5,-103),new(-23,Dive,-110),new(-23.5f,6.2f,-119),new(-24,Dive,-128),new(-21.5f,5.2f,-136),new(-18,Dive,-146));
        ruins.Giant(south,.8f,.4f,10.7f,new(36,Dive,-114),new(37,5.2f,-122),new(36,Dive,-131),new(31,5.4f,-141),new(23,Dive,-149));

        // Around the church. It starts beside the lawn and climbs the tower against the clock.
        Vector3 Church(float along,float height,float side)=>NightWatch.SurveyChurch+NightWatch.Nave*along+NightWatch.Aisle*side+Vector3.up*height;
        ruins.Coil(north,Church(1,0,-10.5f),Church(0,0,0),NightWatch.Nave,NightWatch.Aisle,790,28,.95f,.3f,11.9f);
        var nave=new List<Vector3>();
        foreach(var (along,height,side) in new[]{(14f,Dive,-16f),(15,Rest,-9),(17,Rest,-3),(20,Rest,3),(24,Rest,5),(28,Rest,2)})
        {
            var p=Church(along,0,side);
            nave.Add(new(p.x,height,p.z));
        }
        ruins.Giant(north,.8f,.3f,12.4f,nave.ToArray());
        ruins.Giant(north,.8f,.4f,13.8f,new(-10,Dive,108.4f),new(-4,Rest,112),new(4,9.8f,114.2f),new(13,11.4f,116),new(20,10,117),new(26,Rest,118),new(34,Rest,120.5f),new(44.5f,Dive,119));
        ruins.Giant(north,.95f,.5f,14.6f,new(-9,Dive,179),new(-4,Rest,171),new(4,10.6f,172.5f),new(14,11.8f,174),new(23,9,176),new(30,Dive,178));
        ruins.Giant(north,.8f,.45f,15.9f,new(94,Dive,140),new(95.5f,5.4f,147),new(94,Dive,155),new(93,6.2f,164),new(90,Dive,173),new(82,5.8f,178.5f),new(73,Dive,180),new(65,5,180.5f),new(57,Dive,178.5f));
        ruins.Giant(north,.6f,.3f,16.2f,new(29,Dive,128),new(33,Rest,121),new(39,Rest,117.5f),new(46,9.8f,114),new(52,Rest,112),new(58,Rest,110),new(64,Dive,109));

        ruins.Giant(middle,1,.5f,17.7f,new(-25,Dive,29),new(-14,Rest,33),new(-6,Rest,36),new(2,12.4f,39),new(8,12.2f,41),new(15,Rest,44),new(24,Rest,42),new(33,Rest,38),new(41,Dive,34));
        ruins.Giant(middle,.8f,.4f,18.1f,new(-32,Dive,83),new(-21,Rest,80),new(-8,Rest,78),new(2,12,77.4f),new(11,11,76.4f),new(20,Rest,76),new(30,Rest,74.6f),new(38,Dive,73));
        ruins.Giant(middle,.75f,.35f,19.5f,new(-20,Dive,69),new(-12,Rest,62),new(-4,Rest,60),new(4,11,61),new(12,8,63),new(20,Dive,66));

        foreach(float z in new[]{-68f,-54,-33,-21,-9,8,22,36,50,64,78,92,113,124,139,151,166})
        {
            var middleOfRoad=new Vector3(GrotestraatX(z),0,z);
            var across=new Vector3(4.6f,0,1.7f*Mathf.Sin(z));
            ruins.Vein(z<-3?south:z<107?middle:north,middleOfRoad-across,middleOfRoad+across,.3f+.12f*Mathf.Abs(Mathf.Sin(z*3)),.028f,z*.7f+80);
        }
    }

    internal sealed partial class SchoolRoute
    {
        // The roots leave the doors, the bus stop and every place where walkers arrive free.
        void Overgrow()
        {
            const float Road=.074f;
            Physics.SyncTransforms();
            var ruins=new Ruins(windows.ConvertAll(w=>(district.TransformPoint(w.Item1),w.Item2,w.Item3,w.Item4,w.Item5)),brick){ground=p=>(OnPavement(p)?"Footway":"Pavers",false)};
            var root=Group(district,"Ruins",-Offset);
            Vector3 On(float along,float side,float y=Road)
            {
                var p=Along(along,side);
                return new(p.x,y,p.z);
            }
            Vector3 World(float x,float y,float z)=>new(x+Offset.x,y,z+Offset.z);

            // The long fissure runs through all of the places where the street has buckled.
            float from=-2;
            int before=1;
            var line=new List<Vector3>{new(-17,Road,-73.5f),new(-20,Road,-78.6f),new(-28,Road,-79.6f),new(-39,Road,-79.2f)};
            line.Add(On(from,.8f));
            foreach(var (distance,side) in FaultSites)
            {
                float next=distance-3.8f;
                if(next-from>9)
                {
                    line.Add(On(Mathf.Lerp(from,next,.35f),-.5f*before));
                    line.Add(On(Mathf.Lerp(from,next,.7f),1.2f*side));
                }
                line.Add(On(next,side*3.05f));
                ruins.Fissure(root,.19f,distance*.37f,true,line[0].z>-74,false,line.ToArray());
                line.Clear();
                line.Add(On(distance+3.8f,side*2.95f));
                from=distance+3.8f;
                before=side;
            }
            // Past the practice, around the corner and back along Blauwstraat and Deken Schmerlingstraat.
            line.AddRange(new[]{On(150,.6f),On(158,-.6f),World(-249.4f,Road,-279),World(-250.8f,Road,-266),World(-249.2f,Road,-252),
                World(-250.9f,Road,-238),World(-249.3f,Road,-224),World(-250.4f,Road,-212),World(-245,Road,-204),World(-232,Road,-202.6f),World(-218,Road,-204.4f),
                World(-204,Road,-202.4f),World(-190,Road,-204.2f),World(-176,Road,-203),On(44,-16.6f),On(34,-17.8f),On(25,-15.4f),On(22.4f,-9),On(23.6f,-3)});
            ruins.Fissure(root,.34f,31.3f,true,false,true,line.ToArray());
            line.Clear();
            for(int x=-4;x<=156;x+=5) line.Add(On(x,1.5f*Mathf.Sin(x*.19f)-.4f));
            ruins.Fissure(root,.13f,23.9f,false,true,true,line.ToArray());

            foreach(float x in new[]{4f,19,52.4f,65.6f,79,91.4f,105.6f,121,133.6f,149})
                ruins.Vein(root,On(x-1.6f,-4.9f,0),On(x+1.4f,4.9f,0),.33f+.1f*Mathf.Abs(Mathf.Sin(x)),.064f,x+3);
            foreach(float x in new[]{-240f,-210,-195,-180}) ruins.Vein(root,World(x,0,-208),World(x+2.4f,0,-198.8f),.36f,.064f,-x);
            foreach(float z in new[]{-270f,-258,-231,-219}) ruins.Vein(root,World(-254.8f,0,z),World(-245.4f,0,z+2),.36f,.064f,-z);

            // Low limbs reach into alternate lanes, leaving the central shuttle path clear.
            foreach(var (x,side) in new[]{(38,1),(59,-1),(83,-1),(101,1),(117,-1),(144,-1)})
                ruins.Giant(root,.83f,.32f,x+100,On(x-3,side*7,Dive),On(x-1,side*5,.7f),
                    On(x,side*3.4f,1.32f),On(x+2,side*2.7f,.6f),On(x+4,side*2.3f,Dive));
            foreach(var (x,side) in new[]{(-181,1),(-200,-1),(-225,1),(-235,-1)})
                ruins.Giant(root,.86f,.29f,-x,World(x-4,Dive,-203.4f+side*7),World(x-2,.94f,-203.4f+side*5),
                    World(x,1.44f,-203.4f+side*3.4f),World(x+2,.45f,-203.4f+side*2.7f),World(x+4,Dive,-203.4f+side*2.4f));
            ruins.Giant(root,.9f,.5f,41.2f,On(9,-17,Dive),On(9.6f,-11,5.4f),On(10.6f,-3,9.4f),On(11.6f,5,9.2f),On(12.4f,12,5.2f),On(13,17,Dive));
            ruins.Giant(root,.95f,.42f,42.7f,On(26,21,Dive),On(29,16,Rest),On(32,11.5f,Rest),On(37,3,11),On(42,-3.6f,9.4f),On(46,-9,Rest),On(50,-11,Rest),On(54,-16,Dive));
            ruins.Giant(root,1,.46f,43.5f,On(61,29,Dive),On(65,21,Rest),On(69,16,Rest),On(70,12,Rest),On(70.4f,3,12.6f),On(69,-4.6f,9.6f),On(66.4f,-10,Rest),On(62,-14.6f,Rest),On(57.6f,-19.4f,Dive));
            ruins.Giant(root,.9f,.3f,44.9f,On(121,25.6f,Dive),On(118.4f,18,Rest),On(116.4f,13,Rest),On(113,4.4f,11.4f),On(109,-4,10.4f),On(105.4f,-12,Rest),On(102.4f,-15,Rest));
            ruins.Giant(root,.95f,.3f,45.4f,On(138,30,Dive),On(136,23,Rest),On(135,18,Rest),On(134,10,10.6f),On(131.4f,0,11.4f),On(128.4f,-10.6f,Rest),On(126,-15,Rest),On(123.6f,-17,Rest));
            // Over the whole row of houses, and from there to the school.
            ruins.Giant(root,.8f,.45f,46.8f,World(-160,Dive,-187),World(-169,Rest,-189),World(-184,Rest,-190),World(-199,Rest,-188.6f),World(-214,Rest,-190),World(-229,Rest,-189),World(-239,Dive,-187));
            ruins.Giant(root,.8f,.25f,47.6f,World(-207,Dive,-181),World(-212,Rest,-187),World(-216,10.4f,-197),World(-220,10.8f,-207),World(-225,Rest,-220),World(-228,Rest,-225),World(-231,Rest,-228));
            ruins.Giant(root,.85f,.28f,48.3f,World(-277,Dive,-235),World(-267,Rest,-237),World(-258,10.4f,-238.4f),World(-249,10.6f,-240),World(-240,8.4f,-241),World(-232,Rest,-241),World(-227,Rest,-238));

            // Damage to everything that is a building and not only a wall or a shelf.
            var spots=new List<Vector3>();
            for(int x=2;x<160;x+=6) spots.Add(On(x,0));
            for(int x=-248;x<=-170;x+=6) spots.Add(World(x,0,-203.4f));
            for(int z=-280;z<=-206;z+=6) spots.Add(World(-250,0,z));
            Vector3 Focus(Vector3 p)
            {
                var best=spots[0];
                foreach(var spot in spots) if((spot-p).sqrMagnitude<(best-p).sqrMagnitude) best=spot;
                return best;
            }
            foreach(var wall in district.GetComponentsInChildren<BoxCollider>())
            {
                if(Mathf.Min(wall.size.x,wall.size.z)<4 || wall.size.y<2.8f || wall.size.y>20) continue;
                var middle=wall.transform.TransformPoint(wall.center);
                var focus=Focus(middle);
                if((focus-middle).magnitude>44) continue;
                var front=-wall.transform.forward;
                // Lettering, canopies and doors hang on the fronts. Only homes lose bricks there, upstairs.
                bool home=wall.name is "Vloetweg house" or "Vloetweg garden house" or "Blauwstraat homes" or "Deken Schmerlingstraat house";
                ruins.Damage(wall,root,focus,(p,n,down)=>Vector3.Dot(n,front)<.9f || home && p.y-down*1.1f>3.05f,
                    Mathf.RoundToInt(middle.x*7+middle.z*131));
            }
            foreach(var pane in windows)
                ruins.Windows(root,(district.TransformPoint(pane.Item1),pane.Item2,pane.Item3,pane.Item4,pane.Item5),StreetRoom(pane).x);
            for(int i=0;i<roofs.Count;i++)
            {
                var (eave,ridge,right,half)=roofs[i];
                Vector3 a=district.TransformPoint(eave),b=district.TransformPoint(ridge);
                if(i%5==3 || (Focus(a)-a).magnitude>40) continue;
                ruins.OpenRoof((a,b,right,half),root,i*17+5);
            }
            // From round ten: a hole in the roofs that were still whole, and a root across the street.
            Decline=new Decline();
            ruins.late=true;
            var caved=Decline.Later(2,root,"Caved roofs",false);
            for(int i=3;i<roofs.Count;i+=5)
            {
                var (eave,ridge,right,half)=roofs[i];
                Vector3 a=district.TransformPoint(eave),b=district.TransformPoint(ridge);
                if((Focus(a)-a).magnitude<40) ruins.OpenRoof((a,b,right,half),caved,i*17+5);
            }
            ruins.Giant(Decline.Later(2,root,"Late root Vloetweg",true),.8f,.35f,53.9f,On(78.4f,18.6f,3),On(79,17,Rest),On(80,13.4f,Rest),On(85,5,10.6f),On(92,-1.4f,11.2f),On(98.6f,-6.4f,10.6f),On(103.6f,-11.4f,Rest),On(104.4f,-14,Rest));
            ruins.Finish("Vloetweg");
            Decline.Ignite(ruins.hearths,null);
            Decline.Settle();
        }
        // Eave, ridge, the direction along the eave and half its length, in the frame of the district.
        readonly List<(Vector3 eave,Vector3 ridge,Vector3 right,float half)> roofs=new();
    }
}
