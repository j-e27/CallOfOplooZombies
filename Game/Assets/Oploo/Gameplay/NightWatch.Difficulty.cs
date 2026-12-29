using UnityEngine;

// Easier and normal. Normal is the Black Ops 2 balance and changes nothing. The number of
// zombies, points, prices and speeds stay the same, so both play the same game. How soon
// zombies start to jog and sprint is in ZombieTuning.
public sealed partial class NightWatch
{
    // Normal is zero, so rules that never mention a difficulty play the normal game.
    public enum Difficulty { Easier=-1, Normal }
    public static readonly string[] LevelNames={"Easier","Normal"};
    public static readonly string[] LevelNotes={
        "Weaker zombies that stay slow for longer.",
        "Zombies at their usual strength."};
    public static string LevelName(Difficulty level)=>LevelNames[(int)level+1];
    public Difficulty Level=>Rules.Level;

    // A hit costs 34 health instead of 50, so a player without Juggernog survives two hits.
    const float EasierHealth=.7f,EasierDamage=.68f,EasierSpawns=1.25f;
    float ByLevel(float easier)=>Level==Difficulty.Easier?easier:1;
    int Toughness(int health)=>Mathf.RoundToInt(health*ByLevel(EasierHealth));
    int Strength(int damage)=>Mathf.RoundToInt(damage*ByLevel(EasierDamage));
    float SpawnPace=>ByLevel(EasierSpawns);

    static bool VerifyDifficulty()
    {
        var spot=new Vector3(14,.08f,-18.5f);
        bool ok=default(MatchRules).Level==Difficulty.Normal;
        int[] health={105,150},swipe={34,50},hits={3,2},boosted={8,5},sprint={11,6},rush={19,10};
        for(int i=0;i<LevelNames.Length;i++)
        {
            var level=(Difficulty)(i-1);
            var rules=MatchRules.Default;
            rules.Level=level;
            var w=new NightWatch(new HousePaths()){Rules=rules};
            w.Reset();
            w.Tick(1f/60,spot,Vector3.forward,false);
            ok &= w.Enemies.Count==1 && w.Enemies[0].hp==health[i] && w.Enemies[0].level==level && w.Remaining==SquadTotal(1,1);
            ok &= w.Partner().Level==level && w.Strength(ZombieSwipe)==swipe[i];
            // The hits it takes to go down, without and with Juggernog.
            ok &= Mathf.CeilToInt(PlayerHealth/(float)swipe[i])==hits[i] && Mathf.CeilToInt(250f/swipe[i])==boosted[i];
            int first=0,all=0;
            for(int round=1;round<=20;round++)
            {
                int runners=0;
                for(int slot=0;slot<ZombieTuning.PaceSpread;slot++)
                    if(PaceOf(round,slot,level)==Pace.Sprint) runners++;
                if(runners>0 && first==0) first=round;
                if(runners==ZombieTuning.PaceSpread && all==0) all=round;
            }
            ok &= first==sprint[i] && all==rush[i];
            foreach(int wave in new[]{1,10,50,109})
            {
                w.Round=wave;
                int full=w.Toughness(ZombieHealth(wave));
                int threshold=(int)System.Math.Ceiling(full*.45m);
                var walker=new Walker{hp=full/3,legDamage=threshold-1};
                w.LegWound(walker);
                ok &= !walker.crawler;
                walker.hp--;walker.legDamage++;
                w.LegWound(walker);
                ok &= walker.crawler;
            }
        }
        Debug.Log($"Difficulty levels={ok}");
        return ok;
    }
}
