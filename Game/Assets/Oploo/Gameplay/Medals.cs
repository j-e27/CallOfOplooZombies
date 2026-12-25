using UnityEngine;

// Medals and assists in the matches between players. The host hands them out, and only the player
// who earned one gets to see it.
public sealed partial class NightWatch
{
    public enum Medal : byte { Double,Triple,Quad,Multi,Five,Ten,Fifteen,Twenty,FirstBlood,Revenge,Spoilsport,Assist }
    public static readonly string[] MedalNames={
        "Double kill","Triple kill","Quad kill","Multi kill","On a roll","Unstoppable","Terror of Oploo","Legend of Oploo",
        "First blood","Revenge","Spoilsport","Assist"};
    // Each kill of a series follows the one before it within this time.
    internal const float ChainTime=4;
    // The damage that counts as help.
    const int HelpDamage=20;
    // Who earned it, by slot.
    internal System.Action<int,Medal> Honoured;
    internal int Assists {get;private set;}
    // Kills since the last death.
    internal int Streak {get;private set;}
    int chain,nemesis=Nobody;
    float lastKill;
    bool blooded;
    // What each player took off this one since it was last in full health, by slot.
    readonly int[] harm=new int[8];

    void ResetMedals()
    {
        Honoured=null;
        Assists=Streak=chain=0;
        nemesis=Nobody;
        blooded=false;
        System.Array.Clear(harm,0,harm.Length);
    }
    void NoteHarm(int from,int damage)
    {
        if(Health==MaxHealth) System.Array.Clear(harm,0,harm.Length);
        harm[from]+=Mathf.Min(damage,Health);
    }
    // `this` is the host's own simulation, which runs the match.
    void Honour(NightWatch killer,NightWatch victim)
    {
        int ended=victim.Streak;
        victim.Streak=0;
        if(killer==null) return;
        void Give(NightWatch to,Medal medal)=>Honoured?.Invoke(to.me.slot,medal);
        foreach(var m in squad)
        {
            if(m.survivor==killer || m.survivor==victim || victim.harm[m.slot]<HelpDamage) continue;
            m.survivor.Assists++;
            Give(m.survivor,Medal.Assist);
        }
        System.Array.Clear(victim.harm,0,victim.harm.Length);
        killer.chain=killer.chain>0 && killer.elapsed-killer.lastKill<=ChainTime?killer.chain+1:1;
        killer.lastKill=killer.elapsed;
        killer.Streak++;
        if(!blooded){blooded=true;Give(killer,Medal.FirstBlood);}
        if(killer.chain>1) Give(killer,(Medal)Mathf.Min(killer.chain-2,(int)Medal.Multi));
        if(killer.Streak%5==0 && killer.Streak<=20) Give(killer,(Medal)((int)Medal.Five+killer.Streak/5-1));
        if(ended>=5) Give(killer,Medal.Spoilsport);
        // With two players every kill would be one.
        if(killer.nemesis==victim.me.slot && squad.Count>2) Give(killer,Medal.Revenge);
        killer.nemesis=Nobody;
        victim.nemesis=killer.me.slot;
    }
}
