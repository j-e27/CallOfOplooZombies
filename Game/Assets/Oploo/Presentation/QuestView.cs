using UnityEngine;

// What the side quests look like in the village: garden gnomes, the air-raid siren with its loose
// parts, and the pages of the verger's diary. The simulation says where the gnomes and parts are.
public sealed partial class WatchView
{
    Transform questRoot,sirenRotor,sirenWire;
    readonly Transform[] gnomes=new Transform[NightWatch.GnomeCount],gnomePieces=new Transform[NightWatch.GnomeCount];
    readonly Transform[] sirenParts=new Transform[NightWatch.PartCount];
    readonly Transform[] diary=new Transform[Diary.Count];
    Renderer sirenLamp;
    Material sirenLit;
    AudioSource sirenVoice;
    float sirenSpeed;
    int brokenSeen=-1,takenSeen;
    // One bit for every page that lies in the village for this player.
    internal int DiaryShown;
    static NightWatch.Hideout[] pageSpots;
    // The same ten places in every match, against the nearest wall.
    internal static NightWatch.Hideout[] PageSpots
    {
        get
        {
            if(pageSpots!=null) return pageSpots;
            pageSpots=new NightWatch.Hideout[Diary.Count];
            for(int i=0;i<pageSpots.Length;i++)
            {
                var spot=NightWatch.PageSpots[i];
                if(!NightWatch.Hide(spot,NightWatch.PageClear,out pageSpots[i])) pageSpots[i]=new NightWatch.Hideout{at=new Vector3(spot.x,.08f,spot.y)};
            }
            return pageSpots;
        }
    }

    sealed partial class Scene
    {
        // Fired clay with the paint worn off. About forty centimetres to the tip of the hat.
        public Scene Gnome(Material hat,Material coat)
        {
            Set(Vector3.zero,0);
            Rod(Leftover.stone,Vector3.zero,up*.022f,.105f,.100f,12);
            foreach(int s in new[]{-1,1})
            {
                Box(Leftover.dark,s*.042f,.045f,.018f,.055f,.05f,.10f);
                Rod(coat,new(s*.083f,.185f,0),new(s*.098f,.115f,.055f),.030f,.026f,8);
                Ball(Leftover.muzzle,s*.098f,.110f,.062f,.024f);
            }
            Rod(coat,up*.055f,up*.14f,.088f,.092f,12);
            Rod(coat,up*.14f,up*.215f,.092f,.058f,12);
            Rod(Leftover.dark,up*.118f,up*.136f,.0945f,.0945f,12);
            Ball(Leftover.muzzle,0,.250f,0,.062f);
            Ball(Leftover.muzzle,0,.246f,.063f,.017f);
            // The beard falls over the chest.
            Rod(Leftover.sheet,new(0,.150f,.088f),new(0,.232f,.040f),.014f,.054f,9);
            Rod(hat,up*.272f,up*.288f,.074f,.070f,12);
            Rod(hat,up*.288f,new(.004f,.365f,-.006f),.066f,.036f,12);
            Rod(hat,new(.004f,.365f,-.006f),new(.016f,.432f,-.020f),.036f,.004f,10);
            // A lantern with a stump of candle, still burning.
            Rod(Leftover.wire,new(.098f,.118f,.075f),new(.098f,.094f,.080f),.003f,.003f,5);
            Box(Leftover.dark,.098f,.090f,.080f,.040f,.006f,.040f);
            Box(Leftover.flame,.098f,.066f,.080f,.018f,.034f,.018f);
            Box(Leftover.dark,.098f,.038f,.080f,.040f,.008f,.040f);
            return this;
        }
        public Scene GnomeRubble(Material hat,Material coat)
        {
            Set(Vector3.zero,0);
            Rod(Leftover.stone,Vector3.zero,up*.022f,.105f,.100f,12);
            for(int i=0;i<11;i++)
            {
                float a=Range(0,Mathf.PI*2),far=Range(.05f,.34f),big=Range(.025f,.07f);
                Set(new(Mathf.Cos(a)*far,0,Mathf.Sin(a)*far),Range(0,360));
                Box(i%3==0?hat:i%3==1?coat:Leftover.sheet,0,big*.28f,0,big,.012f,big*Range(.6f,1),Quaternion.Euler(Range(-28,28),0,Range(-28,28)));
            }
            Set(new(.19f,.033f,.10f),62);
            Rod(hat,Vector3.zero,new(.13f,-.012f,0),.036f,.004f,10);
            return this;
        }
        // One horn of the siren, as it lies on the ground or hangs on the mast.
        void SirenHorn(Vector3 from,Vector3 way)
        {
            Rod(Leftover.wire,from,from+way*.10f,.055f,.075f,14);
            Rod(Leftover.wire,from+way*.10f,from+way*.34f,.075f,.19f,16);
            Rod(Leftover.dark,from+way*.33f,from+way*.336f,.165f,.165f,16);
        }
        public Scene SirenPart(int part)
        {
            Set(Vector3.zero,0);
            if(part==0)
            {
                Set(up*.17f,Quaternion.Euler(0,24,-13));
                SirenHorn(new(-.16f,0,0),Vector3.right);
            }
            else if(part==1)
            {
                Box(Leftover.card,0,.055f,0,.26f,.11f,.18f,Quaternion.Euler(0,14,0));
                Rod(Leftover.sheet,new(-.085f,.135f,0),new(.085f,.135f,.02f),.032f,.032f,12);
                foreach(int s in new[]{-1,1}) Rod(Leftover.tins[1],new(s*.095f,.135f,.01f+s*.01f),new(s*.070f,.135f,.01f+s*.008f),.036f,.036f,12);
            }
            else
            {
                for(int ring=0;ring<4;ring++)
                    for(int i=0;i<14;i++)
                    {
                        Vector3 On(int k)
                        {
                            float a=k*Mathf.PI*2/14,r=.15f+ring%2*.022f;
                            return new(Mathf.Cos(a)*r,.02f+ring*.032f,Mathf.Sin(a)*r);
                        }
                        Rod(Leftover.dark,On(i),On(i+1),.017f,.017f,6);
                    }
                Rod(Leftover.tins[1],new(.15f,.13f,0),new(.25f,.06f,.07f),.012f,.012f,6);
            }
            // Somebody left a light with it.
            return Candles(part==2?-.27f:-.30f,0,.10f,.03f,1);
        }
        public Scene SirenMast()
        {
            Set(Vector3.zero,0);
            Rod(Leftover.stone,-up*.1f,up*.10f,.24f,.22f,10);
            Rod(Leftover.wood,-up*.1f,up*4.7f,.095f,.075f,10);
            foreach(float h in new[]{.86f,1.66f}) Rod(Leftover.wire,up*h,up*(h+.045f),.098f,.098f,10);
            Box(Leftover.tins[3],0,1.26f,.155f,.34f,.56f,.16f);
            Box(Leftover.dark,0,1.26f,.238f,.28f,.50f,.008f);
            Box(Leftover.tins[3],0,1.26f,.243f,.262f,.482f,.008f);
            Rod(Leftover.dark,new(.10f,1.25f,.245f),new(.10f,1.25f,.285f),.014f,.014f,8);
            Box(Leftover.dark,.10f,1.285f,.285f,.018f,.10f,.016f);
            // The empty bracket on top.
            Rod(Leftover.wire,up*4.7f,up*4.78f,.14f,.14f,12);
            Rod(Leftover.wire,up*4.78f,up*4.98f,.07f,.07f,10);
            Box(Leftover.paper,0,2.02f,.105f,.62f,.26f,.012f,Quaternion.Euler(0,0,-2));
            Text("LUCHTALARM",0,2.055f,.114f,.0135f,new Color(.45f,.08f,.06f),Quaternion.Euler(0,180,2));
            Text("hoorn - zekering - kabel",0,1.965f,.114f,.0068f,new Color(.12f,.11f,.10f),Quaternion.Euler(0,180,2));
            return this;
        }
        public Scene SirenHead()
        {
            Set(Vector3.zero,0);
            Rod(Leftover.wire,-up*.14f,up*.16f,.10f,.10f,14);
            Rod(Leftover.dark,up*.16f,up*.20f,.12f,.03f,14);
            SirenHorn(new(.07f,0,0),Vector3.right);
            SirenHorn(new(-.07f,0,0),Vector3.left);
            return this;
        }
        public Scene SirenCable()
        {
            Set(Vector3.zero,0);
            Rod(Leftover.dark,new(.10f,1.54f,.12f),new(.085f,4.72f,.03f),.013f,.013f,6);
            return this;
        }
        public Scene DiaryPage(int day)
        {
            Set(new(0,.012f,0),-8);
            // A few sheets torn out of a lined book, held down by a candle.
            for(int i=0;i<3;i++) Box(Leftover.paper,i*.008f,i*.004f,-i*.006f,.21f,.003f,.30f,Quaternion.Euler(0,i*7-6,0));
            for(int i=0;i<9;i++) Box(Leftover.cardDark,-.004f+(i%3)*.004f,.0125f,.095f-i*.024f,.15f-(i%4)*.014f,.0015f,.004f,Quaternion.Euler(0,8,0));
            Set(Vector3.zero,0);
            Candles(.135f,.0f,.11f,.006f,1);
            return this;
        }
    }

    void BuildQuests()
    {
        questRoot=Group(root,"Side quests",Vector3.zero);
        var hats=new[]{Finish(new(.50f,.10f,.07f),"Render"),Finish(new(.13f,.23f,.40f),"Render"),Finish(new(.16f,.30f,.15f),"Render")};
        var coats=new[]{Finish(new(.15f,.24f,.38f),"Render"),Finish(new(.24f,.33f,.16f),"Render"),Finish(new(.46f,.33f,.13f),"Render")};
        for(int i=0;i<gnomes.Length;i++)
        {
            gnomes[i]=Group(questRoot,"Garden gnome",Vector3.zero);
            new Scene(gnomes[i],"Gnome",Vector3.zero,0,300+i).Gnome(hats[i%3],coats[(i+i/3)%3]).Finish(.012f);
            gnomePieces[i]=Group(questRoot,"Broken gnome",Vector3.zero);
            new Scene(gnomePieces[i],"Pieces",Vector3.zero,0,320+i).GnomeRubble(hats[i%3],coats[(i+i/3)%3]).Finish();
        }
        for(int i=0;i<sirenParts.Length;i++)
        {
            sirenParts[i]=Group(questRoot,"Siren part",Vector3.zero);
            new Scene(sirenParts[i],NightWatch.PartNames[i],Vector3.zero,0,340+i).SirenPart(i).Finish(.012f);
        }
        // The box faces the road.
        var mast=Group(questRoot,"Air-raid siren",NightWatch.Siren);
        mast.localRotation=Quaternion.Euler(0,-90,0);
        new Scene(mast,"Mast",Vector3.zero,0,350).SirenMast().Finish(.02f);
        sirenWire=Group(mast,"Cable",Vector3.zero);
        new Scene(sirenWire,"Cable",Vector3.zero,0,351).SirenCable().Finish(.02f);
        sirenRotor=Group(mast,"Siren head",Vector3.up*5.1f);
        new Scene(sirenRotor,"Horns",Vector3.zero,0,352).SirenHead().Finish(.02f);
        sirenLit=Finish(new(1,.12f,.05f),"Graphite",0);
        sirenLamp=Shape(mast,"Signal lamp",new(-.08f,1.44f,.265f),Vector3.one*.05f,sirenLit,PrimitiveType.Sphere).GetComponent<Renderer>();
        // Only players walk into it. The horde keeps its route.
        var block=Group(mast,"Siren block",new(0,1.2f,.04f));
        block.gameObject.layer=3;
        block.gameObject.AddComponent<BoxCollider>().size=new(.34f,2.4f,.34f);
        for(int i=0;i<diary.Length;i++)
        {
            diary[i]=Group(questRoot,"Diary page",Vector3.zero);
            new Scene(diary[i],"Page",Vector3.zero,0,360+i).DiaryPage(i).Finish(.012f);
            Lay(diary[i],PageSpots[i]);
        }
        if(bank!=null) sirenVoice=Loop(mast,"siren_close",95);
        if(sirenVoice) sirenVoice.transform.localPosition=Vector3.up*5;
    }
    // For the test: a gnome, siren part or page of the diary in a place of your choice.
    internal Transform QuestThing(int kind,int i,NightWatch.Hideout at)
    {
        var thing=kind==0?gnomes[i]:kind==1?sirenParts[i]:diary[i];
        Show(thing,true);
        Lay(thing,at);
        return thing;
    }
    static void Lay(Transform t,NightWatch.Hideout h)=>t.SetPositionAndRotation(h.at,Quaternion.Euler(0,h.yaw,0));

    void DrawQuests(NightWatch state)
    {
        var q=state.quests;
        bool shown=q.placed && !state.Versus;
        if(!questRoot)
        {
            if(!shown && DiaryShown==0) return;
            BuildQuests();
        }
        for(int i=0;i<diary.Length;i++) Show(diary[i],(DiaryShown>>i&1)!=0);
        Show(sirenRotor.parent,shown);
        for(int i=0;i<gnomes.Length;i++)
        {
            bool gone=(q.broken>>i&1)!=0;
            Show(gnomes[i],shown && !gone);
            Show(gnomePieces[i],shown && gone);
            if(!shown) continue;
            Lay(gone?gnomePieces[i]:gnomes[i],q.gnomes[i]);
        }
        for(int i=0;i<sirenParts.Length;i++)
        {
            bool here=shown && (q.taken>>i&1)==0;
            Show(sirenParts[i],here);
            if(here) Lay(sirenParts[i],q.parts[i]);
        }
        if(!shown)
        {
            brokenSeen=-1;sirenSpeed=0;
            if(sirenVoice && sirenVoice.isPlaying) sirenVoice.Stop();
            return;
        }
        if(brokenSeen>=0 && bank!=null)
        {
            for(int i=0;i<gnomes.Length;i++)
                if(((q.broken&~brokenSeen)>>i&1)!=0) Carry(bank.Pick("gnome_break"),q.gnomes[i].at+Vector3.up*.2f,.9f,1,34);
            if((q.taken&~takenSeen)!=0) Flat("board_fit",.4f);
        }
        brokenSeen=q.broken;takenSeen=q.taken;
        Show(sirenRotor,q.fitted);
        Show(sirenWire,q.fitted);
        // It winds up in a few seconds and takes its time to run down.
        sirenSpeed=Mathf.MoveTowards(sirenSpeed,q.Wailing?1:0,Time.deltaTime/(q.Wailing?4:7));
        sirenRotor.localRotation=Quaternion.Euler(0,Time.time*26*(sirenSpeed>0?1:0),0);
        sirenLit.SetFloat("_Glow",q.Wailing && Mathf.Repeat(Time.time,1)<.55f?2.2f:0);
        if(!sirenVoice) return;
        sirenVoice.volume=.55f*Mathf.Pow(sirenSpeed,1.4f);
        sirenVoice.pitch=Mathf.Lerp(.24f,1,sirenSpeed);
        if(sirenSpeed>0 && !sirenVoice.isPlaying) sirenVoice.Play();
        else if(sirenSpeed<=0 && sirenVoice.isPlaying) sirenVoice.Stop();
    }
    static void Show(Transform t,bool on)
    {
        if(t.gameObject.activeSelf!=on) t.gameObject.SetActive(on);
    }
    internal void DiaryFound(Vector3 at)
    {
        if(bank!=null) Near("pickup_chime",at,.5f);
    }
}
