import math
from PIL import Image, ImageDraw, ImageFilter, ImageChops
S=3; N=1024
W=N*S
def path(pts,r):
    out=[pts[0]]
    for a,b,c in zip(pts,pts[1:],pts[2:]):
        d1=math.dist(a,b); d2=math.dist(b,c)
        p=(b[0]+(a[0]-b[0])*r/d1,b[1]+(a[1]-b[1])*r/d1); q=(b[0]+(c[0]-b[0])*r/d2,b[1]+(c[1]-b[1])*r/d2)
        o=(p[0]+q[0]-b[0],p[1]+q[1]-b[1])
        a0=math.atan2(p[1]-o[1],p[0]-o[0]); a1=math.atan2(q[1]-o[1],q[0]-o[0])
        da=(a1-a0+math.pi)%(2*math.pi)-math.pi
        out+= [(o[0]+r*math.cos(a0+da*i/60),o[1]+r*math.sin(a0+da*i/60)) for i in range(61)]
    out.append(pts[-1])
    d=[out[0]]
    for a,b in zip(out,out[1:]):
        L=math.dist(a,b); n=max(1,int(L/1.0))
        d+=[(a[0]+(b[0]-a[0])*i/n,a[1]+(b[1]-a[1])*i/n) for i in range(1,n+1)]
    return d
def stroke(m,pts,w):
    d=ImageDraw.Draw(m); r=w*S/2
    for x,y in pts: d.ellipse((x*S-r,y*S-r,x*S+r,y*S+r),fill=255)
def head(m,base,ang,L,hw,rnd):
    # rounded triangle with a slight swept notch
    ux,uy=math.cos(ang),math.sin(ang); vx,vy=-uy,ux
    P=lambda f,s:((base[0]+ux*f+vx*s),(base[1]+uy*f+vy*s))
    tri=[P(L-rnd*1.6,0),P(rnd,hw-rnd),P(rnd*1.35,0),P(rnd,-hw+rnd)]
    d=ImageDraw.Draw(m); d.polygon([(x*S,y*S) for x,y in tri],fill=255)
    for a,b in zip(tri,tri[1:]+tri[:1]):
        d2=[(a[0]+(b[0]-a[0])*i/200,a[1]+(b[1]-a[1])*i/200) for i in range(201)]; stroke(m,d2,rnd*2)
def new(): return Image.new("L",(W,W),0)
def grad(c0,c1,ang=90):
    g=Image.linear_gradient("L")
    if ang==45:
        a=g.resize((512,512)); b=a.rotate(90); g=Image.blend(a,b,.5)
    g=g.resize((W,W),Image.BICUBIC)
    return Image.composite(Image.new("RGB",(W,W),c1),Image.new("RGB",(W,W),c0),g)
def arrow(pts,r,w,L,hw,rnd):
    p=path(pts,r); m=new(); stroke(m,p,w)
    a,b=pts[-2],pts[-1]; head(m,b,math.atan2(b[1]-a[1],b[0]-a[0]),L,hw,rnd); return p,m
def dashes(p,w,on,off,start,end):
    m=new(); s=0; seg=[]
    for i,(a,b) in enumerate(zip(p,p[1:])):
        if start<=s and (s-start)%(on+off)<on and s<end: seg.append(b)
        s+=math.dist(a,b)
    stroke(m,seg,w); return m
def shadow(img,m,blur,off,al,clip=None):
    sh=ImageChops.offset(m,0,int(off*S)).filter(ImageFilter.GaussianBlur(blur*S)).point(lambda v:int(v*al))
    if clip: sh=ImageChops.multiply(sh,clip)
    img.paste(Image.new("RGB",(W,W),(8,14,36)),(0,0),sh) if img.mode=="RGB" else img.alpha_composite(Image.merge("RGBA",[Image.new("L",(W,W),v) for v in (8,14,36)]+[sh]))
def put(img,g,m): 
    t=g.convert("RGBA"); t.putalpha(m); img.alpha_composite(t)
xl,xr,yt,ym,yb=412,612,436,566,706
main,mm=arrow([(xl,1100),(xl,ym),(xr,ym),(xr,352)],88,112,166,138,20)
cor,cm=arrow([(1100,yb),(352,yb)],10,76,120,90,15)
amb,am=arrow([(-80,yt),(672,yt)],10,76,120,90,15)
fg=Image.new("RGBA",(W,W),(0,0,0,0))
for g,p,m in ((grad("#FF8A66","#F2553D"),cor,cm),(grad("#FFCB57","#F7A325"),amb,am)):
    shadow(fg,m,12,10,.38); put(fg,g,m)
    L=len(p); put(fg,Image.new("RGB",(W,W),"white"),dashes(p,9,34,30,0,752).point(lambda v:int(v*.75)))
shadow(fg,mm,16,14,.55); put(fg,grad("#FFFFFF","#E9EEFB"),mm)
put(fg,Image.new("RGB",(W,W),"#2B4BC8"),dashes(main,13,44,34,10,960))
bg=grad("#3F6BFF","#1B2C8F",45).convert("RGBA")
sm=lambda i,n:i.resize((n,n),Image.LANCZOS)
sm(bg,N).convert("RGB").save("bg.png"); sm(fg,N).save("fg.png")
mono=ImageChops.lighter(ImageChops.lighter(cm,am).point(lambda v:v),mm)
gap=new(); 
p2=main; stroke(gap,[q for q in p2],116+44)
under=ImageChops.subtract(ImageChops.lighter(cm,am),gap); mono=ImageChops.lighter(under,mm)
mono=ImageChops.subtract(mono,dashes(main,15,44,34,10,960))
mi=Image.new("RGBA",(W,W),(255,255,255,0)); mi.putalpha(mono); sm(mi,N).save("mono.png")
full=Image.alpha_composite(bg,fg)
c=int(W*(1-72/108)/2)
sq=full.crop((c,c,W-c,W-c)); sm(sq,1024).convert("RGB").save("square.png"); sm(sq,512).convert("RGB").save("play512.png")
def masked(shape,n=1024):
    m=Image.new("L",(n*2,n*2),0); d=ImageDraw.Draw(m)
    if shape=="round": d.ellipse((0,0,n*2-1,n*2-1),fill=255)
    else: d.rounded_rectangle((0,0,n*2-1,n*2-1),radius=int(n*2*.22),fill=255)
    o=sm(sq,n); o.putalpha(m.resize((n,n),Image.LANCZOS)); return o
masked("round").save("round.png"); masked("sq").save("legacy.png")
sheet=Image.new("RGB",(1500,620),"#dfe3ea"); x=20
for im,n in ((masked("sq"),480),(masked("round"),480),(masked("round"),144),(masked("sq"),72),(masked("round"),48)):
    t=im.resize((n,n),Image.LANCZOS); sheet.paste(t,(x,40),t); x+=n+20
mb=Image.new("RGB",(200,200),"#cfd8ff"); t=sm(mi,300).crop((50,50,250,250)); mb.paste(Image.new("RGB",(200,200),"#22305e"),(0,0),t); sheet.paste(mb,(1100,300))
sheet.save("sheet.png")
