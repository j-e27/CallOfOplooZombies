"""Turns a checkout of the game into the film version. Never commit the result to main.
usage: python prepare.py CHECKOUT
Adds Trailer.cs and FilmSound.cs, makes the clock follow the film and writes sounds down instead of playing them."""
import re,sys,pathlib
here=pathlib.Path(__file__).parent;root=pathlib.Path(sys.argv[1])/'Game/Assets/Oploo'
bad=[]
def edit(name,pairs):
    p=root/name;t=p.read_bytes().decode('latin-1')
    nl='\r\n' if '\r\n' in t else '\n';t=t.replace('\r\n','\n')
    for a,b in pairs:
        n=t.count(a)
        if n!=1: bad.append(f'{name}: {n} places for {a[:70]!r}');continue
        t=t.replace(a,b)
    p.write_bytes(t.replace('\n',nl).encode('latin-1'))
for p in root.rglob('*.cs'):
    rel=p.relative_to(root).as_posix()
    if rel.startswith(('Editor/','Diagnostics/')): continue
    t=p.read_bytes().decode('latin-1');o=t
    t=t.replace('Time.unscaledTimeAsDouble','Time.timeAsDouble').replace('Time.unscaledDeltaTime','Time.deltaTime').replace('Time.unscaledTime','Time.time')
    if rel.startswith(('Presentation/WatchView','Presentation/SupplyView','Presentation/DefenceView','UI/Medals','World/')): t=re.sub(r'\b(sound|emitter)\.PlayOneShot\(',r'\1.Cue(',t)
    if t!=o: p.write_bytes(t.encode('latin-1'))
edit('Presentation/WatchView.Audio.cs',[('if(flat[i].isPlaying) continue;','if(FilmSound.Busy(flat[i])) continue;'),('flat[i].Play();','flat[i].Cue(clip,1);'),('flat[k].Play();','flat[k].Cue(clip,1);')])
edit('Presentation/WatchView.cs',[('if(emitter.isPlaying) continue;','if(FilmSound.Busy(emitter)) continue;')])
film='''    bool film;
    internal void FilmRoom(){film=live=host=true;playing=false;matchId="film";people.Clear();people.Add(new Member{id=0,name="You",ready=true});}
    internal void FilmClose(){foreach(var p in people) if(p.model!=null) UnityEngine.Object.Destroy(p.model.gameObject);people.Clear();film=live=host=playing=false;}'''
party=(root/'Multiplayer/OplooParty.cs').read_bytes().decode('latin-1')
# Before and after the online play work of January 2027.
edit('Multiplayer/OplooParty.cs',[('public Member Local=>net==null?null:Find(net.LocalClientId);','public Member Local=>net==null?film?Find(0):null:Find(net.LocalClientId);\n'+film)]
    if 'Member Local=>' in party else [('            if(net==null) return null;\n            if(host || net.IsConnectedClient) mine','            if(net==null) return film?Find(0):null;\n            if(host || net.IsConnectedClient) mine'),('    public Member Local\n',film+'\n    public Member Local\n')])
edit('Player/VillageWalk.cs',[('        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-oplooHorde")>=0)','''        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-oplooTrailer")>=0)
        {
            enabled=false;
            Application.runInBackground=true;
            StartCoroutine(Trailer());
        }
        else if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-oplooHorde")>=0)''')])
edit('Presentation/GunStage.cs',[('thumbnail?96:preview<0?256:384','Film>0?Film:thumbnail?96:preview<0?256:384'),('    internal bool Hurry;','    internal bool Hurry;\n    internal static int Film;')])
for n in('Trailer.cs','TrailerNew.cs','FilmSound.cs'): (root/'Diagnostics'/n).write_bytes((here/n).read_bytes())
print('\n'.join(bad) or 'film version ready');sys.exit(bool(bad))
