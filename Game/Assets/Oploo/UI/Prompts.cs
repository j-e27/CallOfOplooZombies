using UnityEngine;

// What you can do where you stand: perks and power-ups, messages, and the interaction
// prompt. Prompts are laid out as key, action, price, so the cost is always in one place.
public partial class VillageWalk
{
    void PerkBadge(float x,float y,int kind,Color tint)
    {
        overlay.Board(x-2,y-2,40,40,Theme.Fade(Theme.Night,.75f));
        overlay.Board(x,y,36,36,tint);
        overlay.PerkIcon(kind,x+18,y+18,25,Theme.Night);
    }

    struct Prompt
    {
        public string key,title,detail;
        public int cost;
        public bool hold;
    }
    // The simulation words its offers as "[F]   Name   /   detail   /   1000 pts".
    // Only a slash between spaces separates: a name may hold one itself, as in V/D.
    static Prompt ReadPrompt(string text)
    {
        var prompt=new Prompt();
        foreach(string raw in text.Split(" / "))
        {
            string part=raw.Trim();
            int open=part.IndexOf('['),close=part.IndexOf(']');
            if(open>=0 && close>open)
            {
                prompt.key=part.Substring(open+1,close-open-1);
                part=(part.Substring(0,open)+part.Substring(close+1)).Trim();
            }
            if(part.EndsWith(" pts") && int.TryParse(part.Substring(0,part.Length-4),out int cost)){prompt.cost=cost;continue;}
            part=part.Replace("   "," ");
            if(part.Length==0) continue;
            if(prompt.title==null) prompt.title=part;
            else prompt.detail=prompt.detail==null?part:prompt.detail+", "+part;
        }
        return prompt;
    }

    Prompt PerkOffer(string key,string name,string detail,int price)=>new Prompt{
        key=key,title=watch.PerkTitle(name),detail=detail,cost=watch.PerkCost(price)};
    Prompt? SitePrompt(NightWatch.Site site)
    {
        string key=KeyName(Bind.Interact);
        if(site==NightWatch.Site.None) return null;
        if(site==NightWatch.Site.Pack) return ReadPrompt(watch.PackPrompt(key));
        if(site>=NightWatch.Site.Oranje && site<=NightWatch.Site.Deadshot) return ReadPrompt(watch.PerkPrompt(site,key));
        if(site>=NightWatch.Site.HouseWall && site<=NightWatch.LastBox) return ReadPrompt(watch.GearPrompt(site,key));
        switch(site)
        {
            case NightWatch.Site.Church: return new Prompt{key=key,title="Open Sint Matthias",cost=NightWatch.ChurchCost};
            case NightWatch.Site.Shortcut: return new Prompt{key=key,title="Open churchyard shortcut",cost=NightWatch.ShortcutCost};
            case NightWatch.Site.Mill: return new Prompt{key=key,title="Open De Korenbloem",cost=NightWatch.MillCost};
            case NightWatch.Site.Power: return watch.Powered?null:new Prompt{key=key,title="Restore village power"};
            case NightWatch.Site.Shrine:
                if(watch.Ward) return new Prompt{title="Quick Revive",detail=watch.InSquad?"Active":"Ready"};
                if(watch.ReviveSoldOut) return new Prompt{title="Quick Revive",detail="Sold out"};
                return PerkOffer(key,"Quick Revive",watch.InSquad?"Revive teammates faster":"Get back up once",NightWatch.ShrineCost);
            case NightWatch.Site.Bell:
                return watch.Round<watch.BellRound?new Prompt{title="Church bell",detail="Rests until round "+watch.BellRound}:
                    new Prompt{key=key,title="Ring the bell",detail="Calls the infected to the nave",cost=NightWatch.BellCost};
            case NightWatch.Site.Stairs: return new Prompt{key=key,title="Open upstairs",cost=NightWatch.StairCost};
            case NightWatch.Site.Cabinet:
                return watch.MaxHealth>NightWatch.PlayerHealth?new Prompt{title="Juggernog",detail="Active"}:
                    PerkOffer(key,"Juggernog","250 health",NightWatch.CabinetCost);
            default: return new Prompt{key=key,title="Open Grotestraat",cost=NightWatch.StreetCost};
        }
    }
    Prompt ActionPrompt(int action)
    {
        string key=KeyName(Bind.Interact);
        switch(action)
        {
            case 0: return watch.Powered?new Prompt{key=key,title="Start the pump",detail="Makes the water safe"}:
                new Prompt{title="Pump",detail="Needs power from the mill"};
            case 3: return watch.MealPerk?new Prompt{title=NightWatch.MealName,detail="Active"}:
                PerkOffer(key,NightWatch.MealName,"Quicker reloads",NightWatch.MealPrice);
            case 5: return watch.Tombstone?new Prompt{title="Tombstone Soda",detail="Ready"}:
                watch.RecoveryTime>0?new Prompt{title="Tombstone Soda",detail="Recover your gear first"}:
                PerkOffer(key,"Tombstone Soda","Recover your gear after death",NightWatch.TombPrice);
            case NightWatch.BusAction: return StopPrompt(key);
            case NightWatch.WeirAction: return new Prompt{key=key,title="Open the path to the Watermolen",cost=Giant.GateCost};
            case NightWatch.WakeAction:
                var no=watch.GiantRefusal();
                return no!=null?new Prompt{title="Tôntje d'n Dwerg",detail=no}:
                    new Prompt{key=key,title="Wake Tôntje d'n Dwerg",detail="He will not be happy",cost=Giant.Fee};
            case >=NightWatch.PartAction and <=NightWatch.SirenAction: return QuestPrompt(action,key);
            default: return default;
        }
    }

    void DrawPrompt(float cx,float y,Prompt p,float fraction=-1)
    {
        const int Title=24;
        bool shortfall=p.cost>watch.Points && !watch.UnlimitedMoney;
        string price=p.cost>0?p.cost.ToString("N0"):null;
        string detail=shortfall?$"You need {p.cost-watch.Points:N0} more":p.detail;
        float cap=p.key==null?0:overlay.KeyWidth(p.key,34)+14;
        float hold=p.hold?overlay.Measure("Hold",18)+10:0;
        float text=Mathf.Max(overlay.Measure(p.title,Title),overlay.Measure(detail,17));
        float cost=price==null?0:overlay.Measure(price,30)+34;
        float width=Mathf.Min(620,hold+cap+text+cost+44),x=cx-width*.5f,height=detail==null?58:74;
        overlay.Board(x,y,width,height,Theme.Panel);
        float at=x+20,mid=y+height*.5f;
        if(p.hold) Caption(at,mid-20,hold+20,40,"Hold",18,Theme.Haze);
        at+=hold;
        if(p.key!=null) overlay.Key(at,mid-18,34,p.key);
        at+=cap;
        float room=x+width-20-cost-at+4;
        Caption(at,detail==null?mid-20:y+9,room,38,p.title,Title,Theme.Chalk);
        if(detail!=null) Caption(at,y+41,room,24,detail,17,shortfall?Theme.Danger:Theme.Haze);
        if(price!=null)
        {
            Fill(x+width-cost-6,y+14,1,height-28,Theme.Line);
            overlay.DigitsRight(x+width-20,mid-20,price,30,shortfall?Theme.Danger:Gold);
        }
        if(fraction>=0)
        {
            Fill(x+20,y+height-9,width-40,4,Theme.Track);
            Fill(x+20,y+height-9,(width-40)*fraction,4,Gold);
        }
    }

    readonly System.Collections.Generic.Queue<string> supplyNotes=new();
    string lastSupplyNote;
    float supplyUntil;
    Prompt? ActivePrompt(out NightWatch.Site site,out float repair)
    {
        site=NightWatch.Site.None;
        repair=-1;
        if(revivePrompt || watch.Down || watch.Versus) return null;
        if(BusNotice(out var notice)) return notice;
        int action=LocalAction();
        if(action>=0) return ActionPrompt(action);
        int window=watch.RepairTarget(transform.position,Facing);
        if(window>=0)
        {
            repair=watch.fitted[window]/3f;
            return new Prompt{key=KeyName(Bind.Repair),hold=true,title="Repair window",detail=$"{watch.fitted[window]} of 3 boards"};
        }
        site=watch.Nearby(transform.position,Facing);
        return SitePrompt(site);
    }

    void SupplyHud(float w,float h,Prompt? offer,NightWatch.Site site,float repair)
    {
        float left=48,cx=w*.5f;
        int perk=0;
        void Perk(int kind,Color tint)
        {
            PerkBadge(left+44*(perk%4),h-206-44*(perk/4),kind,tint);
            perk++;
        }
        if(watch.Versus?watch.Tough:watch.MaxHealth>NightWatch.PlayerHealth) Perk(0,new Color(.95f,.36f,.27f));
        if(watch.Has(0)) Perk(1,new Color(1,.73f,.31f));
        if(watch.Has(1)) Perk(2,new Color(.85f,.65f,1));
        if(watch.Has(2)) Perk(3,new Color(1,.95f,.6f));
        if(watch.Has(3)) Perk(4,new Color(.49f,1,.61f));
        if(watch.Revives>0 || watch.Swift) Perk(5,new Color(.55f,.85f,1));
        if(watch.MealPerk) Perk(NightOverlay.MealIcon,Gold);
        if(watch.Tombstone) Perk(NightOverlay.TombIcon,new Color(.78f,.82f,.86f));

        // Timed power-ups sit top centre and drain, so the time left reads at a glance.
        int running=(watch.Instant>0?1:0)+(watch.Double>0?1:0);
        float chipTop=watch.giant.Fighting?76:14;
        float chip=cx-(running*260-10)*.5f;
        void Timed(NightWatch.Prize prize,string title,float time)
        {
            var tint=time<5 && Mathf.Repeat(time,.5f)<.2f?Theme.Haze:Gold;
            overlay.Board(chip,chipTop,250,50,Theme.Panel);
            overlay.PerkIcon(NightOverlay.PrizeIcon+(int)prize,chip+26,chipTop+21,31,tint);
            Caption(chip+50,chipTop,153,42,title,21,tint);
            overlay.Right(chip+234,chipTop,42,Mathf.CeilToInt(time).ToString(),22,Theme.Chalk);
            Fill(chip+14,chipTop+41,222,4,Theme.Track);
            Fill(chip+14,chipTop+41,222*Mathf.Clamp01(time/30),4,tint);
            chip+=260;
        }
        if(watch.Instant>0) Timed(NightWatch.Prize.InstaKill,"Insta-kill",watch.Instant);
        if(watch.Double>0) Timed(NightWatch.Prize.DoublePoints,"Double points",watch.Double);

        QuestHud(w,chipTop+(running>0?60:0));

        if(watch.Powered && !watch.Drained && NightWatch.LivePool(transform.position))
            Caption(cx-260,h*.5f-150,520,40,"Live water! Get out",30,Theme.Danger,true);
        if(watch.RecoveryTime>0)
        {
            Vector3 delta=watch.Grave-transform.position;
            float angle=Vector3.SignedAngle(transform.forward,delta,Vector3.up);
            string way=Mathf.Abs(angle)<15?"ahead":Mathf.Abs(angle)>140?"behind you":angle<0?"to the left":"to the right";
            Caption(cx-280,h*.09f,560,32,$"Your gear is {delta.magnitude:F0} m {way}, {Mathf.CeilToInt(watch.RecoveryTime)}s left",19,Gold,true);
        }
        string current=watch.MessageLeft>0?watch.Message:null;
        if(current!=null && current!=lastSupplyNote)
        {
            if(supplyNotes.Count>=3) supplyNotes.Dequeue();
            supplyNotes.Enqueue(current);
        }
        lastSupplyNote=current;
        if(revivePrompt || watch.Down) return;
        float now=Time.unscaledTime;
        if(offer.HasValue) supplyUntil=0;
        else if(supplyNotes.Count>0)
        {
            if(supplyUntil==0) supplyUntil=now+1.6f;
            string note=supplyNotes.Peek().Replace("   /   ",": ").Replace(" / ",": ");
            float opacity=Mathf.Clamp01((supplyUntil-now)/.25f);
            if(now>=supplyUntil){supplyNotes.Dequeue();supplyUntil=0;}
            int prize=System.Array.IndexOf(NightWatch.PrizeNames,note);
            float inset=prize<0?0:34;
            float span=Mathf.Min(672,overlay.Measure(note,20)+44+inset);
            float top=Mathf.Max(h*.61f,h*.5f+104)-8;
            overlay.Board(cx-span*.5f,top,span,38,Theme.Fade(Theme.Night,.78f*opacity));
            if(prize>=0) overlay.PerkIcon(NightOverlay.PrizeIcon+prize,cx-span*.5f+24,top+19,27,Theme.Fade(Gold,opacity));
            Caption(cx-span*.5f+8+inset,top,span-16-inset,38,note,20,Theme.Fade(Theme.Chalk,opacity),true);
        }

        if(!offer.HasValue) return;
        float y=Mathf.Max(h*.68f,h*.5f+132);
        DrawPrompt(cx,y,offer.Value,repair);
        if(site==NightWatch.Site.None) return;
        if(watch.CompareGear(site) is string comparison)
        {
            overlay.Board(cx-264,y-40,528,36,Theme.Panel);
            Caption(cx-258,y-40,516,36,comparison,19,Theme.Chalk,true);
        }
        if((site==NightWatch.Site.Porch || site==NightWatch.Site.Gate) && watch.Boards((int)site)<3)
            DrawPrompt(cx,y+84,new Prompt{key=KeyName(Bind.Repair),hold=true,title="Board it up",
                detail=$"{watch.Boards((int)site)} of 3 boards"},watch.Boards((int)site)/3f);
    }
}
