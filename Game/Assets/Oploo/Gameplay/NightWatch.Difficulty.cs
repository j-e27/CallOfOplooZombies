using UnityEngine;

// Easy, medium and hard. Medium is the Black Ops 2 balance and changes nothing. The number of
// zombies, points, prices and speeds stay the same, so all three play the same game. How soon
// zombies start to jog and sprint is in ZombieTuning.
public sealed partial class NightWatch
{
    // Medium is zero, so rules that never mention a difficulty play the normal game.
    public enum Difficulty { Easy=-1, Medium, Hard }
    public static readonly string[] LevelNames={"Easy","Medium","Hard"};
    public static readonly string[] LevelNotes={
        "Weaker zombies that stay slow for longer.",
        "The normal game.",
        "Tougher zombies that hit harder and run sooner."};
    public static string LevelName(Difficulty level)=>LevelNames[(int)level+1];
    public Difficulty Level=>Rules.Level;

    // A hit costs 34, 50 or 75 health, so easy survives two hits and Juggernog on hard three.
    const float EasyHealth=.7f,HardHealth=1.3f,EasyDamage=.68f,HardDamage=1.5f,EasySpawns=1.25f,HardSpawns=.8f;
    float ByLevel(float easy,float hard)=>Level==Difficulty.Easy?easy:Level==Difficulty.Hard?hard:1;
    int Toughness(int health)=>Mathf.RoundToInt(health*ByLevel(EasyHealth,HardHealth));
    int Strength(int damage)=>Mathf.RoundToInt(damage*ByLevel(EasyDamage,HardDamage));
    float SpawnPace=>ByLevel(EasySpawns,HardSpawns);

    static bool VerifyDifficulty()
    {
        var spot=new Vector3(14,.08f,-18.5f);
        bool ok=default(MatchRules).Level==Difficulty.Medium;
        int[] health={105,150,195},swipe={34,50,75},hits={3,2,2},boosted={8,5,4},sprint={11,6,5},rush={19,10,7};
        for(int i=0;i<3;i++)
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
        }
        Debug.Log($"Difficulty levels={ok}");
        return ok;
    }
}
