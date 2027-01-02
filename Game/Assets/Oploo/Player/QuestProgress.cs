using UnityEngine;

// The player's side of the side quests: what they see happen, the pages they pick up and the credit.
// Every client works this out from the shared state, so nobody depends on a message arriving.
public partial class VillageWalk
{
    int seenBroken=-1,seenTaken;
    bool seenFitted,seenSounded,striding;
    Vector3 strideFrom;

    void Note(string text)
    {
        if(supplyNotes.Count>=3) supplyNotes.Dequeue();
        supplyNotes.Enqueue(text);
    }
    void TrackProgress(float dt)
    {
        var at=transform.position;
        // Your own steps: no bus, no crawling, and no jump to a new starting place.
        float step=new Vector2(at.x-strideFrom.x,at.z-strideFrom.z).magnitude;
        bool onFoot=!watch.Finished && !watch.Out && !watch.Down && !watch.bus.Now.Holds(at);
        if(striding && onFoot && step<.25f+12*dt) watch.stats.metres+=step;
        striding=onFoot;strideFrom=at;

        var save=OplooSave.Current;
        bool pages=mode==Mode.Survive && !watch.Versus && !CustomMatch;
        watchView.DiaryShown=pages?~save.pages&((1<<Diary.Count)-1):0;
        if(pages && !watch.Finished && !watch.Out && !watch.Down && watchView.DiaryShown!=0)
            for(int i=0;i<Diary.Count;i++)
            {
                if((watchView.DiaryShown>>i&1)==0) continue;
                var away=WatchView.PageSpots[i].at-at;
                if(away.x*away.x+away.z*away.z>1.2f || Mathf.Abs(away.y)>1.2f || !save.FindPage(i)) continue;
                OplooSave.Save();
                watchView.DiaryFound(WatchView.PageSpots[i].at);
                Note(save.Pages==Diary.Count?"The diary is complete. Read it under Profile, Challenges":
                    $"Page of a diary, {Diary.Pages[i].day.ToLowerInvariant()}. You have {save.Pages} of {Diary.Count}");
            }

        var q=watch.quests;
        if(watch.Versus || !q.placed){seenBroken=-1;return;}
        if(seenBroken>=0)
        {
            string Credit(int quest)
            {
                if(CustomMatch) return "";
                int xp=save.CreditQuest(quest);
                OplooSave.Save();
                return $"   +{xp:N0} XP";
            }
            if(q.broken!=seenBroken)
                Note(q.GnomesDone?"All seven garden gnomes are gone"+Credit(0):$"Garden gnome {q.Broken} of {NightWatch.GnomeCount}");
            if(q.taken!=seenTaken)
                for(int i=0;i<NightWatch.PartCount;i++)
                    if(((q.taken&~seenTaken)>>i&1)!=0) Note($"You have the {NightWatch.PartNames[i]}, {q.Taken} of {NightWatch.PartCount} parts");
            if(q.fitted && !seenFitted) Note("The siren calls them all. Stay close to it");
            if(q.sounded && !seenSounded) Note("The siren has done its work"+Credit(1));
        }
        seenBroken=q.broken;seenTaken=q.taken;seenFitted=q.fitted;seenSounded=q.sounded;
    }
    Prompt QuestPrompt(int action,string key)
    {
        if(action<NightWatch.SirenAction)
            return new Prompt{key=key,title="Take the "+NightWatch.PartNames[action-NightWatch.PartAction],detail="It belongs to the siren near the church"};
        string needs=watch.SirenNeeds();
        return needs!=null?new Prompt{title="Air-raid siren",detail=needs}:
            new Prompt{key=key,title="Start the air-raid siren",detail="Stay close for a minute while they come"};
    }
    void QuestHud(float w,float top)
    {
        var q=watch.quests;
        if(watch.Versus || !q.Wailing) return;
        bool near=watch.NearSiren(transform.position);
        const float Width=340;
        float x=(w-Width)*.5f;
        overlay.Board(x,top,Width,50,Theme.Panel);
        overlay.Emblem(12,x+27,top+22,32,near?Gold:Theme.Haze);
        string text=watch.State!=NightWatch.Phase.Wave?"It waits for the next round":near?"Hold the siren":"Go back to the siren";
        Fitted(x+54,top,Width-118,42,text,20,near?Theme.Chalk:Theme.Danger);
        overlay.Right(x+Width-16,top,42,Mathf.CeilToInt(NightWatch.WailTime-q.wail)+"s",22,Gold);
        Fill(x+14,top+41,Width-28,4,Theme.Track);
        Fill(x+14,top+41,(Width-28)*Mathf.Clamp01(q.wail/NightWatch.WailTime),4,Gold);
    }

    int diaryDay;
    void DiaryPage(float x,float y,float width)
    {
        var d=OplooSave.Current;
        float rail=width*.22f,left=x+rail+14,span=width-rail-14;
        overlay.Board(x,y,rail,514,Theme.Coal);
        Fitted(x+16,y+8,rail-32,36,$"Diary   /   {d.Pages} of {Diary.Count}",19,Gold);
        for(int i=0;i<Diary.Count;i++)
        {
            bool have=(d.pages>>i&1)!=0;
            float top=y+50+i*46;
            if(!have){Caption(x+24,top,rail-48,40,"Not found yet",17,Theme.Fade(Theme.Haze,.5f));continue;}
            var ink=Cell(Item.DiaryDay,x+10,top,rail-20,41,i,diaryDay==i,out _,false);
            Caption(x+24,top,rail-48,40,Diary.Pages[i].day,18,ink);
        }
        // The paper itself.
        bool found=(d.pages>>diaryDay&1)!=0;
        overlay.Board(left,y,span,300,new Color(.66f,.60f,.48f));
        Fill(left+44,y,2,300,new Color(.55f,.20f,.15f,.5f));
        for(int i=0;i<8;i++) Fill(left,y+62+i*31,span,1,new Color(.20f,.25f,.35f,.22f));
        var pen=new Color(.07f,.065f,.09f);
        Caption(left+62,y+14,span-90,44,found?Diary.Pages[diaryDay].day:"The verger's diary",28,pen);
        overlay.Paragraph(left+62,y+68,span-96,220,found?Diary.Pages[diaryDay].text:
            "Its pages lie around the village. Look for a small candle where nobody has a reason to light one.",22,pen);
        void Quest(int i,int emblem,string title,string hint,int times)
        {
            float cell=(span-12)/2,cx=left+i*(cell+12),top=y+312;
            overlay.Board(cx,top,cell,202,Theme.Coal);
            overlay.Emblem(emblem,cx+44,top+44,54,times>0?Gold:Theme.Haze);
            Fitted(cx+86,top+14,cell-100,34,title,22,Theme.Chalk);
            Fitted(cx+86,top+46,cell-100,28,times>0?$"Finished {times:N0} "+(times==1?"time":"times"):"Not finished yet",17,times>0?Gold:Theme.Haze);
            overlay.Paragraph(cx+18,top+92,cell-36,100,hint,18,Theme.Haze);
        }
        Quest(0,11,"The night watchmen","Seven garden gnomes keep watch, each with a lantern. They stand somewhere else every match. Put out the lights.",d.gnomeQuests);
        Quest(1,12,"The first Monday","The siren near the church is silent: the horn, the fuse and the cable are missing. Find them, and it will call every one of them.",d.sirenQuests);
    }
}
