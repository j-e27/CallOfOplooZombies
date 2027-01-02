from PIL import Image,ImageDraw,ImageFont,ImageFilter
from plan import *
R='/home/user/CallOfOplooZombies/Game/Assets/Oploo/Resources/'
bold=lambda s:ImageFont.truetype(R+'BarlowCondensed-Bold.ttf',s)
semi=lambda s:ImageFont.truetype(R+'Barlow-SemiBold.ttf',s)
sign=lambda s:ImageFont.truetype(R+'SignLettering.ttf',s)
POS={'c1':(110,800),'c8':(110,440),'c9':(110,440),'c10':(110,440)}
def shadow(im,blur=14,a=.75):
    s=Image.new('RGBA',im.size,(0,0,0,0));al=im.getchannel('A').filter(ImageFilter.GaussianBlur(blur)).point(lambda v:min(255,int(v*1.6*a)))
    s.putalpha(al);return Image.alpha_composite(s,im)
def board(a,size,pad,H,x=110,y=96):
    im=Image.new('RGBA',(1920,1080),(0,0,0,0));d=ImageDraw.Draw(im);f=sign(size);W=int(d.textlength(a,font=f)+pad)
    d.rounded_rectangle((x,y,x+W,y+H),14,fill=(238,240,242));d.rounded_rectangle((x+7,y+7,x+W-7,y+H-7),9,fill=(24,62,178))
    d.text((x+W/2,y+H/2),a,font=f,fill=(246,247,248),anchor='mm');return im
for k,a,b,i,j in CAPS:
    if k[0]=="s" and k!="sign":
        shadow(board(a,86,90,134,110,842)).save(f'cap/{k}.png');continue
    im=Image.new('RGBA',(1920,1080),(0,0,0,0));d=ImageDraw.Draw(im)
    if k=="sign":
        f=sign(150);w=d.textlength(a,font=f);x,y=110,96;W,H=int(w+130),210
        d.rounded_rectangle((x,y,x+W,y+H),16,fill=(238,240,242));d.rounded_rectangle((x+8,y+8,x+W-8,y+H-8),10,fill=(24,62,178))
        d.text((x+W/2,y+H/2),a,font=f,fill=(246,247,248),anchor='mm')
    else:
        x,y=POS.get(k,(110,96))
        d.text((x,y),a,font=bold(112),fill=(244,240,230))
        if b: d.text((x+4,y+126),b,font=bold(66),fill=(244,240,230))
    shadow(im).save(f'cap/{k}.png')
im=Image.new('RGBA',(1920,1080),(0,0,0,0));d=ImageDraw.Draw(im)
d.text((143,672),"Free for Windows",font=bold(76),fill=(244,240,230))
d.text((145,768),"Download it on GitHub",font=semi(42),fill=(214,214,220))
shadow(im).save('cap/end.png')
