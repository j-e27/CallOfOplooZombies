using UnityEngine;

// Every zombie tuning value for pace, stride, sway and flanking sits in this block.
public static class ZombieTuning
{
    // Metres a second, fixed for each pace. A player walks at 3.6 and sprints at 7.
    // Rounds change the mix of paces, never the speed of one.
    public const float WalkSpeed=1.7f,JogSpeed=3.2f,SprintSpeed=5.8f;
    // Share of its own pace a zombie keeps while it winds up a swing, so stepping back slowly is not
    // enough to dodge. For a sprinter that is 3.2, just under a walking player. Above .7 it starts
    // to hit players who walk straight backwards.
    public const float SwingPace=.55f;
    // BO2 style roll: (round-1) * PacePerRound + 0..PaceSpread-1.
    // Up to WalkRoll walks, up to JogRoll jogs, above that sprints.
    public const int PacePerRound=8,PaceSpread=35,WalkRoll=35,JogRoll=70;
    // Easier only changes how fast the mix shifts.
    public const int EasierPacePerRound=4;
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
    public static Pace PaceOf(int round,int slot,Difficulty level=Difficulty.Normal)
    {
        int step=level==Difficulty.Easier?ZombieTuning.EasierPacePerRound:ZombieTuning.PacePerRound;
        int roll=(Mathf.Max(1,round)-1)*step+slot*13%ZombieTuning.PaceSpread;
        return roll<=ZombieTuning.WalkRoll?Pace.Walk:roll<=ZombieTuning.JogRoll?Pace.Jog:Pace.Sprint;
    }
    static float PaceSpeed(Pace pace)=>pace==Pace.Sprint?ZombieTuning.SprintSpeed:
        pace==Pace.Jog?ZombieTuning.JogSpeed:ZombieTuning.WalkSpeed;

    // Sprinters in round 25 against a player who moves during the swing. Tapping backwards gets him hit,
    // while walking back, stepping aside and sprinting still dodge.
    internal static bool VerifySwings()
    {
        var m=new NightWatch(new HousePaths());
        // Share of the swings that land. Each swing starts at the edge of its range.
        float Hits(float back,float aside,float tap)
        {
            const float dt=1f/60;
            int hits=0,swings=0;
            for(int slot=0;slot<22;slot++)
            {
                m.Reset(25);
                m.StreetOpen=true;
                m.pending=0;
                var at=new Vector3(3,.08f,-24);
                var w=new Walker{hp=500,age=2,slot=slot,runner=true,position=at,heading=Vector3.forward,strikes=slot/4};
                m.active.Add(w);
                var player=at+Vector3.forward*1.62f;
                if(!m.BeginAttack(w,player,1.62f,0)) return -1;
                swings++;
                int health=m.Health;
                for(int i=0;i<90 && w.swing>0;i++)
                {
                    if(tap<=0 || (i+slot)*dt%.3f<tap) player+=(Vector3.forward*back+Vector3.right*aside)*dt;
                    m.ResolveAttack(w,player,dt,m);
                }
                if(m.Health<health) hits++;
            }
            return hits/(float)swings;
        }
        float still=Hits(0,0,0),slow=Hits(3.6f,0,.1f),walk=Hits(3.6f,0,0),side=Hits(0,3.6f,0),sprint=Hits(7,0,0);
        bool ok=still>.95f && slow>.9f && walk>=0 && walk<.1f && side<.1f && sprint==0;
        Debug.Log($"Zombie swings={ok} still={still:P0} tapping={slow:P0} walking back={walk:P0} aside={side:P0} sprint={sprint:P0}");
        return VerifyPack() && ok;
    }

    // The same with a full pack of 24 on the street, which bumps, flanks and waits its turn. The player backs
    // off in a straight line from the bend by the house, past the tree at the end. A hit gives 1.1 s of safety, so 9 in 10 s is the most.
    static bool VerifyPack()
    {
        const float dt=1f/60,street=22;
        var m=new NightWatch(new HousePaths());
        var from=new Vector3(3.7f,.08f,-36);
        bool clear=true;
        float Hits(float speed,float tap)
        {
            int hits=0,ticks=0;
            for(int run=0;run<3;run++)
            {
                m.Reset(25);
                m.StreetOpen=true;
                m.pending=m.spawned=0;
                for(int i=0;i<24;i++)
                    m.active.Add(new Walker{hp=50000,age=2,slot=i+run*5,runner=true,heading=Vector3.forward,
                        position=from+new Vector3((i%4-1.5f)*.8f,0,i/4*.8f)});
                var player=from+Vector3.forward*7;
                for(int i=0;i<900 && player.z<from.z+street-1;i++,ticks++)
                {
                    m.Health=m.MaxHealth;
                    if(tap<=0 || (i*dt+run*.05f)%.3f<tap)
                    {
                        var next=player+m.LimitPlayerStep(player,Vector3.forward*(speed*dt));
                        clear&=m.paths.CanPass(player,next);
                        player=next;
                    }
                    m.Tick(dt,player,Vector3.back,false);
                    if(m.Health<m.MaxHealth) hits++;
                }
            }
            return hits/(ticks*dt)*10;
        }
        float slow=Hits(3.6f,.15f),aimed=Hits(2.5f,0),walk=Hits(3.6f,0),sprint=Hits(7,0);
        bool ok=clear && slow>3 && aimed>1 && walk<1 && sprint==0;
        Debug.Log($"Zombie pack={ok} street={clear} hits in 10 s tapping={slow:F1} slow={aimed:F1} walking back={walk:F1} sprint={sprint:F1}");
        return ok;
    }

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
