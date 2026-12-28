using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Bots by themselves in the real village, without a network and faster than the clock.
public sealed partial class NightWatch
{
    static List<OplooParty.Member> BotSquad(int people,int bots,BotSkill skill)
    {
        var squad=new List<OplooParty.Member>();
        for(int i=0;i<people+bots;i++)
            squad.Add(new OplooParty.Member{id=(ulong)i,slot=i,name="P"+i,team=i%2,bot=i<people?0:(int)skill+1});
        return squad;
    }
    // Part of a match in one area. Everyone has to fight, keep moving and stay inside.
    static bool VerifyBotMatch(Battleground ground,Contest mode,System.Text.StringBuilder text)
    {
        const float dt=1f/60;
        var area=ArenaOf(ground);
        var people=BotSquad(0,area.Most,BotSkill.Normal);
        var host=new NightWatch(new HousePaths());
        foreach(var p in people) p.survivor=p.slot==0?host:host.Partner();
        foreach(var p in people) p.survivor.Team(people);
        host.StartVersus(mode,ground);
        int kills=0,outside=0,shots=0;
        host.Killed=(by,of,weapon,head)=>{if(by!=of) kills++;};
        var last=new Vector3[people.Count];
        var still=new float[people.Count];
        float longest=0;
        var where=Vector3.zero;
        for(int i=0;i<60*(Countdown+45) && !host.Finished;i++)
        {
            host.ThinkBots(dt);
            host.VersusTick(dt);
            host.RecordTick(dt);
            if(host.Waiting) foreach(var p in people) shots+=p.survivor.Shots;
            foreach(var p in people)
            {
                bool rests=host.Waiting || p.survivor.Out || (p.position-last[p.slot]).sqrMagnitude>.25f;
                still[p.slot]=rests?0:still[p.slot]+dt;
                if(rests) last[p.slot]=p.position;
                if(still[p.slot]>longest){longest=still[p.slot];where=p.position;}
                if(!VillageBoundary.Inside(area.Outline,p.position.x,p.position.z)) outside++;
            }
        }
        bool ok=kills>=people.Count/2 && outside==0 && longest<12 && shots==0;
        text.Append($"{ground}/{mode}={kills} kills/{longest:F1}s still at ({where.x:F1} {where.z:F1})/{outside} outside/{ok} ");
        return ok;
    }
    // One person who does nothing, and two bots. They come along, fight, stay behind the closed gates
    // and help the person up.
    static bool VerifyBotSquad(Vector3 start,System.Text.StringBuilder text)
    {
        const float dt=1f/60;
        var people=BotSquad(1,2,BotSkill.Normal);
        var host=new NightWatch(new HousePaths());
        host.Reset(1,true);
        var person=people[0];
        foreach(var p in people)
        {
            p.survivor=p.slot==0?host:host.Partner();
            p.position=p.spawn=start+new Vector3(p.slot*.8f,0,0);
        }
        foreach(var p in people) p.survivor.Team(people);
        var yard=Farthest(host);
        // How close each of them came after the person had moved. The time covers one who buys a gun first.
        var gap=new[]{99f,99f};
        float helped=-1;
        bool shut=true;
        for(int i=0;i<60*90 && !host.Finished;i++)
        {
            float t=i*dt;
            if(i==60*20) person.position=yard;
            if(t>21 && t<60) for(int k=0;k<2;k++) gap[k]=Mathf.Min(gap[k],(people[k+1].position-yard).magnitude);
            if(i==60*60) host.TestDown();
            if(t>60 && helped<0 && !host.Down) helped=t-60;
            host.ThinkBots(dt);
            for(int k=1;k<people.Count;k++) host.GuestStep(people[k],dt);
            host.Tick(dt,person.position,Vector3.forward,false);
            host.ReviveTick(dt);
            for(int k=1;k<people.Count;k++) shut&=!HousePaths.South(people[k].position) && people[k].position.z>-38 && people[k].position.z< -12;
            if(helped>=0) break;
        }
        int kills=people[1].survivor.Cleared+people[2].survivor.Cleared;
        float far=Mathf.Max(gap[0],gap[1]);
        bool ok=far<8 && helped>=0 && shut && kills>0;
        text.Append($"Squad follow={far:F1}m revive={helped:F1}s gates={shut} kills={kills}/{ok} ");
        return ok;
        // The place in the first area that is the furthest walk from the start.
        Vector3 Farthest(NightWatch game)
        {
            game.paths.Track(start);
            var best=start;
            int far=0;
            foreach(var at in Entries)
            {
                int steps=game.paths.Connected(at)?game.paths.Left(at):0;
                if(steps<=far) continue;
                far=steps;best=at;
            }
            return best;
        }
    }
    // Four bots with money around one person in a later round. They spread out, do not all carry the same
    // guns, and open the street.
    static bool VerifyBotCrew(Vector3 start,System.Text.StringBuilder text)
    {
        const float dt=1f/60;
        var people=BotSquad(1,4,BotSkill.Normal);
        var host=new NightWatch(new HousePaths());
        host.Reset(5,true);
        foreach(var p in people)
        {
            p.survivor=p.slot==0?host:host.Partner();
            p.position=p.spawn=start+new Vector3(p.slot*.8f,0,0);
        }
        foreach(var p in people) p.survivor.Team(people);
        int close=0,looks=0;
        // The shops need some time, and the person has to live that long.
        for(int i=0;i<60*70 && !host.Finished;i++)
        {
            host.Health=host.MaxHealth;
            host.ThinkBots(dt);
            for(int k=1;k<people.Count;k++) host.GuestStep(people[k],dt);
            host.Tick(dt,start,Vector3.forward,false);
            host.ReviveTick(dt);
            if(i<60*8 || i%30!=0) continue;
            for(int a=1;a<people.Count;a++)
            {
                looks++;
                for(int b=1;b<people.Count;b++)
                    if(a!=b && (people[a].position-people[b].position).sqrMagnitude<2.25f){close++;break;}
            }
        }
        var guns=new HashSet<Gear>();
        for(int k=1;k<people.Count;k++){guns.Add(people[k].survivor.Current);guns.Add(people[k].survivor.Spare);}
        guns.Remove(null);
        guns.Remove(Catalogue[0]);
        float together=close/(float)Mathf.Max(1,looks);
        bool ok=together<.4f && guns.Count>1 && host.StreetOpen;
        text.Append($"Crew together={together:P0} guns={guns.Count} street={host.StreetOpen}/{ok} ");
        return ok;
    }
    internal static bool VerifyBots(Vector3 start)
    {
        var text=new System.Text.StringBuilder();
        bool ok=true;
        for(int i=1;i<GroundCount;i++) ok&=VerifyBotMatch((Battleground)i,(Contest)(1+i%3),text);
        ok&=VerifyBotSquad(new Vector3(start.x,.08f,start.z),text);
        ok&=VerifyBotCrew(new Vector3(start.x,.08f,start.z),text);
        Debug.Log($"Bots {text}passed={ok}");
        return ok;
    }
}

// One window: a LAN room with only bots in it, and a match in every mode. No second copy of the game needed.
public partial class VillageWalk
{
    void BotShot(string name)
    {
        menuPreview=true;
        LateUpdate();
        Capture("Bots"+name+".png",1280,720);
        menuPreview=false;
    }
    IEnumerator BotTest(bool capture)
    {
        bool ok=party.live && party.host && !party.CanStart;
        page=Page.Party;
        // The same buttons that the host presses.
        for(int i=0;i<9;i++) PartyAction(Item.AddBot);
        bool room=party.people.Count==8 && party.people.FindAll(p=>p.Bot).Count==7 && party.CanStart;
        PartyAction(Item.DropBot,7);
        PartyAction(Item.DropBot,0);
        room&=party.people.Count==7 && party.host;
        var second=party.people[1];
        var skill=second.Skill;
        int side=second.team;
        PartyAction(Item.BotSkill,1);
        PartyAction(Item.BotTeam,1);
        room&=second.Skill!=skill && second.team==1-side;
        PartyAction(Item.BotTeam,1);
        for(int i=0;i<3;i++) PartyAction(Item.DropBot,party.people.Count-1);
        room&=party.people.Count==4;
        Debug.Log($"Bot room passed={room}");
        ok&=room;
        foreach(var contest in new[]{NightWatch.Contest.Teams,NightWatch.Contest.Everyone,NightWatch.Contest.GunGame,NightWatch.Contest.Zombies})
        {
            bool passed=false;
            yield return BotMatch(contest,capture,r=>passed=r);
            ok&=passed;
        }
        Debug.Log($"Bot test finished passed={ok}");
        if(party.live) party.Leave();
        while(party.busy) yield return null;
        yield return null;
        Application.Quit(ok?0:1);
    }
    IEnumerator BotMatch(NightWatch.Contest contest,bool capture,System.Action<bool> done)
    {
        party.mode=contest;
        party.pvpHealth=contest==NightWatch.Contest.Teams?200:NightWatch.PlayerHealth;
        party.area=NightWatch.Battleground.Auto;
        party.Roster();
        if(capture){page=Page.Party;BotShot("Room"+contest);page=Page.Home;}
        bool versus=contest!=NightWatch.Contest.Zombies;
        party.Launch();
        if(!party.playing){done(false);yield break;}
        // Three times as fast as a real match.
        Time.timeScale=3;
        float started=Time.realtimeSinceStartup,ended=0;
        bool photo=false,board=false,down=false,revived=false,drawn=true;
        int most=0;
        while(party.playing && Time.realtimeSinceStartup-started<(versus?40:22))
        {
            float now=Time.realtimeSinceStartup-started;
            transform.rotation=Quaternion.Euler(0,yaw,0);
            if(!watch.Finished)
            {
                Stance(watch.Down,Time.deltaTime);
                Walk(Vector3.zero,false,Time.deltaTime);
                SquadFrame(false,false,false,0);
            }
            int kills=0;
            foreach(var p in party.people)
            {
                if(!p.Bot) continue;
                kills+=p.survivor.Cleared;
                drawn&=p.model!=null;
            }
            most=Mathf.Max(most,kills);
            if(capture && !photo && now>7){photo=true;BotShot("Live"+contest);}
            if(!versus)
            {
                if(!down && now>5){down=true;watch.TestDown();}
                revived|=down && now>5.2f && !watch.Down && !watch.Out;
                if(revived && now>9) break;
            }
            else if(now>16 && ended==0){foreach(var p in party.people) if(p.Bot) watch.TestMatchPoint(p);ended=now;}
            if(versus && watch.Finished)
            {
                if(capture && !board){board=true;yield return null;BotShot("Board"+contest);}
                break;
            }
            yield return null;
        }
        Time.timeScale=1;
        bool ok=party.playing && most>0 && drawn && (versus?watch.Finished:revived);
        Debug.Log($"Bot match mode={contest} area={watch.Field} kills={most} finished={watch.Finished} revived={revived} passed={ok}");
        if(versus && watch.Finished && party.playing)
        {
            string previousMatch=party.matchId;
            Activate(Item.Rematch);
            party.Pump();
            ok &= party.playing && party.matchId!=previousMatch && !watch.Finished;
        }
        if(party.playing) party.Reopen();
        ok&=party.live && !party.playing && party.CanStart && party.people.Count==4;
        done(ok);
    }
}
