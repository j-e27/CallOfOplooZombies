using System.Collections.Generic;
using UnityEngine;

public partial class VillageWalk
{
    // One baseline per match, including the periodic saves and reconnects in co-op.
    sealed class MatchReport
    {
        internal readonly string Match;
        readonly SaveData.WeaponProgress[] before;
        readonly long[] start;
        internal readonly List<(string name,string detail,int finish,int gun)> Unlocks=new();
        internal readonly List<(string name,string detail,float fraction)> Next=new();
        internal long[] earned;
        internal long xp,total,rank;
        internal string mode;
        internal SaveData.MatchRecord record;
        internal int prestige;
        readonly bool[][] had;
        internal bool Complete=>earned!=null;

        static long[] Sources(SaveData d)=>new[]{d.KillXP,d.HeadXP,d.ReviveXP,d.WinXP,d.bonuses};

        internal MatchReport(SaveData d,string match)
        {
            Match=match;
            before=(SaveData.WeaponProgress[])d.progress.Clone();
            start=Sources(d);
            had=System.Array.ConvertAll(SaveData.Rewards,all=>System.Array.ConvertAll(all,r=>r.Earned(d)));
        }

        internal void Finish(SaveData d,bool versus,SaveData.MatchRecord played=null)
        {
            if(Complete) return;
            mode=versus?"Multiplayer":string.IsNullOrEmpty(Match)?"Solo Zombies":"Co-op Zombies";
            earned=Sources(d);
            for(int i=0;i<earned.Length;i++)
            {
                earned[i]-=start[i];
                xp+=earned[i];
            }
            total=d.XP;
            rank=d.Rank;
            prestige=d.prestige;
            record=played;
            if(d.LevelAt(total-xp)!=rank) Unlocks.Add(($"Level {rank}",d.Title,(int)rank,-1));
            for(int kind=0;kind<had.Length;kind++)
                for(int i=0;i<had[kind].Length;i++)
                    if(!had[kind][i] && SaveData.Rewards[kind][i].Earned(d))
                        Unlocks.Add((SaveData.Rewards[kind][i].Name,SaveData.RewardNames[kind]+"   /   Player card",0,-2));
            for(int i=0;i<before.Length;i++)
            {
                var old=before[i];
                var now=d.progress[i];
                if(now.kills==old.kills && now.versus==old.versus && now.heads==old.heads) continue;
                string gun=NightWatch.Catalogue[i].Name;
                if(now.Level>old.Level) Unlocks.Add(($"{gun}   /   Level {now.Level}",$"+{now.XP-old.XP:N0} weapon XP",now.Level,-1));
                if(NightWatch.Catalogue[i].Wonder) continue;
                long kills=d.WeaponKills(i);
                int earned=SaveData.Tier(kills);
                for(int tier=SaveData.Tier((long)old.kills+old.versus+old.legacy)+1;tier<=earned;tier++)
                    Unlocks.Add((SaveData.Finishes[tier],gun,SaveData.TierFinish(tier),i));
                if(earned+1<SaveData.KillTargets.Length)
                {
                    int target=SaveData.KillTargets[earned+1];
                    Next.Add((SaveData.Finishes[earned+1],$"{gun}   /   {target-kills:N0} kills left",(float)kills/target));
                }
                for(int j=0;j<SaveData.Camos.Length;j++)
                {
                    var camo=SaveData.Camos[j];
                    if(camo.Unlocked(now))
                    {
                        if(!camo.Unlocked(old)) Unlocks.Add((camo.Name,gun,j+4,i));
                    }
                    else if(j>=30 || (j>=24)==versus)
                        Next.Add((camo.Name,$"{gun}   /   {GoalText(j,now)}",(float)camo.Count(now)/camo.Target));
                }
            }
            Next.Sort((a,b)=>b.fraction.CompareTo(a.fraction));
        }
    }

    MatchReport currentReport,lastReport;
    Page reportReturn;
    int rewardPage;
    const int RewardRows=4;
    static readonly string[] EarnedLabels={"Kills","Headshots","Revives","Match wins","Challenge bonuses"};

    void BeginReport()
    {
        string id=party.playing?party.matchId:"";
        if(party.playing && currentReport!=null && !currentReport.Complete && currentReport.Match==id) return;
        currentReport=CustomMatch?null:new MatchReport(OplooSave.Current,id);
    }

    void FinishReport()
    {
        if(currentReport==null || currentReport.Complete) return;
        var save=OplooSave.Current;
        var record=MakeRecord(new SaveData.MatchRecord());
        // The record comes first: it can unlock something that belongs in the report.
        save.AddRecord(record);
        currentReport.Finish(save,watch.Versus,record);
        record.xp=currentReport.xp;
        OplooSave.Save();
        lastReport=currentReport;
        reportTab=0;
        historyPick=-1;
    }

    void ReportButton(float x,float y,float width,float height)
    {
        if(currentReport?.Complete==true)
            Choice(Item.Report,x,y,width,height,$"After-action   /   +{currentReport.xp:N0} XP");
    }

    void ReportPanel(float x,float y,float width)
    {
        var r=lastReport;
        if(r==null) return;
        if(reportTab==1 && r.record!=null){StatsPanel(x,y,width,r.record);return;}
        float left=width*.39f,right=x+left+14,span=width-left-14;
        overlay.Board(x,y,left,510,Theme.Coal);
        Caption(x+22,y+13,left-44,34,r.mode,22,Theme.Haze);
        Caption(x+20,y+48,left-40,72,$"+{r.xp:N0} XP",49,Gold);
        for(int i=0;i<EarnedLabels.Length;i++)
        {
            float top=y+141+i*45;
            Fill(x+20,top,left-40,1,Theme.Line);
            Caption(x+22,top,left-145,44,EarnedLabels[i],18,Theme.Chalk);
            overlay.Right(x+left-22,top,44,$"+{r.earned[i]:N0}",19,r.earned[i]>0?Gold:Theme.Haze);
        }
        Caption(x+22,y+389,left-44,38,(r.prestige>0?$"{SaveData.Roman[r.prestige]}   /   ":"")+$"Level {r.rank}   /   {SaveData.RankName(r.rank)}",23,Theme.Chalk);
        Fill(x+22,y+439,left-44,8,Theme.Line);
        Fill(x+22,y+439,(left-44)*(r.total%1000)/1000f,8,Gold);
        Caption(x+22,y+454,left-44,35,$"{1000-r.total%1000:N0} XP to level {r.rank+1}",18,Theme.Haze);

        overlay.Board(right,y,span,269,Theme.Coal);
        int start=rewardPage*RewardRows;
        string range=r.Unlocks.Count>RewardRows?$"{start+1}\u2013{Mathf.Min(start+RewardRows,r.Unlocks.Count)} of {r.Unlocks.Count}":r.Unlocks.Count.ToString();
        Fitted(right+18,y+6,span-220,42,"New unlocks   /   "+range,23,Gold);
        int pages=(r.Unlocks.Count+RewardRows-1)/RewardRows;
        if(pages>1)
        {
            Choice(Item.RewardPage,right+span-190,y+8,80,36,"Prev",index:-1);
            Choice(Item.RewardPage,right+span-98,y+8,80,36,"Next",index:1);
        }
        if(r.Unlocks.Count==0) Caption(right+18,y+92,span-36,54,"No new unlocks this match",20,Theme.Haze,true);
        for(int i=0;i<RewardRows;i++)
        {
            int n=rewardPage*RewardRows+i;
            if(n>=r.Unlocks.Count) break;
            var reward=r.Unlocks[n];
            float top=y+55+i*51;
            if(reward.gun<0)
            {
                overlay.Plaque(right+18,top+3,84,38,Theme.Red,Theme.Chalk);
                Caption(right+18,top+3,84,38,reward.gun==-2?"NEW":$"LV {reward.finish}",18,Theme.Chalk,true);
            }
            else
            {
                if(Hot(Item.Reward,right+9,top,span-18,44,n)) overlay.Frame(right+9,top,span-18,44,2,Theme.Chalk);
                Swatch(reward.finish,right+18,top+3,84,38);
                overlay.Arrow(right+span-24,top+22,12,Gold);
            }
            Fitted(right+118,top,span*.38f-36,44,reward.name,20,Theme.Chalk);
            Fitted(right+span*.54f,top,span*.46f-38,44,reward.detail,17,Theme.Haze);
        }
        overlay.Board(right,y+281,span,229,Theme.Coal);
        Caption(right+18,y+289,span-36,36,"Next rewards",22,Gold);
        if(r.Next.Count==0)
            Caption(right+18,y+353,span-36,44,$"Next level   /   {1000-r.total%1000:N0} XP remaining",19,Theme.Chalk,true);
        for(int i=0;i<Mathf.Min(3,r.Next.Count);i++)
        {
            var next=r.Next[i];
            float top=y+328+i*58;
            Caption(right+18,top,span-36,24,next.name,18,Theme.Chalk);
            Fitted(right+18,top+22,span-36,24,next.detail,16,Theme.Haze);
            Fill(right+18,top+48,span-36,3,Theme.Line);
            Fill(right+18,top+48,(span-36)*next.fraction,3,Gold);
        }
    }
}
