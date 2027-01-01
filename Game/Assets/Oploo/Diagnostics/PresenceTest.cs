using System.Collections;
using UnityEngine;
using Unity.Services.Lobbies;

public partial class VillageWalk
{
    // Launch two isolated clients with -oplooPresence A/B and a shared random test suffix.
    IEnumerator PresenceTest()
    {
        var args=System.Environment.GetCommandLineArgs();
        int at=System.Array.IndexOf(args,"-oplooPresence");
        var role=args[at+1];
        party.Probe=args[at+2];
        party.nickname="Probe"+role;
        bool host=role=="A";
        Switch(host?Mode.Survive:Mode.Menu);
        if(host) SetPaused(true);
        float start=Time.realtimeSinceStartup;
        bool sent=false,ok=false,opened=false,connected=false;
        while(Time.realtimeSinceStartup-start<95)
        {
            party.Pump();
            party.Presence(party.live?"In room":mode==Mode.Survive?"Singleplayer":"In menu");
            var peer=party.players.Find(p=>p.name==(host?"ProbeB":"ProbeA"));
            if(peer!=null && party.Population=="2 online")
            {
                if(!opened)
                {
                    Debug.Log("Presence found "+peer.Tag+" "+peer.activity);
                    menuPreview=true;
                    Activate(Item.Players);
                    WatchHud();
                    Activate(Item.Profile,System.Array.IndexOf(shownPeers,peer));
                    if(contact!=peer) break;
                    opened=true;
                }
                if(!sent && !host)
                {
                    var task=party.Send(peer,"hello",false);
                    while(!task.IsCompleted) yield return null;
                    sent=task.Result;
                }
                if(!connected && (host?peer.lines.Contains("ProbeB   hello"):peer.Invited))
                {
                    if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
                    {
                        LateUpdate();
                        Capture("Profile"+role+".png",1280,720);
                    }
                    Activate(host?Item.Invite:Item.JoinInvite);
                    if(!confirmingRoom || host && mode!=Mode.Survive) break;
                    Activate(Item.Proceed);
                    connected=true;
                }
                if(connected && party.live && party.people.Count==2){ok=true;break;}
            }
            yield return null;
        }
        Debug.Log($"Presence {role} {party.Population} room={party.people.Count} passed={ok} {party.status}");
        yield return new WaitForSecondsRealtime(host?5:3);
        if(party.live) party.Leave();
        while(party.busy) yield return null;
        if(host && ok)
        {
            // Simulate a quick restart where a previous presence has yet to expire.
            var service=LobbyService.Instance;
            var duplicate=service.CreateLobbyAsync("OplooProbe"+party.Probe,1,new CreateLobbyOptions{IsLocked=true});
            while(!duplicate.IsCompleted) yield return null;
            float until=Time.realtimeSinceStartup+22;
            while(Time.realtimeSinceStartup<until && party.players.Count>0)
            {
                party.Presence("In menu");
                yield return null;
            }
            ok=duplicate.IsCompletedSuccessfully && party.Population=="1 online" && party.players.Count==0;
            if(duplicate.IsCompletedSuccessfully)
            {
                var cleanup=service.DeleteLobbyAsync(duplicate.Result.Id);
                while(!cleanup.IsCompleted) yield return null;
            }
            Debug.Log($"Presence after guest exit {party.Population} passed={ok}");
        }
        party.StopPresence();
        yield return new WaitForSecondsRealtime(1);
        Application.Quit(ok?0:1);
    }
}
