using UnityEngine;

public partial class VillageWalk
{
    int careerTab,weaponPage;
    const int RowsPerPage=6;
    static int WeaponPages=>(NightWatch.Catalogue.Length+RowsPerPage-1)/RowsPerPage;

    int camoPage,camoGun;
    static readonly string[] Collections={"Kills","Headshots","Best run","Dedication","Multiplayer"};
    void CamoPanel(float x,float y,float width,SaveData d)
    {
        var progress=d.progress[camoGun];
        int total=0,preview=progress.paint;
        foreach(var camo in SaveData.Camos) if(camo.Unlocked(progress)) total++;
        float panel=width*.36f,grid=x+panel+16,space=width-panel-16;
        overlay.Board(x,y,panel,511,Theme.Coal);
        Fitted(x+16,y+5,panel-32,40,NightWatch.Catalogue[camoGun].Name,24,Theme.Chalk);
        bool inClass=page==Page.Classes;
        float tabWidth=(width+10)/5;
        for(int i=0;i<5;i++)
        {
            float left=x+i*tabWidth;
            var ink=Cell(Item.CamoPage,left,y-79,tabWidth-8,57,i,camoPage==i,out bool over,false);
            Caption(left,y-78,tabWidth-8,22,i==4?"MULTIPLAYER":"ZOMBIES",14,over?ink:i==camoPage?Theme.Chalk:Gold,true);
            Caption(left,y-59,tabWidth-8,34,i==4?"Kills":Collections[i],21,ink,true);
        }

        float cell=(space-12)/2;
        for(int i=0;i<6;i++)
        {
            int id=camoPage*6+i;
            var camo=SaveData.Camos[id];
            long count=System.Math.Min(camo.Target,camo.Count(progress));
            bool ready=count>=camo.Target,equipped=progress.paint==id+4;
            float left=grid+i%2*(cell+12),top=y+i/2*174;
            bool hover=Hot(Item.Paint,left,top,cell,162,id+4);
            if(hover) preview=id+4;
            var accent=equipped?Gold:ready?Theme.Good:Theme.Red;
            if(hover || equipped) Fill(left-3,top-3,cell+6,168,hover?Theme.Chalk:Gold);
            overlay.Board(left,top,cell,162,hover?Theme.Slate:Theme.Coal);
            overlay.Photo(camo.Pattern,left+5,top+5,cell-10,81);
            Fitted(left+12,top+87,cell-103,38,camo.Name,21,Theme.Chalk);
            overlay.Right(left+cell-12,top+88,36,equipped?"Equipped":ready?"Equip":"Locked",16,ready?accent:Theme.Haze);
            Fitted(left+12,top+122,cell-24,32,$"{count:N0} / {camo.Target:N0}   {camo.Goal}",17,Theme.Haze);
            Fill(left,top+158,cell,4,Theme.Line);
            Fill(left,top+158,cell*count/camo.Target,4,accent);
        }

        float part=(panel-24)/2;
        for(int i=0;i<4;i++)
        {
            float left=x+10+i%2*(part+4),top=y+341+i/2*48;
            bool earned=d.CanEquip(camoGun,i);
            var tint=Cell(Item.Paint,left,top,part,43,i,progress.paint==i,out bool hover,false);
            if(hover) preview=i;
            string label=SaveData.Finishes[i]+(earned?"":i==1?" / 100":i==2?" / 500":" / 1,000");
            Caption(left,top,part,43,label,17,hover || earned?tint:Theme.Haze,true);
        }
        var mod=inClass?(classCamo==1?classes[kit].MainMod:classes[kit].SideMod):NightWatch.Mod.None;
        stage.Hurry=menuPreview;
        Portrait(stage.Gun(camoGun,mod,(panel-20)/175,preview),x+10,y+48,panel-20,175);
        string name=preview<4?SaveData.Finishes[preview]:SaveData.Camos[preview-4].Name;
        Fitted(x+16,y+225,panel-32,37,(preview==progress.paint?"Equipped":"Preview")+"   /   "+name,20,Gold);
        Caption(x+16,y+265,panel-32,30,$"{total} / {SaveData.Camos.Length} patterns unlocked",18,Theme.Chalk);
        Fill(x+16,y+299,panel-32,4,Theme.Line);
        Fill(x+16,y+299,(panel-32)*total/SaveData.Camos.Length,4,Gold);
        Caption(x+16,y+307,panel-32,32,$"Mastery   /   {d.WeaponKills(camoGun):N0} kills",17,Theme.Haze);
        if(inClass) Choice(Item.ClassCamo,x+10,y+451,panel-20,46,classCamo==1?"View secondary":"View primary",index:3-classCamo);
        else Choice(Item.Career,x+10,y+451,panel-20,46,"Change gun",index:2);
    }

    void CareerPanel(float x,float y,float width)
    {
        var d=OplooSave.Current;
        if(careerTab==4){CamoPanel(x,y,width,d);return;}
        d.Rotate(System.DateTime.UtcNow);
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
        if(careerTab==2)
        {
            for(int i=0;i<RowsPerPage;i++)
            {
                int n=weaponPage*RowsPerPage+i;
                if(n>=NightWatch.Catalogue.Length) break;
                var gun=NightWatch.Catalogue[n];
                long k=d.WeaponKills(n);
                int finish=d.FinishFor(n);
                float top=y+114+i*45;
                bool over=!gun.Wonder && Hot(Item.CamoGun,x,top,width,42,n);
                overlay.Board(x,top,width,42,over?Theme.Red:Theme.Coal);
                if(n==camoGun) Fill(x,top,5,42,Gold);
                Caption(x+18,top,width*.42f,42,gun.Name,19,Theme.Chalk);
                Caption(x+width*.43f,top,160,42,$"Level {1+k/25}",19,Theme.Haze);
                Caption(x+width*.60f,top,150,42,$"{k:N0} kills",19,Gold);
                overlay.Right(right,top,42,gun.Wonder?"Special":d.FinishName(n)+"   \u00bb",19,finish<4?SaveData.Colours[finish]:Gold);
            }
            Choice(Item.WeaponPage,x,y+390,92,42,"Prev",index:-1);
            Choice(Item.WeaponPage,right-68,y+390,92,42,"Next",index:1);
            Caption(x+95,y+390,width-190,42,$"{weaponPage+1} / {WeaponPages}    Select a weapon to view its camos",19,Theme.Chalk,true);
            Caption(x,y+445,width,40,"Each gun earns its own patterns. Custom matches give no progress.",18,Theme.Haze,true);
            return;
        }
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
        if(careerTab==1)
        {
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
            return;
        }
        for(int i=0;i<4;i++)
        {
            float left=x+i%2*(cell+12),top=y+115+i/2*185;
            overlay.Board(left,top,cell,175,Theme.Coal);
            Caption(left+18,top+8,cell-36,35,i==0?"Zombies   /   best round":NightWatch.ContestNames[i]+"   /   most kills",22,Gold);
            for(int j=0;j<4;j++)
            {
                string name=i==0?(j<2?"Solo":"Co-op")+(j%2==0?"   Normal":"   Easier"):NightWatch.ArenaOf((NightWatch.Battleground)(j+1)).Name;
                Caption(left+18,top+44+j*30,cell-70,28,name,18,Theme.Chalk);
                overlay.Right(left+cell-16,top+44+j*30,28,d.records[i*4+j].ToString("N0"),18,Gold);
            }
        }
    }
}
