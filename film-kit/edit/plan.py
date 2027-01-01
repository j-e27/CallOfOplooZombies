B=36 # frames in a beat at 100 bpm, 60 fps
# shot, start second in the shot, beats
CUTS=[("street",.6,4),("troon",.5,2),("shops",.5,2),("dusk2",.9,4),
 ("rise",1.2,4),("graves",1.6,2),("fence",1.0,4),
 ("vloet",.6,4),("glass",.5,3),("busv",1.0,4),
 ("camo",.3,3),
 ("fall10",1.2,4),("fall15",2.2,4),
 ("wounded",.3,5),
 ("wake",3.7,3),("boss",1.0,4),("boss2",5.4,4),
 ("finale",.5,4),
 ("end",0,8)]
OFFSET={}  # seconds at the start of a shot that were not saved
seg=[];b=0
for s,t,n in CUTS: seg.append((s,round(t*60),b*B,n*B));b+=n
TOTAL=b*B
def at(k): return seg[k][2]/60
def cut(name,nth=0): return [i for i,x in enumerate(seg) if x[0]==name][nth]
c=cut
# key, text, sub, first cut, last cut (inclusive)
CAPS=[("sign","Oploo","",0,0),("c1","The village has fallen","",1,2),
 ("c2","They climb out of the ground","",c("rise"),c("graves")),("c3","And over your fences","",c("fence"),c("fence")),
 ("c4","Fight through the Vloetweg","",c("vloet"),c("vloet")),("c5","Shoot out the windows","",c("glass"),c("glass")),
 ("c6","Ride the bus","",c("busv"),c("busv")),("c7","30 new camos","",c("camo"),c("camo")),
 ("c8","Every few rounds","it gets worse",c("fall10"),c("fall15")),
 ("c9","T\u00f4ntje d\u2019n Reus","hits harder",c("wake"),c("boss2"))]
if __name__=="__main__":
    for i,x in enumerate(seg): print(i,x[0],x[1]/60,'at',x[2]/60,x[3]/60)
    print(TOTAL/60)
