using UnityEngine;

// The numbers of one match, as the last page of a report and for every earlier match.
public partial class VillageWalk
{
    int reportTab;
    int historyPage,historyPick=-1;
    const int HistoryRows=7;
    static string Metres(double m)=>m>=10000?$"{m/1000:N1} km":$"{m:N0} m";
    static string Percent(float share)=>$"{share*100:0.#}%";
    static string LengthOf(float seconds)
    {
        int s=Mathf.Max(0,Mathf.RoundToInt(seconds));
        return s>=3600?$"{s/3600}:{s/60%60:00}:{s%60:00}":$"{s/60}:{s%60:00}";
    }
    // The village is the place for Zombies; its level matters more there.
    static string Place(SaveData.MatchRecord r)=>r.Versus?NightWatch.ArenaOf((NightWatch.Battleground)Mathf.Max(1,r.area)).Name:
        NightWatch.LevelName((NightWatch.Difficulty)r.level);

    SaveData.MatchRecord MakeRecord(SaveData.MatchRecord r)
    {
        var me=party.playing?party.Local:null;
        r.match=party.playing?party.matchId:"";
        r.when=System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        r.mode=(int)watch.Mode;r.area=(int)watch.Field;r.level=(int)watch.Level;
        r.players=party.playing?party.people.Count:1;
        r.round=watch.Round;
        r.result=watch.Versus && me!=null?watch.Outcome(me,party.people):0;
        r.kills=watch.Cleared;r.heads=watch.Headshots;
        r.downs=me?.downs??0;r.revives=me?.revives??0;
        r.assists=!watch.Versus?0:party.host?watch.Assists:me?.assists??0;
        r.points=watch.Points;r.seconds=runSeconds;
        foreach(var pair in watch.RunWeaponKills)
            if(pair.Value>r.gunKills){r.gunKills=pair.Value;r.gun=pair.Key.Name;}
        r.quests=(watch.quests.GnomesDone?1:0)|(watch.quests.sounded?2:0);
        // The simulation starts counting again in the next match.
        r.stats=watch.stats.Copy();
        return r;
    }

    void StatsPanel(float x,float y,float width,SaveData.MatchRecord r)
    {
        var s=r.stats;
        float left=width*.34f,right=x+left+14,span=width-left-14;
        overlay.Board(x,y,left,510,Theme.Coal);
        Fill(x,y,7,510,!r.Versus?Theme.Red:r.result>0?Theme.Good:r.result<0?Theme.Red:Theme.Haze);
        Fitted(x+24,y+12,left-44,34,r.ModeName+"   /   "+Place(r),20,Theme.Haze);
        Fitted(x+23,y+46,left-44,70,r.Result,48,!r.Versus?Theme.Chalk:r.result>0?Theme.Good:r.result<0?Theme.Danger:Theme.Chalk);
        Fitted(x+24,y+114,left-44,30,$"{r.Local:d MMM yyyy, HH:mm}   /   {LengthOf(r.seconds)}"+(r.players>1?$"   /   {r.players} players":""),17,Theme.Haze);
        int row=0;
        void Line(string title,string value,bool gold=false)
        {
            float top=y+154+row++*43;
            Fill(x+22,top,left-42,1,Theme.Line);
            Caption(x+24,top,left*.6f,42,title,19,Theme.Haze);
            overlay.Right(x+left-20,top,42,value,22,gold?Gold:Theme.Chalk);
        }
        Line("Kills",r.kills.ToString("N0"));
        Line("Headshots",r.heads.ToString("N0"));
        Line(r.Versus?"Deaths":"Downs",r.Versus || r.players>1?r.downs.ToString("N0"):"-");
        Line(r.Versus?"Assists":"Revives",r.Versus?r.assists.ToString("N0"):r.players>1?r.revives.ToString("N0"):"-");
        if(!r.Versus) Line("Points earned",s.earned.ToString("N0"));
        Line("XP earned",$"+{r.xp:N0}",true);
        if(!r.Versus) Line("Side quests",r.quests==0?"-":r.quests==3?"Gnomes, siren":r.quests==1?"Gnomes":"Siren");

        const int Columns=3;
        float cell=(span-10*(Columns-1))/Columns;
        void Tile(int i,string title,string value,string detail,float share=-1)
        {
            float cx=right+i%Columns*(cell+10),cy=y+i/Columns*173;
            overlay.Board(cx,cy,cell,164,Theme.Coal);
            Fitted(cx+18,cy+12,cell-36,30,title,19,Theme.Haze);
            Fitted(cx+18,cy+44,cell-36,62,value,42,Theme.Chalk);
            Fitted(cx+18,cy+116,cell-36,30,detail,17,Gold);
            if(share<0) return;
            Fill(cx,cy+159,cell,5,Theme.Line);
            Fill(cx,cy+159,cell*Mathf.Clamp01(share),5,Gold);
        }
        Tile(0,"Accuracy",s.fired>0?Percent(s.Accuracy):"-",s.fired>0?$"{s.landed:N0} of {s.fired:N0} shots hit":"No shots fired",s.Accuracy);
        Tile(1,"Damage dealt",s.dealt.ToString("N0"),r.seconds>=60?$"{s.dealt/(r.seconds/60):N0} a minute":"");
        Tile(2,"Damage taken",s.taken.ToString("N0"),s.taken==0?"Not a scratch":$"{r.kills/Mathf.Max(1,s.taken/100f):0.#} kills per 100 damage");
        Tile(3,"Best weapon",r.gun==""?"-":r.gun,r.gunKills>0?$"{r.gunKills:N0} kills":"");
        Tile(4,"Longest kill",s.farthest>0?$"{s.farthest:0.0} m":"-","With a bullet");
        Tile(5,"Kills without injury",s.streak.ToString("N0"),"Best streak");
        Tile(6,"Knife kills",s.knives.ToString("N0"),r.kills>0?$"{100f*s.knives/r.kills:0.#}% of your kills":"");
        Tile(7,"Explosive kills",s.blasts.ToString("N0"),r.kills>0?$"{100f*s.blasts/r.kills:0.#}% of your kills":"");
        Tile(8,"Distance on foot",Metres(s.metres),r.seconds>=60?$"{s.metres/(r.seconds/60):N0} m a minute":"");
    }

    void HistoryPage(float x,float y,float width)
    {
        var d=OplooSave.Current;
        var list=d.history;
        if(historyPick>=list.Count) historyPick=-1;
        if(historyPick>=0){StatsPanel(x,y,width,list[historyPick]);return;}
        // Everything together, from the first match that was counted this way.
        const float High=84;
        float cell=(width-5*8)/6;
        void Total(int i,string title,string value)
        {
            float cx=x+i*(cell+8);
            overlay.Board(cx,y,cell,High,Theme.Coal);
            Fitted(cx+14,y+8,cell-24,26,title,16,Theme.Haze);
            Fitted(cx+14,y+32,cell-24,44,value,27,Theme.Chalk);
        }
        Total(0,"Accuracy",d.shotsFired>0?Percent(d.shotsLanded/(float)d.shotsFired):"-");
        Total(1,"Damage dealt",d.damageDealt.ToString("N0"));
        Total(2,"Longest kill",d.farthestKill>0?$"{d.farthestKill:0.0} m":"-");
        Total(3,"Best streak",d.bestStreak.ToString("N0"));
        Total(4,"Knife / explosive",$"{d.knifeKills:N0} / {d.blastKills:N0}");
        Total(5,"On foot",Metres(d.metresWalked));
        y+=High+10;
        if(list.Count==0)
        {
            overlay.Board(x,y,width,376,Theme.Coal);
            Caption(x,y+130,width,46,"No matches yet",30,Theme.Chalk,true);
            Caption(x,y+182,width,34,"Every match you finish is kept here, except custom games.",19,Theme.Haze,true);
            return;
        }
        int pages=(list.Count+HistoryRows-1)/HistoryRows;
        historyPage=Mathf.Clamp(historyPage,0,pages-1);
        for(int i=0;i<HistoryRows;i++)
        {
            int n=historyPage*HistoryRows+i;
            if(n>=list.Count) break;
            var r=list[n];
            float top=y+i*53;
            bool over=Hot(Item.HistoryPick,x,top,width,48,n);
            overlay.Board(x,top,width,48,over?Theme.Slate:Theme.Coal);
            if(over) overlay.Frame(x,top,width,48,2,Theme.Chalk);
            Fill(x,top,6,48,!r.Versus?Theme.Red:r.result>0?Theme.Good:r.result<0?Theme.Red:Theme.Haze);
            Fitted(x+20,top,width*.13f,48,$"{r.Local:d MMM, HH:mm}",17,Theme.Haze);
            Fitted(x+width*.155f,top,width*.17f,48,r.ModeName,19,Theme.Chalk);
            Fitted(x+width*.335f,top,width*.16f,48,Place(r),17,Theme.Haze);
            Fitted(x+width*.50f,top,width*.11f,48,r.Result,21,r.Versus && r.result>0?Theme.Good:Theme.Chalk);
            overlay.Right(x+width*.71f,top,48,$"{r.kills:N0} kills",18,Theme.Chalk);
            overlay.Right(x+width*.80f,top,48,r.stats.fired>0?Percent(r.stats.Accuracy):"-",18,Theme.Haze);
            overlay.Right(x+width*.88f,top,48,LengthOf(r.seconds),18,Theme.Haze);
            overlay.Right(x+width-34,top,48,$"+{r.xp:N0} XP",18,Gold);
            overlay.Arrow(x+width-16,top+24,12,Theme.Haze);
        }
        y+=HistoryRows*53+2;
        if(pages>1)
        {
            Choice(Item.HistoryTurn,x,y,92,42,"Prev",index:-1);
            Choice(Item.HistoryTurn,x+width-92,y,92,42,"Next",index:1);
        }
        Fitted(x+width*.5f-250,y,500,42,(pages>1?$"{historyPage+1} / {pages}    ":"")+$"{d.matchesRecorded:N0} matches played, the last {SaveData.HistoryCap} are kept",17,Theme.Haze);
    }
}
