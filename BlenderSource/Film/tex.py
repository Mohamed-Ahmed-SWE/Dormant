import numpy as np, zlib, struct, sys
O=sys.argv[1]; R=np.random.default_rng(11)
def png(p,a):
    a=(np.clip(a,0,1)*255+.5).astype(np.uint8); h,w,c=a.shape; raw=np.concatenate([np.zeros((h,1),np.uint8),a.reshape(h,-1)],1).tobytes(); ch=lambda t,d: struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d)); open(p,'wb').write(b'\x89PNG\r\n\x1a\n'+ch(b'IHDR',struct.pack('>IIBBBBB',w,h,8,6 if c==4 else 2,0,0,0))+ch(b'IDAT',zlib.compress(raw,6))+ch(b'IEND',b''))
def fbm(n,beta,lo=1,seed=0):
    r=np.random.default_rng(seed); F=np.fft.rfft2(r.standard_normal((n,n))); fy=np.fft.fftfreq(n)[:,None]*n; fx=np.fft.rfftfreq(n)[None]*n; f=np.hypot(fx,fy); x=np.fft.irfft2(F*(np.maximum(f,lo)**-beta),(n,n)); return (x-x.mean())/x.std()
N=2048; y,x=np.mgrid[0:N,0:N]; u=(x+.5)/N*2-1; v=1-(y+.5)/N*2; rr=np.hypot(u,v)/.96; z=np.sqrt(np.clip(1-rr**2,0,1))
h=fbm(N,1.7,3,1)*.006
for k in range(900):
    s=.004*(1/(R.random()+.02))**.75; s=min(s,.11); cx,cy=R.uniform(-1,1,2); 
    if cx*cx+cy*cy>1: continue
    i0,i1=[int(np.clip((c+1)/2*N,0,N)) for c in (cx-2.2*s,cx+2.2*s)]; j0,j1=[int(np.clip((1-c)/2*N,0,N)) for c in (cy+2.2*s,cy-2.2*s)]
    d=np.hypot(u[j0:j1,i0:i1]-cx,v[j0:j1,i0:i1]-cy)/s; h[j0:j1,i0:i1]+=s*.16*(np.where(d<1,-(1-d**2)*.8,0)+np.exp(-((d-1)/.22)**2)*.55)
gy,gx=np.gradient(h*N/2); L=np.clip(1-.42*gx-.38*gy,.45,1.6)
m=fbm(N,1.55,3,8); mar=1/(1+np.exp(-(m-.3)*2.2)); ray=fbm(N,1.1,8,9); alb=.95-.30*mar+.05*ray; a=np.clip((1-rr)/.004,0,1); c=alb*L*(.62+.38*z**.45); png(O+'/Film_Moon.png',np.stack([c*.95,c*.985,c*1.0,a],-1))
n=1024; y,x=np.mgrid[0:n,0:n]; q=np.hypot((x-n/2)/(n/2),(y-n/2)/(n/2)); 
for i in range(2): f=1/(1+np.exp(-(fbm(n,1.45,3,20+i)-.1)*1.9)); png(O+'/Film_Mist_%d.png'%i,np.stack([np.ones((n,n))]*3+[f*np.clip(1-q,0,1)**1.4],-1))
s=256; y,x=np.mgrid[0:s,0:s]; q=np.hypot((x-s/2+.5)/(s/2),(y-s/2+.5)/(s/2)); png(O+'/Film_Soft.png',np.stack([np.ones((s,s))]*3+[np.exp(-(q*2.2)**2)*np.clip((1-q)*4,0,1)],-1))
