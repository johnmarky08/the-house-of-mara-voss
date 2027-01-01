"""Paints the four things into the two pictures of the old sitting room.

Reads  tools/source/sitting_room_remembered.png  (the empty room) and writes
sitting_room_photograph.png (how it was) and sitting_room_crumbling.png
(what the house changed). Needs Pillow. Run from the game folder:
    python tools/build_sitting_room_photo.py
"""
import os
from PIL import Image, ImageDraw
import math
os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'assets', 'images'))
bg=Image.open('../../tools/source/sitting_room_remembered.png').convert('RGB'); LW,LH=344,192
SX,SY=LW/1152,LH/648
O=(38,24,20)
def P(im,rows,x,y,pal):
    for j,r in enumerate(rows):
        for i,c in enumerate(r):
            if c!='.': im.putpixel((x+i,y+j),pal[c]+(255,))
def shadow(im,pts,a=95): 
    s=Image.new('RGBA',im.size); ImageDraw.Draw(s).polygon(pts,fill=(16,8,8,a)); im.alpha_composite(s)
def clock(im,h,m):
    d=ImageDraw.Draw(im); cx,cy=62,44
    d.ellipse([cx-10,cy-11,cx+10,cy+11],fill=(66,38,22,255)); d.ellipse([cx-9,cy-10,cx+9,cy+10],fill=(226,206,160,255)); d.ellipse([cx-8,cy-9,cx+7,cy+8],fill=(240,224,182,255))
    for k in range(12):
        a=math.radians(k*30-90); x,y=round(cx+math.cos(a)*7.4),round(cy+math.sin(a)*8.4); d.point((x,y),fill=(70,44,30,255) if k%3==0 else (170,140,100,255))
        if k%3==0: d.point((round(cx+math.cos(a)*6.4),round(cy+math.sin(a)*7.4)),fill=(70,44,30,255))
    def hand(t,l,w):
        a=math.radians(t*6-90); d.line([(cx,cy),(round(cx+math.cos(a)*l),round(cy+math.sin(a)*l*1.12))],fill=(34,22,20,255),width=w)
    hand(m,7,1); hand((h%12)*5+m/12,4.4,2); d.point((cx,cy),fill=(150,60,40,255))
def book(im,x,y):
    # lying flat on the rug, seen from above and in front
    shadow(im,[(x-1,y+7),(x+5,y+2),(x+27,y+2),(x+24,y+10),(x,y+10)])
    d=ImageDraw.Draw(im)
    d.polygon([(x+5,y),(x+25,y),(x+21,y+6),(x,y+6)],fill=(150,38,32,255)); d.rectangle([x,y+7,x+21,y+8],fill=(224,206,166,255)); d.line([(x,y+9),(x+21,y+9)],fill=(96,20,22,255))
    d.line([(x+22,y+7),(x+25,y+2)],fill=(196,176,138,255)); d.line([(x+22,y+8),(x+25,y+3)],fill=(170,148,112,255)); d.line([(x+22,y+9),(x+25,y+4)],fill=(80,16,20,255))
    d.line([(x+5,y),(x+25,y)],fill=(196,66,50,255)); d.line([(x,y+6),(x+5,y)],fill=(104,24,26,255)); d.line([(x+2,y+6),(x+7,y)],fill=(104,24,26,255))
    d.line([(x+10,y+2),(x+19,y+2)],fill=(226,176,82,255)); d.line([(x+10,y+4),(x+16,y+4)],fill=(206,150,64,255))
def letter(im,x,y):
    d=ImageDraw.Draw(im); shadow(im,[(x+1,y+2),(x+15,y+1),(x+17,y+7),(x+2,y+8)],110)
    d.polygon([(x,y+1),(x+13,y),(x+16,y+5),(x+2,y+7)],fill=(232,218,184,255)); d.line([(x+2,y+7),(x+16,y+5)],fill=(176,150,112,255)); d.line([(x,y+1),(x+13,y)],fill=(250,240,212,255))
    for k,(a,b) in enumerate(((3,11),(4,12))): d.line([(x+a,y+2+2*k),(x+b,y+2+2*k)],fill=(168,144,122,255))
C={'o':O,'w':(240,226,196),'c':(214,194,158),'d':(168,142,112),'t':(92,48,24),'T':(130,74,36),'s':(198,176,142),'k':(120,96,76)}
UP=['....ooooooo....','...owTttttwo...','...owwwwwwcooo.','...owwwwwccodo.','...owwwwccdood.','....owwccdoo...','.oosowccdosoo..','osswwooooccsdo.','.oossssssddoo..','...ooooooo.....']
TI=['..........ooo..','..ooooooootTto.','.oowwwwwwwottto','odowwwwwwcottto','odowwwwwcccotTo','.oowccccccdooo.','..ooooooooo....']
def up(im,x,y): shadow(im,[(x,y+9),(x+15,y+7),(x+17,y+10),(x+4,y+11)],110); P(im,UP,x,y,C)
def tip(im,x,y):
    d=ImageDraw.Draw(im); d.polygon([(x+8,y+5),(x+14,y+3),(x+24,y+5),(x+27,y+7),(x+20,y+10),(x+9,y+9)],fill=(40,16,10,255)); d.polygon([(x+11,y+6),(x+15,y+4),(x+22,y+6),(x+18,y+8)],fill=(66,28,14,255)); d.line([(x+16,y+5),(x+21,y+6)],fill=(190,120,64,255)); d.line([(x+23,y+9),(x+23,y+13)],fill=(40,16,10,255)); d.point((x+23,y+15),fill=(40,16,10,255))
    P(im,TI,x,y,C)
def build(right):
    im=Image.new('RGBA',(LW,LH))
    if right: clock(im,4,0); book(im,118,170); letter(im,176,129); up(im,193,124)
    else: clock(im,4,47); book(im,226,168); tip(im,188,127)
    return im
if __name__=='__main__':
    for n,r in(('photograph',1),('crumbling',0)):
        im=build(r).resize(bg.size,0); o=bg.convert('RGBA'); o.alpha_composite(im); o.convert('RGB').save(f'rooms/sitting_room_{n}.png',optimize=True)
