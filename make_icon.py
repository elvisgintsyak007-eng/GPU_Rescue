from PIL import Image, ImageDraw
import math
S=1024; cx=cy=S//2
img=Image.new("RGBA",(S,S),(0,0,0,0)); d=ImageDraw.Draw(img)
bg=(22,26,30,255); green=(118,185,0,255)
d.rounded_rectangle((30,30,S-30,S-30),radius=220,fill=bg)
# chip + pins
d.rounded_rectangle((352,352,672,672),radius=46,fill=green)
d.rounded_rectangle((430,430,594,594),radius=20,fill=bg)
for i in range(3):
    o=410+i*102
    d.rectangle((o-17,290,o+17,352),fill=green); d.rectangle((o-17,672,o+17,734),fill=green)
    d.rectangle((290,o-17,352,o+17),fill=green); d.rectangle((672,o-17,734,o+17),fill=green)
# circular arrows
r=372; w=58
bbox=(cx-r,cy-r,cx+r,cy+r)
for a0,a1 in ((15,145),(195,325)):
    d.arc(bbox,a0,a1,fill=green,width=w)
    t=math.radians(a1); px=cx+r*math.cos(t); py=cy+r*math.sin(t)
    tx,ty=-math.sin(t),math.cos(t); nx,ny=math.cos(t),math.sin(t)
    d.polygon([(px+tx*95,py+ty*95),(px+nx*68,py+ny*68),(px-nx*68,py-ny*68)],fill=green)
base=img.resize((256,256),Image.LANCZOS)
base.save("build/app.ico",sizes=[(16,16),(20,20),(24,24),(32,32),(40,40),(48,48),(64,64),(128,128),(256,256)])
base.save("build/preview.png")
