using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

// Two hidden side quests in Zombies, shared by the whole squad. The host deals and judges them,
// and every snapshot repeats the state, so somebody who joins late sees the same village.
// Gnomes: shoot seven garden gnomes. Siren: find three parts, fit them and hold the churchyard lawn.
public sealed partial class NightWatch
{
    internal const int GnomeCount=7,PartCount=3;
    internal const int PartAction=30,SirenAction=PartAction+PartCount;
    internal const float WailTime=60,WailReach=14;
    const int GnomePoints=1500,SirenPoints=2500;
    internal static readonly string[] PartNames={"siren horn","siren fuse","siren cable"};
    // Beside the Grotestraat, on the lawn in front of the church.
    internal static readonly Vector3 Siren=new(9.5f,0,47.5f);

    [Serializable]
    internal struct Hideout
    {
        public Vector3 at;
        // Degrees. The back is against the wall.
        public float yaw;
    }
    [Serializable]
    internal sealed class SideQuests
    {
        public bool placed;
        public Hideout[] gnomes=new Hideout[GnomeCount],parts=new Hideout[PartCount];
        // One bit for each gnome that is broken and each part that somebody took.
        public int broken,taken;
        public bool fitted,sounded;
        public float wail;
        internal bool GnomesDone=>placed && broken==(1<<GnomeCount)-1;
        internal bool Complete=>taken==(1<<PartCount)-1;
        internal bool Wailing=>fitted && !sounded;
        internal int Broken=>Bits(broken);
        internal int Taken=>Bits(taken);
        static int Bits(int mask){int n=0;for(;mask!=0;mask&=mask-1) n++;return n;}
        internal void Clear()
        {
            placed=fitted=sounded=false;
            broken=taken=0;wail=0;
        }
    }
    internal SideQuests quests=new();
    // Dealt on the first tick of a match, when the village stands.
    bool questsDealt;
    bool QuestsOn=>quests.placed && !Versus;

    // Places a player can walk to, in metres. Hide puts the thing itself against the nearest wall.
    internal static readonly Vector2[][] GnomeSpots={
        // The mill, the fair and the meadow, the house and the street, and the road north with the church.
        new Vector2[]{new(-17.6f,-70),new(-49.6f,-69.2f),new(-43.6f,-67.6f),new(-52,-60.4f),new(-44.8f,-60.4f),new(1.2f,-60),new(-36.4f,-52),new(-50.8f,-52),new(-23.6f,-64.8f)},
        new Vector2[]{new(13.6f,-33.6f),new(31.6f,-28.4f),new(18.4f,-30),new(8,-22.4f),new(30,-14.4f),new(26.4f,-21.6f)},
        new Vector2[]{new(4,11.2f),new(6.8f,22.8f),new(25.2f,31.6f),new(17.2f,36.8f),new(74,32),new(65.6f,46),new(16.4f,54),new(66.8f,54.8f),new(52.8f,58)}
    };
    internal static readonly int[] GnomesIn={3,2,2};
    internal static readonly Vector2[][] PartSpots={
        new Vector2[]{new(-9.2f,-68.4f),new(-42.8f,-49.2f),new(-17.2f,-62.8f)},
        new Vector2[]{new(23.2f,-32),new(11.2f,-30),new(23.6f,-15.2f)},
        new Vector2[]{new(21.6f,41.2f),new(67.2f,39.2f),new(74,58)}
    };
    internal static readonly Vector2[] PageSpots={
        new(-.4f,-21.6f),new(23.5f,-25.5f),new(-23.6f,-53.6f),new(-7.6f,-46.8f),new(7.6f,16.4f),
        new(20,33),new(58,41.2f),new(28.8f,32.4f),new(47.6f,48.8f),new(60,57)
    };

    // How far they stand from the wall. A hedge has leaves well outside its solid core.
    internal const float GnomeClear=.34f,PartClear=.38f,PageClear=.36f;
    // Against the nearest wall within four metres, facing away from it. Without a wall it stands in the open.
    internal static bool Hide(Vector2 spot,float clear,out Hideout found)
    {
        found=default;
        const int solid=1;
        if(!Physics.Raycast(new Vector3(spot.x,2.2f,spot.y),Vector3.down,out var ground,3,solid,QueryTriggerInteraction.Ignore) ||
            ground.normal.y<.9f || Mathf.Abs(ground.point.y)>.7f) return false;
        var feet=ground.point;
        found=new Hideout{at=feet,yaw=Mathf.Repeat(spot.x*37+spot.y*11,360)};
        var from=feet+Vector3.up*.28f;
        float nearest=4;
        for(int i=0;i<16;i++)
        {
            var way=Quaternion.Euler(0,i*22.5f,0)*Vector3.forward;
            if(!Physics.Raycast(from,way,out var wall,nearest,solid,QueryTriggerInteraction.Ignore)) continue;
            if(Mathf.Abs(wall.normal.y)>.3f || wall.distance<clear*1.5f) continue;
            var out_=Vector3.ProjectOnPlane(wall.normal,Vector3.up).normalized;
            var at=wall.point+out_*clear;
            // It stands on the same ground, and you can see it from where you walk.
            if(!Physics.Raycast(at+Vector3.up*.6f,Vector3.down,out var under,1.2f,solid,QueryTriggerInteraction.Ignore) ||
                under.normal.y<.9f || Mathf.Abs(under.point.y-feet.y)>.25f) continue;
            at.y=under.point.y;
            if(ShotCast(feet+Vector3.up*1.5f,at+Vector3.up*.28f-feet-Vector3.up*1.5f,out _,Vector3.Distance(at+Vector3.up*.28f,feet+Vector3.up*1.5f)-.06f)) continue;
            // You can walk up to it: no low fence or hedge in between that only the eye gets over.
            var walk=at+out_*.6f-feet;walk.y=0;
            if(walk.magnitude>.05f && Physics.CapsuleCast(feet+Vector3.up*.6f,feet+Vector3.up*1.4f,.25f,walk.normalized,walk.magnitude,1|1<<3,QueryTriggerInteraction.Ignore)) continue;
            nearest=wall.distance;
            found=new Hideout{at=at,yaw=Mathf.Atan2(out_.x,out_.z)*Mathf.Rad2Deg};
        }
        return true;
    }

    void DealQuests()
    {
        questsDealt=true;
        quests.Clear();
        // Its own dice, so the drops and the weapon box stay as they were.
        var dice=new System.Random(Guid.NewGuid().GetHashCode());
        int n=0;
        bool Pick(Vector2[] from,int count,float clear,Hideout[] into,ref int at)
        {
            var left=new List<Vector2>(from);
            while(count>0 && left.Count>0)
            {
                int i=dice.Next(left.Count);
                var spot=left[i];
                left.RemoveAt(i);
                if(!Hide(spot,clear,out var found)) continue;
                into[at++]=found;
                count--;
            }
            return count==0;
        }
        bool ok=true;
        for(int k=0;k<GnomeSpots.Length;k++) ok&=Pick(GnomeSpots[k],GnomesIn[k],GnomeClear,quests.gnomes,ref n);
        n=0;
        for(int k=0;k<PartCount;k++) ok&=Pick(PartSpots[k],1,PartClear,quests.parts,ref n);
        quests.placed=ok;
    }

    NightWatch QuestHost=>dropHost??this;
    // A bullet breaks a gnome and flies on. `reach` is where the bullet ended.
    void ShootGnomes(Vector3 eye,Vector3 dir,float reach)
    {
        if(!QuestsOn || quests.GnomesDone) return;
        for(int i=0;i<GnomeCount;i++)
        {
            if((quests.broken>>i&1)!=0) continue;
            var at=quests.gnomes[i].at;
            if(Entry(eye,dir,at+Vector3.up*.1f,at+Vector3.up*.34f,.13f)<=reach+.05f) BreakGnome(i);
        }
    }
    void BlastGnomes(Vector3 point,float radius)
    {
        if(!QuestsOn || quests.GnomesDone) return;
        for(int i=0;i<GnomeCount;i++)
        {
            if((quests.broken>>i&1)!=0) continue;
            var middle=quests.gnomes[i].at+Vector3.up*.25f;
            if(Vector3.Distance(point,middle)<radius*.75f && !SightBlocked(point,middle)) BreakGnome(i);
        }
    }
    bool KnifeGnome(Vector3 from,Vector3 aim,float reach)
    {
        if(!QuestsOn || quests.GnomesDone) return false;
        for(int i=0;i<GnomeCount;i++)
        {
            if((quests.broken>>i&1)!=0) continue;
            var delta=quests.gnomes[i].at+Vector3.up*.25f-from;
            if(delta.magnitude>reach+.35f || Vector3.Dot(delta,aim)<.7f*delta.magnitude || SightBlocked(from,from+delta)) continue;
            BreakGnome(i);
            return true;
        }
        return false;
    }
    void BreakGnome(int i)
    {
        quests.broken|=1<<i;
        var host=QuestHost;
        if(!quests.GnomesDone){Reward(50,"GNOME");return;}
        host.PayAll(GnomePoints,"GNOMES");
        host.LeavePrizes(quests.gnomes[i].at,Prize.MaxAmmo,Prize.InstaKill);
    }
    // Points outside the drop budget, so a side quest never holds back a normal drop.
    void Reward(int amount,string label)
    {
        NoteAward(amount,label);
        Points+=amount;
        Total+=amount;
        stats.earned=Total;
    }
    void PayAll(int amount,string label)
    {
        if(squad==null){Reward(amount,label);return;}
        foreach(var m in squad) m.survivor.Reward(amount,label);
    }
    // In a circle around the place, out of reach, so nobody takes one by accident.
    void LeavePrizes(Vector3 around,params Prize[] kinds)
    {
        int placed=0;
        foreach(float radius in new[]{2.4f,3.4f,1.6f,.9f})
            for(int i=0;i<Ring.Length && placed<kinds.Length;i++)
            {
                var at=new Vector3(around.x+Ring[i].x*radius,.08f,around.z+Ring[i].y*radius);
                if(!Reachable(at) || pickups.Exists(p=>(p.point-at).sqrMagnitude<1)) continue;
                pickups.Add(new Pickup{point=at,kind=kinds[placed++]});
            }
    }

    int QuestAction(Vector3 p)
    {
        if(!QuestsOn || quests.sounded) return -1;
        for(int i=0;i<PartCount;i++)
            if((quests.taken>>i&1)==0 && Near(quests.parts[i].at,p,1.7f)) return PartAction+i;
        return !quests.fitted && Near(Siren,p,2.1f)?SirenAction:-1;
    }
    static bool Near(Vector3 a,Vector3 b,float reach)=>
        (a.x-b.x)*(a.x-b.x)+(a.z-b.z)*(a.z-b.z)<reach*reach && Mathf.Abs(a.y-b.y)<1.6f;
    // What the siren still needs, or null.
    internal string SirenNeeds()
    {
        if(!quests.Complete)
        {
            string text="";
            for(int i=0;i<PartCount;i++)
                if((quests.taken>>i&1)==0) text+=(text==""?"":", ")+PartNames[i].Substring(6);
            return "Missing: "+text;
        }
        return Powered?null:"Needs power from the mill";
    }
    bool UseQuest(int action)
    {
        if(!QuestsOn) return false;
        if(action<SirenAction){quests.taken|=1<<(action-PartAction);return true;}
        if(quests.fitted || SirenNeeds()!=null) return false;
        quests.fitted=true;
        return true;
    }
    internal bool NearSiren(Vector3 p)=>new Vector2(p.x-Siren.x,p.z-Siren.z).sqrMagnitude<WailReach*WailReach;
    // The siren counts while somebody alive stays close to it, during a round.
    internal void TickQuests(float dt)
    {
        if(!questsDealt && ownsWorld)
        {
            questsDealt=true;
            if(!Versus) DealQuests();
        }
        if(!QuestsOn || !quests.Wailing || State!=Phase.Wave) return;
        bool held=!Down && NearSiren(lastPlayer);
        if(!held && squad!=null)
            foreach(var m in squad) if(!m.survivor.Down && !m.survivor.Out && NearSiren(m.position)){held=true;break;}
        if(!held) return;
        // It calls them: the rest of the round arrives sooner.
        spawnTime-=dt*.6f;
        quests.wail+=dt;
        if(quests.wail<WailTime) return;
        quests.wail=WailTime;
        quests.sounded=true;
        PayAll(SirenPoints,"ALL CLEAR");
        LeavePrizes(Siren,Prize.Nuke,Prize.MaxAmmo,Prize.DoublePoints);
        if(squad==null) FreePacks++;
        else foreach(var m in squad) m.survivor.FreePacks++;
    }

    // --- snapshots ---
    // The places never change during a match, so they only come along now and then.
    int questBeat;
    void WriteQuests(FastBufferWriter w,NightWatch self)
    {
        bool places=quests.placed && self.questBeat++%16==0;
        w.WriteValueSafe((byte)((quests.placed?1:0)|(quests.fitted?2:0)|(quests.sounded?4:0)|(places?8:0)));
        w.WriteValueSafe((byte)quests.broken);w.WriteValueSafe((byte)quests.taken);
        w.WriteValueSafe((byte)Mathf.Clamp(Mathf.RoundToInt(quests.wail*4),0,255));
        if(!places) return;
        foreach(var h in quests.gnomes) WriteHideout(w,h);
        foreach(var h in quests.parts) WriteHideout(w,h);
    }
    static void WriteHideout(FastBufferWriter w,Hideout h)
    {
        Put(w,h.at);
        w.WriteValueSafe((byte)(Mathf.RoundToInt(Mathf.Repeat(h.yaw,360)*256/360)&255));
    }
    static Hideout ReadHideout(FastBufferReader r)
    {
        var h=new Hideout{at=Get(r)};
        r.ReadValueSafe(out byte yaw);
        h.yaw=yaw*360f/256;
        return h;
    }
    void ReadQuests(FastBufferReader r)
    {
        r.ReadValueSafe(out byte flags);r.ReadValueSafe(out byte broken);r.ReadValueSafe(out byte taken);r.ReadValueSafe(out byte wail);
        if((flags&8)!=0)
        {
            for(int i=0;i<GnomeCount;i++) quests.gnomes[i]=ReadHideout(r);
            for(int i=0;i<PartCount;i++) quests.parts[i]=ReadHideout(r);
        }
        // Nothing stands anywhere before the first list of places is in.
        quests.placed=(flags&1)!=0 && (quests.placed || (flags&8)!=0);
        quests.fitted=(flags&2)!=0;quests.sounded=(flags&4)!=0;
        quests.broken=broken;quests.taken=taken;quests.wail=wail*.25f;
    }
    internal void CopyQuests(SideQuests from)
    {
        quests.Clear();
        questsDealt=false;
        // A match saved before there were side quests gets new ones.
        if(from==null || !from.placed || from.gnomes==null || from.gnomes.Length!=GnomeCount || from.parts==null || from.parts.Length!=PartCount) return;
        from.gnomes.CopyTo(quests.gnomes,0);
        from.parts.CopyTo(quests.parts,0);
        quests.placed=from.placed;quests.fitted=from.fitted;quests.sounded=from.sounded;
        quests.broken=from.broken&((1<<GnomeCount)-1);quests.taken=from.taken&((1<<PartCount)-1);
        quests.wail=Mathf.Clamp(from.wail,0,WailTime);
        questsDealt=true;
    }

    // Every place has to exist in the real village, and both quests have to be playable from start to end.
    internal static bool VerifyQuests()
    {
        var w=new NightWatch(new HousePaths());
        w.paths.SetMill(true);
        w.paths.SetNorth(true,true);
        var bad=new List<string>();
        int walls=0,total=0;
        var used=new List<Vector3>();
        // Walk there in steps of the route map, so nothing lies behind a locked fence.
        void Look(string kind,Vector2[] spots,float clear)
        {
            foreach(var spot in spots)
            {
                total++;
                var feet=new Vector3(spot.x,.08f,spot.y);
                if(!Hide(spot,clear,out var h)){bad.Add($"{kind} {spot} no ground");continue;}
                if(!HousePaths.WalkerClear(feet) && !HousePaths.WalkerClear(h.at+Quaternion.Euler(0,h.yaw,0)*Vector3.forward*.6f+Vector3.up*.08f)) bad.Add($"{kind} {spot} blocked");
                if(new Vector2(h.at.x-spot.x,h.at.z-spot.y).sqrMagnitude>.01f) walls++;
                foreach(var other in used) if((other-h.at).sqrMagnitude<.8f) bad.Add($"{kind} {spot} on top of another");
                used.Add(h.at);
            }
        }
        foreach(var spots in GnomeSpots) Look("gnome",spots,GnomeClear);
        foreach(var spots in PartSpots) Look("part",spots,PartClear);
        Look("page",PageSpots,PageClear);
        bool pole=Physics.Raycast(Siren+Vector3.up*3,Vector3.down,out var foot,4,1,QueryTriggerInteraction.Ignore) && Mathf.Abs(foot.point.y)<.4f;
        if(!pole || !HousePaths.WalkerClear(Siren+new Vector3(1.2f,.08f,0))) bad.Add("siren");
        foreach(string text in bad) Debug.Log("Side quest place "+text);

        w.Reset();
        w.TickQuests(0);
        bool dealt=w.quests.placed && !w.quests.GnomesDone;
        // The last gnome pays; a wall in front of a gnome keeps it whole.
        int before=w.Points;
        w.paths.SetMill(true);
        w.paths.SetNorth(true,true);
        w.paths.Track(w.quests.gnomes[GnomeCount-1].at);
        for(int i=0;i<GnomeCount && dealt;i++)
        {
            var at=w.quests.gnomes[i].at+Vector3.up*.22f;
            var eye=at+Quaternion.Euler(0,w.quests.gnomes[i].yaw,0)*Vector3.forward*.9f+Vector3.up*.5f;
            w.ShootGnomes(eye,(at-eye).normalized,.2f);
            dealt &= w.quests.Broken==i;
            w.ShootGnomes(eye,(at-eye).normalized,3);
            dealt &= w.quests.Broken==i+1;
        }
        bool gnomes=dealt && w.quests.GnomesDone && w.Points==before+50*(GnomeCount-1)+GnomePoints;
        gnomes &= w.pickups.Count==2 && w.pickups.TrueForAll(p=>(p.point-w.quests.gnomes[GnomeCount-1].at).sqrMagnitude>.5f);

        bool siren=w.QuestAction(Siren)==SirenAction && !w.UseQuest(SirenAction);
        for(int i=0;i<PartCount;i++)
        {
            var at=w.quests.parts[i].at;
            siren &= w.QuestAction(at)==PartAction+i && w.ActivateDefence(PartAction+i) && w.QuestAction(at)!=PartAction+i;
        }
        siren &= w.SirenNeeds()!=null && !w.UseQuest(SirenAction);
        w.Powered=true;
        siren &= w.ActivateDefence(SirenAction) && w.quests.Wailing && w.QuestAction(Siren)<0;
        w.lastPlayer=Siren+Vector3.right*(WailReach+2);
        w.TickQuests(5);
        siren &= w.quests.wail==0;
        w.lastPlayer=Siren+Vector3.right*3;
        w.State=Phase.Break;
        w.TickQuests(5);
        siren &= w.quests.wail==0;
        w.State=Phase.Wave;
        before=w.Points;int packs=w.FreePacks;
        w.pickups.Clear();
        w.paths.Track(Siren);
        for(int i=0;i<61;i++) w.TickQuests(1);
        siren &= w.quests.sounded && w.Points==before+SirenPoints && w.FreePacks==packs+1 && w.pickups.Count==3;

        // What a guest receives, with the places only now and then.
        var guest=new NightWatch(new HousePaths());
        guest.quests.Clear();
        bool sent=true;
        for(int i=0;i<2;i++)
        {
            using var packet=new FastBufferWriter(256,Unity.Collections.Allocator.Temp);
            w.WriteQuests(packet,w);
            using var read=new FastBufferReader(packet,Unity.Collections.Allocator.Temp);
            guest.ReadQuests(read);
            sent &= read.Position==read.Length;
        }
        sent &= guest.quests.placed && guest.quests.GnomesDone && guest.quests.sounded && guest.quests.Complete &&
            (guest.quests.gnomes[2].at-w.quests.gnomes[2].at).sqrMagnitude<.001f &&
            Mathf.Abs(Mathf.DeltaAngle(guest.quests.parts[1].yaw,w.quests.parts[1].yaw))<1;
        w.Reset();
        sent &= !w.quests.placed && !w.quests.sounded && w.quests.broken==0;
        // A saved match keeps them.
        w.TickQuests(0);
        w.quests.broken=5;w.quests.taken=2;
        var copy=JsonUtility.FromJson<SideQuests>(JsonUtility.ToJson(w.quests));
        var place=w.quests.gnomes[3].at;
        w.Reset();
        w.CopyQuests(copy);
        w.TickQuests(0);
        sent &= w.quests.broken==5 && w.quests.taken==2 && (w.quests.gnomes[3].at-place).sqrMagnitude<.0001f;
        w.CopyQuests(new SideQuests());
        w.TickQuests(0);
        sent &= w.quests.placed && w.quests.broken==0;
        w.Reset();
        bool ok=bad.Count==0 && dealt && gnomes && siren && sent;
        Debug.Log($"Side quests places={total} walls={walls} wrong={bad.Count} dealt={dealt} gnomes={gnomes} siren={siren} sent={sent} passed={ok}");
        return ok;
    }
}
