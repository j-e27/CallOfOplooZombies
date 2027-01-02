using System;
using UnityEngine;

public sealed partial class SaveData
{
    public int[] records=new int[16];
    public int birds,busKills,churchBest,pistolBest,perfectGiant;
    public int dayId,weekId,daily,weekly,bonuses;
    public string progressMatch="";
    public int countedBirds,countedBus;
    internal long Kills=>totalKills+coopKills+versusKills;
    internal long KillXP=>10*Kills;
    internal long HeadXP=>5*(headshots+coopHeads+versusHeadshots);
    internal long ReviveXP=>50*coopRevives;
    internal long WinXP=>100L*versusWins;
    internal long XP=>KillXP+HeadXP+ReviveXP+WinXP+bonuses;
    internal long Rank=>LevelAt(XP);
    internal static string RankName(long level)=>level>=50?"Mayor":level>=25?"Veteran":level>=10?"Watch captain":level>=5?"Ranger":"Resident";
    internal string Title=>RankName(Rank);
    internal static bool VerifyCareer()
    {
        var test=new SaveData();
        test.AddRun(4,500,50,12,120,new[]{"op12"},new[]{"Starter"},new long[]{50});
        long initial=test.XP;
        test.AddSquad("match",3,100,88,1);
        long after=test.XP;
        test.AddSquad("match",3,100,88,1);
        var copy=JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(test));
        copy.Sanitize();
        bool ok=initial==810 && after==3050 && copy.XP==after && copy.weaponKills[0]==50 &&
            Tier(999)==0 && Tier(1000)==1 && Tier(2499)==1 && Tier(2500)==2 &&
            Tier(4999)==2 && Tier(5000)==3 && Tier(9999)==3 && Tier(10000)==4;
        copy.CreditWeapon(0,false,100,12);
        copy.CreditWeapon(0,false,100,12);
        copy.CreditWeapon(1,true,10,3);
        copy.progress[0].paint=5;
        copy.progress[1].paint=5;
        copy=JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(copy));
        copy.Sanitize();
        ok &= copy.FinishFor(0)==5 && copy.FinishFor(1)==0 && copy.WeaponKills(0)==100 &&
            copy.progress[0].heads==12 && copy.progress[0].runs==1 && copy.progress[0].best==100 &&
            !Camos[24].Unlocked(copy.progress[0]) && Camos[24].Unlocked(copy.progress[1]) && !Camos[25].Unlocked(copy.progress[1]);
        ok &= copy.progress[0].NewPage(0) && !copy.progress[0].New(1) && copy.progress[1].NewPage(4);
        copy.progress[0].unseen=0;
        copy.CreditWeapon(0,false,100,12);
        ok &= copy.progress[0].unseen==0;
        var sample=new WeaponProgress();
        for(int level=2;level<=WeaponProgress.MaxLevel;level++)
        {
            sample.kills=WeaponProgress.Threshold(level)/10;
            ok &= sample.Level==level;
            sample.kills--;
            ok &= sample.Level==level-1;
        }
        copy.progress[2]=new WeaponProgress{versus=(WeaponProgress.Threshold(50)+49)/50};
        ok &= copy.CanEquip(2,39) && !copy.CanEquip(1,39);
        copy.progress[2]=new WeaponProgress{kills=5000,versus=4999,paint=3};
        ok &= copy.CanEquip(2,3) && !copy.CanEquip(2,Diamond);
        copy.CreditWeapon(2,true,1,0);
        ok &= copy.CanEquip(2,Diamond) && copy.progress[2].FirstNew==Diamond && !copy.CanEquip(1,Diamond);
        copy.progress[2].paint=Diamond;
        copy=JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(copy));
        copy.Sanitize();
        ok &= copy.FinishFor(2)==Diamond && copy.FinishName(2)=="Diamond" && copy.progress[2].New(Diamond);
        copy.Rotate(DateTime.UtcNow.AddDays(8));
        ok &= copy.daily==0 && copy.weekly==0 && copy.XP==after;
        Debug.Log($"Career XP={after} passed={ok}");
        return ok;
    }

    public bool masteryIntroduced,diamondIntroduced;
    internal void RepairCareer()
    {
        Array.Resize(ref records,16);
        Array.Resize(ref progress,NightWatch.Catalogue.Length);
        for(int i=0;i<progress.Length;i++)
        {
            ref var row=ref progress[i];
            if(!CanEquip(i,row.paint)) row.paint=0;
            if(NightWatch.Catalogue[i].Wonder){row.unseen=0;continue;}
            if(!masteryIntroduced)
                for(int j=30;j<Camos.Length;j++) if(Camos[j].Unlocked(row)) row.unseen|=1L<<(4+j);
            if(!diamondIntroduced && CanEquip(i,Diamond)) row.unseen|=1L<<Diamond;
            row.unseen&=(1L<<(Diamond+1))-2;
            if(row.unseen!=0)
                for(int j=1;j<=Diamond;j++) if(row.New(j) && !CanEquip(i,j)) row.unseen&=~(1L<<j);
        }
        masteryIntroduced=diamondIntroduced=true;
        RepairHistory();
        RepairUnlocks();
    }
    internal long WeaponKills(int i)=>(long)progress[i].kills+progress[i].versus+progress[i].legacy;
    // IDs 4 through 39 belong to existing patterns in saved loadouts.
    internal const int Diamond=40;
    internal static readonly int[] KillTargets={0,1000,2500,5000,10000};
    internal static int TierFinish(int tier)=>tier==4?Diamond:tier;
    internal static int FinishPage(int id)=>id<4 || id==Diamond?0:(id-4)/6;
    internal bool CanEquip(int i,int id)=>id>=0 && id<=Diamond &&
        (id==Diamond?WeaponKills(i)>=KillTargets[4]:id<4?id<=Tier(WeaponKills(i)):Camos[id-4].Unlocked(progress[i]));
    internal int FinishFor(int i)=>progress[i].paint;
    internal string FinishName(int i)=>FinishLabel(FinishFor(i));
    internal static string FinishLabel(int id)=>id==Diamond?Finishes[4]:id<4?Finishes[id]:Camos[id-4].Name;
    internal static int Tier(long kills)
    {
        for(int i=KillTargets.Length-1;i>0;i--) if(kills>=KillTargets[i]) return i;
        return 0;
    }
    internal static readonly string[] Finishes={"Standard","Copper","Cobalt","Gold","Diamond"};
    internal static readonly Color[] Colours={Color.white,new(1,.52f,.27f),new(.32f,.64f,1),new(1,.82f,.28f)};
    internal void Rotate(DateTime date)
    {
        int day=(int)(date.Date-DateTime.UnixEpoch).TotalDays;
        if(dayId!=day){dayId=day;daily=0;}
        if(weekId!=(day+3)/7){weekId=(day+3)/7;weekly=0;}
    }
    internal void Challenges(int kills,int heads)
    {
        Rotate(DateTime.UtcNow);
        if(daily<50 && (daily+=Math.Max(0,kills))>=50) bonuses+=250;
        if(weekly<100 && (weekly+=Math.Max(0,heads))>=100) bonuses+=750;
    }

    internal void Track(NightWatch state,string match,int index,int best)
    {
        records[index]=Math.Max(records[index],best);
        if(string.IsNullOrEmpty(match) || progressMatch!=match)
        {
            progressMatch=match;
            countedBirds=countedBus=0;
            for(int i=0;i<progress.Length;i++) progress[i].credited=progress[i].creditedHeads=0;
        }
        birds+=Math.Max(0,state.birdKills-countedBirds);
        busKills+=Math.Max(0,state.roadKills-countedBus);
        countedBirds=Math.Max(countedBirds,state.birdKills);
        countedBus=Math.Max(countedBus,state.roadKills);
        if(state.cleanGiant) perfectGiant=1;
        churchBest=Math.Max(churchBest,state.churchRecord);
        for(int i=0;i<progress.Length;i++)
            if(state.RunWeaponKills.TryGetValue(NightWatch.Catalogue[i],out int amount))
                CreditWeapon(i,state.Versus,amount,state.weaponHeads[i]);
    }
}

public sealed partial class NightWatch
{
    internal int birdKills,roadKills,churchRecord;
    internal bool cleanGiant,pistolOnly;
    bool giantHurt,leftChurch;
    int churchStreak;
    void CareerReset()
    {
        birdKills=roadKills=churchStreak=churchRecord=0;
        giantHurt=cleanGiant=leftChurch=false;
        pistolOnly=true;
    }
    void TrackVillage(Vector3 at)
    {
        if(Current!=Catalogue[0]) pistolOnly=false;
        if(State!=Phase.Wave || leftChurch) return;
        var local=at-ChurchOrigin;
        float along=Vector3.Dot(local,Nave);
        if(along< -2 || along>35.2f || Mathf.Abs(Vector3.Dot(local,Aisle))>5.3f || Down) leftChurch=true;
    }
    void EndVillageWave()
    {
        churchStreak=leftChurch?0:churchStreak+1;
        churchRecord=Math.Max(churchRecord,churchStreak);
        leftChurch=giantHurt=false;
    }
}
