using System.Collections.Generic;
using System.IO;
using UnityEngine;

// How a hand holds something, in the space of the weapon (metres, origin on the bore above the trigger).
internal sealed class HandPose
{
    internal Vector3 at;
    internal Quaternion turn=Quaternion.identity;
    internal readonly Quaternion[] fingers=new Quaternion[15]; // thumb to little finger, three joints each

    internal void Set(HandPose p){at=p.at;turn=p.turn;p.fingers.CopyTo(fingers,0);}
    internal void Blend(HandPose p,float t)
    {
        if(t<=0) return;
        at=Vector3.Lerp(at,p.at,t);
        turn=Quaternion.Slerp(turn,p.turn,t);
        for(int i=0;i<15;i++) fingers[i]=Quaternion.Slerp(fingers[i],p.fingers[i],t);
    }
    internal void Move(Vector3 offset,Quaternion spin){at=offset+spin*at;turn=spin*turn;}
    // Opens the four fingers, and the thumb a little.
    internal void Open(float amount)
    {
        for(int i=0;i<15;i++) fingers[i]=Quaternion.Slerp(fingers[i],Quaternion.identity,i<3?amount*.5f:amount);
    }

    // Written by tools/weapons/build_hands.py: right hand on the grip, left hand
    // supporting, left hand on the magazine.
    static Dictionary<string,HandPose[]> all;
    internal static HandPose[] For(string key)
    {
        if(all==null)
        {
            all=new Dictionary<string,HandPose[]>();
            using var file=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Arms/poses").bytes));
            Quaternion Q()=>new(file.ReadSingle(),file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
            file.ReadInt32();
            for(int n=file.ReadInt32();n>0;n--)
            {
                string name=file.ReadString();
                var set=new HandPose[3];
                for(int i=0;i<3;i++)
                {
                    var pose=set[i]=new HandPose{at=new(file.ReadSingle(),file.ReadSingle(),file.ReadSingle()),turn=Q()};
                    for(int j=0;j<15;j++) pose.fingers[j]=Q();
                }
                all[name]=set;
            }
        }
        return all[key is "buis" or "boog"?"schar":key];
    }
}

// The moving parts of a weapon and both hands at one moment: firing, racking and reloading.
// Everything is in weapon space, so the same motion serves every camera and resolution.
internal sealed class GunAction
{
    internal enum Feed { Magazine,Tube,Cylinder,Break }
    internal struct Placed
    {
        internal Vector3 at;
        internal Quaternion turn;
        internal bool hidden;
    }

    internal readonly Dictionary<string,Placed> parts=new();
    internal readonly HandPose left=new(),right=new();
    // Added to the pose of the whole weapon: metres and degrees.
    internal Vector3 shift,tilt;
    internal readonly Feed feed;
    internal readonly bool pistol;
    internal readonly bool wrist;        // the right hand holds the stock itself
    readonly string key;
    readonly HandPose[] holds;
    readonly HandPose work=new();
    readonly Dictionary<string,Vector3> anchor;
    bool knobbed=>key=="duin" || key=="trom";     // the cocking handle sits on the bolt
    bool bolted=>key=="reiger" || key=="boer";     // worked by hand after every shot
    bool belted=>key=="eclipse" || key=="zaag";     // a cover on top, with a belt under it
    readonly float stroke;      // travel of the slide or bolt, metres
    readonly bool locks;        // stays open on an empty magazine
    float since=9,loading,spin,turned;
    bool wound;
    // Where the weight of the weapon is during a reload, and how fast it moves.
    Vector3 heftShift,heftTilt,driftShift,driftTilt;

    internal GunAction(string name,Dictionary<string,Vector3> anchors)
    {
        key=name;anchor=anchors;holds=HandPose.For(name);
        pistol=name=="op12" || name=="k12" || name=="wolf" || name=="straal" || name=="vijf" || name=="haak" || name=="zak";
        wrist=name=="cinder" || name=="eik" || name=="dubbel" || name=="licht" || name=="boer";
        feed=name=="cinder"?Feed.Tube:name=="wolf"?Feed.Cylinder:name=="dubbel"?Feed.Break:Feed.Magazine;
        stroke=name switch{"op12"=>.046f,"k12"=>.046f,"spark"=>.05f,"duin"=>.066f,"msmc"=>.05f,"cinder"=>.076f,"reiger"=>.088f,
            "vespers"=>.082f,"brak"=>.074f,"donder"=>.07f,"straal"=>.011f,"wiek"=>0,
            "vijf"=>.042f,"galm"=>.082f,"valk"=>.07f,"eik"=>.07f,"storm"=>.074f,"hamer"=>.066f,"kanon"=>.09f,
            "kort"=>.05f,"zwerm"=>.045f,"oud"=>.066f,"schar"=>.07f,"haan"=>.06f,"zaag"=>.07f,"sperwer"=>.082f,
            "haak"=>.040f,"zak"=>.032f,"pijp"=>.066f,"prik"=>.034f,"licht"=>.055f,"boer"=>.082f,_=>.062f};
        locks=name=="op12" || name=="k12" || name=="peel" || name=="msmc" || name=="donder" ||
            name=="vijf" || name=="valk" || name=="eik" || name=="kanon" || name=="schar" || name=="sperwer" || name=="haak" || name=="zak" || name=="prik";
    }

    static float Ease(float a,float b,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
    // Up between a and b, down between c and d.
    static float Hold(float a,float b,float c,float d,float x)=>Ease(a,b,x)*(1-Ease(c,d,x));
    static float Bump(float centre,float width,float x){float q=(x-centre)/width;return Mathf.Exp(-q*q);}

    Vector3 At(string name)=>anchor.TryGetValue(name,out var p)?p:Vector3.zero;
    void Put(string part,Vector3 at,Quaternion turn,bool hidden=false)=>parts[part]=new Placed{at=at,turn=turn,hidden=hidden};
    void Put(string part,Vector3 at)=>Put(part,at,Quaternion.identity);
    void Swing(string part,Vector3 pivot,Quaternion turn,Vector3 slide=default,bool hidden=false)=>
        Put(part,pivot-turn*pivot+slide,turn,hidden);

    internal void Reset(){since=9;loading=0;heftShift=heftTilt=driftShift=driftTilt=Vector3.zero;StopSails();}
    internal void StopSails(){spin=turned=0;wound=false;}

    // reload: 0 to 1 while reloading, below 0 otherwise. empty: nothing in the weapon.
    internal void Evaluate(float reload,bool empty,bool fired,int shots,float dt)
    {
        since=fired?dt:since+dt;
        bool busy=reload>=0;
        float t=busy?reload:0;
        loading=Mathf.MoveTowards(loading,busy?1:0,dt/.16f);
        shift=tilt=Vector3.zero;
        right.Set(holds[0]);
        left.Set(holds[1]);

        // The trigger finger squeezes with every shot.
        float squeeze=Mathf.Clamp01(1-since/.11f);
        for(int i=4;i<6;i++) right.fingers[i]=Quaternion.Slerp(right.fingers[i],right.fingers[i]*right.fingers[i],squeeze*.16f);
        Swing("trigger",new(0,-.012f,0),Quaternion.Euler(9*squeeze,0,0));

        float action=0;         // 0 closed, 1 fully open
        if(key=="cinder") action=Pump();
        else if(bolted) action=Bolt(busy && empty?Mathf.InverseLerp(.80f,1,t):since<1.1f && !busy?Mathf.InverseLerp(.20f,.86f,since):0);
        else if(key!="wolf" && key!="eclipse" && key!="dubbel") action=since<.085f?Mathf.Sin(Mathf.PI*since/.085f):0;

        if(feed==Feed.Tube) Shells(t,busy);
        else if(feed==Feed.Cylinder) Cylinder(t,busy,shots);
        else if(feed==Feed.Break) Break(t,busy);
        else action=Mathf.Max(action,Magazine(t,busy,empty));
        // The glowing bars sit in the power cell and leave the grip with it.
        if(key=="straal") parts["chargecell"]=parts["mag"];
        if(key=="wiek") Sails(t,busy,fired,dt);

        var back=Vector3.back*(stroke*action);
        if(pistol)
        {
            Put("slide",back);
            if(key=="haak") Toggle(action);
            // The slide pushes the hammer down on its way back.
            Swing("hammer",new(0,-.010f,-.066f),Quaternion.Euler(-34*Mathf.Clamp01(action*2.2f),0,0));
        }
        else if(!bolted) Put("bolt",back);
        if(knobbed) Put("handle",back);
        Heft(busy,dt);
    }

    // A weapon has weight: it lags behind the wrists, swings a little too far and rocks after a knock.
    // Only part of the pose follows the spring, so a slap on the magazine stays sharp.
    void Heft(bool busy,float dt)
    {
        if(!busy && loading<=0 || dt>.2f)
        {
            heftShift=shift;heftTilt=tilt;
            driftShift=driftTilt=Vector3.zero;
            return;
        }
        float rate=pistol?25:key is "zaag" or "donder" or "eclipse" or "trom" or "kanon" or "hamer"?15:19;
        // Small steps, so that it moves the same at every frame rate.
        int steps=Mathf.CeilToInt(dt*240);
        float step=dt/Mathf.Max(1,steps);
        for(int i=0;i<steps;i++)
        {
            driftShift+=((shift-heftShift)*(rate*rate)-driftShift*(1.1f*rate))*step;
            driftTilt+=((tilt-heftTilt)*(rate*rate)-driftTilt*(1.1f*rate))*step;
            heftShift+=driftShift*step;
            heftTilt+=driftTilt*step;
        }
        float share=.65f*loading;
        shift=Vector3.LerpUnclamped(shift,heftShift,share);
        tilt=Vector3.LerpUnclamped(tilt,heftTilt,share);
    }

    // The Luger opens like a knee: the rear link swings up, and the front one follows it down to the bolt.
    void Toggle(float action)
    {
        Vector3 heel=At("hinge"),knee=At("knee"),toe=At("linkend");
        float a=(knee-heel).magnitude,b=(toe-knee).magnitude;
        float up=62*action,down=Mathf.Asin(a*Mathf.Sin(up*Mathf.Deg2Rad)/b)*Mathf.Rad2Deg;
        var rear=Quaternion.Euler(-up,0,0);
        Swing("toggle",heel,rear);
        Swing("link",knee,Quaternion.Euler(down,0,0),heel+rear*(knee-heel)-knee);
    }

    // The sails whirl with every gust and while a fresh bottle fills, and always come to rest crosswise:
    // the shooter looks through the gap between the upper two. `spin` runs after `turned`, in degrees.
    void Sails(float t,bool busy,bool fired,float dt)
    {
        if(fired) turned+=1080;
        bool full=busy && t>.78f;
        if(full && !wound) turned+=360;
        wound=full;
        spin=Mathf.Lerp(spin,turned,1-Mathf.Exp(-3.6f*dt));
        if(turned-spin<.05f) spin=turned=0;
        Swing("sails",At("axle"),Quaternion.Euler(0,0,-spin));
        parts["chargewindsails"]=parts["sails"];
        parts["chargewindmag"]=parts["mag"];
        // The blast throws the whole staff back in the hands.
        float kick=since<.5f?Mathf.Exp(-since*9)*Mathf.Clamp01(since/.03f):0;
        shift+=new Vector3(0,.004f,-.03f)*kick;
    }

    // Swapping a magazine, and racking the action when the old one ran dry.
    float Magazine(float t,bool busy,bool empty)
    {
        var seat=At("magtop");
        var way=At("magdir").normalized;
        float action=0;
        if(!busy)
        {
            Put("mag",Vector3.zero);
            if(belted){Put("cover",Vector3.zero);Put("belt",Vector3.zero);Put("handle",Vector3.zero);}
            else if(!knobbed) Put("handle",Vector3.zero);
            return locks && empty && since>.05f?1:0;
        }
        float draw=Ease(.10f,.24f,t)*(1-Ease(.64f,.765f,t)),away=Hold(.19f,.36f,.45f,.66f,t);
        // The Ray Gun: the hand holds the fresh power cell up beside the gun before it goes in.
        bool cell=key=="straal";
        float show=0;
        if(cell)
        {
            draw=Ease(.10f,.24f,t)*(1-Ease(.665f,.765f,t));
            away=Hold(.17f,.32f,.34f,.52f,t);
            show=Hold(.34f,.52f,.58f,.68f,t);
        }
        // Kalashnikov, FAL and M14 magazines hook in at the front and rock into place.
        float rock=key is "vespers" or "brak" or "galm" or "storm" or "valk" or "eik" or "sperwer"?Hold(.07f,.17f,.70f,.80f,t):0;
        float length=pistol?.112f:key is "msmc" or "kort"?.13f:key is "eclipse" or "donder" or "trom" or "hamer" or "zaag" or "pijp"?.06f:key=="zwerm"?.045f:.085f;
        var turn=Quaternion.Euler(-30*rock+14*away-30*show,18*away+70*show,-26*away+20*show);
        var slide=way*(length*draw)+new Vector3(-.10f,-.27f,-.09f)*away+new Vector3(-.12f,.10f,.05f)*show;
        Swing("mag",seat,turn,slide);
        var grab=holds[2];
        work.Set(grab);
        // Low on the power cell, so that its bars show above the fingers.
        if(cell) work.at+=way*.03f;
        work.Move(seat-turn*seat+slide,turn);
        // A slap to seat it.
        float slap=Bump(.775f,.016f,t);
        work.Open(.35f*Hold(.05f,.09f,.10f,.14f,t));
        float touch=Hold(0,.105f,.80f,.90f,t);
        bool rack=empty && !locks && anchor.ContainsKey("handle");
        float pull=rack?Hold(.88f,.925f,.935f,.955f,t):0;
        if(rack) touch=Hold(0,.105f,.78f,.86f,t);
        // The hand swings out and round, not through the weapon.
        float swing=4*touch*(1-touch);
        left.Blend(work,touch);
        left.at+=new Vector3(-.035f,-.03f,0)*swing;
        left.Open(.45f*swing);
        if(rack)
        {
            var knob=At("handle")+Vector3.back*(stroke*pull);
            bool far=knob.x>0;
            var hand=far?right:left;
            work.Set(hand);
            // Hook the first two fingers over the handle.
            var reach=new Vector3(far?-.018f:.018f,-.020f,.112f);
            work.turn=Quaternion.Euler(8,far?-38:38,far?-42:42)*Quaternion.Euler(0,0,far?-90:90);
            work.at=knob-work.turn*reach;
            for(int i=3;i<15;i++) work.fingers[i]=Quaternion.Euler(i%3==0?36:i%3==1?62:34,0,0);
            float on=Hold(.79f,.875f,.955f,1,t),arc=4*on*(1-on);
            hand.Blend(work,on);
            hand.at+=new Vector3(far?.05f:-.05f,.012f,0)*arc;
            action=pull;
        }
        if(!knobbed && !belted) Put("handle",Vector3.back*(stroke*(rack && key!="donder"?pull:rack?pull*.8f:0)));
        if(locks && empty) action=1-Ease(.855f,.875f,t);
        if(belted)
        {
            // Open the cover, lay in the belt, close it again.
            float open=Hold(.05f,.13f,.80f,.865f,t);
            Swing("cover",At("hinge"),Quaternion.Euler(-62*open,0,0));
            Put("belt",slide*Mathf.Clamp01(draw*2),Quaternion.identity,away>.02f);
            Put("handle",Vector3.back*(stroke*pull));
        }

        float lean=Hold(.0f,.14f,.80f,1,t);
        if(pistol)
        {
            shift=new Vector3(-.018f,.050f,-.01f)*lean;
            tilt=new Vector3(-16,10,-26)*lean;
        }
        else
        {
            shift=new Vector3(-.020f,.046f,-.02f)*lean;
            tilt=new Vector3(-13,13,-30)*lean;
        }
        float tug=Bump(.12f,.03f,t);
        shift+=new Vector3(0,-.010f*tug+.013f*slap,0);
        tilt+=new Vector3(3.5f*tug-4.5f*slap,0,-3*slap);
        if(rack)
        {
            float on=Hold(.80f,.88f,.955f,1,t);
            tilt+=new Vector3(-2+5*pull,-4,16)*on;
            shift+=new Vector3(.01f,-.008f,-.016f*pull)*on;
        }
        else if(locks && empty) tilt+=new Vector3(3*Bump(.88f,.018f,t),0,0);
        return action;
    }

    // Pump gun: shot, back, forward. The left hand and the bolt travel with the forend.
    float Pump()
    {
        float back=Hold(.13f,.27f,.33f,.47f,since);
        var travel=Vector3.back*(stroke*back);
        Put("pump",travel);
        left.at+=travel;
        tilt+=new Vector3(-3.5f*back,2*back,-7*back);
        shift+=new Vector3(0,-.006f,-.012f)*back;
        return back;
    }

    void Shells(float t,bool busy)
    {
        // Each cycle is one shell: up from the pocket, into the port, thumbed home.
        float carry=Ease(.12f,.60f,t),push=Ease(.60f,.80f,t),drop=Ease(.82f,1,t);
        var pocket=new Vector3(-.07f,-.21f,-.10f);
        var path=pocket*(1-carry)+new Vector3(0,0,.052f)*push+pocket*drop;
        if(carry<1) path+=new Vector3(-.02f,-.01f,0)*(4*carry*(1-carry));
        var turn=Quaternion.Euler(-24*(1-carry),0,-18*(1-carry));
        // Hidden inside the receiver once pushed in, and while the pump gun is ready.
        Swing("round",At("maghold"),turn,path+Vector3.up*(.018f*push),!busy || push>.95f);
        work.Set(holds[2]);
        work.Move(At("maghold")-turn*At("maghold")+path,turn);
        left.Blend(work,Mathf.SmoothStep(0,1,loading));
        float lean=Mathf.SmoothStep(0,1,loading);
        shift+=new Vector3(-.015f,.052f,-.03f)*lean+Vector3.up*(.006f*Bump(.74f,.07f,t));
        tilt+=new Vector3(-15,11,-46)*lean+new Vector3(-2.2f*Bump(.74f,.07f,t),0,0);
    }

    // Double barrel: tip the barrels, let the empties jump out, drop two shells in and snap it shut.
    // Every shell is modelled in its chamber, so all of this happens in the space of the barrels.
    void Break(float t,bool busy)
    {
        float open=busy?Hold(.06f,.17f,.76f,.84f,t):0;
        var hinge=At("hinge");
        var tip=Quaternion.Euler(44*open,0,0);
        Swing("barrel",hinge,tip);
        var rest=hinge-tip*hinge;
        left.Move(rest,tip);
        if(!busy){Put("round",Vector3.zero,Quaternion.identity,true);return;}
        Vector3 path;
        var turn=Quaternion.identity;
        bool gone=false;
        if(t<.34f)
        {
            float jump=Mathf.InverseLerp(.17f,.31f,t);
            path=new Vector3(.03f*jump,.10f*jump-.34f*jump*jump,-.24f*jump);
            turn=Quaternion.Euler(-150*jump,0,-20*jump);
            gone=jump>=1;
        }
        else
        {
            float carry=Ease(.36f,.57f,t),push=Ease(.57f,.68f,t);
            path=new Vector3(-.09f,-.22f,-.10f)*(1-carry)+new Vector3(0,.022f*(1-push),-.078f*(1-push));
            path+=new Vector3(-.03f,.02f,-.02f)*(4*carry*(1-carry));
            turn=Quaternion.Euler(20*(1-carry)+8*(1-push),12*(1-carry),0);
            gone=t<.37f;
        }
        var seat=At("maghold");
        var place=rest+tip*(seat-turn*seat+path);
        Put("round",place,tip*turn,gone);
        // The fingers hold the brass end, or they would go into the chambers with it.
        work.Set(holds[2]);
        // The wrist stays flatter than the barrels, so that the arm comes from below.
        var wristTurn=Quaternion.Euler(12*open,0,0)*turn;
        work.Move(place+tip*turn*(seat+new Vector3(0,0,-.030f))-wristTurn*seat,wristTurn);
        float touch=Hold(.20f,.37f,.67f,.78f,t),arc=4*touch*(1-touch);
        left.Blend(work,touch);
        left.at+=new Vector3(-.06f,.03f,0)*arc;
        left.Open(.4f*arc);
        float lean=Hold(0,.13f,.84f,1,t),shut=Bump(.845f,.02f,t);
        // Turned across the view, or the receiver would hide the open barrels.
        shift=new Vector3(-.085f,.050f,.05f)*lean+new Vector3(0,.010f*shut,0);
        tilt=new Vector3(-14,50,-10)*lean+new Vector3(4*Bump(.17f,.03f,t)-5*shut,0,0);
    }

    void Cylinder(float t,bool busy,int shots)
    {
        // One chamber per shot, turned while the hammer comes back.
        float cock=Ease(.10f,.30f,since);
        spin=busy?0:(shots-1+cock)*60;
        float fall=since<.03f?1:1-Ease(.10f,.30f,since);
        Swing("hammer",new(0,-.006f,-.054f),Quaternion.Euler(30*fall,0,0));
        float open=busy?Hold(.07f,.17f,.76f,.84f,t):0;
        var axis=At("cylaxis");
        var crane=At("crane");
        var swing=Quaternion.Euler(0,0,82*open);
        var turn=swing*Quaternion.AngleAxis(spin,Vector3.forward);
        // Turn round its own axis first, then swing out on the crane.
        var at=crane+swing*(axis-crane)-turn*axis;
        Put("cyl",at,turn);
        float eject=Ease(.235f,.30f,t),bring=Ease(.42f,.63f,t);
        bool gone=busy && eject>=1 && bring<=0;
        var path=!busy || eject<1?new Vector3(0,-.10f*eject*eject,-.10f*eject):new Vector3(-.09f,-.20f,-.12f)*(1-bring);
        Put("rounds",at+path,turn,gone);
        if(!busy) return;
        work.Set(holds[2]);
        var centre=crane+swing*(axis-crane)-axis;
        var away=new Vector3(-.08f,-.20f,-.10f)*Hold(.31f,.42f,.42f,.63f,t);
        work.Move(centre+away,Quaternion.identity);
        float touch=Hold(0,.12f,.84f,.97f,t),arc=4*touch*(1-touch);
        left.Blend(work,touch);
        left.at+=new Vector3(-.03f,-.025f,0)*arc;
        left.Open(.35f*arc);
        float lean=Hold(0,.13f,.82f,1,t),tip=Hold(.17f,.24f,.31f,.42f,t);
        shift=new Vector3(-.02f,.045f,-.01f)*lean+new Vector3(0,.03f,0)*tip;
        tilt=new Vector3(8,14,-18)*lean+new Vector3(-52,0,-10)*tip+new Vector3(0,0,9*Bump(.82f,.03f,t));
    }

    // Bolt action, x from 0 to 1: lift, pull, push, close. The right hand works the knob.
    float Bolt(float x)
    {
        float lift=Hold(.10f,.26f,.76f,.90f,x),pull=Hold(.26f,.46f,.54f,.76f,x);
        var turn=Quaternion.Euler(0,0,58*lift);
        var pivot=new Vector3(0,key=="reiger"?.008f:0,0);
        Swing("bolt",pivot,turn,Vector3.back*(stroke*pull));
        float on=Hold(0,.11f,.88f,1,x);
        if(on<=0) return 0;
        var knob=pivot+turn*(At("handle")-pivot)+Vector3.back*(stroke*pull);
        work.Set(holds[0]);
        work.turn=Quaternion.Euler(4,-22,-40-34*lift);
        work.at=knob-work.turn*new Vector3(-.012f,-.026f,.102f);
        for(int i=3;i<15;i++) work.fingers[i]=Quaternion.Euler(i%3==0?34:i%3==1?58:30,0,0);
        float arc=4*on*(1-on);
        right.Blend(work,on);
        right.at+=new Vector3(.035f,0,0)*arc;
        tilt+=new Vector3(-2.5f,3,-9)*on+new Vector3(-4*pull,0,0);
        shift+=new Vector3(0,.008f,-.014f*pull)*on;
        return pull;
    }
}
