# Draws the title as cut-corner letters, like the prototype of the menu.
import sys
from PIL import Image, ImageDraw
K=4
def word(d,text,x,y,h,w,t,gap,c,fill):
    def poly(p): d.polygon([(int(a*K),int(b*K)) for a,b in p],fill=fill)
    def box(a,b,e,f): poly([(a,b),(e,b),(e,f),(a,f)])
    for ch in text:
        W={'I':t,' ':w*.55}.get(ch,w); X,Y,R,B=x,y,x+W,y+h; m=y+h/2
        def ring(top,bottom,open_right=False):
            k=t*.55
            poly([(X+c,top),(R-c,top),(R,top+c),(R,top+max(c,t)),(R-t,top+max(c,t)),(R-t,top+c*.4+t),(R-c*.4-t,top+t),(X+c*.4+t,top+t),(X+t,top+t+c*.4),(X+t,bottom-t-c*.4),(X+t+c*.4,bottom-t),(R-t-c*.4,bottom-t),(R-t,bottom-t-c*.4),(R-t,bottom-max(c,t)),(R,bottom-max(c,t)),(R,bottom-c),(R-c,bottom),(X+c,bottom),(X,bottom-c),(X,top+c)])
            if not open_right: box(R-t,top+max(c,t)-.5,R,bottom-max(c,t)+.5)
        if ch in 'FEL': box(X,Y,X+t,B)
        if ch in 'FE': box(X,Y,R,Y+t); box(X,m-t/2,R-w*.12,m+t/2)
        if ch in 'EL': box(X,B-t,R,B)
        if ch=='I': box(X,Y,R,B)
        if ch=='T': box(X,Y,R,Y+t); box(X+W/2-t/2,Y,X+W/2+t/2,B)
        if ch=='N': box(X,Y,X+t,B); box(R-t,Y,R,B); poly([(X,Y),(X+t*1.15,Y),(R,B),(R-t*1.15,B)])
        if ch=='O': ring(Y,B)
        if ch=='C': ring(Y,B,True)
        if ch in 'RP':
            box(X,Y,X+t,B); mm=Y+h*.6; poly([(X,Y),(R-c,Y),(R,Y+c),(R,mm-c),(R-c,mm),(X,mm),(X,mm-t),(R-t-c*.3,mm-t),(R-t,mm-t-c*.3),(R-t,Y+t+c*.3),(R-t-c*.3,Y+t),(X,Y+t)])
            if ch=='R': poly([(X+W*.42,mm-.5),(X+W*.42+t*1.1,mm-.5),(R,B),(R-t*1.15,B)])
        if ch=='A': poly([(X,B),(X+W/2-t*.55,Y),(X+W/2+t*.55,Y),(R,B),(R-t*1.05,B),(X+W/2,Y+t*1.6),(X+t*1.05,B)]); box(X+W*.24,Y+h*.62,R-W*.24,Y+h*.62+t)
        if ch=='S':
            poly([(R,Y+t+c*.4),(R,Y+c),(R-c,Y),(X+c,Y),(X,Y+c),(X,m-c+t/2),(X+c,m+t/2),(R-t,m+t/2),(R-t,B-t),(X+t,B-t),(X+t,B-t-c*.4),(X,B-t-c*.4),(X,B-c),(X+c,B),(R-c,B),(R,B-c),(R,m+c-t/2),(R-c,m-t/2),(X+t,m-t/2),(X+t,Y+t),(R-t,Y+t),(R-t,Y+t+c*.4)])
        x+=W+gap
    return x-gap
im=Image.new('L',(760*K,190*K),0); d=ImageDraw.Draw(im); end=word(d,'FRONTLINE',4,4,100,74,21,11.5,11,255)
probe=Image.new('L',(2000*K,60*K),0); n=len('TACTICAL OPERATIONS'); w=word(ImageDraw.Draw(probe),'TACTICAL OPERATIONS',0,0,26,20,3.2,0,3.5,255); gap=(end-4-w)/(n-1); word(d,'TACTICAL OPERATIONS',4,138,26,20,3.2,gap,3.5,175)
im=im.crop((0,0,int((end+4)*K),168*K)).resize((int(end+4),168),Image.LANCZOS); out=Image.new('RGBA',im.size,(226,222,214,0)); out.putalpha(im); out.save(sys.argv[1]); print(out.size)
bg=Image.new('RGB',im.size,(40,42,46)); bg.paste(out,(0,0),out); bg.save(sys.argv[2])
# Shade for the left side of the menu: dark on the left, clear by the middle.
g=Image.new('RGBA',(256,4)); g.putdata([(8,10,12,int(215*max(0,1-x/255)**1.35)) for y in range(4) for x in range(256)]); g.save(sys.argv[3])
