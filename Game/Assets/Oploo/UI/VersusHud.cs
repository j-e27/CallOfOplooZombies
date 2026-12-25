using System.Collections.Generic;
using UnityEngine;

// The HUD and scoreboard for matches between players.
public partial class VillageWalk
{
    readonly List<OplooParty.Member> ranking=new();
    float kitAt=-99;
    // The best first. In a team match the leading team comes first.
    List<OplooParty.Member> Ranking()
    {
        ranking.Clear();
        ranking.AddRange(party.people);
        ranking.Sort((a,b)=>{
            if(watch.Mode==NightWatch.Contest.Teams && a.team!=b.team)
            {
                int lead=watch.TeamScore[b.team]-watch.TeamScore[a.team];
                return lead!=0?lead:a.team-b.team;
            }
            int order=watch.Rank(a,b);
            return order!=0?order:a.slot-b.slot;
        });
        return ranking;
    }
    string Verdict()
    {
        int result=watch.Outcome(party.Local,party.people);
        if(result==0) return "It is a draw.";
        if(watch.Mode==NightWatch.Contest.Teams) return NightWatch.TeamNames[watch.TeamScore[0]>watch.TeamScore[1]?0:1]+" wins.";
        return result>0?"You win.":Ranking()[0].name+" wins.";
    }
    int Score(OplooParty.Member p)=>watch.Mode==NightWatch.Contest.GunGame?p.done?watch.Limit:p.tier+1:p.kills;

    void VersusHud(float w,float h)
    {
        ScoreStrip(w);
        KillFeed(w);
        foreach(var p in party.people)
        {
            if(p==party.Local || p.outOfPlay || p.model==null || !Mate(p)) continue;
            var screen=view.WorldToViewportPoint(p.model.position+Vector3.up*2);
            if(screen.z<=0 || screen.x<=0 || screen.x>=1) continue;
            Caption(screen.x*w-125,(1-screen.y)*h,250,25,p.name,16,Tint(p),true);
        }
        if(squadMenu) return;
        float cx=w*.5f,now=Time.unscaledTime;
        if(watch.Waiting)
        {
            // The daylight sky behind these lines is nearly white.
            string note=NightWatch.ContestNotes[(int)watch.Mode];
            float wide=Mathf.Max(600,overlay.Measure(note,20)+64);
            overlay.Round(cx-wide*.5f,h*.17f-12,wide,206,14,Theme.Panel);
            Caption(cx-400,h*.17f,800,58,NightWatch.ContestNames[(int)watch.Mode],48,Theme.Chalk,true);
            Caption(cx-wide*.5f,h*.17f+58,wide,32,note,20,Theme.Haze,true);
            if(watch.Mode==NightWatch.Contest.Teams)
                Caption(cx-400,h*.17f+92,800,32,"You are in "+NightWatch.TeamNames[party.Local.team],21,Tint(party.Local),true);
            Caption(cx-400,h*.17f+128,800,60,Mathf.CeilToInt(watch.Timer).ToString(),54,Gold,true);
            KitRow(cx,h);
        }
        else if(watch.Out)
        {
            float wide=Mathf.Max(360,overlay.Measure("Killed by "+killerName,44)+64);
            overlay.Round(cx-wide*.5f,h*.2f-8,wide,106,14,Theme.Panel);
            Caption(cx-400,h*.2f,800,58,killerName==""?"You died":"Killed by "+killerName,44,Theme.Danger,true);
            string back=$"Back in {Mathf.Max(1,Mathf.CeilToInt(watch.Bleed))}";
            Caption(cx-400,h*.2f+56,800,32,killerGun==""?back:killerGun+".   "+back,21,Theme.Chalk,true);
            KitRow(cx,h);
        }
        else
        {
            float age=now-victimAt;
            if(age<1.8f) Caption(cx-300,h*.5f+92,600,32,"You killed "+victimName,21,Theme.Fade(Theme.Chalk,Mathf.Clamp01((1.8f-age)/.4f)),true);
            if(watch.Shielded) Caption(cx-300,h*.72f,600,30,"Protected until you attack",18,Theme.Good,true);
            else if(now-kitAt<2.4f) Caption(cx-300,h*.72f,600,30,"Next life: "+NightWatch.Kits[kit].Name,19,Gold,true);
        }
    }
    void ScoreStrip(float w)
    {
        const float Half=262;
        float cx=w*.5f,y=18;
        overlay.Round(cx-Half,y,Half*2,52,12,Theme.Panel);
        overlay.Round(cx-80,y+55,160,26,8,Theme.Panel);
        var time=watch.Timer<30 && !watch.Waiting?Theme.Danger:Theme.Chalk;
        Caption(cx-60,y,120,50,watch.Waiting?"Ready":WatchView.Clock(watch.Timer),26,time,true);
        var me=party.Local;
        string left,right,leftScore,rightScore;
        Color a,b;
        if(watch.Mode==NightWatch.Contest.Teams)
        {
            int own=me.team;
            left=NightWatch.TeamNames[own];right=NightWatch.TeamNames[1-own];
            leftScore=watch.TeamScore[own].ToString();rightScore=watch.TeamScore[1-own].ToString();
            a=SideTint[own];b=SideTint[1-own];
        }
        else
        {
            OplooParty.Member rival=null;
            foreach(var p in Ranking()) if(p!=me){rival=p;break;}
            left="You";leftScore=Score(me).ToString();a=Tint(me);
            right=rival?.name??"";rightScore=rival==null?"":Score(rival).ToString();
            b=rival==null?Theme.Haze:Tint(rival);
        }
        overlay.Round(cx-Half+10,y+11,6,30,3,a);
        overlay.Round(cx+Half-16,y+11,6,30,3,b);
        Caption(cx-Half+26,y,126,50,left,left.Length>9?16:18,Theme.Chalk);
        overlay.Right(cx-64,y,50,leftScore,30,a);
        Caption(cx+64,y,50,50,rightScore,30,b);
        overlay.Right(cx+Half-26,y,50,right,right.Length>9?16:18,Theme.Chalk);
        string goal=watch.Mode==NightWatch.Contest.GunGame?$"Gun {me.tier+1} of {watch.Limit}":$"First to {watch.Limit}";
        Caption(cx-150,y+54,300,26,goal,16,Theme.Haze,true);
    }
    void KillFeed(float w)
    {
        float now=Time.unscaledTime,y=24;
        foreach(var line in killList)
        {
            float a=Mathf.Clamp01((KillTime-(now-line.at))/.6f);
            if(a<=0) continue;
            string what=line.what+(line.head?", head":"");
            float x=w-28,wv=overlay.Measure(line.victim,17),wh=overlay.Measure(what,16),wk=overlay.Measure(line.killer,17);
            float wide=wv+wh+wk+(wk>0?56:42);
            overlay.Round(x-wide,y,wide,28,7,Theme.Fade(line.own?Theme.Sign:Theme.Panel,a*(line.own?.8f:1)));
            float at=x-wide+14;
            if(wk>0){Caption(at,y-1,wk+20,28,line.killer,17,Theme.Fade(line.by,a));at+=wk+14;}
            // A death without a killer reads "Name died".
            if(wk>0){Caption(at,y-1,wh+20,28,what,16,Theme.Fade(Theme.Haze,a));at+=wh+14;Caption(at,y-1,wv+20,28,line.victim,17,Theme.Fade(line.of,a));}
            else {Caption(at,y-1,wv+20,28,line.victim,17,Theme.Fade(line.of,a));Caption(at+wv+14,y-1,wh+20,28,what,16,Theme.Fade(Theme.Haze,a));}
            y+=33;
        }
    }
    void KitRow(float cx,float h)
    {
        if(watch.Mode==NightWatch.Contest.GunGame) return;
        const float Cell=172,Gap=10;
        var kits=NightWatch.Kits;
        float x=cx-(kits.Length*(Cell+Gap)-Gap)*.5f,y=h*.62f;
        const string Prompt="Choose your weapons";
        float wide=overlay.Measure(Prompt,18)+36;
        overlay.Round(cx-wide*.5f,y-40,wide,32,8,Theme.Panel);
        Caption(cx-300,y-40,600,32,Prompt,18,Theme.Chalk,true);
        for(int i=0;i<kits.Length;i++,x+=Cell+Gap)
        {
            bool on=i==kit;
            overlay.Round(x,y,Cell,96,10,on?Theme.Sign:Theme.Panel);
            float cap=overlay.Key(x+12,y+12,24,(i+1).ToString(),on);
            Caption(x+cap+22,y+9,Cell-cap-30,30,kits[i].Name,20,Theme.Chalk);
            Caption(x+12,y+41,Cell-18,24,ShortName(kits[i].Main),16,on?Theme.Chalk:Theme.Haze);
            Caption(x+12,y+64,Cell-18,24,ShortName(kits[i].Side),16,on?Theme.Chalk:Theme.Haze);
        }
    }

    void VersusBoard(float w,float h)
    {
        const float Width=984,Row=44;
        bool teams=watch.Mode==NightWatch.Contest.Teams,guns=watch.Mode==NightWatch.Contest.GunGame,over=watch.Finished;
        var order=Ranking();
        float height=170+Mathf.Max(2,order.Count)*Row+(teams?2*46:0)+(over?76:52);
        float x=(w-Width)*.5f,y=(h-height)*.5f;
        overlay.Panel(0,0,w,h,Theme.Fade(Theme.Night,.55f));
        overlay.Round(x,y,Width,height,14,Theme.Fade(Theme.Panel,1.09f));
        float sign=overlay.SignWidth("Oploo",52);
        overlay.Sign(x+28,y+24,sign,52,"Oploo");
        string title=NightWatch.ContestNames[(int)watch.Mode];
        int result=over?watch.Outcome(party.Local,party.people):0;
        Caption(x+sign+48,y+22,560,56,over?Verdict():title,34,!over || result==0?Theme.Chalk:result>0?Theme.Good:Theme.Danger);
        overlay.Right(x+Width-28,y+22,56,over?title:WatchView.Clock(watch.Timer),20,Theme.Haze);
        string[] labels={guns?"Gun":"Score","Kills","Deaths","Headshots","Ping"};
        float[] edge={522,622,722,850,956};
        float head=y+94;
        Caption(x+46,head,200,26,"Player",16,Theme.Haze);
        for(int i=0;i<labels.Length;i++) overlay.Right(x+edge[i],head,26,labels[i],16,Theme.Haze);
        Fill(x+28,y+124,Width-56,1,Theme.Line);
        float top=y+132;
        void Side(int team)
        {
            Caption(x+28,top+2,400,38,NightWatch.TeamNames[team],23,SideTint[team]);
            overlay.Right(x+edge[0],top+2,38,watch.TeamScore[team].ToString(),26,SideTint[team]);
            top+=46;
        }
        int side=-1;
        for(int i=0;i<order.Count;i++)
        {
            var p=order[i];
            if(teams && p.team!=side){side=p.team;Side(side);}
            if(p==party.Local) overlay.Round(x+16,top,Width-32,Row-4,8,Theme.Fade(Theme.Sign,.75f));
            overlay.Round(x+28,top+9,8,Row-22,4,Tint(p));
            Caption(x+46,top,300,Row-4,p.name,20,p.outOfPlay && !over?Theme.Haze:Theme.Chalk);
            overlay.Right(x+edge[0],top,Row-4,guns?$"{Score(p)} of {watch.Limit}":p.kills.ToString(),19,Gold);
            int[] stats={p.kills,p.downs,p.heads};
            for(int k=0;k<stats.Length;k++) overlay.Right(x+edge[k+1],top,Row-4,stats[k].ToString("N0"),19,Theme.Chalk);
            overlay.Right(x+edge[4],top,Row-4,p.id==0?"Host":p.ping==0?"...":p.ping+" ms",18,PingTint(p));
            top+=Row;
        }
        // Everyone of one side has left.
        if(teams) for(int t=0;t<2;t++) if(!party.people.Exists(p=>p.team==t)) Side(t);
        float bottom=y+height-(over?62:46);
        float cap=overlay.Key(x+28,bottom+(over?11:2),26,"Esc");
        Caption(x+28+cap+10,bottom+(over?9:0),300,30,"Match menu",17,Theme.Haze);
        if(!over) return;
        if(party.host) Choice(Item.Primary,x+Width-268,bottom,240,48,"Back to the room",true);
        else overlay.Right(x+Width-28,bottom,48,"The host can start another match",18,Theme.Haze);
    }
}
