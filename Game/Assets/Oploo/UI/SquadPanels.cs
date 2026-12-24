using UnityEngine;

// Co-op panels: the squad list during play, the spectator bar and the scoreboard.
public partial class VillageWalk
{
    static string Condition(OplooParty.Member p)=>p.outOfPlay?"Out":p.down?$"Down {Mathf.CeilToInt(p.bleed)}s":
        p.health<=NightWatch.PlayerHealth/4?"Critical":p.health<NightWatch.PlayerHealth?"Hurt":"Active";
    static bool InTrouble(OplooParty.Member p)=>p.outOfPlay || p.down || p.health<=NightWatch.PlayerHealth/4;

    void Scoreboard(float w,float h)
    {
        if(watch.Versus){VersusBoard(w,h);return;}
        const float Width=984,Row=44;
        float height=170+Mathf.Max(2,party.people.Count)*Row+52;
        float x=(w-Width)*.5f,y=(h-height)*.5f;
        overlay.Panel(0,0,w,h,Theme.Fade(Theme.Night,.55f));
        overlay.Round(x,y,Width,height,14,Theme.Fade(Theme.Panel,1.09f));
        float sign=overlay.SignWidth("Oploo",52);
        overlay.Sign(x+28,y+24,sign,52,"Oploo");
        if(watch.Finished) overlay.SignStrike(x+28,y+24,sign,52);
        Caption(x+sign+48,y+22,600,56,(watch.Finished?$"Overrun in round {watch.Round}":"Round "+watch.Round)+", "+NightWatch.LevelName(watch.Level).ToLowerInvariant(),34,watch.Finished?Theme.Danger:Theme.Chalk);
        string[] labels={"Points","Kills","Headshots","Downs","Revives","Ping"};
        float[] edge={506,592,702,782,868,956};
        float head=y+94;
        Caption(x+46,head,200,26,"Survivor",16,Theme.Haze);
        Caption(x+264,head,120,26,"Status",16,Theme.Haze);
        for(int i=0;i<labels.Length;i++) overlay.Right(x+edge[i],head,26,labels[i],16,Theme.Haze);
        Fill(x+28,y+124,Width-56,1,Theme.Line);
        float top=y+132;
        foreach(var p in party.people)
        {
            var c=Colours[p.slot];
            if(p==party.Local) overlay.Round(x+16,top,Width-32,Row-4,8,Theme.Fade(Theme.Sign,.75f));
            overlay.Round(x+28,top+9,8,Row-22,4,c);
            Caption(x+46,top,214,Row-4,p.name,20,Theme.Chalk);
            Caption(x+264,top,150,Row-4,Condition(p),18,InTrouble(p)?Theme.Danger:Theme.Haze);
            int[] stats={p.score,p.kills,p.heads,p.downs,p.revives};
            for(int i=0;i<stats.Length;i++) overlay.Right(x+edge[i],top,Row-4,stats[i].ToString("N0"),19,Theme.Chalk);
            overlay.Right(x+edge[5],top,Row-4,p.id==0?"Host":p.ping==0?"...":p.ping+" ms",18,PingTint(p));
            top+=Row;
        }
        float cap=overlay.Key(x+28,y+height-44,26,"Esc");
        Caption(x+28+cap+10,y+height-46,300,30,"Match menu",17,Theme.Haze);
    }
    static Color PingTint(OplooParty.Member p)=>p.ping>180?Theme.Danger:p.ping>95?Theme.Lamp:Theme.Haze;

    void SquadHud(float w,float h)
    {
        if(watch.Versus){VersusHud(w,h);return;}
        const float Width=286;
        float left=w-Width-28,y=24;
        bool roomy=party.people.Count<=4;
        float row=roomy?46:32;
        foreach(var p in party.people)
        {
            var c=Colours[p.slot];
            float tall=row-4;
            overlay.Round(left,y,Width,tall,8,Theme.Panel);
            overlay.Round(left+8,y+7,6,tall-14,3,c);
            float line=roomy?26:tall,lift=roomy?3:0;
            Caption(left+24,y+lift,150,line,p.name,roomy?18:16,p.outOfPlay?Theme.Haze:Theme.Chalk);
            // Ping only speaks up when it is bad; the scoreboard always has it.
            bool trouble=InTrouble(p),lag=p.id!=0 && p.ping>180;
            overlay.Right(left+Width-12,y+lift,line,trouble?Condition(p):lag?p.ping+" ms":p.score.ToString("N0"),roomy?18:16,trouble||lag?Theme.Danger:c);
            if(roomy)
            {
                overlay.Round(left+24,y+32,Width-36,4,2,Theme.Track);
                float share=p.outOfPlay || p.down?0:Mathf.Clamp01(p.health/(float)NightWatch.PlayerHealth);
                overlay.Round(left+24,y+32,(Width-36)*share,4,2,trouble?Theme.Danger:Theme.Chalk);
            }
            y+=row;
            if(p==party.Local || p.outOfPlay) continue;
            var screen=view.WorldToViewportPoint(watch.bus.OnScreen(p.position)+Vector3.up*(p.down?1:2));
            if(screen.z<=0 || screen.x<=0 || screen.x>=1) continue;
            float sx=screen.x*w,sy=(1-screen.y)*h;
            Caption(sx-125,sy,250,25,p.down?"Revive "+p.name:p.name,p.down?19:16,p.down?Gold:c,true);
            if(p.down)
            {
                overlay.Round(sx-40,sy+26,80,5,2.5f,Theme.Fade(Theme.Night,.8f));
                overlay.Round(sx-40,sy+26,80*Mathf.Clamp01(p.revive),5,2.5f,Gold);
            }
        }
        // The match menu keeps the squad list in view and nothing else.
        if(squadMenu) return;
        if(watch.Out) SpectatorBar(w,h);
        else if(watch.Down)
        {
            Caption(w*.5f-350,h*.2f,700,54,"You are down",44,Theme.Danger,true);
            string line=party.Local.revive>0?"A teammate is reviving you":$"Hold on for {Mathf.CeilToInt(watch.Bleed)}s. You can still shoot";
            Caption(w*.5f-350,h*.2f+52,700,32,line,20,Theme.Chalk,true);
            if(party.Local.revive>0)
            {
                overlay.Round(w*.5f-130,h*.2f+92,260,8,4,Theme.Fade(Theme.Night,.8f));
                overlay.Round(w*.5f-130,h*.2f+92,260*Mathf.Clamp01(party.Local.revive),8,4,Gold);
            }
        }
        else foreach(var p in party.people) if(p.down && !p.outOfPlay && Vector3.Distance(p.position,transform.position)<2)
        {
            DrawPrompt(w*.5f,h*.55f,new Prompt{key=KeyName(Bind.Interact),hold=true,title="Revive "+p.name,
                detail=$"{Mathf.CeilToInt(p.bleed)}s left"},Mathf.Clamp01(p.revive));
            break;
        }
    }
    void SpectatorBar(float w,float h)
    {
        const float Width=620;
        var followed=Followed();
        float x=(w-Width)*.5f,y=h-152;
        overlay.Round(x,y,Width,124,14,Theme.Panel);
        string back=watch.State==NightWatch.Phase.Break?$"You return in {Mathf.CeilToInt(watch.Timer)}s":"You return next round";
        if(followed!=null)
        {
            overlay.Round(x+20,y+20,8,38,4,Colours[followed.slot]);
            Caption(x+42,y+14,330,32,"Watching "+followed.name,26,Theme.Chalk);
            var gun=NightWatch.Catalogue[Mathf.Clamp(followed.gun,0,NightWatch.Catalogue.Length-1)];
            Caption(x+42,y+44,330,24,$"{Condition(followed)}, {(followed.packed?gun.Packed:gun.Name)}",17,Theme.Haze);
        }
        overlay.Right(x+Width-22,y+18,34,back,20,Gold);
        Fill(x+20,y+78,Width-40,1,Theme.Line);
        string key=KeyName(Bind.Fire);
        float cap=overlay.Key(x+20,y+88,24,key);
        Caption(x+30+cap,y+85,160,30,"Next survivor",17,Theme.Haze);
        float tab=overlay.Key(x+Width*.5f+20,y+88,24,"Tab");
        Caption(x+Width*.5f+30+tab,y+85,160,30,"Scoreboard",17,Theme.Haze);
    }
}
