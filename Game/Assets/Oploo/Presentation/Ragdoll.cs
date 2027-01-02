using UnityEngine;

// Points held together by links that fall, slide and come to rest against the colliders of the village.
// A dead villager uses seventeen of them, a loose limb two and a scrap one. The points move in fixed
// steps, so a body falls the same way at any frame rate.
internal sealed class Ragdoll
{
    internal const float Step=1f/60;
    const float Gravity=10.5f,Fastest=15,Skin=.02f;
    const int Passes=9;
    // Metres per pass that a slack joint opens at most.
    const float Sag=.0025f;
    // Metres per step that a kneeling body slides open.
    const float Spread=.004f;

    // `rest` is how far apart two points drift once the body goes slack, or 0.
    // `start` is the distance when it died.
    struct Link{public int a,b;public float min,max,rest,start;}
    // `reach` is how far the flesh keeps the bone from this surface.
    struct Plane{public Vector3 point,normal;public bool on;public float reach;}

    readonly int count;
    internal readonly Vector3[] p;
    readonly Vector3[] old,from,shown,before;
    internal readonly float[] radius;
    // Parts that have come off no longer touch anything.
    internal readonly bool[] gone;
    // Every point remembers two surfaces, enough for a corner of a floor and a wall.
    readonly Plane[] planes;
    readonly float[] lowest;
    Link[] links=new Link[48];
    int used;
    // Set by the owner once the weight lies on the ground.
    internal bool Down=true;
    float carry,calm;
    // What it can still spend on moving and climbing.
    float energy;
    int ticks;
    internal float Age {get;private set;}
    internal bool Asleep {get;private set;}
    // Set in the step in which something hits the ground hard enough to hear or bleed.
    internal float Thud;
    // Drawn this much lower than the colliders, for bodies in the stream. Below zero it is drawn higher.
    internal float Sunk;
    // Ground for places without a collider under them.
    float bottom=float.NegativeInfinity;
    // Thickness of the body around a point in some direction. Without it `radius` counts.
    internal System.Func<int,Vector3,float> Flesh;
    // From 0 to 1: how far the joints have gone slack. The owner raises it once the body is down,
    // and with Easing on the body does not go to rest before that is done.
    internal float Slack;
    internal bool Easing;
    // Set by the owner while the body kneels with its middle in the air. Everything slides away from
    // under that middle then, until it lies flat.
    internal bool Bridged;
    internal Vector3 Middle;
    // The point that each point hangs from, to find limbs that stick through a step or a wall.
    internal int[] Chain;
    // Extra rules of the owner, applied together with the links.
    internal System.Action Limits;

    internal Ragdoll(int count)
    {
        this.count=count;
        p=new Vector3[count];old=new Vector3[count];from=new Vector3[count];shown=new Vector3[count];
        radius=new float[count];gone=new bool[count];before=new Vector3[count];planes=new Plane[count*2];lowest=new float[count];
    }

    internal void Clear()
    {
        used=0;energy=float.PositiveInfinity;carry=calm=Age=Thud=Sunk=Slack=0;ticks=0;Asleep=Easing=Bridged=false;
        System.Array.Clear(planes,0,planes.Length);
        System.Array.Clear(gone,0,count);
    }
    internal void Tie(int a,int b,float min,float max,float rest=0)
    {
        if(used==links.Length) System.Array.Resize(ref links,used*2);
        links[used++]=new Link{a=a,b=b,min=min,max=max,rest=rest};
    }

    // Call once the points are in place. `ground` is where the simulation says the floor is.
    internal void Begin(Vector3 velocity,float ground)
    {
        for(int i=0;i<count;i++){old[i]=p[i]-velocity*Step;before[i]=old[i];shown[i]=p[i];lowest[i]=radius[i];}
        for(int k=0;k<used;k++) links[k].start=(p[links[k].a]-p[links[k].b]).magnitude;
        var top=p[0]+Vector3.up*(Sunk+.3f);
        bool solid=Physics.Raycast(top,Vector3.down,out var under,8,1,QueryTriggerInteraction.Ignore);
        bottom=solid?ground-9:ground;
        // Lawns and streets are drawn a hand's width above their colliders. Villagers walk on what is drawn.
        float above=ground-under.point.y;
        if(solid && Sunk==0 && above>0 && above<.13f) Sunk=-above;
    }
    internal void Push(int i,Vector3 velocity){old[i]-=velocity*Step;Asleep=false;calm=0;energy=float.PositiveInfinity;}
    internal Vector3 Speed(int i)=>(p[i]-old[i])/Step;
    // Between the last two steps, so that motion stays smooth above 60 frames a second.
    internal Vector3 At(int i)=>Vector3.Lerp(shown[i],p[i],Asleep?1:Mathf.Clamp01(carry/Step));

    // `target` is a pose to follow while the body still has some tension in it.
    internal void Advance(float dt,Vector3[] target=null,float grip=0)
    {
        if(Asleep) return;
        carry=Mathf.Min(carry+dt,Step*16);
        while(carry>=Step && !Asleep)
        {
            carry-=Step;
            Tick(target,grip);
        }
    }

    void Tick(Vector3[] target,float grip)
    {
        Age+=Step;ticks++;
        float keep=Age<1.2f?.993f:Mathf.Max(.86f,.98f-.06f*(Age-1.2f));
        var fall=Vector3.down*(Gravity*Step*Step);
        for(int i=0;i<count;i++)
        {
            shown[i]=from[i]=p[i];
            var move=Vector3.ClampMagnitude((p[i]-old[i])*keep,Fastest*Step);
            old[i]=p[i];
            p[i]+=move+fall;
            if(Bridged)
            {
                var away=p[i]-Middle;
                away.y=0;
                if(away.sqrMagnitude>.01f) p[i]+=away.normalized*Spread;
            }
            if(grip>0 && target!=null && !gone[i]) p[i]=Vector3.Lerp(p[i],target[i],grip);
        }
        for(int i=0;i<count && Flesh!=null;i++)
        {
            if(gone[i]) continue;
            lowest[i]=Thicken(lowest[i],i,Vector3.up);
            for(int k=i*2;k<i*2+2;k++) if(planes[k].on) planes[k].reach=Thicken(planes[k].reach,i,planes[k].normal);
        }
        // A body that is down loses the spring in its bones, or it keeps creeping about.
        float dull=Mathf.Clamp01((Age-1)/.8f)*.9f;
        for(int pass=0;pass<Passes;pass++)
        {
            for(int k=0;k<used;k++)
            {
                ref var link=ref links[k];
                var d=p[link.b]-p[link.a];
                float length=d.magnitude;
                // Whoever died bent over opens up in half a second, without a jolt.
                float least=link.rest>0?Mathf.Min(link.min,link.start+Age*.8f):link.min;
                // A limb that still hangs in the air after that just drops.
                // Limbs that are jammed under a raised body give way.
                if(Bridged && link.max>50) least*=.8f;
                bool hangs=link.rest>0 && Chain[link.b]>=0 && Slack>.4f && !planes[link.b*2].on && !planes[link.b*2+1].on;
                if(hangs) least*=Mathf.Lerp(1,.6f,(Slack-.4f)*3);
                float want=Mathf.Clamp(length,least,link.max);
                // Slack joints open by their own weight: slowly, and not against a wall.
                if(Slack>0 && !hangs && link.rest>0 && length<link.rest && length>1e-5f && !gone[link.a] && !gone[link.b])
                {
                    var open=d*(Mathf.Min(link.rest-length,Sag*Mathf.Min(1,Slack*2))*.5f/length);
                    Shift(link.a,-open,1);Shift(link.b,open,1);
                }
                if(length<1e-5f || Mathf.Abs(want-length)<1e-5f) continue;
                d*=(length-want)*.5f/length;
                // A joint at its limit stops there. Only bones pass speed on.
                Shift(link.a,d,link.min==link.max?dull:Soft);
                Shift(link.b,-d,link.min==link.max?dull:Soft);
            }
            if(!Bridged) Limits?.Invoke();
            for(int i=0;i<count;i++) Rest(i);
        }
        float quick=0;
        for(int i=0;i<count;i++)
        {
            // A stretched knee that snaps to its other side takes a few steps for it.
            if(Flesh!=null)
            {
                var jump=p[i]-from[i];
                float most=Mathf.Max((from[i]-before[i]).magnitude+.022f,.03f),far=jump.magnitude;
                if(far>most) Shift(i,jump*(most/far-1),1);
                before[i]=from[i];
            }
            Touch(i);
            if(!gone[i]) quick=Mathf.Max(quick,(p[i]-from[i]).sqrMagnitude);
        }
        Spend(grip>0);
        // Lying still for a third of a second, or fidgeting for too long.
        float still=Mathf.Lerp(.0025f,.006f,(Age-1.2f)/2);
        calm=quick<still*still && !Bridged && (!Easing || Slack>=1)?calm+Step:0;
        if(calm>.33f || Age>7){Asleep=true;for(int i=0;i<count;i++) shown[i]=p[i];}
    }

    // Joints that push against a wall and a floor at once would make a body jump up again. Nothing dead
    // does that, so a step never leaves it with more energy than it had.
    void Spend(bool led)
    {
        float moving=0,height=0;
        for(int i=0;i<count;i++)
        {
            if(gone[i]) continue;
            moving+=.5f*Speed(i).sqrMagnitude;
            height+=Gravity*p[i].y;
        }
        if(!led && moving+height>energy)
        {
            float keep=Mathf.Sqrt(Mathf.Max(0,energy-height)/Mathf.Max(moving,1e-6f));
            for(int i=0;i<count;i++) old[i]=p[i]-(p[i]-old[i])*keep;
            return;
        }
        energy=led?float.PositiveInfinity:moving+height;
    }

    // Moves a point. `soft` is the share that does not turn into speed.
    internal const float Soft=.85f;
    internal void Shift(int i,Vector3 by,float soft=Soft){p[i]+=by;old[i]+=by*soft;}

    // Grows and shrinks slowly, so that a body that rolls over is not pushed up with a jolt.
    float Thicken(float now,int i,Vector3 normal)=>Mathf.MoveTowards(now,Flesh(i,-normal),now<0?.014f:.005f);

    // Keeps a point outside the surfaces it touched last.
    void Rest(int i)
    {
        if(gone[i]) return;
        for(int k=i*2;k<i*2+2;k++)
        {
            if(!planes[k].on) continue;
            float depth=planes[k].reach-Vector3.Dot(p[i]-planes[k].point,planes[k].normal);
            if(depth>0) p[i]+=planes[k].normal*depth;
        }
        float low=bottom+lowest[i]-p[i].y;
        if(low>0) p[i]+=Vector3.up*low;
    }

    void Touch(int i)
    {
        if(gone[i]) return;
        var rise=Vector3.up*Sunk;
        var way=p[i]-from[i];
        float length=way.magnitude,r=radius[i];
        if(length>1e-6f && Physics.SphereCast(from[i]+rise,r*.9f,way/length,out var hit,length+Skin,1,QueryTriggerInteraction.Ignore))
        {
            var at=hit.point-rise;
            // Where it stops, unless it only came near.
            if(hit.distance<length) p[i]=from[i]+way*(hit.distance/length);
            Learn(i,at,hit.normal);
        }
        // Something between this point and the one it hangs from: it was inside a step or a wall all along.
        if(Chain!=null && Chain[i]>=0 && (ticks+i)%4==0)
        {
            var start=p[Chain[i]];
            var bone=p[i]-start;
            bool stuck=Physics.Raycast(start+rise,bone,out var wall,bone.magnitude,1,QueryTriggerInteraction.Ignore);
            for(int k=i*2;k<i*2+2;k++) if(planes[k].on && planes[k].reach<0) planes[k].on=false;
            if(stuck)
            {
                // From as deep as it is now, it comes out a little every step.
                float deep=Vector3.Dot(p[i]+rise-wall.point,wall.normal);
                if(deep<0) Learn(i,wall.point-rise,wall.normal,deep);
            }
        }
        // A surface is forgotten when the point has slid off its edge.
        for(int k=i*2;k<i*2+2;k++)
        {
            if(!planes[k].on || planes[k].reach<0 || (ticks+i+k)%3!=0) continue;
            var n=planes[k].normal;
            if(Physics.Raycast(p[i]+rise,-n,out var below,Mathf.Max(r,planes[k].reach)+.07f,1,QueryTriggerInteraction.Ignore) && Vector3.Dot(below.normal,n)>.8f)
            {
                planes[k].point=below.point-rise;
                planes[k].normal=below.normal;
            }
            else planes[k].on=false;
        }
        Rest(i);
        // Rough ground: no bounce, and little sliding.
        for(int k=i*2;k<i*2+3;k++)
        {
            Vector3 n;
            if(k==i*2+2){if(p[i].y>bottom+lowest[i]+.004f) continue;n=Vector3.up;}
            else
            {
                if(!planes[k].on || Vector3.Dot(p[i]-planes[k].point,planes[k].normal)>planes[k].reach+.004f) continue;
                n=planes[k].normal;
            }
            var move=p[i]-old[i];
            float into=Vector3.Dot(move,n);
            // What it was doing before the surface stopped it.
            Thud=Mathf.Max(Thud,-Vector3.Dot(way,n)/Step);
            var slide=move-n*into;
            float drag=Bridged?.04f:slide.sqrMagnitude<.0012f*.0012f?1:n.y>.5f?.26f:.1f;
            // What lies on the ground sticks to it, or the pull of the joints would slowly drag the body along.
            var crept=p[i]-from[i];
            crept-=n*Vector3.Dot(crept,n);
            float hold=n.y>.5f && !Bridged && (Down || Age>4) && (!Easing || Slack>=1)?Mathf.Lerp(0,.005f,Age-.6f):0;
            if(crept.sqrMagnitude<hold*hold){p[i]-=crept;drag=1;}
            old[i]=p[i]-slide*(1-drag)-n*(Mathf.Max(0,into)*.5f);
        }
    }

    void Learn(int i,Vector3 point,Vector3 normal,float deep=0)
    {
        int free=i*2;
        float reach=radius[i];
        for(int k=i*2;k<i*2+2;k++)
        {
            if(planes[k].on && Vector3.Dot(planes[k].normal,normal)>.85f){free=k;reach=planes[k].reach;break;}
            if(!planes[k].on) free=k;
        }
        planes[free]=new Plane{point=point,normal=normal,on=true,reach=deep<0?deep:reach};
    }
    // Whether a point leans on something upright.
    internal bool Leans(int i)
    {
        for(int k=i*2;k<i*2+2;k++) if(planes[k].on && Mathf.Abs(planes[k].normal.y)<.5f) return true;
        return false;
    }
    // Whether nothing carries a point.
    internal bool Hangs(int i)
    {
        for(int k=i*2;k<i*2+2;k++)
            if(planes[k].on && Vector3.Dot(p[i]-planes[k].point,planes[k].normal)<planes[k].reach+.03f) return false;
        return p[i].y>bottom+lowest[i]+.03f;
    }
    // The surface under a point that lies on something.
    internal bool Lies(int i,out Vector3 point,out Vector3 normal)
    {
        for(int k=i*2;k<i*2+2;k++)
            if(planes[k].on && planes[k].normal.y>.5f){point=planes[k].point;normal=planes[k].normal;return true;}
        point=new Vector3(p[i].x,bottom,p[i].z);normal=Vector3.up;
        return p[i].y<bottom+lowest[i]+.02f;
    }
}
