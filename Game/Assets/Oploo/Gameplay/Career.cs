using System;
using UnityEngine;

public sealed partial class SaveData
{
    // Existing solo and multiplayer totals count immediately on an old save.
    public int[] records=new int[16],mastery=new int[NightWatch.Catalogue.Length];
    public int[] inMatch=new int[NightWatch.Catalogue.Length];
    public int birds,busKills,churchBest,pistolBest,perfectGiant,paint;
    public int dayId,weekId,daily,weekly,bonuses;
    public string progressMatch="";
    public int countedBirds,countedBus;
    internal long Kills=>totalKills+coopKills+versusKills;
    internal long XP=>10*Kills+5*(headshots+coopHeads+versusHeadshots)+50*coopRevives+100L*versusWins+bonuses;
    internal long Rank=>1+XP/1000;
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
        bool ok=initial==810 && after==3050 && copy.XP==after && copy.WeaponKills(0)==50 &&
            Tier(99)==0 && Tier(100)==1 && Tier(499)==1 && Tier(500)==2 && Tier(999)==2 && Tier(1000)==3;
        copy.Rotate(DateTime.UtcNow.AddDays(8));
        ok &= copy.daily==0 && copy.weekly==0 && copy.XP==after;
        Debug.Log($"Career XP={after} passed={ok}");
        return ok;
    }

    internal void RepairCareer()
    {
        Array.Resize(ref records,16);
        Array.Resize(ref mastery,NightWatch.Catalogue.Length);
        Array.Resize(ref inMatch,NightWatch.Catalogue.Length);
        paint=Mathf.Clamp(paint,0,3);
    }
    internal long WeaponKills(int i)
    {
        int n=Array.IndexOf(weaponKeys,NightWatch.Catalogue[i].Key);
        return (n>=0?weaponKills[n]:0)+mastery[i];
    }
    internal int FinishFor(int i)=>Math.Min(paint,Tier(WeaponKills(i)));
    internal static int Tier(long kills)=>kills>=1000?3:kills>=500?2:kills>=100?1:0;
    internal static readonly string[] Finishes={"Standard","Copper","Cobalt","Gold"};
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
        if(progressMatch!=match)
        {
            progressMatch=match;
            countedBirds=countedBus=0;
            Array.Clear(inMatch,0,inMatch.Length);
        }
        birds+=Math.Max(0,state.birdKills-countedBirds);
        busKills+=Math.Max(0,state.roadKills-countedBus);
        countedBirds=Math.Max(countedBirds,state.birdKills);
        countedBus=Math.Max(countedBus,state.roadKills);
        if(state.cleanGiant) perfectGiant=1;
        churchBest=Math.Max(churchBest,state.churchRecord);
        // Solo weapon totals are already recorded by AddRun.
        if(!string.IsNullOrEmpty(match))
            for(int i=0;i<mastery.Length;i++)
                if(state.RunWeaponKills.TryGetValue(NightWatch.Catalogue[i],out int amount) && amount>inMatch[i])
                {
                    mastery[i]+=amount-inMatch[i];
                    inMatch[i]=amount;
                }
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
