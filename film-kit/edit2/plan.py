B=36 # frames in a beat at 100 bpm, 60 fps
# shot, start second in the shot, beats
CUTS=[("street",1.7,3),("mill",3.0,3),("church",2.2,3),("water",2.2,3),("hall",2.5,2),
 ("super",2.75,2),("bike",1.8,2),("waard2",2.2,2),("snack",2.2,2),("avia",2.2,2),("truck",2.2,2),
 ("dusk2",.9,4),("rise",1.6,3),("fence",.3,3),("sill",.8,2),("kermis",0,2),("vloet",.6,4),("busv",1.0,3),("box",3.7,3),("packed",1.0,3),
 ("coop",2.5,3),("teams4",15.05,3),("everyone3",8.45,3),("gungame3",5.0,3),
 ("wake",4.05,3),("boss",.15,3),("boss2",6.3,3),("finale",.5,4),
 ("end",0,8)]
OFFSET=dict(street=1.5,mill=2.5,church=1.5,water=1.5,hall=.8,super=1.2,bike=1.2,waard2=.8,snack=.8,avia=1.2,truck=.8,dusk2=.7,rise=1.2,fence=0,sill=.4,kermis=0,vloet=.4,busv=.8,box=3.2,packed=.4,coop=1.4,teams4=895/60,everyone3=500/60,gungame3=227/60,wake=3.7,boss=0,boss2=6.1,finale=.3,end=0) # seconds at the start of a shot that are not in its clip
seg=[];b=0
for s,t,n in CUTS: seg.append((s,round(t*60),b*B,n*B));b+=n
TOTAL=b*B
def at(k): return seg[k][2]/60
def cut(name,nth=0): return [i for i,x in enumerate(seg) if x[0]==name][nth]
c=cut
# key, text, sub, first cut, last cut (inclusive)
one=lambda k,t,s,u="":(k,t,u,c(s),c(s))
CAPS=[("sign","Oploo","",0,0),one("s1","De Korenbloem","mill"),one("s2","Sint Matthias","church"),one("s3","Watermolen","water"),one("s4","De Oude Heerlijkheid","hall"),
 one("s5","Super+","super"),one("s6","Bike Totaal","bike"),one("s7","De Neije Waard","waard2"),one("s8","Snack & bar","snack"),one("s10","Avia","avia"),one("s9","Kom Thai","truck"),
 ("c1","Then night falls","",c("dusk2"),c("dusk2")),
 ("c2","They climb out of the ground","",c("rise"),c("rise")),("c3","Over your fences","and through your windows",c("fence"),c("sill")),
 one("s11","Kermis","kermis"),one("c4","Survive endless rounds","vloet"),one("c5","Ride the bus","busv"),one("c6","Try your luck","box"),
 one("c7","Co-op","coop","with friends or bots"),one("c8","Team deathmatch","teams4"),one("c9","Free for all","everyone3"),one("c10","Gun game","gungame3"),
 ("c11","T\u00f4ntje d\u2019n Reus","the giant of Oploo",c("wake"),c("boss2"))]
if __name__=="__main__":
    for i,x in enumerate(seg): print(i,x[0],x[1]/60,'at',x[2]/60,x[3]/60)
    print(TOTAL/60)
