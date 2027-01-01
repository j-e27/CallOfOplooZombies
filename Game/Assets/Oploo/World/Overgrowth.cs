using UnityEngine;

public sealed partial class WatchView
{
    // One bark mesh and one leaf mesh per existing street block. Use the same
    // local coordinates as its window panels so the village cuts move together.
    sealed class Creepers
    {
        readonly HouseMesh wood=new();
        readonly HouseVerge.Batch ivy=new();
        readonly System.Random random=new(792);
        float Sample()=>(float)random.NextDouble();

        public void Climb(Vector3 foot,Vector3 normal,float height)
        {
            var across=Vector3.Cross(Vector3.up,normal);
            float phase=Sample()*6.28f;
            Vector3 Stem(float t)=>foot+Vector3.up*(t*height)
                +across*(.41f*Mathf.Sin(6*t+phase)+.12f*Mathf.Sin(14*t))
                +normal*(.07f+.1f*(1-t)*(1-t));
            for(int i=0;i<10;i++)
            {
                float t=i*.1f;
                wood.Tube(Stem(t),Stem(t+.1f),.14f-.09f*t,.13f-.09f*t);
            }
            for(int j=0;j<7;j++)
            {
                float t=.18f+j*.106f;
                var origin=Stem(t);
                var p=origin;
                float reach=(j%2==0?1:-1)*(.75f+Sample()*1.34f);
                for(int k=1;k<=7;k++)
                {
                    float f=k/7f;
                    var q=origin+across*(reach*f)+Vector3.up*(Mathf.Sin(f*2.8f)*.49f+.18f*Sample())
                        -normal*(.03f*f);
                    wood.Tube(p,q,.045f-.033f*f,.04f-.033f*f,5);
                    for(int l=0;l<6;l++)
                    {
                        var leaf=Vector3.Lerp(p,q,Sample())+normal*(.03f+Sample()*.07f)
                            +Vector3.up*(.14f-Sample()*(k==7?.6f:.3f));
                        ivy.Clip(leaf,normal,.12f+.14f*Sample(),random);
                    }
                    p=q;
                }
            }
        }

        public void Attach(Transform root,Material bark,Material leaves)
        {
            wood.Attach(root,"Strangler roots",bark);
            ivy.Attach(root,"Trailing ivy",leaves);
        }
    }

    internal sealed partial class SchoolRoute
    {
        internal static readonly (int distance,int side)[] FaultSites={
            (6,1),(15,-1),(33,-1),(42,1),(51,-1),(60,1),(69,1),(78,-1),
            (87,-1),(96,1),(105,1),(114,-1),(123,-1),(139,1),(149,-1)
        };

        void Faults((int distance,int side)[] sites)
        {
            var split=Batch(Finish(new(.075f,.052f,.041f),"Soil"));
            var ember=Batch(Finish(new(.92f,.27f,.055f),"Graphite",.65f));
            var paving=Batch(VillageSurface("Pavers"));
            var bark=Batch(VillageSurface("Bark"));
            var growth=new Creepers();
            foreach(var (x,side) in sites)
            {
                var rng=new System.Random(x);
                float Sample()=>(float)rng.NextDouble();
                Vector3 At(float along,float outwards,float y)=>new(x+along,y,side*outwards);
                // Opposing lips of displaced paving. Keep the centre clear for
                // the shuttle and use one obstacle per pair of adjoining slabs.
                var prev=At(-4,3.2f,.078f);
                for(int i=0;i<10;i++)
                {
                    float t=(i+1)*.1f;
                    float lift=Mathf.Sin(Mathf.PI*(t-.05f));
                    var next=At(-4+8*t,2.85f+.64f*Sample(),.078f);
                    var width=Vector3.forward*(.12f+.54f*lift);
                    split.Face(prev-width,next-width,next+width,prev+width,Vector3.up);
                    var glow=Vector3.up*.005f;
                    ember.Face(prev+glow-width*.19f,next+glow-width*.19f,next+glow+width*.19f,prev+glow+width*.19f,Vector3.up);
                    for(int s=-1;s<=1;s+=2)
                    {
                        var lip=(prev+next)*.5f+width*s;
                        float rise=(.94f+Sample()*1.04f)*lift;
                        var run=new Vector3(0,rise,-s*(.65f+.76f*lift));
                        var edge=next-prev;
                        var centre=lip+Vector3.up*rise-run*.5f;
                        Batch(i%3==0?slate:worn).Box(centre-Vector3.up*.14f,edge*.96f,Vector3.up*.32f,run);
                        paving.Box(centre+Vector3.up*.04f,edge*.96f,Vector3.up*.08f,run);
                        var chip=At(-4+8*t,3.15f+s*(1.4f+Sample()),.08f);
                        // Loose bricks from the paving, flat on the road.
                        var lie=Quaternion.Euler(12*Sample()-6,360*Sample(),12*Sample()-6);
                        paving.Box(chip+Vector3.up*.035f,lie*Vector3.right*.21f,lie*Vector3.up*.08f,lie*Vector3.forward*.105f);
                    }
                    if(i>=1 && i<=8)
                        Solid(At(-3.6f+i*.8f,3.23f,.78f*lift),new(.81f,1.56f*lift,2.96f));
                    prev=next;
                }
                // Root runners break out through the slabs and dive back under the road.
                for(int j=0;j<3;j++)
                {
                    var p=At(-2+j,4.9f,-.2f);
                    for(int k=1;k<=10;k++)
                    {
                        float t=k*.1f;
                        var q=At(-2+j+3*t+.22f*Mathf.Sin(11*t+j),4.9f-3.36f*t,
                            (1.34f+.29f*j)*Mathf.Sin(Mathf.PI*t)-.14f);
                        bark.Tube(p,q,.68f-.49f*t,.63f-.49f*t);
                        p=q;
                    }
                }
            }
            if(sites!=FaultSites) return;
            foreach(var (x,side) in new[]{(30,1),(46,1),(84,-1),(127,-1)})
                growth.Climb(new(x+4.4f,0,side*10),Vector3.back*side,5.48f);
            growth.Attach(frame,VillageSurface("Bark"),HouseVerge.LeafMaterial(
                VillageSurface("OplooFoliageHedge"),0,new(.63f,.71f,.49f)));
        }
    }
}
