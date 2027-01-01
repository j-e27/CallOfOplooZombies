import subprocess,numpy as np,random
from plan import *
R='/home/user/CallOfOplooZombies/Game/Assets/Oploo/Resources/Audio/';SR=48000
import glob,os
C={}
def load(n):
    if n not in C:
        p=[q for q in glob.glob(R+n+'.*') if not q.endswith('.meta')]
        if not p: print('missing',n);C[n]=None
        else: C[n]=np.frombuffer(subprocess.run(["ffmpeg","-v","error","-i",p[0],"-ac","2","-ar",str(SR),"-f","f32le","-"],capture_output=True).stdout,np.float32).reshape(-1,2).copy()
    return C[n]
def low(x,fc):
    if fc>=15000 or len(x)<16: return x
    X=np.fft.rfft(x,axis=0);f=np.fft.rfftfreq(len(x),1/SR);return np.fft.irfft(X*(1/np.sqrt(1+(f/fc)**4))[:,None],len(x),axis=0).astype(np.float32)
def high(x,fc):
    X=np.fft.rfft(x,axis=0);f=np.fft.rfftfreq(len(x),1/SR);return np.fft.irfft(X*((f/fc)**2/np.sqrt(1+(f/fc)**4))[:,None],len(x),axis=0).astype(np.float32)
N=int(TOTAL/60*SR)
sfx=np.zeros((N,2),np.float32);amb=sfx.copy();mus=sfx.copy()
def put(bus,x,t,g=1.0):
    i=int(round(t*SR));j=0
    if i<0: j=-i;i=0
    n=min(len(x)-j,N-i)
    if n>0: bus[i:i+n]+=x[j:j+n]*g
def env(x,a=0.,r=0.):
    x=x.copy();a=int(a*SR);r=int(r*SR)
    if a: x[:a]*=np.linspace(0,1,a)[:,None]
    if r: x[-r:]*=np.linspace(1,0,r)[:,None]
    return x
SKIP=('amb_','pickup_','nuke','revive')
for s,a,st,ln in seg:
    p=f'enc/{s}.tsv'
    if not os.path.exists(p): continue
    bus=np.zeros((int((ln/60+.35)*SR),2),np.float32);cnt=0
    for l in open(p):
        fr,n,v,pi,sb,x,y,z,cut=l.rstrip('\n').split('\t');fr=int(fr);v,pi,sb,x,y,z,cut=map(float,(v,pi,sb,x,y,z,cut))
        if n.startswith(SKIP) or fr<max(1,a-40) or fr>=a+ln: continue
        if n.startswith('mus_') and s!='box': continue
        c=load(n)
        if c is None: continue
        if s=='box' and n=='mus_box_roll': v*=.35
        dist=(x*x+y*y+z*z)**.5
        if sb>.5:
            g=v*max(0,min(1,(13-dist)/(13-1.6)))
            if s in('street','troon','shops','dusk2','rise','graves','fence','sill','fall10b','fall15','busv','wake') and not n.startswith('step'): g=v*max(.35,(16-dist)/14.4)
        else: g=v
        if g<.004: continue
        pan=0 if sb<.5 or dist<.01 else .75*x/max(dist,1.6)
        c=low(c,cut)
        if abs(pi-1)>.004:
            q=np.arange(0,len(c)-1,pi);k=q.astype(int);w=(q-k)[:,None].astype(np.float32);c=c[k]*(1-w)+c[k+1]*w
        y2=np.stack([c[:,0]*np.cos((pan+1)*np.pi/4)*1.414,c[:,1]*np.sin((pan+1)*np.pi/4)*1.414],1)*g
        i=int((fr-a)/60*SR);j=0
        if i<0:j=-i;i=0
        n2=min(len(y2)-j,len(bus)-i)
        if n2>0: bus[i:i+n2]+=y2[j:j+n2];cnt+=1
    # a cut lets the last shot ring for a third of a second
    put(sfx,env(bus,.004,.35),st/60,{'vloet':.66,'glass':.8,'boss':.8,'wounded':.85,'finale':.9}.get(s,1));print(s,cnt,'rms %.1f peak %.2f'%(20*np.log10(np.sqrt((bus**2).mean())+1e-9),abs(bus).max()))
def loop(name,t0,t1,rms,fa=.4,fr=.4):
    c=load(name);n=int((t1-t0)*SR);x=np.tile(c,(n//len(c)+1,1))[:n];x=x*(10**(rms/20)/np.sqrt((c**2).mean()));put(amb,env(x,fa,fr),t0)
def one(bus,name,t,peak): 
    c=load(name);put(bus,c*(peak/abs(c).max()),t)
T=[x[2]/60 for x in seg]+[TOTAL/60]
ix={}
for i,x in enumerate(seg): ix.setdefault(x[0],i)
D,X,M,W,E,F=T[ix['dusk2']],T[ix['vloet']],T[ix['fall10b']],T[ix['wake']],TOTAL/60,T[ix['end']]
loop('amb_wind_1',0,D+.4,-37);loop('amb_wind_2',D,E,-36,.6,2)
one(amb,'amb_crow_1',.9,.14);one(amb,'amb_dog_2',2.6,.07);one(amb,'amb_siren_1',D-.4,.12)
loop('rain_loop_1',T[ix['rise']],E,-34,1.2,2)
loop('fire_loop_1',M,W,-30,.3,.3)
h=T[ix['rise']];one(sfx,'zombie_voice_4',h+.4,.3);one(sfx,'zombie_voice_7',h+1.5,.4);one(sfx,'zombie_sprint_2',T[ix['graves']]+.3,.4)
one(sfx,'zombie_attack_2',T[ix['fence']]+.9,.4);one(sfx,'giant_growl_1',W+1.0,.55)
# ---- music
def piece(name,a,b,t,g,fa=0,fr=0): put(mus,env(load(name)[int(a*SR):int(b*SR)],fa,fr),t,g)
piece('mus_menu',0,D+1.4,0,1.35,.1,1.6)
piece('mus_round_start',0,X-D,D,1.0,0,.3)
piece('mus_battle',0,W-X,X,.95,0,.05)
piece('mus_frenzy',0,F-W,W,1.0,0,.05)
piece('mus_round_end',0,E-F,F,1.15,0,1.6)
for k,b in(('mus',mus),('sfx',sfx),('amb',amb)): print(k,'rms %.1f peak %.2f'%(20*np.log10(np.sqrt((b**2).mean())),abs(b).max()))
# gunfire pushes the music down a little
e=np.abs(sfx).max(1);k=int(.02*SR);e=np.repeat(np.maximum.reduceat(e,np.arange(0,N,k)),k)[:N]
r=np.zeros(N//k+1);v=0
for i in range(len(r)):
    x=e[min(i*k,N-1)];v=max(x,v*.90);r[i]=v
d=1-.38*np.clip(np.interp(np.arange(N),np.arange(len(r))*k,r)/.5,0,1)
mix=mus*d[:,None].astype(np.float32)*.72+sfx*.8+amb
mix[-int(.8*SR):]*=np.linspace(1,0,int(.8*SR))[:,None]
mix.astype(np.float32).tofile('mix.f32')
subprocess.run("ffmpeg -v error -y -f f32le -ar 48000 -ac 2 -i mix.f32 -af 'highpass=f=28,acompressor=threshold=0.2:ratio=2.5:attack=8:release=160:makeup=1,volume=2.3dB,alimiter=limit=0.84:attack=3:release=60:level=0' -ar 48000 -c:a pcm_s16le mix.wav && ffmpeg -hide_banner -i mix.wav -af ebur128=peak=true -f null - 2>&1 | tail -14",shell=True)
