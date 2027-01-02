using System;
using UnityEngine;

// Prestige and the things you can wear or show. All of it is looks: none of it makes anyone stronger.
public sealed partial class SaveData
{
    internal const int PrestigeLevel=50,MaxPrestige=10;
    const long PrestigeXP=(PrestigeLevel-1)*1000L;
    public int prestige;
    // XP beyond level 50 stays, so nobody loses anything by waiting.
    internal long LevelAt(long xp)=>1+Math.Max(0,xp-PrestigeXP*prestige)/1000;
    // The level without prestige is what leaderboards compare and what other players receive.
    internal long TotalLevel=>1+XP/1000;
    internal static long LevelOf(long total,int prestige)=>Math.Max(1,total-PrestigeXP/1000*prestige);
    internal bool CanPrestige=>prestige<MaxPrestige && Rank>=PrestigeLevel;
    internal bool Prestige()
    {
        if(!CanPrestige) return false;
        prestige++;
        return true;
    }
    internal static readonly string[] Roman={"","I","II","III","IV","V","VI","VII","VIII","IX","X"};

    // --- side quests ---
    public int gnomeQuests,sirenQuests;
    // One bit for each page of the verger's diary.
    public int pages;
    internal const int FirstQuestXP=1000,NextQuestXP=250,PageXP=100;
    internal int Pages
    {
        get {int n=0;for(int i=0;i<Diary.Count;i++) if((pages>>i&1)!=0) n++;return n;}
    }
    // Returns the XP it was worth.
    internal int CreditQuest(int quest)
    {
        ref int times=ref (quest==0?ref gnomeQuests:ref sirenQuests);
        int xp=times++==0?FirstQuestXP:NextQuestXP;
        bonuses+=xp;
        return xp;
    }
    internal bool FindPage(int page)
    {
        if(page<0 || page>=Diary.Count || (pages>>page&1)!=0) return false;
        pages|=1<<page;
        bonuses+=PageXP;
        return true;
    }

    // --- the player card ---
    internal sealed class Reward
    {
        internal readonly string Name,Goal;
        readonly Func<SaveData,double> count;
        readonly double target;
        // For a card background the two colours, for gloves the colour in `A`.
        internal readonly Color A,B;
        internal Reward(string name,string goal="",Func<SaveData,double> count=null,double target=0,int a=0,int b=0)
        {
            Name=name;Goal=goal;this.count=count;this.target=target;
            Color Ink(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            A=Ink(a);B=Ink(b);
        }
        internal float Share(SaveData d)=>count==null?1:Mathf.Clamp01((float)(count(d)/target));
        internal bool Earned(SaveData d)=>count==null || count(d)>=target;
    }
    // Once you have prestiged you keep what earlier levels gave you.
    double Reached=>prestige>0?PrestigeLevel:Rank;
    static Reward AtLevel(string name,int level,int a=0,int b=0)=>new(name,$"Reach level {level}",d=>d.Reached,level,a,b);
    static Reward AtPrestige(string name,int times,int a=0,int b=0)=>new(name,times==1?"Prestige for the first time":$"Reach prestige {Roman[times]}",d=>d.prestige,times,a,b);

    // New entries go at the end: a save and the other players know them by their number.
    internal static readonly Reward[] Emblems={
        new("Windmill"),new("Church"),
        AtLevel("Skull",5),
        new("Knife","50 knife kills",d=>d.knifeKills,50),
        new("Grenade","50 kills with explosives",d=>d.blastKills,50),
        new("Mussenvoer","Take down 100 mussen",d=>d.birds,100),
        new("Crosshair","A kill from 50 metres",d=>d.farthestKill,50),
        new("Field medic","Revive 10 teammates",d=>d.coopRevives,10),
        new("Runner","Walk 25 kilometres",d=>d.metresWalked,25000),
        new("Gravestone","Play 50 matches",d=>d.matchesRecorded,50),
        AtLevel("Fallout",20),
        new("Garden gnome","Finish the gnome side quest",d=>d.gnomeQuests,1),
        new("Air-raid siren","Finish the siren side quest",d=>d.sirenQuests,1),
        new("Diary","Find every page of the diary",d=>d.Pages,Diary.Count),
        AtPrestige("Star",1)
    };
    internal static readonly Reward[] Titles={
        new("Villager"),new("Night watch"),
        new("Night owl","Reach round 10",d=>d.BestRound,10),
        new("Sharpshooter","60% accuracy in a match with 100 shots",d=>d.bestAccuracy,.6),
        new("Untouchable","50 kills in a row without injury",d=>d.bestStreak,50),
        new("Gnome hunter","Finish the gnome side quest",d=>d.gnomeQuests,1),
        new("Air-raid warden","Finish the siren side quest",d=>d.sirenQuests,1),
        new("Keeper of the keys","Find every page of the diary",d=>d.Pages,Diary.Count),
        new("Village doctor","Revive 25 teammates",d=>d.coopRevives,25),
        new("Pigeon problem","Take down 250 mussen",d=>d.birds,250),
        new("Four Days marcher","Walk 160 kilometres",d=>d.metresWalked,160000),
        new("Tontje's nightmare","Beat Tontje without taking damage",d=>d.perfectGiant,1),
        AtLevel("Old hand",35),
        AtPrestige("Mayor emeritus",1),AtPrestige("Legend of Oploo",5)
    };
    internal static readonly Reward[] Backgrounds={
        new("Charcoal",a:0x2b2420,b:0x3b322c),new("Mill brick",a:0x4a241b,b:0x6c3526),
        AtLevel("Evening sky",5,0x3a1016,0x8c2c14),
        AtLevel("Church stone",10,0x3c3a35,0x66625a),
        AtLevel("Canal",15,0x0f2b35,0x1f5361),
        AtLevel("Peel forest",25,0x17291b,0x30502e),
        new("Road closed","Play 50 matches",d=>d.matchesRecorded,50,0x5d120e,0x8e8a80),
        new("Pointed hat","Finish the gnome side quest",d=>d.gnomeQuests,1,0x651310,0x1c3a5e),
        new("All clear","Finish the siren side quest",d=>d.sirenQuests,1,0x5b4a12,0x2a2f33),
        AtPrestige("Brass",1,0x4d3814,0x9a7427),AtPrestige("Black tulip",3,0x0e0a10,0x3a2243)
    };
    internal static readonly Reward[] Gloves={
        new("Leather",a:0x44372b),
        AtLevel("Black",5,0x1f1f21),
        AtLevel("Canvas",10,0x6e6248),
        AtLevel("Moss",15,0x3b4a2c),
        AtLevel("Overall blue",20,0x2b4160),
        AtLevel("Oxblood",30,0x551f1a),
        new("Gnome red","Finish the gnome side quest",d=>d.gnomeQuests,1,0x7a1c14),
        new("Warden grey","Finish the siren side quest",d=>d.sirenQuests,1,0x565b5e),
        AtPrestige("Brass",1,0x86632a)
    };
    internal static readonly Reward[][] Rewards={Emblems,Titles,Backgrounds,Gloves};
    internal static readonly string[] RewardNames={"Emblem","Title","Background","Gloves"};
    public int emblem,title,background,gloves;
    internal ref int Worn(int kind)
    {
        switch(kind)
        {
            case 0: return ref emblem;
            case 1: return ref title;
            case 2: return ref background;
            default: return ref gloves;
        }
    }
    internal bool Wear(int kind,int index)
    {
        var all=Rewards[kind];
        if(index<0 || index>=all.Length || !all[index].Earned(this)) return false;
        Worn(kind)=index;
        return true;
    }
    internal string TitleName=>Titles[title].Name;

    // What the others see, in one number. A newer game may know more of them than this one.
    internal readonly struct Card
    {
        internal readonly int Emblem,Title,Background,Prestige;
        internal Card(int packed)
        {
            int Within(int value,int count)=>value<count?value:0;
            packed=Math.Max(0,packed);
            Emblem=Within(packed&63,Emblems.Length);
            Title=Within(packed>>6&63,Titles.Length);
            Background=Within(packed>>12&63,Backgrounds.Length);
            Prestige=Mathf.Min(MaxPrestige,packed>>18&15);
        }
    }
    internal int CardCode=>emblem|title<<6|background<<12|prestige<<18;

    void RepairUnlocks()
    {
        gnomeQuests=Math.Max(0,gnomeQuests);sirenQuests=Math.Max(0,sirenQuests);
        pages&=(1<<Diary.Count)-1;
        prestige=Mathf.Clamp(prestige,0,MaxPrestige);
        while(prestige>0 && XP<PrestigeXP*prestige) prestige--;
        for(int kind=0;kind<Rewards.Length;kind++)
        {
            ref int worn=ref Worn(kind);
            if(worn<0 || worn>=Rewards[kind].Length || !Rewards[kind][worn].Earned(this)) worn=0;
        }
    }

    static bool VerifyUnlocks()
    {
        bool ok=true;
        foreach(var all in Rewards) ok &= all.Length<=64 && all[0].Earned(new SaveData());
        var d=new SaveData{totalKills=4899};
        ok &= d.Rank==49 && !d.Prestige();
        d.totalKills=5120;
        ok &= d.Rank==52 && !d.Wear(0,14) && d.Prestige() && d.prestige==1 && d.Rank==3 && d.XP==51200 && !d.Prestige();
        ok &= d.TotalLevel==52 && LevelOf(d.TotalLevel,1)==d.Rank;
        // The rewards for earlier levels stay, and the star comes with the first prestige.
        ok &= d.Wear(0,14) && d.Wear(3,5) && d.Wear(2,5) && !d.Wear(0,11) && !d.Wear(1,99);
        ok &= d.CreditQuest(0)==FirstQuestXP && d.CreditQuest(0)==NextQuestXP && d.CreditQuest(1)==FirstQuestXP && d.bonuses==2250;
        ok &= d.Wear(0,11) && d.Wear(1,6) && d.Wear(3,6);
        ok &= d.FindPage(0) && !d.FindPage(0) && !d.FindPage(Diary.Count) && d.Pages==1 && d.bonuses==2350;
        var copy=JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(d));
        copy.Sanitize();
        ok &= copy.emblem==11 && copy.title==6 && copy.gloves==6 && copy.prestige==1 && copy.Pages==1;
        var card=new Card(d.CardCode);
        ok &= card.Emblem==11 && card.Title==6 && card.Background==5 && card.Prestige==1;
        var strange=new Card(int.MaxValue);
        ok &= strange.Emblem==0 && strange.Title==0 && strange.Background==0 && strange.Prestige==MaxPrestige;
        // An edited save cannot wear what it has not earned.
        var edited=new SaveData{prestige=4,emblem=14,title=-3,background=70,gloves=5,pages=-1};
        edited.Sanitize();
        ok &= edited.prestige==0 && edited.emblem==0 && edited.title==0 && edited.background==0 && edited.gloves==0;
        Debug.Log($"Prestige and player card passed={ok}");
        return ok;
    }
}

// What the verger wrote in the last days. The pages lie around the village, one find each.
internal static class Diary
{
    internal static readonly (string day,string text)[] Pages={
        ("Day 1","The radio calls it a fever in the cities. We rang the bells for Mass as always and the whole village came. Nobody coughed. I wrote that down because it seemed worth writing down."),
        ("Day 2","A man walked in from the direction of the canal. He had no shoes and did not answer. The practice took him in. By the evening they had locked the door from the outside."),
        ("Day 3","The miller let the sails turn all night so that people could see there was somebody at home. I could hear them from the churchyard. It helped more than he will ever know."),
        ("Day 4","The fair was still standing in the field and nobody had the heart to take it down. The children rode the merry-go-round once more. The power went off while they were laughing."),
        ("Day 5","Somebody from number twelve put all his garden gnomes outside, facing the road. He says they keep watch. I told him to come to the church. He said not without them."),
        ("Day 6","They came over the fields today, slowly, from every side at once. They stop for a fence but they do not turn back. We boarded up the windows of the house on the corner."),
        ("Day 7","The siren was for the first Monday of the month and for the war. When it sounded they all came to it, and the street behind us was empty long enough to bring nineteen people across."),
        ("Day 8","The siren is silent. Somebody took it apart so that it would never call them again. The horn, the fuse and the cable are in three different places. I am not to write down where."),
        ("Day 9","The last bus left with its doors open. The driver said he would be back within the hour. The suitcases are still at the stop. I walk past them as if they belong to someone."),
        ("Day 11","Nobody comes. I have put the key under the stone and the candles in the window. If you read this, you are alive, and so the village is too. Keep the light on.")
    };
    internal const int Count=10;
}
