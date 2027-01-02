import subprocess,sys
from plan import *
GRADE={'glass':'eq=gamma=1.25:saturation=1.0','rise':'eq=gamma=1.42:contrast=1.06:saturation=1.06','sill':'eq=gamma=1.42:contrast=1.06:saturation=1.06','graves':'eq=gamma=1.3:contrast=1.05:saturation=1.06','fall15':'eq=gamma=1.38:contrast=1.06:saturation=1.08','fall10b':'eq=gamma=1.28:contrast=1.05:saturation=1.06','vloet':'eq=gamma=1.3:contrast=1.05:saturation=1.06','busv':'eq=gamma=1.28:contrast=1.05:saturation=1.06','end':'eq=gamma=1.12:saturation=1.08','dusk2':'eq=gamma=1.08:saturation=1.04'}
crf,preset,out=sys.argv[1:4]
inp=[];f=[];n=0
for s,a,st,ln in seg:
    inp+=["-ss",f"{a/60-OFFSET.get(s,0):.5f}","-t",f"{ln/60+.2:.5f}","-i",f"enc/{s}.mp4"]
    day=s in("street","mill","church","water","hall","super","bike","waard2","snack","avia","truck","teams4","everyone3","gungame3")
    # Measured on the finished shots; see look.py.
    g=GRADE.get(s,"eq=gamma=1.05:saturation=1.04" if day else "eq=gamma=1.18:contrast=1.05:saturation=1.08")
    x=""
    if n==0: x=",fade=in:0:24"
    if s=="end": x=f",fade=in:0:10,fade=out:{ln-40}:40"
    f.append(f"[{n}:v]trim=end_frame={ln},setpts=PTS-STARTPTS,scale=in_color_matrix=bt709:out_color_matrix=bt709:flags=accurate_rnd,{g}{x},setsar=1[v{n}]");n+=1
f.append("".join(f"[v{i}]" for i in range(len(seg)))+f"concat=n={len(seg)}:v=1[c0]")
last="c0";k=0
caps=[(c[0],seg[c[3]][2],seg[c[4]][2]+seg[c[4]][3]) for c in CAPS]+[("end",seg[-1][2]+40,TOTAL)]
for name,a,b in caps:
    inp+=["-loop","1","-framerate","60","-t",f"{(b-a)/60:.5f}","-i",f"cap/{name}.png"]
    a0=a+(16 if a==0 else 3 if name!="end" else 0)
    dur=(b-a)/60
    f.append(f"[{n}:v]format=rgba,scale=out_color_matrix=bt709,fade=in:st=0:d=0.2:alpha=1,fade=out:st={dur-(.7 if name=='end' else 0.22):.4f}:d={0.6 if name=='end' else 0.15}:alpha=1,setpts=PTS-STARTPTS+{a0/60:.5f}/TB[p{k}]")
    f.append(f"[{last}][p{k}]overlay=x='-46*pow(1-min(1,(t-{a0/60:.4f})/.32),3)':y=0:eof_action=pass:enable='between(t,{a0/60:.4f},{b/60:.4f})'[o{k}]")
    last=f"o{k}";k+=1;n+=1
f.append(f"[{last}]format=yuv420p,setparams=color_primaries=bt709:color_trc=bt709:colorspace=bt709:range=tv[z]")
subprocess.run(["ffmpeg","-v","error","-stats","-y"]+inp+["-filter_complex",";".join(f),"-map","[z]","-frames:v",str(TOTAL),"-r","60","-c:v","libx264","-preset",preset,"-crf",crf,"-pix_fmt","yuv420p","-color_primaries","bt709","-color_trc","bt709","-colorspace","bt709",out],check=True)
