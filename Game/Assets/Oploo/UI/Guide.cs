using System.Collections.Generic;
using UnityEngine;

// Short tips for players who are new to zombies. Each one waits for the moment it is about,
// goes away once you have done it, and is never shown twice.
internal sealed class Guide
{
    internal enum Tip { Sparrows, Shoot, Repair, WallGun, Street, Grenade, Map, Power, Juggernog, Pack, Box, Farmer }
    internal const int Count=(int)Tip.Farmer+1;
    // Seconds a tip stays at least and at most, and the quiet time after it.
    internal const float Least=4,Most=14,Rest=5,FadeIn=.25f,FadeOut=.4f;

    // One bit for each tip that has been shown.
    internal int Seen;
    internal bool Showing {get;private set;}
    internal Tip Now {get;private set;}
    internal float Alpha=>!Showing?0:Mathf.Clamp01(age/FadeIn)*Mathf.Clamp01((end-age)/FadeOut);
    float age,end,rest;
    int frags,boards;

    internal static bool Has(int seen,Tip tip)=>(seen>>(int)tip&1)!=0;

    // A new match starts quietly. A tip that was cut short comes back.
    internal void Stop()
    {
        Showing=false;
        rest=1.5f;
    }

    // Says whether Seen changed, so the caller knows when to store it.
    internal bool Tick(NightWatch watch,Vector3 player,bool solo,float dt)
    {
        if(!Showing)
        {
            rest-=dt;
            if(rest>0 || watch.Down) return false;
            for(int i=0;i<Count;i++)
            {
                // The farmer cannot wait: his tip is last in the list but goes first.
                var tip=(Tip)((i+Count-1)%Count);
                if(Has(Seen,tip) || !Due(tip,watch,player,solo)) continue;
                Now=tip;
                Showing=true;
                age=0;end=Most;
                frags=watch.Frags;boards=Boards(watch);
                return false;
            }
            return false;
        }
        age+=dt;
        if(age>=Least && Done(watch)) end=Mathf.Min(end,age+FadeOut);
        if(age<end) return false;
        Showing=false;
        rest=Rest;
        Seen|=1<<(int)Now;
        return true;
    }
    // The map covers the tip that sends you there.
    internal bool OpenedMap()
    {
        if(!Showing || Now!=Tip.Map) return false;
        Showing=false;
        rest=Rest;
        Seen|=1<<(int)Tip.Map;
        return true;
    }

    static int Boards(NightWatch watch)
    {
        int total=0;
        foreach(int n in watch.fitted) total+=n;
        return total;
    }
    static bool Due(Tip tip,NightWatch w,Vector3 player,bool solo)
    {
        // The tips explain the game against zombies.
        if(w.Versus) return false;
        switch(tip)
        {
            case Tip.Sparrows: return w.SparrowRound && w.State==NightWatch.Phase.Wave;
            case Tip.Shoot: return w.Round==1 && w.Cleared==0;
            case Tip.Repair:
                for(int i=0;i<NightWatch.Windows.Length;i++)
                {
                    var d=player-NightWatch.Windows[i].point;
                    if(w.fitted[i]<3 && d.sqrMagnitude<36 && Vector3.Dot(d,NightWatch.Windows[i].normal)>0) return true;
                }
                return false;
            case Tip.WallGun: return w.Spare==null && w.Points>=Wall.Price;
            case Tip.Street: return !w.StreetOpen && w.Round>=2 && w.Points>=NightWatch.StreetCost;
            case Tip.Grenade:
                if(w.Round<2 || w.Frags<=0) return false;
                int near=0;
                foreach(var e in w.Enemies) if((e.position-player).sqrMagnitude<144) near++;
                return near>=4;
            case Tip.Map: return solo && w.StreetOpen;
            case Tip.Power: return w.StreetOpen && !w.Powered && (w.MillOpen || w.Points>=NightWatch.MillCost);
            case Tip.Juggernog: return w.StreetOpen && w.MaxHealth<=NightWatch.PlayerHealth && w.Points>=w.PerkCost(NightWatch.CabinetCost);
            case Tip.Pack: return w.ChurchOpen && w.Powered && !w.Packed && w.InPress==null && w.Points>=NightWatch.PackCost;
            case Tip.Farmer: return Visited(w);
            default: return w.Round>=3 && w.OfferTime<=0 && w.Points>=NightWatch.RollCost;
        }
    }
    bool Done(NightWatch w)=>Now switch {
        Tip.Sparrows=>!w.SparrowRound || w.State!=NightWatch.Phase.Wave,
        Tip.Shoot=>w.Cleared>0,
        Tip.Repair=>Boards(w)>boards,
        Tip.WallGun=>w.Spare!=null,
        Tip.Street=>w.StreetOpen,
        Tip.Grenade=>w.Frags<frags,
        Tip.Power=>w.Powered,
        Tip.Juggernog=>w.MaxHealth>NightWatch.PlayerHealth,
        Tip.Pack=>w.Packed,
        Tip.Box=>w.OfferTime>0,
        Tip.Farmer=>!Visited(w),
        _=>false};
    static bool Visited(NightWatch w)
    {
        foreach(var e in w.Enemies) if(e.Special) return true;
        return false;
    }
    // The first gun on the wall is the one in the starting house.
    internal static NightWatch.Gear Wall=>NightWatch.Catalogue[1];
}

public partial class VillageWalk
{
    const string GuideKey="Oploo.Guide.Seen",GuideStartKey="Oploo.Guide.Start";
    readonly Guide guide=new();
    // Scripted runs keep their screens free of tips, unless a capture asks for one.
    Guide.Tip? guidePreview;

    void LoadGuide()
    {
        guide.Seen=PlayerPrefs.GetInt(GuideKey,0);
        if(PlayerPrefs.HasKey(GuideStartKey)) return;
        // Whoever already knows the game when the tips arrive starts with them off.
        var data=OplooSave.Current;
        PlayerPrefs.SetInt(GuideStartKey,1);
        if(Mathf.Max(data.highestRound,data.coopRound)>=8)
        {
            values[(int)Pref.Tips]=0;
            PlayerPrefs.SetInt("Oploo.UI."+Pref.Tips,0);
        }
        PlayerPrefs.Save();
    }
    void StoreGuide()
    {
        if(Application.isBatchMode) return;
        PlayerPrefs.SetInt(GuideKey,guide.Seen);
        PlayerPrefs.Save();
    }
    // Turning the tips on again starts them from the beginning.
    void RestartGuide()
    {
        guide.Stop();
        guide.Seen=0;
        StoreGuide();
    }

    (string key,string title,string text) GuideText(Guide.Tip tip)
    {
        switch(tip)
        {
            case Guide.Tip.Sparrows: return (null,"Hell mussen","They dive from the sky. Look up when one screams and step aside. The last one leaves a Max Ammo.");
            case Guide.Tip.Shoot: return (KeyName(Bind.Fire),"Shoot to earn points","Every hit pays, and headshots pay more. Points buy guns, drinks and new areas.");
            case Guide.Tip.Repair: return (KeyName(Bind.Repair),"Repair the window","Stand at the window and hold the key. Boards slow zombies down and earn you points.");
            case Guide.Tip.WallGun: return (KeyName(Bind.Interact),"Buy a better gun",$"The {Guide.Wall.Name.Split(' ')[0]} hangs on the wall beside the kitchen for {Guide.Wall.Price:N0} points.");
            case Guide.Tip.Street: return (KeyName(Bind.Interact),"Open the village",$"Pay {NightWatch.StreetCost:N0} points at the front door or the garden gate to leave the house.");
            case Guide.Tip.Grenade: return (KeyName(Bind.Frag),"Throw a grenade","Good against a group. Let go within three seconds. Your grenades refill to two each round.");
            case Guide.Tip.Map: return (KeyName(Bind.Map),"Look at the map","It shows where to buy things. The game waits while you look.");
            case Guide.Tip.Power: return (null,"Turn on the power",watch.MillOpen?"The switch is inside the windmill, De Korenbloem.":
                $"Open the windmill, De Korenbloem, for {NightWatch.MillCost:N0} points. The switch is inside.");
            case Guide.Tip.Juggernog: return (KeyName(Bind.Interact),"Drink Juggernog",$"The red machine left of the front door raises your health to {NightWatch.FieldKitHealth} for {watch.PerkCost(NightWatch.CabinetCost):N0} points.");
            case Guide.Tip.Pack: return (KeyName(Bind.Interact),"Upgrade your gun",$"The Pack-a-Punch inside De Oude Heerlijkheid makes the gun you hold much stronger for {NightWatch.PackCost:N0} points.");
            case Guide.Tip.Farmer: return (null,"The farmer and his pigs","Pigs run in a straight line. Step aside when one scrapes the ground. The last one leaves a power-up.");
            default: return (KeyName(Bind.Interact),"Try the weapon box",$"The blue beam shows where it is. A random gun costs {NightWatch.RollCost:N0} points.");
        }
    }

    void GuideHud()
    {
        if(guidePreview!=null){DrawTip(guidePreview.Value,1);return;}
        if(!On(Pref.Tips) || Application.isBatchMode || OplooSave.Scripted) return;
        // Endless points or ammo are for players who already know what those buy.
        var rules=watch.Rules;
        if(rules.Money || rules.Health || rules.NoReloads || rules.Ammo) return;
        if(guide.Tick(watch,transform.position,!party.playing,Mathf.Min(.1f,Time.unscaledDeltaTime))) StoreGuide();
        if(guide.Showing && !watch.Down) DrawTip(guide.Now,guide.Alpha);
    }
    void DrawTip(Guide.Tip tip,float alpha)
    {
        const float X=48,Y=64,Width=350,Line=24;
        const int Size=18;
        var (key,title,text)=GuideText(tip);
        guideLines.Clear();
        string line="";
        foreach(string word in text.Split(' '))
        {
            string longer=line.Length==0?word:line+" "+word;
            if(line.Length>0 && overlay.Measure(longer,Size)>Width-52){guideLines.Add(line);line=word;}
            else line=longer;
        }
        guideLines.Add(line);
        // Only the first tip says how to be rid of them.
        bool first=guide.Seen==0;
        float height=62+guideLines.Count*Line+(first?26:0);
        overlay.Board(X,Y,Width,height,Theme.Fade(Theme.Panel,alpha));
        Fill(X,Y+14,4,height-28,Theme.Fade(Gold,alpha));
        float at=X+20;
        // The key cap has no transparency of its own, so it waits for the panel.
        if(key!=null)
        {
            if(alpha>.6f) overlay.Key(at,Y+14,28,key);
            at+=overlay.KeyWidth(key,28)+10;
        }
        Caption(at,Y+10,X+Width-16-at,34,title,22,Theme.Fade(Theme.Chalk,alpha));
        float row=Y+48;
        foreach(string part in guideLines)
        {
            Caption(X+20,row,Width-32,Line,part,Size,Theme.Fade(Theme.Haze,alpha));
            row+=Line;
        }
        if(first) Caption(X+20,row+2,Width-32,Line,"Turn tips off in Settings, HUD",16,Theme.Fade(Gold,.8f*alpha));
    }
    readonly List<string> guideLines=new();

    // Runs the tips on a match of their own, without drawing them.
    bool VerifyGuide()
    {
        const float dt=.1f;
        var probe=new NightWatch(new HousePaths());
        probe.Reset(1,true);
        var tips=new Guide();
        bool Run(float seconds)
        {
            bool stored=false;
            for(float t=0;t<seconds;t+=dt) stored |= tips.Tick(probe,start,true,dt);
            return stored;
        }
        tips.Stop();
        bool ok=!Run(1) && !tips.Showing;
        // The first tip opens the match, stays until it times out and does not come back.
        Run(1);
        ok &= tips.Showing && tips.Now==Guide.Tip.Shoot;
        ok &= !Run(Guide.Least+1) && tips.Showing;
        ok &= Run(Guide.Most) && tips.Seen==1<<(int)Guide.Tip.Shoot;
        ok &= !Run(Guide.Rest+2) && !tips.Showing;
        // A torn board near the player brings up the repair tip, and fitting it ends the tip early.
        int window=0;
        var inside=NightWatch.Windows[window].point+NightWatch.Windows[window].normal;
        probe.fitted[window]=2;
        for(int i=0;i<5;i++) tips.Tick(probe,inside,true,dt);
        ok &= tips.Showing && tips.Now==Guide.Tip.Repair;
        probe.fitted[window]=3;
        Run(Guide.Least+1);
        ok &= !tips.Showing && Guide.Has(tips.Seen,Guide.Tip.Repair);
        // A tip that a new match cuts short is still to come.
        tips=new Guide();
        Run(.5f);
        ok &= tips.Showing;
        tips.Stop();
        ok &= !tips.Showing && tips.Seen==0;
        Run(2);
        ok &= tips.Showing && tips.Now==Guide.Tip.Shoot;
        for(int i=0;i<Guide.Count;i++)
        {
            var (_,title,text)=GuideText((Guide.Tip)i);
            ok &= !string.IsNullOrEmpty(title) && text.Length<=100;
        }
        Debug.Log($"Guide passed={ok}");
        return ok;
    }
}
