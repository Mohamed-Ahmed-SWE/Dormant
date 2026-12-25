import sys,bpy,numpy as np; S=sys.argv[-1]; src=open(S+'/ink.py').read(); exec(src[src.index('def load'):src.index('def gauss')])
O=S+'/film/story/'
x=load(S+'/film/ink/story3.jpg').copy(); r,g,b=x[...,0],x[...,1],x[...,2]; y=np.clip((np.minimum(r,g)-b)*2.2,0,1)*np.clip(1.25-np.abs(r-g)*2.5,0,1); x[...,1]=g*(1-.42*y); x[...,0]=np.clip(r*(1+.12*y),0,1); save(O+'story3.jpg',x)
x=load(S+'/film/ink/story4.jpg').copy(); h,w=x.shape[:2]; yy,xx=np.mgrid[0:h,0:w]
for cx,cy in ((834,412),(877,410)):
    dy=yy-(h-1-cy); x+=(np.exp(-((xx-cx)**2+dy**2)/42**2)[...,None]*np.array([.25,.55,.95])+np.exp(-((xx-cx)/13)**2-(dy/4.5)**2)[...,None]*1.2+np.exp(-((xx-cx)/70)**2-(dy/2.6)**2)[...,None]*np.array([.4,.6,.9])).astype(np.float32)
save(O+'story4.jpg',x); print('FIXED')
