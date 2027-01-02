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
        if(!watch.Out) Minimap(w);
        DrawMedals(w*.5f,h);
        float cx=w*.5f,now=Time.unscaledTime;
        if(watch.Waiting)
        {
            string note=NightWatch.ContestNotes[(int)watch.Mode];
            bool teams=watch.Mode==NightWatch.Contest.Teams;
            float wide=Mathf.Max(600,overlay.Measure(note,20)+64),top=h*.14f,tall=teams?254:212;
            overlay.Board(cx-wide*.5f,top,wide,tall,Theme.Panel);
            overlay.Barrier(cx-wide*.5f-10,top-10,wide+20,24);
            Caption(cx-400,top+22,800,58,NightWatch.ContestNames[(int)watch.Mode],48,Theme.Chalk,true);
            Caption(cx-wide*.5f,top+74,wide,30,watch.Area.Name,22,Gold,true);
            Caption(cx-wide*.5f,top+102,wide,30,note,19,Theme.Haze,true);
            if(teams) TeamSign(cx-120,top+140,240,38,party.Local.team,"You are in "+NightWatch.TeamNames[party.Local.team],18);
            Caption(cx-400,top+tall-70,800,64,Mathf.CeilToInt(watch.Timer).ToString(),58,Gold,true);
            KitRow(w,h);
        }
        else if(watch.Out)
        {
            float wide=Mathf.Max(420,overlay.Measure("Killed by "+killerName,44)+170);
            overlay.Blood(cx,h*.2f-42,wide,176,1);
            Caption(cx-400,h*.2f,800,58,killerName==""?"You died":"Killed by "+killerName,44,Theme.Chalk,true);
            if(party.people.Exists(WatchingKiller))
            {
                overlay.Board(cx-175,h*.2f+92,350,32,Theme.Track);
                Caption(cx-175,h*.2f+94,350,28,"Watching "+killerName,18,Gold,true);
            }
            string back=$"Back in {Mathf.Max(1,Mathf.CeilToInt(watch.Bleed))}";
            Caption(cx-400,h*.2f+56,800,32,killerGun==""?back:killerGun+".   "+back,21,Theme.Chalk,true);
            KitRow(w,h);
        }
        else
        {
            int pickup=watch.NearbyGun(transform.position);
            if(pickup>=0 && !watch.Cooking && watch.MeleeTime<=0)
                DrawPrompt(cx,h*.58f,new Prompt{key=KeyName(Bind.Interact),title="Swap for "+ShortName(NightWatch.Catalogue[watch.drops[pickup].gun])});
            float age=now-victimAt;
            if(age<1.8f) Caption(cx-300,h*.77f,600,32,"You killed "+victimName,21,Theme.Fade(Theme.Chalk,Mathf.Clamp01((1.8f-age)/.4f)),true);
            if(watch.Shielded) Caption(cx-300,h*.72f,600,30,"Protected until you attack",18,Theme.Good,true);
            else if(now-kitAt<2.4f) Caption(cx-300,h*.72f,600,30,"Next life: "+classes[kit].Name,19,Gold,true);
        }
    }
    // Team Mill is on the blue signs of the village, Team Church on the yellow ones of a diversion.
    static Color SignOf(int team)=>team==0?Theme.Sign:Theme.Detour;
    static Color InkOf(int team)=>team==0?Theme.Chalk:Theme.Night;
    void TeamSign(float x,float y,float w,float h,int team,string title,int size)
    {
        var ink=InkOf(team);
        overlay.Plaque(x,y,w,h,SignOf(team),ink);
        float text=overlay.Measure(title,size),icon=h*.72f,left=x+(w-text-icon-8)*.5f;
        overlay.TeamIcon(team,left+icon*.5f,y+h*.5f,icon,ink);
        Caption(left+icon+8,y-1,text+8,h,title,size,ink);
    }
    // One arm of the signpost at the top: who, and how many.
    void ScoreArm(float inner,float y,float w,bool leftward,Color plate,Color ink,int icon,string name,string score)
    {
        const float High=48,Tip=20;
        float x=leftward?inner-w:inner;
        overlay.Plaque(x,y,w,High,plate,ink,leftward?-Tip:Tip);
        float outer=leftward?x+Tip+8:x+w-Tip-8;
        if(icon>=0)
        {
            overlay.TeamIcon(icon,outer+(leftward?16:-16),y+High*.5f,32,ink);
            outer+=leftward?40:-40;
        }
        float room=w-Tip-(icon>=0?48:8)-74;
        int size=overlay.Measure(name,19)>room?16:19;
        // The score hangs beside the post, where both can be compared at a glance.
        if(leftward)
        {
            Caption(outer,y-1,room,High,name,size,ink);
            overlay.Right(inner-22,y-1,High,score,34,ink);
        }
        else
        {
            overlay.Right(outer,y-1,High,name,size,ink);
            Caption(inner+22,y-1,60,High,score,34,ink);
        }
    }
    void ScoreStrip(float w)
    {
        const float Post=132,Arm=252;
        float cx=w*.5f,y=18;
        var me=party.Local;
        if(watch.Mode==NightWatch.Contest.Teams)
        {
            int own=me.team,other=1-own;
            ScoreArm(cx-Post*.5f+6,y+5,Arm,true,SignOf(own),InkOf(own),own,NightWatch.TeamNames[own],watch.TeamScore[own].ToString());
            ScoreArm(cx+Post*.5f-6,y+5,Arm,false,SignOf(other),InkOf(other),other,NightWatch.TeamNames[other],watch.TeamScore[other].ToString());
        }
        else
        {
            OplooParty.Member rival=null;
            foreach(var p in Ranking()) if(p!=me){rival=p;break;}
            ScoreArm(cx-Post*.5f+6,y+5,Arm,true,Theme.Sign,Theme.Chalk,-1,"You",Score(me).ToString());
            if(rival!=null) ScoreArm(cx+Post*.5f-6,y+5,Arm,false,Theme.Chalk,Theme.Night,-1,rival.name,Score(rival).ToString());
        }
        overlay.Board(cx-Post*.5f,y,Post,80,new Color(Theme.Panel.r,Theme.Panel.g,Theme.Panel.b));
        var time=watch.Timer<30 && !watch.Waiting?Theme.Danger:Theme.Chalk;
        Caption(cx-60,y+4,120,46,watch.Waiting?"Ready":WatchView.Clock(watch.Timer),32,time,true);
        string goal=watch.Mode==NightWatch.Contest.GunGame?$"Gun {me.tier+1} of {watch.Limit}":$"First to {watch.Limit}";
        if(ConnectionWarning() is string warning)
        {
            overlay.Board(cx-128,y+51,256,31,Theme.Night);
            Caption(cx-128,y+51,256,31,warning,18,Gold,true);
        }
        else Caption(cx-64,y+48,128,24,goal,16,Theme.Haze,true);
    }
    void KillFeed(float w)
    {
        // On a narrow screen the list would run into the signpost, so it starts below it.
        float now=Time.unscaledTime,y=w<1360?276:24;
        foreach(var line in killList)
        {
            float a=Mathf.Clamp01((KillTime-(now-line.at))/.6f);
            if(a<=0) continue;
            bool made=line.killer!="";
            string icon=!made?null:line.weapon==NightWatch.KnifeKill?"knife":line.weapon==NightWatch.GrenadeKill?"grenade":
                line.weapon<NightWatch.Catalogue.Length?NightWatch.Catalogue[line.weapon].Key:null;
            const float Gap=11,Head=21;
            float gun=icon==null?0:overlay.KillIconWidth(icon,74,line.weapon<NightWatch.Catalogue.Length?22:icon=="knife"?46:26);
            float wk=overlay.Measure(line.killer,17),wv=overlay.Measure(line.victim,17),wh=gun>0?gun:overlay.Measure(line.what,16);
            float wide=(made?wk+Gap:0)+wh+Gap+(line.head?Head+Gap:0)+wv+28,x=w-28-wide,at=x+14;
            // Your own lines are painted in blood, the others in soot.
            overlay.Smear(x-14,y-3,wide+44,34,Theme.Fade(line.own?new Color(.3f,.008f,.012f):Theme.Night,a*.95f));
            void Name(string name,float width,Color c){Caption(at,y-1,width+20,28,name,17,Theme.Fade(c,a));at+=width+Gap;}
            if(made) Name(line.killer,wk,line.by);
            // A death without a killer reads "Name died".
            else Name(line.victim,wv,line.of);
            if(gun>0) overlay.KillIcon(icon,at,y+14,gun,Theme.Fade(Theme.Chalk,a));
            else Caption(at,y-1,wh+20,28,line.what,16,Theme.Fade(Theme.Haze,a));
            at+=wh+Gap;
            if(line.head){overlay.Skull(at+Head*.5f,y+14,Head,Theme.Fade(Gold,a));at+=Head+Gap;}
            if(made) Name(line.victim,wv,line.of);
            y+=33;
        }
    }
    // One low row at the bottom, so the view stays free. Only the chosen one names its guns.
    void KitRow(float w,float h,bool replay=false)
    {
        if(watch.Mode==NightWatch.Contest.GunGame) return;
        const float Cell=164,High=84,Gap=8;
        var kits=classes;
        float wide=kits.Length*(Cell+Gap)-Gap,x=(w-wide)*.5f,y=h-134;
        // On a narrow screen the ammunition and the perks are in the way.
        if(!replay && w<wide+2*260) y=h-310;
        overlay.Board(x-16,y-49,wide+32,High+64,Theme.Fade(Theme.Night,.9f));
        stage.Hurry=menuPreview;
        void Picture(NightWatch.Gear gun,NightWatch.Mod mod,float left,float width)
        {
            int index=System.Array.IndexOf(NightWatch.Catalogue,gun);
            Portrait(stage.Gun(index,mod,width/39),left,y+39,width,39);
        }
        string guns=ShortName(kits[kit].Main)+" and "+ShortName(kits[kit].Side);
        float line=overlay.Measure(guns,17)+80;
        overlay.Smear((w-line)*.5f,y-42,line,33,Theme.Fade(Theme.Night,.95f));
        Caption(w*.5f-300,y-41,600,30,guns,17,Theme.Chalk,true);
        for(int i=0;i<kits.Length;i++,x+=Cell+Gap)
        {
            bool on=i==kit;
            if(on) overlay.Plaque(x,y-3,Cell,High+4,Theme.Sign,Theme.Chalk);
            else overlay.Board(x,y,Cell,High,Theme.Panel);
            float cap=overlay.Key(x+10,y+9,22,(i+1).ToString(),on);
            var set=kits[i];
            if(on) CheckMark(x+Cell-25,y+13,Theme.Chalk);
            Fitted(x+cap+19,y-1,Cell-cap-(on?46:26),42,set.Name,18,on?Theme.Chalk:Theme.Haze);
            Picture(set.Main,set.MainMod,x+5,104);
            Picture(set.Side,set.SideMod,x+111,48);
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
        overlay.Board(x,y,Width,height,Theme.Panel);
        float sign=NightOverlay.VillageWidth(52);
        overlay.Village(x+28,y+24,52);
        string title=NightWatch.ContestNames[(int)watch.Mode];
        int result=over?watch.Outcome(party.Local,party.people):0;
        Caption(x+sign+48,y+22,560,56,over?Verdict():title,34,!over || result==0?Theme.Chalk:result>0?Theme.Good:Theme.Danger);
        overlay.Right(x+Width-28,y+22,56,over?title:WatchView.Clock(watch.Timer),20,Theme.Haze);
        string[] labels={guns?"Gun":"Score","Kills","Deaths","Assists","Headshots","Ping"};
        float[] edge={440,532,632,738,856,956};
        float head=y+94;
        Caption(x+46,head,200,26,"Player",16,Theme.Haze);
        for(int i=0;i<labels.Length;i++) overlay.Right(x+edge[i],head,26,labels[i],16,Theme.Haze);
        Fill(x+28,y+124,Width-56,1,Theme.Line);
        float top=y+132;
        void Side(int team)
        {
            var ink=InkOf(team);
            overlay.Plaque(x+20,top+1,Width-40,40,SignOf(team),ink,18);
            overlay.TeamIcon(team,x+46,top+21,30,ink);
            Caption(x+70,top,400,40,NightWatch.TeamNames[team],23,ink);
            overlay.Right(x+edge[0],top,40,watch.TeamScore[team].ToString(),30,ink);
            top+=46;
        }
        int side=-1;
        for(int i=0;i<order.Count;i++)
        {
            var p=order[i];
            if(teams && p.team!=side){side=p.team;Side(side);}
            if(p==party.Local) overlay.Board(x+16,top,Width-32,Row-4,Theme.Fade(Theme.Sign,.75f));
            Fill(x+28,top+9,8,Row-22,Tint(p));
            if(!p.Bot)
            {
                var card=new SaveData.Card(p.card);
                overlay.Emblem(card.Emblem,x+58,top+20,26,card.Prestige>0?Gold:Theme.Bone);
            }
            Fitted(x+80,top,266,Row-4,p.name,20,p.outOfPlay && !over?Theme.Haze:Theme.Chalk);
            overlay.Right(x+edge[0],top,Row-4,guns?$"{Score(p)} of {watch.Limit}":p.kills.ToString(),19,Gold);
            int[] stats={p.kills,p.downs,p.assists,p.heads};
            for(int k=0;k<stats.Length;k++) overlay.Right(x+edge[k+1],top,Row-4,stats[k].ToString("N0"),19,Theme.Chalk);
            overlay.Right(x+edge[5],top,Row-4,Latency(p),18,PingTint(p));
            top+=Row;
        }
        // Everyone of one side has left.
        if(teams) for(int t=0;t<2;t++) if(!party.people.Exists(p=>p.team==t)) Side(t);
        float bottom=y+height-(over?62:46);
        if(over && currentReport?.Complete==true) ReportButton(x+26,bottom,305,48);
        else
        {
            float cap=overlay.Key(x+28,bottom+(over?11:2),26,"Esc");
            Caption(x+28+cap+10,bottom+(over?9:0),300,30,"Match menu",17,Theme.Haze);
        }
        if(!over) return;
        RematchButton(x+Width*.5f,bottom,48);
        if(party.host) Choice(Item.Primary,x+Width-268,bottom,240,48,"Back to the room");
        else overlay.Right(x+Width-28,bottom,48,"The host can start another match",18,Theme.Haze);
    }
}
