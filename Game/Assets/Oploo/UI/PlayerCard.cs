using UnityEngine;

// The player card in the profile: what you show other people, and prestige.
public partial class VillageWalk
{
    int rewardKind;
    static string LevelLine(long level,int prestige)=>
        (prestige>0?$"PRESTIGE {SaveData.Roman[prestige]}   /   ":"")+$"LEVEL {level}   /   {SaveData.RankName(level)}";
    void CardPage(float x,float y,float width)
    {
        var d=OplooSave.Current;
        float left=width*.40f,right=x+left+16,span=width-left-16;
        // The card as the others see it, with what the mouse is on.
        int shownKind=-1,shown=0;
        const int Columns=3;
        var all=SaveData.Rewards[rewardKind];
        float tab=(span+6)/SaveData.RewardNames.Length;
        for(int i=0;i<SaveData.RewardNames.Length;i++)
            Choice(Item.RewardKind,right+i*tab,y,tab-6,46,SaveData.RewardNames[i],i==rewardKind,index:i);
        float cell=(span-8*(Columns-1))/Columns;
        const float High=86;
        for(int i=0;i<all.Length;i++)
        {
            var reward=all[i];
            float cx=right+i%Columns*(cell+8),cy=y+56+i/Columns*(High+6);
            bool earned=reward.Earned(d),worn=d.Worn(rewardKind)==i;
            bool over=Hot(Item.RewardPick,cx,cy,cell,High,i);
            if(over){shownKind=rewardKind;shown=i;}
            if(over || worn) Fill(cx-2,cy-2,cell+4,High+4,over?Theme.Chalk:Gold);
            overlay.Board(cx,cy,cell,High,over?Theme.Slate:Theme.Coal);
            float inset=12;
            if(rewardKind!=1)
            {
                overlay.Board(cx+10,cy+12,40,40,Theme.Night);
                if(rewardKind==0) overlay.Emblem(i,cx+30,cy+32,32,earned?Theme.Bone:Theme.Fade(Theme.Haze,.45f));
                else if(rewardKind==2){Fill(cx+12,cy+14,18,36,reward.A);Fill(cx+30,cy+14,18,36,reward.B);}
                else Fill(cx+12,cy+14,36,36,GloveInk(i));
                inset=60;
            }
            Fitted(cx+inset,cy+7,cell-inset-(worn?34:10),28,reward.Name,19,earned?Theme.Chalk:Theme.Haze);
            if(worn) CheckMark(cx+cell-26,cy+14,Gold);
            overlay.Paragraph(cx+inset,cy+35,cell-inset-8,44,worn?"In use":earned?"Unlocked":reward.Goal,15,worn?Gold:earned?Theme.Good:Theme.Haze);
            if(earned) continue;
            Fill(cx,cy+High-4,cell,4,Theme.Line);
            Fill(cx,cy+High-4,cell*reward.Share(d),4,Theme.Red);
        }

        int Shown(int kind)=>shownKind==kind?shown:d.Worn(kind);
        var card=new SaveData.Card(Shown(0)|Shown(1)<<6|Shown(2)<<12|d.prestige<<18);
        overlay.Card(x,y,left,132,card,party.nickname,LevelLine(d.Rank,0));
        overlay.Board(x,y+142,left,54,Theme.Coal);
        Fill(x+16,y+152,34,34,GloveInk(Shown(3)));
        Fitted(x+64,y+142,left-80,54,"Gloves   /   "+SaveData.Gloves[Shown(3)].Name,19,Theme.Chalk);

        overlay.Board(x,y+206,left,308,Theme.Coal);
        string now=d.prestige>0?"Prestige "+SaveData.Roman[d.prestige]:"Prestige";
        Caption(x+20,y+214,left-40,46,now,28,Gold);
        float pip=(left-40-9*6)/10;
        for(int i=0;i<SaveData.MaxPrestige;i++) Fill(x+20+i*(pip+6),y+264,pip,8,i<d.prestige?Gold:Theme.Line);
        bool ready=d.CanPrestige,done=d.prestige>=SaveData.MaxPrestige;
        overlay.Paragraph(x+20,y+286,left-40,132,done?"You have reached the highest prestige. Your level keeps going up.":
            $"At level {SaveData.PrestigeLevel} you can start again at level 1 with a prestige badge on your card. XP above level {SaveData.PrestigeLevel} comes along. You keep your stats, records, camos, weapon levels and everything on this page.",18,Theme.Haze);
        if(ready) Choice(Item.Prestige,x+20,y+440,left-40,56,"Enter prestige "+SaveData.Roman[d.prestige+1],true);
        else if(!done)
        {
            Fitted(x+20,y+428,left-40,32,$"Level {d.Rank} of {SaveData.PrestigeLevel}",19,Theme.Chalk);
            Fill(x+20,y+468,left-40,10,Theme.Line);
            Fill(x+20,y+468,(left-40)*Mathf.Clamp01((d.Rank-1+(d.XP%1000)/1000f)/(SaveData.PrestigeLevel-1)),10,Gold);
        }
    }
    static Color GloveInk(int glove)=>SaveData.Gloves[glove].A;
    void RewardAction(Item item,int index)
    {
        var d=OplooSave.Current;
        if(item==Item.RewardKind){rewardKind=index;Restore(Item.RewardKind,index);return;}
        if(!d.Wear(rewardKind,index)) return;
        OplooSave.Save();
        if(rewardKind==3) GloveRig.Dress();
    }
    void EnterPrestige()
    {
        var d=OplooSave.Current;
        if(!d.Prestige()) return;
        OplooSave.Save();
        // A report from before this would talk about the old level.
        if(currentReport?.Complete==true) currentReport=null;
        lastReport=null;
        careerTab=8;
        recordNotice="";
    }
}
