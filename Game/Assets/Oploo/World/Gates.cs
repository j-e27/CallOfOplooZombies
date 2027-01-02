using System.Collections.Generic;
using UnityEngine;

// The gates that open for points. The blocker goes at once, and the leaves swing aside after it.
public sealed partial class WatchView
{
    sealed class SwingGate
    {
        const float Seconds=1.3f;
        readonly GameObject blocker;
        readonly List<(Transform leaf,float turn)> leaves=new();
        bool open;
        float since;
        public SwingGate(GameObject blocker)=>this.blocker=blocker;
        // A leaf runs along x from its hinge, or against it with side -1.
        public Transform Leaf(Transform parent,Vector3 hinge,float turn)
        {
            var leaf=Group(parent,"Gate leaf",hinge);
            leaves.Add((leaf,turn));
            return leaf;
        }
        public void Draw(bool opened)
        {
            if(blocker.activeSelf==opened) blocker.SetActive(!opened);
            if(opened && !open) since=Time.unscaledTime;
            open=opened;
            float t=open?Mathf.Clamp01((Time.unscaledTime-since)/Seconds):0;
            // Starts slowly, and falls back a little after it hits its stop.
            float swing=t<.8f?Mathf.SmoothStep(0,1,t/.8f):1-.035f*Mathf.Sin((t-.8f)/.2f*Mathf.PI);
            foreach(var (leaf,turn) in leaves) leaf.localRotation=Quaternion.Euler(0,turn*swing,0);
        }
        // For pictures taken while the clock stands still.
        public void Settle()=>since=Time.unscaledTime-Seconds;
    }
    SwingGate millGate,northGate,graveGate,weirGate,gardenGate;
    internal void SettleGates()
    {
        foreach(var gate in new[]{millGate,northGate,graveGate,weirGate,gardenGate}) gate.Settle();
        porch.Settle();
    }

    sealed partial class HouseMesh
    {
        // Slanted stripes over a board, cut off at its ends. `back` puts them on the other side.
        public void Stripes(Vector3 centre,Vector3 right,Vector3 up,float width,float height,float band)
        {
            var n=Vector3.Cross(right,up);
            float half=width*.5f;
            for(float x=-half-height;x<half;x+=band*2)
            {
                var strip=new List<Vector2>{new(x,-height*.5f),new(x+band,-height*.5f),new(x+band+height,height*.5f),new(x+height,height*.5f)};
                foreach(float side in new[]{-1f,1f})
                {
                    var cut=new List<Vector2>();
                    for(int i=0;i<strip.Count;i++)
                    {
                        Vector2 a=strip[i],b=strip[(i+1)%strip.Count];
                        bool inA=a.x*side<=half,inB=b.x*side<=half;
                        if(inA) cut.Add(a);
                        if(inA!=inB) cut.Add(a+(b-a)*((side*half-a.x)/(b.x-a.x)));
                    }
                    strip=cut;
                }
                Vector3 P(int i)=>centre+right*strip[i].x+up*strip[i].y;
                for(int i=2;i<strip.Count;i++)
                {
                    // The two sides of a board are drawn by two calls, so one winding is enough.
                    bool turned=Vector3.Dot(Vector3.Cross(P(i-1)-P(0),P(i)-P(0)),n)<0;
                    Quad(P(0),P(turned?i:i-1),P(turned?i-1:i),P(turned?i-1:i));
                }
            }
        }
        // A round plate or roller, closed at both ends.
        public void Disc(Vector3 a,Vector3 b,float radius,int sides=16)
        {
            var middle=(a+b)*.5f;
            Tube(middle,a,radius,radius,sides);
            Tube(middle,b,radius,radius,sides);
        }
        // A bent bar.
        public void Loop(Vector3 centre,Vector3 right,Vector3 up,float radius,float thick,float from=0,float to=360,int steps=14)
        {
            Vector3 P(int i)
            {
                float angle=Mathf.Lerp(from,to,i/(float)steps)*Mathf.Deg2Rad;
                return centre+(right*Mathf.Cos(angle)+up*Mathf.Sin(angle))*radius;
            }
            for(int i=0;i<steps;i++) Bar(P(i),P(i+1),thick,4);
        }
    }

    // Leaves out small parts from a distance, sooner at the lower quality levels.
    static void FadeOut(Transform small,float height)
    {
        var group=small.gameObject.AddComponent<LODGroup>();
        group.SetLODs(new[]{new LOD(height,small.GetComponentsInChildren<Renderer>())});
        group.RecalculateBounds();
    }

    // A warning board that reads from both sides.
    static void WarningBoard(HouseMesh board,HouseMesh stripe,Vector3 centre,float width,float height,float depth)
    {
        board.Box(centre,new(width,height,depth));
        float off=depth*.5f+.003f;
        stripe.Stripes(centre+Vector3.forward*off,Vector3.right,Vector3.up,width-.03f,height-.03f,.13f);
        stripe.Stripes(centre+Vector3.back*off,Vector3.left,Vector3.up,width-.03f,height-.03f,.13f);
    }
    // A chain with a padlock around the two meeting stiles.
    static void Padlock(Transform parent,Vector3 at,Material iron,Material brass)
    {
        HouseMesh chain=new(),padlock=new();
        for(int row=0;row<2;row++)
        for(int i=0;i<16;i++)
        {
            float angle=i*Mathf.PI*2/16;
            Vector3 P(float a)=>at+new Vector3(.105f*Mathf.Cos(a),.07f*row+.03f*Mathf.Sin(a+row),.075f*Mathf.Sin(a));
            Vector3 centre=P(angle),along=(P(angle+.1f)-P(angle-.1f)).normalized;
            var side=(i%2==0?Vector3.up:Vector3.Cross(along,Vector3.up)).normalized;
            chain.Loop(centre,along*1.45f,side,.0165f,.0052f,0,360,5);
        }
        padlock.Box(at+new Vector3(0,-.115f,.095f),new(.085f,.075f,.034f));
        chain.Loop(at+new Vector3(0,-.078f,.095f),Vector3.right,Vector3.up,.027f,.007f,0,180,7);
        var small=Group(parent,"Lock",Vector3.zero);
        chain.Attach(small,"Chain",iron,false);
        padlock.Attach(small,"Padlock",brass,false);
        FadeOut(small,.012f);
    }

    // Two iron leaves with spears, and scrolls between the rails.
    SwingGate IronGate(string name,Vector3 at,float yaw,float width,float opening,float turn,float out_,Material brass,out Transform frame)
    {
        var f=EdgeFinishes();
        frame=Group(root,name,at);
        frame.localRotation=Quaternion.Euler(0,yaw,0);
        var stop=Group(frame,"Locked",Vector3.zero).gameObject;
        stop.layer=3;
        var wall=stop.AddComponent<BoxCollider>();
        wall.center=Vector3.up*1.35f;
        wall.size=new(width,2.7f,.17f);
        var gate=new SwingGate(stop);
        float w=opening*.5f-.02f;
        foreach(float side in new[]{-1f,1f})
        {
            var leaf=gate.Leaf(frame,new(side*opening*.5f,0,out_),side*turn);
            var iron=new HouseMesh();
            var gold=new HouseMesh();
            float X(float x)=>-side*x;
            float Crown(float x)=>1.74f+.36f*Mathf.Pow(x/w,2);
            void Rail(float y,float high)=>iron.Box(new(X(w*.5f),y,0),new(w,high,.028f));
            iron.Box(new(X(.025f),.96f,0),new(.05f,1.84f,.05f));
            iron.Box(new(X(w-.02f),1.07f,0),new(.04f,2.06f,.04f));
            iron.Tube(new(X(.025f),1.88f,0),new(X(.025f),1.94f,0),.034f,.004f);
            Rail(.13f,.05f);Rail(.86f,.04f);Rail(1.09f,.04f);
            // The top rail rises towards the middle.
            for(int i=0;i<8;i++)
            {
                float a=w*i/8,b=w*(i+1)/8;
                iron.Tube(new(X(a),Crown(a)-.14f,0),new(X(b),Crown(b)-.14f,0),.02f,.02f,6);
            }
            int bars=Mathf.RoundToInt(w/.135f);
            for(int i=1;i<bars;i++)
            {
                float x=w*i/bars;
                Spear(iron,new(X(x),.13f,0),new(X(x),Crown(x),0),.0105f);
                // Half-height bars that keep dogs out.
                if(i<bars) Spear(iron,new(X(x-w*.5f/bars),.13f,0),new(X(x-w*.5f/bars),.55f,0),.008f);
                gold.Box(new(X(x),Crown(x)-.14f,0),new(.034f,.05f,.034f));
            }
            // Rings between the two middle rails, and a pair of scrolls under the top rail.
            for(int i=0;i<bars;i++) iron.Loop(new(X(w*(i+.5f)/bars),.975f,0),Vector3.right,Vector3.up,Mathf.Min(.09f,w*.5f/bars),.0065f,0,360,10);
            foreach(float s in new[]{-1f,1f})
            {
                iron.Loop(new(X(w*.5f)+s*.15f,1.36f,.016f),Vector3.right*s,Vector3.up,.13f,.009f,-60,200,12);
                iron.Loop(new(X(w*.5f)+s*.08f,1.4f,.016f),Vector3.right*s,Vector3.up,.055f,.008f,-160,120,9);
            }
            // Hinges on the pier, and a drop bolt.
            foreach(float y in new[]{.3f,1.5f})
            {
                iron.Tube(new(0,y-.05f,-.01f),new(0,y+.05f,-.01f),.03f,.03f);
                iron.Box(new(X(-.03f),y,-out_*.5f),new(.03f,.05f,out_));
            }
            iron.Tube(new(X(w-.02f),.03f,.03f),new(X(w-.02f),.5f,.03f),.01f,.01f,6);
            iron.Attach(leaf,"Wrought iron",f.iron);
            var collars=Group(leaf,"Collars",Vector3.zero);
            gold.Attach(collars,"Brass collars",brass,false);
            FadeOut(collars,.07f);
        }
        Padlock(stop.transform,new(0,1.02f,out_),f.zinc,brass);
        return gate;
    }

    void BuildChurchGates(Material brass,Material amber)
    {
        var f=EdgeFinishes();
        northGate=IronGate("Sint Matthias gate",new(1,0,-12.6f),0,4,4,-166,.29f,brass,out var north);
        foreach(float side in new[]{-1f,1f})
        {
            // Brick piers with a lantern.
            var pier=Group(north,"Gate pier",new(side*2.27f,0,0));
            var s=new Stretch(pier,1,7);
            s[f.old].Box(new(0,1.2f,0),new(.52f,2.4f,.52f));
            s[f.stone].Box(new(0,.15f,0),new(.62f,.3f,.62f));
            s[f.stone].Box(new(0,1.62f,0),new(.58f,.07f,.58f));
            s.Cap(f.stone,new(0,2.4f,0),.33f,.09f,.09f);
            foreach(float x in new[]{-.09f,.09f})
            foreach(float z in new[]{-.09f,.09f}) s[f.iron].Tube(new(x,2.52f,z),new(x*1.25f,2.8f,z*1.25f),.012f,.012f,5);
            s[f.iron].Box(new(0,2.53f,0),new(.24f,.04f,.24f));
            s[f.iron].Tube(new(0,2.8f,0),new(0,2.95f,0),.19f,.02f,4);
            s[amber].Tube(new(0,2.56f,0),new(0,2.7f,0),.045f,.03f,10);
            s.Finish("Gate pier");
        }
        // Its posts are the brick piers of the graveyard fence.
        graveGate=IronGate("Graveyard gate",new(54,0,48.5f),90,3,2.5f,-160,.27f,brass,out _);
    }

    // A steel post on a concrete foot, with a warning lamp on top.
    static void LampPost(Stretch s,EdgeFinish f,Material steel,Material lamp,Vector3 at,float high)
    {
        s[f.kerb].Box(at+Vector3.up*.16f,new(.44f,.32f,.44f));
        s[f.kerb].Box(at+Vector3.up*.35f,new(.36f,.06f,.36f));
        s[steel].Tube(at+Vector3.up*.3f,at+Vector3.up*high,.085f,.085f,12);
        s[steel].Tube(at+Vector3.up*high,at+Vector3.up*(high+.05f),.12f,.11f,12);
        // A dark collar, and bars that guard the glass.
        s[steel].Tube(at+Vector3.up*(high+.05f),at+Vector3.up*(high+.075f),.105f,.105f,12);
        foreach(float turn in new[]{20f,110f})
        {
            var side=Quaternion.Euler(0,turn,0)*Vector3.right*.1f;
            s[steel].Tube(at+side+Vector3.up*(high+.07f),at+side+Vector3.up*(high+.19f),.007f,.007f,4);
            s[steel].Tube(at-side+Vector3.up*(high+.07f),at-side+Vector3.up*(high+.19f),.007f,.007f,4);
            s[steel].Tube(at+side+Vector3.up*(high+.19f),at+Vector3.up*(high+.235f),.007f,.007f,4);
            s[steel].Tube(at-side+Vector3.up*(high+.19f),at+Vector3.up*(high+.235f),.007f,.007f,4);
        }
        lamp=f.lamp;
        s[lamp].Tube(at+Vector3.up*(high+.05f),at+Vector3.up*(high+.17f),.09f,.085f,12);
        s[lamp].Tube(at+Vector3.up*(high+.17f),at+Vector3.up*(high+.22f),.085f,.04f,12);
    }

    // The checkpoint on the way to the windmill: a barrier gate of steel tube with warning boards.
    void BuildMillGate(Material iron,Material amber,Material warning)
    {
        var f=EdgeFinishes();
        var frame=Group(root,"De Korenbloem • toll",new(1,0,-37.4f));
        var stop=Group(frame,"Locked",Vector3.zero).gameObject;
        stop.layer=3;
        var barrier=stop.AddComponent<BoxCollider>();
        barrier.center=new Vector3(0,1.4f,0);
        barrier.size=new Vector3(4,2.8f,.17f);
        millGate=new SwingGate(stop);
        var posts=new Stretch(frame,4,3);
        const float W=1.93f,Low=.24f,High=1.52f;
        foreach(float side in new[]{-1f,1f})
        {
            LampPost(posts,f,iron,amber,new(side*2.15f,0,0),1.92f);
            var leaf=millGate.Leaf(frame,new(side*1.98f,0,0),-side*92);
            var s=new Stretch(leaf,W,5);
            var tube=s[f.zinc];
            float X(float x)=>-side*x;
            foreach(float x in new[]{.03f,W*.5f,W-.03f}) tube.Tube(new(X(x),Low,0),new(X(x),High,0),.03f,.03f);
            foreach(float y in new[]{Low,High}) tube.Tube(new(X(.03f),y,0),new(X(W-.03f),y,0),.03f,.03f);
            tube.Tube(new(X(.05f),Low+.03f,0),new(X(W*.5f),.5f,0),.02f,.02f);
            for(int i=1;i<15;i++) tube.Box(new(X(W*i/15),(Low+High)*.5f,0),new(.009f,High-Low,.009f));
            foreach(float y in new[]{.66f,1.2f}) WarningBoard(s[f.sheet[1]],s[warning],new(X(W*.5f),y,0),W-.16f,.24f,.075f);
            // A round sign in the middle: closed to all traffic.
            var hub=new Vector3(X(W*.5f),.93f,0);
            foreach(float z in new[]{-1f,1f})
            {
                s[warning].Tube(hub,hub+Vector3.forward*z*.052f,.2f,.2f,20);
                s[f.sheet[1]].Tube(hub,hub+Vector3.forward*z*.056f,.145f,.145f,20);
            }
            foreach(float y in new[]{.4f,1.36f}) s[iron].Tube(new(0,y-.06f,0),new(0,y+.06f,0),.045f,.045f);
            // A castor under the far end.
            s[f.rubber].Disc(new(X(W-.1f),.09f,-.03f),new(X(W-.1f),.09f,.03f),.09f,12);
            s[iron].Box(new(X(W-.1f),.2f,0),new(.05f,.12f,.08f));
            s.Finish("Barrier gate");
        }
        posts.Finish("Barrier posts");
        Padlock(stop.transform,new(0,.94f,0),f.zinc,f.zinc);
    }

    // The field gate behind the windmill: five oak bars and a brace on each leaf.
    void BuildFieldGate(Material iron,Material amber,Material warning)
    {
        var f=EdgeFinishes();
        var frame=Group(root,"Watermolen • gate",new(VillageBoundary.WeirX,0,VillageBoundary.Weir));
        var stop=Group(frame,"Locked",Vector3.zero).gameObject;
        stop.layer=3;
        var barrier=stop.AddComponent<BoxCollider>();
        barrier.center=new Vector3(0,1.4f,0);
        barrier.size=new Vector3(4,2.8f,.3f);
        weirGate=new SwingGate(stop);
        var oak=f.fence[1];
        var posts=new Stretch(frame,4,9);
        const float W=1.83f;
        foreach(float side in new[]{-1f,1f})
        {
            posts[oak].Upright(new(side*2.02f,1,0),new(.24f,2,.24f));
            posts.Cap(oak,new(side*2.02f,2,0),.14f,.03f,.09f);
            posts[amber].Tube(new(side*2.02f,1.72f,.12f),new(side*2.02f,1.72f,.15f),.06f,.055f,12);
            var leaf=weirGate.Leaf(frame,new(side*1.87f,0,0),-side*76);
            var s=new Stretch(leaf,W,11);
            float X(float x)=>-side*x;
            // The bars lie closer together near the ground, against lambs.
            foreach(float y in new[]{.26f,.45f,.68f,.96f,1.3f})
                s.Beam(oak,new(X(.05f),y+s.Range(-.008f,.008f),0),new(X(W-.03f),y+s.Range(-.008f,.008f),0),y>1.2f?.12f:.09f,.04f);
            s[oak].Upright(new(X(.055f),.82f,0),new(.11f,1.34f,.075f));
            s[oak].Upright(new(X(W-.045f),.8f,0),new(.09f,1.24f,.075f));
            s[oak].Upright(new(X(W*.5f),.78f,.034f),new(.08f,1.06f,.024f));
            s.Beam(oak,new(X(.1f),.24f,-.034f),new(X(W-.1f),1.3f,-.034f),.085f,.024f);
            foreach(float y in new[]{.45f,1.3f})
            {
                s[f.iron].Box(new(X(.24f),y,.026f),new(.52f,.04f,.012f));
                s[f.iron].Tube(new(0,y-.05f,.02f),new(0,y+.05f,.02f),.022f,.022f);
            }
            WarningBoard(s[f.sheet[1]],s[warning],new(X(W*.5f),1.12f,.055f),.92f,.2f,.02f);
            s.Finish("Field gate");
        }
        posts.Finish("Gate posts");
        Padlock(stop.transform,new(0,.82f,0),f.zinc,f.zinc);
    }

    // The way out through the back garden: two low leaves of upright boards.
    void BuildGardenGate()
    {
        var f=EdgeFinishes();
        var at=NightWatch.Sites[1];
        var frame=Group(root,"Garden gate",new(at.x,0,at.z));
        gardenGate=new SwingGate(Group(frame,"Locked",Vector3.zero).gameObject);
        var posts=new Stretch(frame,2,13);
        const float W=.93f;
        foreach(float side in new[]{-1f,1f})
        {
            posts[f.fence[1]].Upright(new(side*1.0f,.72f,0),new(.12f,1.44f,.12f));
            posts.Cap(f.fence[1],new(side*1.0f,1.44f,0),.075f,.02f,.05f);
            var leaf=gardenGate.Leaf(frame,new(side*.94f,0,0),-side*98);
            var s=new Stretch(leaf,W,17);
            float X(float x)=>-side*x;
            for(int i=0;i<7;i++)
            {
                float x=(i+.5f)*W/7,top=.98f-.09f*Mathf.Sin(Mathf.PI*.5f*(1-x/W));
                s[f.paint[0]].Upright(new(X(x),.05f+top*.5f,.012f),new(W/7-.012f,top-.02f,.022f));
            }
            foreach(float y in new[]{.24f,.76f})
            {
                s[f.fence[1]].Box(new(X(W*.5f),y,-.018f),new(W-.02f,.085f,.034f));
                s[f.iron].Box(new(X(.2f),y,.027f),new(.4f,.035f,.01f));
            }
            s.Beam(f.fence[1],new(X(.07f),.26f,-.018f),new(X(W-.07f),.74f,-.018f),.075f,.032f);
            s.Finish("Garden gate");
        }
        posts.Finish("Garden gate posts");
    }
}
