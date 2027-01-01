B=36 # frames in a beat at 100 bpm, 60 fps
# shot, start second in the shot, beats
CUTS=[("street",1.7,4),("troon",2.2,2),("shops",2.6,2),("dusk2",.9,4),
 ("rise",1.6,4),("graves",1.4,2),("fence",.3,3),("sill",.8,3),
 ("vloet",.6,4),("glass",.95,3),("busv",1.0,4),
 ("camo",.3,3),
 ("fall10b",1.5,4),("fall15",.3,3),
 ("wounded",.3,5),
 ("wake",3.9,3),("boss",.15,3),("boss2",6.3,4),
 ("finale",.5,4),
 ("end",0,8)]
OFFSET={"street":1.5,"troon":2,"shops":2.4,"dusk2":.7,"rise":1.4,"graves":1.2,"fence":.1,"sill":.6,"vloet":.4,"glass":.3,"busv":.8,"camo":.1,"fall10b":1.3,"fall15":.1,"wounded":.1,"wake":3.7,"boss":0,"boss2":6.1,"finale":.3,"end":0} # seconds at the start of a shot that are not in its clip
seg=[];b=0
for s,t,n in CUTS: seg.append((s,round(t*60),b*B,n*B));b+=n
TOTAL=b*B
def at(k): return seg[k][2]/60
def cut(name,nth=0): return [i for i,x in enumerate(seg) if x[0]==name][nth]
c=cut
# key, text, sub, first cut, last cut (inclusive)
CAPS=[("sign","Oploo","",0,0),("c1","The village has fallen","",1,2),
 ("c2","They climb out of the ground","",c("rise"),c("graves")),("c3","Over your fences","and through your windows",c("fence"),c("sill")),
 ("c4","Fight through the Vloetweg","",c("vloet"),c("vloet")),("c5","Shoot out the windows","",c("glass"),c("glass")),
 ("c6","Ride the bus","",c("busv"),c("busv")),("c7","30 new camos","",c("camo"),c("camo")),
 ("c8","Every few rounds","it gets worse",c("fall10b"),c("fall15")),
 ("c10","Almost dead?","Now you really see it",c("wounded"),c("wounded")),
 ("c9","T\u00f4ntje d\u2019n Reus","hits harder",c("wake"),c("boss2"))]
if __name__=="__main__":
    for i,x in enumerate(seg): print(i,x[0],x[1]/60,'at',x[2]/60,x[3]/60)
    print(TOTAL/60)
