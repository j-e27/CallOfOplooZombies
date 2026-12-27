using UnityEngine;

// The options of a custom match. A normal match and every co-op match keep the defaults,
// apart from the difficulty, which every match can choose.
public sealed partial class NightWatch
{
    public enum SparrowRule { Off, Normal, Every }
    public struct MatchRules
    {
        public bool Money,Health,NoReloads,Ammo;
        public SparrowRule Sparrows;
        public Difficulty Level;
        public static MatchRules Default=>new(){Sparrows=SparrowRule.Normal};
    }
    public MatchRules Rules=MatchRules.Default;
    public bool UnlimitedMoney=>Rules.Money;
    public const int LastStart=100;

    // Without reloads the gun draws every shot from its spare ammo, so the magazine stays full
    // until the reserve is gone.
    void FeedMagazine()
    {
        if(!Rules.NoReloads) return;
        Sprinting=false;
        Reload=0;
        int shells=Mathf.Clamp(Capacity-Ammo,0,Reserve);
        Ammo+=shells;
        TakeReserve(shells);
    }
    void TakeReserve(int shells)
    {
        if(!Rules.Ammo) Reserve-=shells;
    }

    internal static bool VerifyRules()
    {
        const float dt=1f/60;
        var spot=new Vector3(14,.08f,-18.5f);
        NightWatch Match(MatchRules rules,int round=1)
        {
            var w=new NightWatch(new HousePaths()){Rules=rules};
            w.Reset(round,true);
            return w;
        }
        // Holds the trigger with no walkers around and reports whether a reload was ever seen.
        bool Empty(NightWatch w,int ticks)
        {
            bool reloaded=false;
            w.pending=0;w.State=Phase.Break;w.Timer=9999;
            for(int i=0;i<ticks;i++)
            {
                w.Tick(dt,spot,Vector3.up,true);
                reloaded |= w.Reload>0;
            }
            return reloaded;
        }
        var plain=MatchRules.Default;
        var feed=plain;feed.NoReloads=true;
        var spare=plain;spare.Ammo=true;
        var both=feed;both.Ammo=true;

        var gun=Match(feed);
        int rounds=gun.Ammo+gun.Reserve;
        Empty(gun,1);
        bool ammo=gun.Shots==1 && gun.Ammo==gun.Capacity && gun.Ammo+gun.Reserve==rounds-1;
        ammo &= !Empty(gun,3000) && gun.Shots==rounds && gun.Ammo==0 && gun.Reserve==0;
        gun=Match(spare);
        int reserve=gun.Reserve;
        ammo &= Empty(gun,3000) && gun.Reserve==reserve && gun.Shots>gun.Capacity*2;
        gun=Match(both);
        ammo &= !Empty(gun,3000) && gun.Reserve==reserve && gun.Ammo==gun.Capacity && gun.Shots>rounds;

        var tough=plain;tough.Health=true;
        var man=Match(tough);
        man.StrikePlayer(500);
        bool health=man.Health==man.MaxHealth && man.State!=Phase.Lost && man.Hurt==0;
        man=Match(plain);
        man.StrikePlayer(500);
        health &= man.State==Phase.Lost;

        var none=plain;none.Sparrows=SparrowRule.Off;
        var pack=plain;pack.Sparrows=SparrowRule.Every;
        bool sparrows=true;
        var quiet=Match(none);
        var wild=Match(pack,3);
        sparrows &= wild.IncomingSparrow && !quiet.IncomingSparrow;
        for(int r=1;r<=30;r++)
        {
            quiet.Round=r;
            quiet.StartWave();
            sparrows &= !quiet.SparrowRound && quiet.Remaining==SquadTotal(r,1);
        }
        for(int r=3;r<=8;r++)
        {
            wild.Round=r;
            wild.StartWave();
            sparrows &= wild.SparrowRound && wild.SparrowCount==r && wild.Remaining==SparrowTotal(r,1);
            // Clear the pack so the match plans the next one itself.
            wild.pending=0;
            wild.Tick(dt,spot,Vector3.up,false);
            sparrows &= wild.State==Phase.Break && wild.IncomingSparrow;
        }

        bool starts=true;
        foreach(int first in new[]{2,37,LastStart})
        {
            var w=Match(plain,first);
            starts &= w.Round==first-1 && w.State==Phase.Break && w.Points==StartingPoints(first);
            w.Timer=dt*.5f;
            w.Tick(dt,spot,Vector3.up,false);
            starts &= w.Round==first && w.State==Phase.Wave && w.Remaining==SquadTotal(first,1) && ZombieHealth(first)>0;
        }
        Debug.Log($"Custom match rules ammo={ammo} health={health} sparrows={sparrows} starts={starts}");
        return ammo && health && sparrows && starts && VerifyDifficulty();
    }
}
