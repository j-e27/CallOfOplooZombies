using UnityEngine;

public sealed partial class NightWatch
{
    internal float WeatherTime=>(float)clock;
}

public partial class VillageWalk
{
    int forecastSeed,lastThunder=-1;
    float rainLevel=1,fogBank,cloudLight,stormTime;
    void BeginForecast()
    {
        forecastSeed=0;
        if(party.playing && !string.IsNullOrEmpty(party.matchId))
            foreach(char c in party.matchId) forecastSeed=unchecked(forecastSeed*31+c);
        else if(!OplooSave.Scripted) forecastSeed=System.Environment.TickCount;
        lastThunder=-1;
        stormTime=fogBank=cloudLight=0;
    }

    // One forecast per wave, derived from the room id rather than consuming gameplay RNG.
    void UpdateWeather()
    {
        bool enabledHere=mode==Mode.Survive && !watch.Versus && !OplooSave.Scripted;
        int wave=enabledHere?watch.Round:0;
        uint mix=unchecked((uint)(forecastSeed+wave*374761393));
        mix=(mix^(mix>>13))*1274126177u;
        uint roll=(mix^(mix>>16))%12;
        bool night=enabledHere && watch.State==NightWatch.Phase.Wave;
        bool storm=night && roll>=10;
        float dt=paused?0:Time.deltaTime;
        if(party.playing) stormTime=party.host?watch.WeatherTime:Mathf.Max(0,(float)watch.ViewTime);
        else stormTime+=dt;
        float t=stormTime%31;
        bool outage=storm && t>=9 && t<16;
        if(storm && t>=10 && t<11 && lastThunder!=(int)(stormTime/31))
        {
            lastThunder=(int)(stormTime/31);
            watchView.Thunder();
        }
        // A single, gradual lift of the cloud light, followed by distant thunder.
        float glow=storm?Mathf.Clamp01(1-Mathf.Abs(t-9)*1.8f)*.38f:0;
        float rain=!enabledHere?1:storm?1.8f:roll<5?0:1;
        rainLevel=Mathf.MoveTowards(rainLevel,rain,dt*.5f);
        Shader.SetGlobalFloat("_OplooRain",rainLevel);
        Shader.SetGlobalFloat("_OplooGrid",outage?.1f:1);
        watchView.Blackout=outage;
        float fog=Mathf.MoveTowards(fogBank,night && roll==4?1:0,dt*.32f);
        if(fog!=fogBank || cloudLight!=glow)
        {
            fogBank=fog;cloudLight=glow;
            ApplySparrowAtmosphere();
        }
    }
}

public sealed partial class WatchView
{
    internal bool Blackout;
    internal void Thunder()
    {
        if(bank!=null) PlayFlat(bank.Pick("explosion"),.27f,.52f,800);
    }
}
