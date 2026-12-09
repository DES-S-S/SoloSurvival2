from PIL import Image, ImageDraw, ImageFont, ImageFilter
W,H=1920,1080
B='/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'; R='/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'; C='/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf'
GRASS=(108,129,25); BLOOD=(150,32,28); PALE=(226,222,206)
def F(p,s): return ImageFont.truetype(p,s)
def center(d,y,txt,f,fill,spacing=0):
    w=d.textlength(txt,font=f); d.text(((W-w)/2,y),txt,font=f,fill=fill)
def title_card(name, lines_big, lines_small, accent=True):
    im=Image.new('RGB',(W,H),(10,11,9)); d=ImageDraw.Draw(im)
    # subtle vignette grain band
    for i in range(0,H,4): d.line([(0,i),(W,i)],fill=(13,14,11))
    y=H*0.36
    for txt,f,col in lines_big:
        center(d,y,txt,f,col); y+=f.size*1.25
    if accent: d.rectangle([W/2-140,y+6,W/2+140,y+10],fill=GRASS); y+=40
    for txt,f,col in lines_small:
        center(d,y,txt,f,col); y+=f.size*1.5
    im.save(name)
title_card('card_title.png',[('SOLO SURVIVAL',F(B,132),PALE)],[('Вертикальний зріз · Рівень 1 «Дорога»',F(R,40),(170,170,160)),('Демонстрація ігрової сцени',F(R,30),(120,120,112))])
title_card('card_end.png',[('SOLO SURVIVAL',F(B,96),PALE),('Далі ще буде...',F(R,42),(190,186,170))],
  [('Гаврилюк Олександр Олегович · група КН-24002б · 3 курс',F(R,32),(170,170,160)),('Розробка ігрових додатків · Unity 6 (URP) · 2026',F(R,28),(120,120,112))])
# lower-third captions (transparent PNG)
def caption(name, head, sub):
    im=Image.new('RGBA',(W,H),(0,0,0,0)); d=ImageDraw.Draw(im)
    fh=F(B,54); fs=F(R,32)
    wh=max(d.textlength(head,font=fh), d.textlength(sub,font=fs))
    x=90; y=H-250
    band=Image.new('RGBA',(int(wh+120),170),(8,9,7,190)); im.alpha_composite(band,(x-40,y-30))
    d=ImageDraw.Draw(im)
    d.rectangle([x-40,y-30,x-30,y+140],fill=GRASS+(255,))
    d.text((x,y),head,font=fh,fill=PALE+(255,)); d.text((x,y+76),sub,font=fs,fill=(200,198,186,255))
    im.save(name)
caption('cap1.png','Прокинувся в лісі.','Неподалік стежка веде до покинутого дому')
caption('cap2.png','У домі знайшов пістолет. Далі — селище.','Тільки кожен постріл чують усі мерці довкола')
caption('cap3.png','У хатах ще лишились припаси.','Знайшов мачете — тепер набої можна берегти')
caption('cap4.png','Бензин є. Тепер потрібна машина.','Міст через річку обвалився, тож піду в обхід лісом')
caption('cap5.png','Лісом — тихо і пригнувшись.','Присівши, я не видаю жодного звуку')
caption('cap6.png','Ось і машина.','Заправлю — і геть звідси')
