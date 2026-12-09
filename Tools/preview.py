import sys
from PIL import Image, ImageDraw
d='out'; F=48
body=Image.open(f'{d}/player_anim.png')
def comp(item, rows):
    ov=Image.open(f'{d}/weapon_{item}.png')
    out=Image.new('RGBA',(24*F,len(rows)*F),(60,90,60,255))
    for i,r in enumerate(rows):
        out.alpha_composite(body.crop((0,r*F,24*F,r*F+F)),(0,i*F))
        out.alpha_composite(ov.crop((0,r*F,24*F,r*F+F)),(0,i*F))
    return out
plan=[('axe',[0,1,2]),('pistol',[0,3,4,5,6,7]),('axe',[8]),('machete',[8]),('crowbar',[8]),('stick',[8]),('knife',[9]),('fists',[9])]
ims=[comp(i,r) for i,r in plan]
H=sum(i.size[1] for i in ims); full=Image.new('RGBA',(24*F,H)); y=0
for im in ims: full.paste(im,(0,y)); y+=im.size[1]
s=int(sys.argv[1]) if len(sys.argv)>1 else 3
full=full.resize((full.size[0]*s,full.size[1]*s),Image.NEAREST)
dr=ImageDraw.Draw(full)
for x in range(0,full.size[0],6*F*s): dr.line([(x,0),(x,full.size[1])],fill=(30,40,30),width=2)
full.save('preview_full.png'); print(full.size)
