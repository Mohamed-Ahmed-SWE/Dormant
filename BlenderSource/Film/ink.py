# turns a rendered frame into an inked, painted page: Kuwahara paint + XDoG ink + cel light + halftone
import bpy,sys,numpy as np
a=sys.argv[sys.argv.index('--')+1:]; OUT=a[0]; jobs=a[1:]
def load(f): im=bpy.data.images.load(f); w,h=im.size; x=np.empty(w*h*4,np.float32); im.pixels.foreach_get(x); return x.reshape(h,w,4)[...,:3]
def save(f,x):
    h,w=x.shape[:2]; o=bpy.data.images.new('o',w,h); y=np.ones((h,w,4),np.float32); y[...,:3]=np.clip(x,0,1); o.pixels.foreach_set(y.ravel()); o.filepath_raw=f; o.file_format='JPEG'; bpy.context.scene.render.image_settings.quality=93; o.save(quality=93)
def gauss(x,s):
    r=int(3*s)+1; k=np.exp(-np.arange(-r,r+1)**2/(2*s*s)); k/=k.sum(); 
    for ax in (0,1):
        p=[(0,0)]*x.ndim; p[ax]=(r,r); y=np.pad(x,p,'edge'); o=np.zeros_like(x)
        for i,c in enumerate(k): o+=c*np.take(y,range(i,i+x.shape[ax]),ax)
        x=o
    return x
def kuwa(x,r,q=6):
    L=x.mean(2); h,w=L.shape; S=np.zeros_like(x); W=np.zeros((h,w,1),np.float32)
    for k in range(8):
        th=k*np.pi/4; dy,dx=int(round(np.sin(th)*r*.75)),int(round(np.cos(th)*r*.75)); 
        if k==0: m=gauss(x,r*.42); s=gauss((x**2).mean(2),r*.42)-(m**2).mean(2)
        mm=np.roll(m,(-dy,-dx),(0,1)); ss=np.roll(s,(-dy,-dx),(0,1)); wt=(1/(1+(255*np.sqrt(np.maximum(ss,0)))**q))[...,None]; S+=mm*wt; W+=wt
    return S/np.maximum(W,1e-12)
R=np.random.default_rng(2)
for j in jobs:
    src,dst,kind=j.split('|'); x=load(src); h,w=x.shape[:2]; L0=x@np.array([.3,.59,.11],np.float32); gain=float(np.clip(.36/(np.percentile(L0,88)+1e-3),.9,2.2)); x=1-(1-np.clip(x*gain,0,1))**1.12; x=x+(x-gauss(x,2.0))*.7
    p=kuwa(np.clip(x,0,1),7); p=kuwa(p,4); L=p@np.array([.3,.59,.11],np.float32)
    q=np.clip(L,0,1); n=7; f=q*n; c=(np.floor(f)+1/(1+np.exp(-(f%1-.5)*9)))/n; p=p*((.45*q+.55*c)/np.maximum(q,.02))[...,None]; g=p.mean(2,keepdims=True); p=g+(p-g)*1.38
    G=gauss(np.clip(x,0,1),.8)@np.array([.3,.59,.11],np.float32); G=G**.6; e=gauss(G,1.3)-.985*gauss(G,2.6); ink=np.where(e>.0025,1,1+np.tanh((e-.0025)*95)); ink=np.clip(gauss(ink,.6),0,1); p*=(.10+.90*ink)[...,None]
    hi=np.clip((gauss(G,.8)-gauss(G,2.2))*9-.35,0,1); p=p+hi[...,None]*np.array([.75,.85,1.],np.float32)*.5
    yy,xx=np.mgrid[0:h,0:w]; u=(xx+yy)*.7071/7; v=(xx-yy)*.7071/7; dot=np.hypot(u%1-.5,v%1-.5); sh=np.clip((.26-L)/.26,0,1); p*=(1-.30*sh*(dot<.34*sh+.08))[...,None]
    if kind=='eye':   # the moon becomes the eye of the Spell
        B=gauss(L0,3); m=B>.42*B.max(); ys,xs=np.where(m); cy,cx=np.median(ys),np.median(xs); rad=float(a and np.sqrt(m.sum()/np.pi)); rr=np.hypot(xx-cx,yy-cy)/rad; th=np.arctan2(yy-cy,xx-cx); fig=(L0<.16)&(rr<1); fig=gauss(fig.astype(np.float32),.8)
        ir=np.clip((.62-rr)/.02,0,1); fib=.55+.45*np.sin(th*71+4*np.sin(th*9)+rr*12)*np.sin(th*37+rr*5); col=np.stack([.30+.35*fib*(1-rr),.16+.25*fib*(1-rr),.62+.38*fib],-1)*(1.25-1.0*np.abs(rr-.42))[...,None]; ring=np.exp(-((rr-.62)/.018)**2); pu=np.hypot((xx-cx)/(.16*rad),(yy-cy)/(.52*rad)); pup=np.clip((1-pu)/.05,0,1); E=p*(1-ir[...,None])+col*ir[...,None]; E*=(1-.85*ring)[...,None]; E*=(1-pup)[...,None]; E+=np.exp(-((xx-cx+.2*rad)**2+(yy-cy-.3*rad)**2)/(.055*rad)**2)[...,None]*.9; p=np.where((rr<1)[...,None],E*(1-fig[...,None])+p*fig[...,None]*.4,p)
    vg=1-.42*np.clip(np.hypot((xx/w-.5)*1.15,(yy/h-.5))/.62,0,1)**3; p*=vg[...,None]; p+=(gauss(R.standard_normal((h,w)).astype(np.float32),.7)*.022)[...,None]; save(OUT+'/'+dst+'.jpg',p); print('INK',dst)
