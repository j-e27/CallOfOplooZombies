using UnityEngine;

// Every zombie tuning value for pace, stride, sway and flanking sits in this block.
public static class ZombieTuning
{
    // Metres a second, fixed for each pace. A player walks at 3.6 and sprints at 7.
    // Rounds change the mix of paces, never the speed of one.
    public const float WalkSpeed=1.7f,JogSpeed=3.2f,SprintSpeed=5.8f;
    // BO2 style roll: (round-1) * PacePerRound + 0..PaceSpread-1.
    // Up to WalkRoll walks, up to JogRoll jogs, above that sprints.
    public const int PacePerRound=8,PaceSpread=35,WalkRoll=35,JogRoll=70;
    // Easy and hard only change how fast the mix shifts.
    public const int EasyPacePerRound=4,HardPacePerRound=12;
    // Leg phase in radians a metre. Lower means longer, slower steps.
    public const float WalkStride=4.2f,JogStride=3f,SprintStride=2.4f;
    // Share of the original side-to-side upper body swing. The head hitbox follows it.
    public const float UpperSway=.45f;
    // Hip rise and dip, in metres, while a jogger or sprinter has both feet off the ground.
    public const float RunBounce=.022f;
    // One walker in FlankEvery heads beside the player instead of straight at him,
    // FlankWidth metres to the side plus up to FlankLead metres ahead of his movement.
    public const int FlankEvery=3;
    public const float FlankWidth=.9f,FlankLead=1.1f;
}

public sealed partial class NightWatch
{
    public enum Pace { Walk,Jog,Sprint }

    // The spread is walked in even steps by arrival number, so small rounds still get the
    // intended mix. Guests know the round and the slot, so nothing extra is sent to them.
    public static Pace PaceOf(int round,int slot,Difficulty level=Difficulty.Medium)
    {
        int step=level==Difficulty.Easy?ZombieTuning.EasyPacePerRound:
            level==Difficulty.Hard?ZombieTuning.HardPacePerRound:ZombieTuning.PacePerRound;
        int roll=(Mathf.Max(1,round)-1)*step+slot*13%ZombieTuning.PaceSpread;
        return roll<=ZombieTuning.WalkRoll?Pace.Walk:roll<=ZombieTuning.JogRoll?Pace.Jog:Pace.Sprint;
    }
    static float PaceSpeed(Pace pace)=>pace==Pace.Sprint?ZombieTuning.SprintSpeed:
        pace==Pace.Jog?ZombieTuning.JogSpeed:ZombieTuning.WalkSpeed;

    // Round 1 only walks, sprinters first show up on round 6 with the last walkers gone,
    // everyone sprints from round 10, and no zombie outruns a sprinting player.
    internal static bool VerifyPaces()
    {
        bool ok=true;
        float prior=0;
        for(int round=1;round<=20;round++)
        {
            int walk=0,jog=0,sprint=0;
            float mean=0;
            for(int slot=0;slot<ZombieTuning.PaceSpread;slot++)
            {
                var pace=PaceOf(round,slot);
                if(pace==Pace.Walk) walk++;else if(pace==Pace.Jog) jog++;else sprint++;
                var w=new Walker{slot=slot,runner=pace==Pace.Sprint};
                ok &= w.PaceAt(round)==pace && w.Speed(round)<6.9f;
                mean+=PaceSpeed(pace);
            }
            ok &= mean>=prior && (round>1 || walk==ZombieTuning.PaceSpread) &&
                (round<6?sprint==0:sprint>0 && walk==0) && (round<10 || jog==0);
            prior=mean;
        }
        Debug.Log($"Zombie paces={ok}");
        return ok;
    }
}
