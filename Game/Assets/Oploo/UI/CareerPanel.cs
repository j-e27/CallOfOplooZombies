using UnityEngine;

public partial class VillageWalk
{
    static readonly string[] BoardNames={"Best round","Total kills","Level","Zombie kills","Versus kills","Versus KDA"};
    int boardCategory,boardPage;
    readonly System.Collections.Generic.List<OplooParty.Score> standings=new();
    readonly OplooParty.Score personal=new(){id="",combat=true};
    void Leaderboards(float x,float y,float width)
    {
        var d=OplooSave.Current;
        personal.name=party.nickname+"   (You)";
        personal.round=d.BestRound;personal.kills=d.Kills;personal.level=d.Rank;
        personal.zombies=d.ZombieKills;personal.versus=d.versusKills;
        personal.kdaKills=d.kdaKills;personal.deaths=d.versusDeaths;personal.assists=d.versusAssists;
        standings.Clear();
        standings.Add(personal);
        foreach(var row in party.Standings) if(row.Value(boardCategory)>=0) standings.Add(row);
        standings.Sort((a,b)=>{
            int order=b.Value(boardCategory).CompareTo(a.Value(boardCategory));
            return order!=0?order:string.CompareOrdinal(a.id,b.id);
        });
        int RankAt(int i)
        {
            double value=standings[i].Value(boardCategory);
            if(value<0) return 0;
            while(i>0 && standings[i-1].Value(boardCategory)==value) i--;
            return i+1;
        }
        int rank=RankAt(standings.IndexOf(personal));
        Fitted(x,y,width*.46f,48,"Leaderboards",30,Theme.Chalk);
        overlay.Right(x+width,y,48,rank==0?"Play Versus to rank":$"Your rank   #{rank}",22,Gold);
        float tab=(width+6)/BoardNames.Length;
        for(int i=0;i<BoardNames.Length;i++)
            Choice(Item.BoardSort,x+i*tab,y+57,tab-6,43,BoardNames[i],i==boardCategory,index:i);
        const int rows=6;
        int pages=(standings.Count+rows-1)/rows;
        boardPage=Mathf.Clamp(boardPage,0,pages-1);
        for(int n=0;n<rows;n++)
        {
            int i=boardPage*rows+n;
            if(i>=standings.Count) break;
            var row=standings[i];
            float top=y+112+n*52;
            int place=RankAt(i);
            bool mine=row==personal;
            overlay.Board(x,top,width,47,mine?Theme.Slate:Theme.Coal);
            if(mine) Fill(x,top,5,47,Theme.Red);
            Caption(x+14,top,72,47,place>0?$"#{place}":"-",20,place<=3?Gold:Theme.Haze);
            Fitted(x+92,top,width*.45f,47,row.name,21,Theme.Chalk);
            double value=row.Value(boardCategory);
            overlay.Right(x+width-18,top,47,value<0?"-":value.ToString(boardCategory==5?"N2":"N0"),23,mine?Gold:Theme.Chalk);
        }
        if(standings.Count==1)
            Caption(x,y+224,width,45,"Other players appear as you see them online.",20,Theme.Haze,true);
        if(pages>1)
        {
            Choice(Item.BoardPage,x,y+456,88,45,"Prev",index:-1);
            Choice(Item.BoardPage,x+width-88,y+456,88,45,"Next",index:1);
        }
        Fitted(x+102,y+454,width-204,47,$"{boardPage+1} / {pages}    Last known scores from players seen online",17,Theme.Haze);
    }

    OplooParty.Peer profilePeer;
    readonly OplooParty.Peer[] profileRows=new OplooParty.Peer[6];
    int profilePage;
    void ProfileOverview(float x,float y,float width)
    {
        var d=OplooSave.Current;
        var list=party.players;
        if(profilePeer!=null && !list.Contains(profilePeer)) profilePeer=null;
        float rail=width*.30f,left=x+rail+16,span=width-rail-16;
        overlay.Board(x,y,rail,514,Theme.Coal);
        Choice(Item.ProfilePlayer,x+12,y+12,rail-24,53,"My profile",profilePeer==null);
        Caption(x+18,y+79,rail-36,34,$"Online players   /   {list.Count}",19,Theme.Haze);
        int pages=Mathf.Max(1,(list.Count+5)/6);
        profilePage=Mathf.Clamp(profilePage,0,pages-1);
        for(int i=0;i<6;i++)
        {
            int at=profilePage*6+i;
            if(at>=list.Count) break;
            var peer=profileRows[i]=list[at];
            float top=y+122+i*54;
            var ink=Cell(Item.ProfilePlayer,x+12,top,rail-24,48,i,peer==profilePeer,out _,false);
            Fitted(x+23,top,rail-46,48,peer.Tag,18,ink);
        }
        if(pages>1)
        {
            Choice(Item.ProfilePage,x+12,y+457,76,42,"Prev",index:-1);
            Choice(Item.ProfilePage,x+rail-88,y+457,76,42,"Next",index:1);
            Caption(x+88,y+457,rail-176,42,$"{profilePage+1}/{pages}",17,Theme.Chalk,true);
        }
        if(list.Count==0) Caption(x+18,y+122,rail-36,62,party.PopulationLoading?"Checking who is online...":"No other players online",17,Theme.Haze);
        var p=profilePeer;
        long level=p?.rank??d.Rank,kills=p?.versus??d.versusKills,k=p?.kdaKills??d.kdaKills;
        long deaths=p?.deaths??d.versusDeaths,assists=p?.assists??d.versusAssists;
        bool available=p==null || p.combatStats;
        overlay.Board(left,y,span,136,Theme.Coal);
        Fill(left,y,7,136,Theme.Red);
        overlay.Village(left+26,y+42,48,false);
        float start=NightOverlay.VillageWidth(48)+48;
        Fitted(left+start,y+16,span-start-20,57,p?.name??party.nickname,36,Theme.Chalk);
        Fitted(left+start,y+75,span-start-20,38,$"LEVEL {level}   /   {SaveData.RankName(level)}",23,Gold);
        void Metric(int i,string title,string value,string detail)
        {
            float w=(span-12)/2,at=left+i%2*(w+12),top=y+148+i/2*189;
            overlay.Board(at,top,w,177,Theme.Coal);
            Fitted(at+20,top+14,w-40,34,title,21,Theme.Haze);
            Fitted(at+20,top+46,w-40,76,value,48,Theme.Chalk);
            Fitted(at+20,top+126,w-40,33,detail,17,Gold);
        }
        Metric(0,"Best Zombies round",(p?.round??d.BestRound).ToString("N0"),"Solo and co-op");
        Metric(1,"Zombies kills",available?(p?.zombies??d.ZombieKills).ToString("N0"):"-","Solo and co-op");
        Metric(2,"Versus kills",available?kills.ToString("N0"):"-","All versus modes");
        Metric(3,"Versus KDA",available && (k>0 || assists>0 || deaths>0)?(((double)k+assists)/System.Math.Max(1,deaths)).ToString("N2"):"-",
            !available?"Update needed":$"{k:N0} K   /   {deaths:N0} D   /   {assists:N0} A"+(k<kills?"   since update":""));
    }

    void UnlockDot(float x,float y)
    {
        overlay.Round(x-8,y-8,16,16,8,Theme.Coal);
        overlay.Round(x-5,y-5,10,10,5,new Color(1,.73f,.16f));
    }

    int careerTab,weaponPage;
    const int RowsPerPage=6;
    readonly System.Collections.Generic.List<(int gun,int goal,float fraction)> arsenal=new();
    static readonly string[] WeaponTypes={"All weapons","Pistols","Submachine guns","Rifles","Machine guns","Shotguns","Snipers","Wonder Weapons","Launchers & Specials"};
    bool weaponFilterOpen;
    bool ChoosingWeaponType=>weaponFilterOpen && page==Page.Stats && careerTab==2;
    static int WeaponGroup(NightWatch.Gear gun)=>gun.Wonder?7:gun.LadderOnly?8:1+(int)gun.Class;

    void WeaponFilter(float x,float y,float width)
    {
        bool over=Hot(Item.WeaponType,x,y,width,39);
        var ink=over?Theme.Coal:Theme.Chalk;
        overlay.Board(x,y,width,39,over?Theme.Chalk:Theme.Slate);
        Fitted(x+14,y,width-48,39,WeaponTypes[weaponType],18,ink);
        for(int i=0;i<7;i++)
            Fill(x+width-27+i,y+(weaponFilterOpen?22-i:16+i),15-2*i,2,ink);
        if(!weaponFilterOpen) return;

        float top=y+43;
        overlay.Board(x,top,width,WeaponTypes.Length*34+4,Theme.Coal);
        overlay.Frame(x,top,width,WeaponTypes.Length*34+4,2,Gold);
        for(int i=0;i<WeaponTypes.Length;i++)
        {
            float row=top+2+i*34;
            bool hot=Hot(Item.WeaponGroup,x+2,row,width-4,34,i);
            if(hot) overlay.Board(x+2,row,width-4,34,Theme.Chalk);
            var tint=hot?Theme.Coal:i==weaponType?Gold:Theme.Chalk;
            Fitted(x+14,row,width-48,34,WeaponTypes[i],18,tint);
            if(i==weaponType) CheckMark(x+width-30,row+10,tint);
        }
    }
    int weaponType;
    bool closestFirst;
    int WeaponPages=>Mathf.Max(1,(arsenal.Count+RowsPerPage-1)/RowsPerPage);

    static (int gun,int goal,float fraction) NextPattern(int gun)
    {
        int goal=-1;
        float best=-1;
        var progress=OplooSave.Current.progress[gun];
        if(!NightWatch.Catalogue[gun].Wonder)
            for(int i=0;i<SaveData.Camos.Length;i++)
            {
                var c=SaveData.Camos[i];
                float f=i>=30?(float)progress.XP/SaveData.WeaponProgress.Threshold(c.Target):(float)c.Count(progress)/c.Target;
                if(f>=1 || f<=best) continue;
                goal=i;
                best=f;
            }
        return (gun,goal,best);
    }

    static string GoalText(int i,SaveData.WeaponProgress progress)
    {
        var c=SaveData.Camos[i];
        long count=c.Count(progress),left=c.Target-count;
        if(i>=30) return $"Reach weapon level {c.Target}";
        if(i/6==2) return $"Get {c.Target:N0} kills in one run   /   Best {count:N0}";
        string unit=i/6==3?(left==1?"run with 10+ kills":c.Goal):left==1?c.Goal.TrimEnd('s'):c.Goal;
        return $"{left:N0} more {unit}";
    }

    void Swatch(int finish,float x,float y,float w,float h)
    {
        if(finish==SaveData.Diamond) overlay.Photo(GunMesh.DiamondPattern,x,y,w,h);
        else if(finish>=4) overlay.Photo(SaveData.Camos[finish-4].Pattern,x,y,w,h);
        else if(finish>0) Fill(x,y,w,h,SaveData.Colours[finish]);
        else
        {
            Fill(x,y,w,h,GunStage.Backdrop);
            overlay.Slant(x+w*.34f,y,w*.32f,h,4,Theme.Haze);
        }
    }

    void Arsenal(float x,float y,float width,SaveData d)
    {
        arsenal.Clear();
        for(int i=0;i<NightWatch.Catalogue.Length;i++)
            if(weaponType==0 || WeaponGroup(NightWatch.Catalogue[i])==weaponType) arsenal.Add(NextPattern(i));
        if(closestFirst) arsenal.Sort((a,b)=>a.fraction==b.fraction?a.gun.CompareTo(b.gun):b.fraction.CompareTo(a.fraction));
        weaponPage=Mathf.Min(weaponPage,WeaponPages-1);
        const float filterWidth=244;
        WeaponFilter(x,y+114,filterWidth);
        Choice(Item.Closest,x+filterWidth+8,y+114,168,39,"Closest unlock",closestFirst);
        float goalX=x+width*.47f,finishX=x+width*.81f;
        if(d.NewGun>=0)
        {
            Choice(Item.NewCamo,goalX,y+114,width*.29f,39,"View new camo");
            UnlockDot(goalX+width*.29f-13,y+124);
        }
        else Caption(goalX,y+114,width*.32f,39,"Next pattern",18,Theme.Haze);
        Caption(finishX,y+114,width*.18f,39,"Equipped",18,Theme.Haze);
        stage.Hurry=menuPreview;
        for(int i=0;i<RowsPerPage;i++)
        {
            int at=weaponPage*RowsPerPage+i;
            if(at>=arsenal.Count) break;
            var (n,goal,fraction)=arsenal[at];
            var gun=NightWatch.Catalogue[n];
            long kills=d.WeaponKills(n);
            float top=y+161+i*51;
            bool over=!gun.Wonder && Hot(Item.CamoGun,x,top,width,46,n);
            float inset=weaponFilterOpen?filterWidth+6:0;
            overlay.Board(x+inset,top,width-inset,46,over?Theme.Slate:Theme.Coal);
            if(over) overlay.Frame(x,top,width,46,2,Theme.Chalk);
            if(!weaponFilterOpen) Portrait(stage.Gun(n,NightWatch.Mod.None,3,thumbnail:true),x+5,top+3,120,40);
            if(!weaponFilterOpen && d.progress[n].unseen!=0) UnlockDot(x+116,top+11);
            float nameX=x+(weaponFilterOpen?filterWidth+14:138);
            Fitted(nameX,top,goalX-nameX-8,25,gun.Name,18,Theme.Chalk);
            Fitted(nameX,top+22,goalX-nameX-8,21,$"Level {d.progress[n].Level}    /    {kills:N0} kills",15,Theme.Haze);
            if(goal>=0)
            {
                Caption(goalX,top,width*.32f,24,(goal>=30?"Mastery":goal>=24?"MP":"Zombies")+"   /   "+SaveData.Camos[goal].Name,16,Gold);
                Fitted(goalX,top+21,width*.32f,22,GoalText(goal,d.progress[n]),16,Theme.Haze);
                Fill(goalX,top+44,width*.30f*fraction,2,Gold);
            }
            else Caption(goalX,top,width*.32f,46,gun.Wonder?"Special weapon   /   No camos":"All patterns earned",17,Theme.Haze);
            if(gun.Wonder) continue;
            Swatch(d.FinishFor(n),finishX,top+10,34,26);
            Fitted(finishX+43,top,width*.19f-62,46,d.FinishName(n),16,Theme.Chalk);
            overlay.Arrow(x+width-13,top+23,12,Theme.Haze);
        }
        if(WeaponPages==1)
        {
            Caption(x,y+470,width,42,weaponType==7?"Wonder Weapons do not support camos.":"Select a weapon to preview its next pattern",17,Theme.Haze,true);
            return;
        }
        Choice(Item.WeaponPage,x,y+470,92,42,"Prev",index:-1);
        Choice(Item.WeaponPage,x+width-92,y+470,92,42,"Next",index:1);
        Caption(x+95,y+470,width-190,42,$"{weaponPage+1} / {WeaponPages}    Select a weapon to preview its next pattern",17,Theme.Haze,true);
    }

    int camoPage,camoGun;
    static readonly string[] Collections={"Kills","Headshots","Best run","Dedication"};
    void CamoPanel(float x,float y,float width,SaveData d)
    {
        var progress=d.progress[camoGun];
        int total=0,preview=progress.paint;
        foreach(var camo in SaveData.Camos) if(camo.Unlocked(progress)) total++;
        float panel=width*.42f,grid=x+panel+16,space=width-panel-16;
        overlay.Board(x,y,panel,511,Theme.Coal);
        Fitted(x+16,y+5,panel-32,40,NightWatch.Catalogue[camoGun].Name,24,Theme.Chalk);
        bool inClass=page==Page.Classes;
        float tab=(panel+6)/3;
        Choice(Item.CamoMode,x,y-86,tab-6,56,"Zombies",camoPage<4,index:0);
        Choice(Item.CamoMode,x+tab,y-86,tab-6,56,"Versus",camoPage==4,index:4);
        Choice(Item.CamoMode,x+2*tab,y-86,tab-6,56,"Mastery",camoPage==5,index:5);
        if(camoPage==5) Fitted(grid+10,y-86,space-20,56,"Weapon XP     +10 Zombie     +5 Headshot     +50 Versus kill",18,Gold);
        else if(camoPage==4) Caption(grid+14,y-86,space-28,56,"Multiplayer   /   Player kills",22,Gold);
        else for(int i=0;i<4;i++)
            Choice(Item.CamoPage,grid+i*(space+8)/4,y-86,(space+8)/4-8,56,Collections[i],camoPage==i,index:i);

        if((progress.unseen&0xffffff0L)!=0) UnlockDot(x+tab-16,y-76);
        if(progress.NewPage(4)) UnlockDot(x+2*tab-16,y-76);
        if(progress.NewPage(5)) UnlockDot(x+3*tab-16,y-76);
        if(camoPage<4) for(int i=0;i<4;i++)
            if(progress.NewPage(i)) UnlockDot(grid+(i+1)*(space+8)/4-19,y-76);
        float cell=(space-12)/2;
        for(int i=0;i<6;i++)
        {
            int id=camoPage*6+i;
            var camo=SaveData.Camos[id];
            long count=System.Math.Min(camo.Target,camo.Count(progress));
            bool ready=count>=camo.Target,equipped=progress.paint==id+4;
            float left=grid+i%2*(cell+12),top=y+i/2*174;
            bool hover=Hot(Item.Paint,left,top,cell,162,id+4);
            if(hover){preview=id+4;d.Seen(camoGun,preview);}

            var accent=equipped?Gold:ready?Theme.Good:Theme.Red;
            if(hover || equipped) Fill(left-3,top-3,cell+6,168,hover?Theme.Chalk:Gold);
            overlay.Board(left,top,cell,162,hover?Theme.Slate:Theme.Coal);
            overlay.Photo(camo.Pattern,left+3,top+3,cell-6,85);
            if(!hover && progress.New(id+4)) UnlockDot(left+cell-18,top+18);
            if(equipped)
            {
                Fill(left+9,top+9,28,26,Theme.Coal);
                CheckMark(left+15,top+15,Gold);
            }
            Fitted(left+12,top+87,cell-103,38,camo.Name,21,Theme.Chalk);
            overlay.Right(left+cell-12,top+88,36,equipped?"Equipped":ready?"Equip":"Locked",16,ready?accent:Theme.Haze);
            Fitted(left+12,top+122,cell-24,32,camoPage==5?$"Level {camo.Target}   /   "+(ready?"Earned":$"{SaveData.WeaponProgress.Threshold(camo.Target)-progress.XP:N0} XP left"):$"{count:N0} / {camo.Target:N0}   {camo.Goal}",17,Theme.Haze);
            Fill(left,top+158,cell,4,Theme.Line);
            float progress01=camoPage==5?Mathf.Clamp01((float)progress.XP/SaveData.WeaponProgress.Threshold(camo.Target)):(float)count/camo.Target;
            Fill(left,top+158,cell*progress01,4,accent);
        }

        float half=(panel-24)/2;
        for(int tier=0;tier<SaveData.KillTargets.Length;tier++)
        {
            int id=SaveData.TierFinish(tier);
            bool diamond=id==SaveData.Diamond;
            float part=diamond?panel-20:half;
            float left=x+10+tier%2*(half+4),top=y+341+tier/2*36;
            bool earned=d.CanEquip(camoGun,id),selected=progress.paint==id;
            var tint=Cell(Item.Paint,left,top,part,32,id,selected,out bool hover,false);
            if(hover){preview=id;d.Seen(camoGun,id);}
            else if(progress.New(id)) UnlockDot(left+part-12,top+9);
            if(selected) CheckMark(left+part-25,top+9,hover?Theme.Coal:Theme.Chalk);
            float inset=diamond?44:9;
            if(diamond) Swatch(id,left+5,top+4,32,24);
            string label=SaveData.Finishes[tier];
            if(!earned) label+=$" / {SaveData.KillTargets[tier]:N0} kills";
            Fitted(left+inset,top,part-inset-(selected?31:9),32,label,16,hover || earned?tint:Theme.Haze);
        }
        var mod=inClass?(classCamo==1?classes[kit].MainMod:classes[kit].SideMod):NightWatch.Mod.None;
        stage.Hurry=menuPreview;
        Portrait(stage.Gun(camoGun,mod,(panel-20)/175,preview),x+10,y+48,panel-20,175);
        string name=SaveData.FinishLabel(preview);
        Fitted(x+16,y+225,panel-32,34,"Equipped   /   "+d.FinishName(camoGun),20,Gold);
        Fitted(x+16,y+260,panel-32,32,preview==progress.paint?$"{total} / {SaveData.Camos.Length} patterns unlocked":"Trying   /   "+name,18,Theme.Chalk);
        int level=progress.Level;
        bool maxed=level==SaveData.WeaponProgress.MaxLevel;
        int from=SaveData.WeaponProgress.Threshold(level),next=SaveData.WeaponProgress.Threshold(level+1);
        Fill(x+16,y+299,panel-32,4,Theme.Line);
        Fill(x+16,y+299,(panel-32)*(maxed?1:(float)(progress.XP-from)/(next-from)),4,Gold);
        Fitted(x+16,y+307,panel-32,32,$"LEVEL {level}   /   "+(maxed?"Mastered":$"{next-progress.XP:N0} XP to level {level+1}"),17,Gold);
        if(inClass) Choice(Item.ClassCamo,x+10,y+451,panel-20,46,classCamo==1?"View secondary":"View primary",index:3-classCamo);
        else Choice(Item.Career,x+10,y+451,panel-20,46,page==Page.Report?"Return to report":"Change gun",index:2);
    }

    void CareerPanel(float x,float y,float width)
    {
        var d=OplooSave.Current;
        if(careerTab==4){CamoPanel(x,y,width,d);return;}
        d.Rotate(System.DateTime.UtcNow);
        CareerHeader(x,y,width,d);
        if(careerTab==2){Arsenal(x,y,width,d);return;}
        if(careerTab==5)
        {
            overlay.Board(x,y+126,width,164,Theme.Coal);
            Caption(x+24,y+142,width-48,40,"Manage profile",26,Theme.Chalk);
            Caption(x+24,y+188,width-48,36,"Reset all levels, XP, records, stats, challenges and weapon finishes on this PC.",18,Theme.Haze);
            Choice(Item.ResetRecords,x+24,y+231,220,44,"Reset career",danger:true);
            return;
        }
        CareerGoals(x,y,width,d);
    }

    void CareerHeader(float x,float y,float width,SaveData d)
    {
        overlay.Board(x,y,width,103,Theme.Coal);
        var accent=SaveData.Colours[Mathf.Min(3,(int)(d.Rank/5))];
        Fill(x+16,y+12,7,78,accent);
        overlay.Village(x+36,y+25,48,false);
        float start=x+NightOverlay.VillageWidth(48)+56;
        Caption(start,y+8,width*.48f,48,$"Level {d.Rank}   /   {d.Title}",29,accent);
        Caption(start,y+53,width*.5f,33,$"{d.XP:N0} XP    /    {1000-d.XP%1000} to next level",19,Theme.Haze);
        float right=x+width-24;
        overlay.Right(right,y+18,36,$"{d.Kills:N0} kills   /   {d.coopRevives:N0} revives",21,Gold);
        Fill(right-width*.28f,y+65,width*.28f,9,Theme.Line);
        Fill(right-width*.28f,y+65,width*.28f*(d.XP%1000)/1000f,9,accent);
    }

    void CareerGoals(float x,float y,float width,SaveData d)
    {
        float cell=(width-12)/2;
        void Goal(int n,string label,string detail,long value,long goal)
        {
            float left=x+n%2*(cell+12),top=y+113+n/2*75;
            bool met=value>=goal;
            overlay.Board(left,top,cell,69,Theme.Coal);
            Caption(left+16,top+3,cell-140,31,label,20,met?Gold:Theme.Chalk);
            overlay.Right(left+cell-15,top+3,31,met?"Earned":$"{value}/{goal}",17,met?Theme.Good:Theme.Haze);
            Caption(left+16,top+32,cell-28,28,detail,16,Theme.Haze);
            Fill(left,top+66,cell*Mathf.Clamp01((float)value/goal),3,met?Gold:Theme.Red);
        }
        Goal(0,"Daily   +250 XP","50 kills today (UTC)",d.daily,50);
        Goal(1,"Weekly   +750 XP","100 headshots since Monday (UTC)",d.weekly,100);
        Goal(2,"The Mayor of Oploo","Survive 30 rounds solo",Mathf.Max(0,d.highestRound-1),30);
        Goal(3,"Pigeon Problem","Take down 250 mussen",d.birds,250);
        Goal(4,"Village Doctor","Revive 25 teammates",d.coopRevives,25);
        Goal(5,"One Man Army","Finish round 20 solo",Mathf.Max(0,d.highestRound-1),20);
        Goal(6,"Tontje's Nightmare","Beat Tontje without taking damage",d.perfectGiant,1);
        Goal(7,"Sunday Service","Stay inside church for 5 full solo rounds",d.churchBest,5);
        Goal(8,"Public Transport","50 bus kills",d.busKills,50);
        Goal(9,"Old School","Reach solo round 15 with the starter pistol",d.pistolBest,15);
    }

    void PersonalRecords(float x,float y,float width,float cell,SaveData d)
    {
        float right=x+cell+16,span=width-cell-16;
        overlay.Board(x,y,cell,154,Theme.Coal);
        overlay.Board(right,y,span,154,Theme.Coal);
        Caption(x+18,y+4,cell-36,34,"Best round",19,Gold);
        Caption(right+18,y+4,span*.33f,34,"Most kills by map",18,Gold);
        float column=span*.64f/3;
        for(int mode=1;mode<=3;mode++)
        {
            float end=x+width-18-(3-mode)*column;
            string label=NightWatch.ContestNames[mode];
            int size=17;
            while(size>12 && overlay.Measure(label,size)>column-6) size--;
            overlay.Right(end,y+4,34,label,size,Gold);
        }
        for(int row=0;row<4;row++)
        {
            float top=y+39+27*row;
            string mode=(row<2?"Solo":"Co-op")+(row%2==0?"   Normal":"   Easier");
            Caption(x+18,top,cell-80,27,mode,17,Theme.Haze);
            overlay.Right(x+cell-18,top,27,d.records[row].ToString("N0"),17,Theme.Chalk);
            string arena=NightWatch.ArenaOf((NightWatch.Battleground)(row+1)).Name;
            Fitted(right+18,top,span*.36f-16,27,arena,17,Theme.Haze);
            for(int i=1;i<=3;i++)
                overlay.Right(x+width-18-(3-i)*column,top,27,d.records[i*4+row].ToString("N0"),17,Theme.Chalk);
        }
    }
}
