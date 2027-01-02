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
        overlay.Board(x,y,Width,height,Theme.Panel);
        float sign=NightOverlay.VillageWidth(52);
        overlay.Village(x+28,y+24,52,watch.Finished);
        Caption(x+sign+48,y+22,600,56,(watch.Finished?$"Game over in round {watch.Round}":"Round "+watch.Round)+", "+NightWatch.LevelName(watch.Level).ToLowerInvariant(),34,watch.Finished?Theme.Danger:Theme.Chalk);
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
            if(p==party.Local) overlay.Board(x+16,top,Width-32,Row-4,Theme.Fade(Theme.Sign,.75f));
            Fill(x+28,top+9,8,Row-22,c);
            var card=new SaveData.Card(p.card);
            overlay.Emblem(card.Emblem,x+58,top+20,26,card.Prestige>0?Gold:Theme.Bone);
            Fitted(x+80,top,180,Row-4,p.name,20,Theme.Chalk);
            Caption(x+264,top,150,Row-4,Condition(p),18,InTrouble(p)?Theme.Danger:Theme.Haze);
            int[] stats={p.score,p.kills,p.heads,p.downs,p.revives};
            for(int i=0;i<stats.Length;i++) overlay.Right(x+edge[i],top,Row-4,stats[i].ToString("N0"),19,Theme.Chalk);
            overlay.Right(x+edge[5],top,Row-4,Latency(p),18,PingTint(p));
            top+=Row;
        }
        if(watch.Finished) RematchButton(x+Width*.5f,y+height-45,38);
        if(watch.Finished && party.host) Choice(Item.Primary,x+Width-270,y+height-45,244,38,"Back to the room",true);
        if(watch.Finished && currentReport?.Complete==true){ReportButton(x+26,y+height-45,305,38);return;}
        float cap=overlay.Key(x+28,y+height-44,26,"Esc");
        Caption(x+28+cap+10,y+height-46,300,30,"Match menu",17,Theme.Haze);
    }
    static Color PingTint(OplooParty.Member p)=>p.ping>180?Theme.Danger:p.ping>95?Theme.Lamp:Theme.Haze;

    bool revivePrompt;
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
            overlay.Board(left,y,Width,tall,Theme.Panel);
            Fill(left+8,y+7,6,tall-14,c);
            float line=roomy?26:tall,lift=roomy?3:0;
            Caption(left+24,y+lift,150,line,p.name,roomy?18:16,p.outOfPlay?Theme.Haze:Theme.Chalk);
            // Ping only speaks up when it is bad; the scoreboard always has it.
            bool trouble=InTrouble(p),lag=p.id!=0 && p.ping>180;
            overlay.Right(left+Width-12,y+lift,line,trouble?Condition(p):lag?p.ping+" ms":p.score.ToString("N0"),roomy?18:16,trouble||lag?Theme.Danger:c);
            if(roomy)
            {
                Fill(left+24,y+32,Width-36,4,Theme.Track);
                float share=p.outOfPlay || p.down?0:Mathf.Clamp01(p.health/(float)NightWatch.PlayerHealth);
                Fill(left+24,y+32,(Width-36)*share,4,trouble?Theme.Danger:Theme.Chalk);
            }
            y+=row;
            if(p==party.Local || p.outOfPlay) continue;
            var at=watch.bus.OnScreen(p.position);
            var screen=view.WorldToViewportPoint(at+Vector3.up*(p.down?1:2));
            float sx=screen.x*w,sy=(1-screen.y)*h;
            if(!p.down)
            {
                if(screen.z>0 && screen.x>0 && screen.x<1) Caption(sx-125,sy,250,25,p.name,16,c,true);
                continue;
            }
            if(squadMenu || watch.Out || watch.Down) continue;
            float metres=Vector3.Distance(at,transform.position);
            if(metres<2) continue;
            var local=view.transform.InverseTransformPoint(at);
            bool behind=screen.z<=0;
            if(behind) {sx=local.x<0?0:w;sy=h*.5f;}
            bool edge=sx<124 || sx>w-124;
            sx=Mathf.Clamp(sx,124,w-124);
            sy=Mathf.Clamp(sy,h*.27f,h*.72f);
            overlay.Board(sx-110,sy,220,58,Theme.Panel);
            if(edge) overlay.Arrow(sx+(sx<w*.5f?-94:94),sy+29,16,Gold,sx<w*.5f);
            Caption(sx-86,sy+2,172,26,"Revive "+p.name,17,Gold,true);
            Caption(sx-85,sy+27,80,24,$"{metres:F0} m away",16,Theme.Chalk,true);
            Fill(sx-2,sy+31,2,16,Theme.Haze);
            Caption(sx+3,sy+27,84,24,$"{Mathf.CeilToInt(p.bleed)}s left",17,p.bleed<=10?Theme.Danger:Gold,true);
            Fill(sx-110,sy+54,220*Mathf.Clamp01(p.revive),4,Gold);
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
                Fill(w*.5f-130,h*.2f+92,260,8,Theme.Fade(Theme.Night,.8f));
                Fill(w*.5f-130,h*.2f+92,260*Mathf.Clamp01(party.Local.revive),8,Gold);
            }
        }
        else foreach(var p in party.people) if(p.down && !p.outOfPlay && Vector3.Distance(p.position,transform.position)<2)
        {
            revivePrompt=true;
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
        overlay.Board(x,y,Width,124,Theme.Panel);
        string back=watch.State==NightWatch.Phase.Break?$"You return in {Mathf.CeilToInt(watch.Timer)}s":"You return next round";
        if(followed!=null)
        {
            Fill(x+20,y+20,8,38,Colours[followed.slot]);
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
