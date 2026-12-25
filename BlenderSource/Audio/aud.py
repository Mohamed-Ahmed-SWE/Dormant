import numpy as np, wave, sys, os
SR=44100; O=sys.argv[1]; which=sys.argv[2:]; os.makedirs(O,exist_ok=True)
def n_(d): return int(SR*d)
def T(d): return np.arange(n_(d))/SR
R=np.random.default_rng(3)
def filt(x,lo=None,hi=None,sl=1.0):
    F=np.fft.rfft(x); f=np.fft.rfftfreq(len(x),1/SR); g=np.ones_like(f)
    if lo: g*=1/(1+(lo/np.maximum(f,1e-3))**(4*sl))
    if hi: g*=1/(1+(f/hi)**(4*sl))
    return np.fft.irfft(F*g,len(x))
def bp(x,c,q): F=np.fft.rfft(x); f=np.fft.rfftfreq(len(x),1/SR)+1e-3; return np.fft.irfft(F/np.sqrt(1+q*q*(f/c-c/f)**2),len(x))
def noise(d): return R.standard_normal(n_(d))
def env(d,a,r,p=1.0): t=T(d); return np.clip(t/max(a,1e-4),0,1)**p*np.exp(-np.clip(t-a,0,None)/r)
def verb(x,d=1.8,mix=.3,pre=.02,dark=5000):
    ir=R.standard_normal((n_(d),2))*np.exp(-T(d)/ (d/5.5))[:,None]; ir=np.stack([filt(ir[:,0],150,dark),filt(ir[:,1],150,dark)],1); ir=np.vstack([np.zeros((n_(pre),2)),ir]); ir/=np.sqrt((ir**2).sum(0)); x=np.atleast_2d(x.T).T; x=x if x.shape[1]==2 else np.repeat(x,2,1); N=len(x)+len(ir); L=2**int(np.ceil(np.log2(N))); w=np.fft.irfft(np.fft.rfft(x,L,axis=0)*np.fft.rfft(ir,L,axis=0),L,axis=0)[:N]; y=np.zeros((N,2)); y[:len(x)]=x*(1-mix*.4); return y+w*mix
def save(name,x,peak=.89,mono=False):
    x=np.asarray(x,float); 
    if mono and x.ndim==2: x=x.mean(1)
    x=np.tanh(x/np.abs(x).max()*1.15); x=x/np.abs(x).max()*peak; f=min(len(x)//2,200); ramp=np.linspace(0,1,f); 
    if x.ndim==2: ramp=ramp[:,None]
    x[:f]*=ramp; x[-f:]*=ramp[::-1]; d=(x*32767).astype('<i2'); w=wave.open(O+'/'+name+'.wav','wb'); w.setnchannels(1 if x.ndim==1 else 2); w.setsampwidth(2); w.setframerate(SR); w.writeframes(d.tobytes()); w.close()
def loop(name,x,fade=2.0,peak=.7):
    f=n_(fade); k=np.linspace(0,1,f); k=k[:,None] if x.ndim==2 else k; y=x[:-f].copy(); y[:f]=x[:f]*np.sqrt(k)+x[-f:]*np.sqrt(1-k); x=y; x=x/np.abs(x).max()*peak; d=(x*32767).astype('<i2'); w=wave.open(O+'/'+name+'.wav','wb'); w.setnchannels(1 if x.ndim==1 else 2); w.setsampwidth(2); w.setframerate(SR); w.writeframes(d.tobytes()); w.close()
def swp(f): return np.sin(2*np.pi*np.cumsum(f)/SR)
def interp(d,pts): return np.interp(T(d),[p[0] for p in pts],[p[1] for p in pts])
# ---------- a voice: glottal pulses through moving formants
def throat(d,f0,forms,rough=.3,breath=.25,sub=.4):
    t=T(d); jit=filt(R.standard_normal(len(t)),None,28); jit/=np.abs(jit).max()+1e-9; f=f0*(1+.09*rough*jit); ph=np.cumsum(f)/SR; g=sum(np.sin(2*np.pi*k*ph)/k**1.05 for k in range(1,26)); am=1+rough*np.sin(2*np.pi*np.cumsum(f*.5)/SR)*sub+rough*filt(R.standard_normal(len(t)),18,60)*2.0; x=g*am+breath*R.standard_normal(len(t))*3; return sum(a*bp(x,c,q) for c,q,a in forms)
def sfx():
    for i in range(4): d=.34; f=interp(d,[(0,700+120*i),(.11,2600+260*i),(.34,900)]); x=noise(d); y=sum(bp(x,c,3.2)*np.exp(-((f-c)/700)**2) for c in range(600,3800,300)); y=y*env(d,.09,.07,1.6)+.12*filt(x,5000)*env(d,.08,.04); save('Swish_%d'%i,verb(y,.5,.12),.8,True)
    for i in range(2): d=.55; x=noise(d); f=interp(d,[(0,200),(.2,1100),(.55,250)]); y=sum(bp(x,c,2.2)*np.exp(-((f-c)/330)**2) for c in range(150,1700,150)); save('SwishHeavy_%d'%i,verb(y*env(d,.19,.10,1.5),.7,.16),.88,True)
    for i in range(3):
        d=.42; t=T(d); th=np.sin(2*np.pi*np.cumsum(95*np.exp(-t*9)+42)/SR)*np.exp(-t*17); sq=bp(noise(d),900+200*i,1.2)*np.exp(-t*38); wet=filt(noise(d)*(filt(R.standard_normal(len(t)),None,120)*9)**2,300,2600)*env(d,.02,.05); cr=filt(noise(d),2600)*np.exp(-t*95); save('Flesh_%d'%i,verb(th*1.5+sq*.5+wet*.22+cr*.35,.4,.10),.92,True)
    for i in range(3):
        d=1.0; t=T(d); b=[1870+90*i,2930+70*i,4210,5620+110*i,7340]; r=sum(np.sin(2*np.pi*f*t+i)*np.exp(-t*(5.5+k*2.4))/(k+1.3) for k,f in enumerate(b)); c=filt(noise(d),1800)*np.exp(-t*70); th=np.sin(2*np.pi*120*t)*np.exp(-t*30); save('Clang_%d'%i,verb(r*.7+c*.8+th*.8,1.1,.22),.85,True)
    d=1.5; t=T(d); r=sum(np.sin(2*np.pi*f*t)*np.exp(-t*(2.4+k))/(k+1) for k,f in enumerate([2450,3680,5120,6900])); save('Parry',verb(r+filt(noise(d),3000)*np.exp(-t*60)*1.2,1.6,.35),.9,True)
    d=.8; t=T(d); save('BodyFall',verb(np.sin(2*np.pi*np.cumsum(70*np.exp(-t*7)+34)/SR)*np.exp(-t*9)*1.6+filt(noise(d),80,700)*np.exp(-t*14)*.8+filt(noise(d),200,1500)*env(d,.12,.06)*.25,.6,.15),.95,True)
    for i in range(4): d=.24; t=T(d); save('StepStone_%d'%i,verb(np.sin(2*np.pi*(88+6*i)*t)*np.exp(-t*50)+bp(noise(d),1500+240*i,1)*np.exp(-t*60)*.6+filt(noise(d),2800)*env(d,.03,.018)*.22,.35,.1),.6,True)
    for i in range(4): d=.34; t=T(d); gr=(np.abs(filt(R.standard_normal(len(t)),None,160))*9)**2; save('StepSand_%d'%i,filt(noise(d)*gr,700,5200)*env(d,.05,.06)+filt(noise(d),60,300)*np.exp(-t*30)*.5,.42,True)
    for i in range(4): d=.40; t=T(d); gr=(np.abs(filt(R.standard_normal(len(t)),None,90))*10)**3; save('StepSnow_%d'%i,filt(noise(d)*gr,1100,7000)*env(d,.07,.07)*.5+filt(noise(d),90,520)*env(d,.03,.05)*.6,.45,True)
    d=.12; t=T(d); save('UiClick',np.sin(2*np.pi*1150*t)*np.exp(-t*70)+.5*np.sin(2*np.pi*2300*t)*np.exp(-t*110)+filt(noise(d),3000)*np.exp(-t*200)*.3,.35,True)
    d=2.6; t=T(d); save('SpellChime',verb(sum(np.sin(2*np.pi*f*t+k)*np.exp(-np.clip(t-.09*k,0,9)*(1.6+.3*k))*(t>.09*k)/(1+.3*k) for k,f in enumerate([523.25,783.99,1046.5,1244.5,1567.98]))+filt(noise(d),4000,9000)*env(d,.5,.4)*.05,2.6,.55),.5)
    d=3.6; t=T(d); hit=np.sin(2*np.pi*np.cumsum(62*np.exp(-t*2.2)+30)/SR)*np.exp(-t*1.5)*1.7+filt(noise(d),40,260)*np.exp(-t*4); br=sum(filt(np.sign(np.sin(2*np.pi*f*t*(1+.002*k))),60,900)*env(d,.10,.9) for k,f in enumerate([55,55.4,82.4,110.2])); save('BossSting',verb(hit*1.4+br*.32,3.0,.4,dark=3000),.95)
    d=.7; t=T(d); save('Heartbeat',sum(np.sin(2*np.pi*48*np.clip(t-o,0,9))*np.exp(-np.clip(t-o,0,9)*22)*(t>o)*a for o,a in ((0.01,1),(.24,.7))),.9,True)
def beasts():
    d=5.4; f0=interp(d,[(0,190),(.35,300),(.9,520),(1.6,610),(3.2,585),(4.2,500),(5.0,330),(5.4,260)]); t=T(d); vib=1+.011*np.sin(2*np.pi*5.2*t)*np.clip((t-1.2)/1.2,0,1); f=f0*vib
    ph=np.cumsum(f)/SR; h=sum(np.sin(2*np.pi*k*ph)*a for k,a in ((1,1),(2,.42),(3,.17),(4,.09),(5,.05),(6,.03)))+.05*bp(noise(d),900,1); f2=f*1.0*interp(d,[(0,1),(5.4,1)]); e=interp(d,[(0,0),(.25,.4),(.9,.9),(1.8,1),(3.4,.9),(4.6,.5),(5.4,0)]); save('Howl',verb(h*e,4.5,.75,.09,3800),.9)
    d=4.6; f=interp(d,[(0,230),(.4,390),(1.2,470),(2.6,455),(4,300),(4.6,240)])*(1+.013*np.sin(2*np.pi*4.7*T(d))); ph=np.cumsum(f)/SR; save('HowlFar',verb(filt(sum(np.sin(2*np.pi*k*ph)*a for k,a in ((1,1),(2,.3),(3,.1)))*interp(d,[(0,0),(.7,1),(3,.8),(4.6,0)]),None,1300),5.5,1.6,.16,1800),.5)
    FW=[(420,2.5,1),(900,3,.6),(1900,4,.35),(3100,4,.2)]
    for i in range(3): d=1.5+.2*i; save('Growl_%d'%i,verb(throat(d,interp(d,[(0,62),(.5,78+6*i),(d,54)]),FW,1.0,.5,1.0)*interp(d,[(0,0),(.25,1),(d*.7,.8),(d,0)]),.7,.12),.8,True)
    for i in range(3): d=.42; save('Bark_%d'%i,verb(throat(d,interp(d,[(0,150),(.07,310+30*i),(.42,120)]),[(700,2,1),(1500,3,.8),(2800,3,.4)],.8,.4)*env(d,.03,.09)+filt(noise(d),2000)*np.exp(-np.abs(T(d)-.30)*160)*.5,.6,.15),.9,True)
    for i in range(2): d=.55; save('Yelp_%d'%i,verb(throat(d,interp(d,[(0,520),(.08,980+90*i),(.3,700),(.55,430)]),[(1100,2,1),(2300,3,.6)],.25,.15)*env(d,.03,.16),.6,.15),.7,True)
    for i in range(2): d=2.7; x=throat(d,interp(d,[(0,58),(.35,118+8*i),(1.3,96),(2.7,40)]),[(300,1.8,1.2),(720,2,1),(1350,2.5,.7),(2600,3,.5)],1.3,.9,1.3)*interp(d,[(0,0),(.12,1),(1.6,.9),(2.7,0)]); sub=swp(interp(d,[(0,48),(.5,60),(2.7,32)]))*interp(d,[(0,0),(.2,1),(2.7,0)]); save('Roar_%d'%i,verb(np.tanh(x/np.abs(x).max()*3.0)+sub*.6,2.4,.32,.03,3500),.97)
    for i in range(3): d=1.0; x=throat(d,interp(d,[(0,240),(.15,640+90*i),(.6,520),(1,210)]),[(950,2,1),(2200,2.5,.9),(3900,3,.7)],1.5,1.1,1.4)*env(d,.05,.34); save('Screech_%d'%i,verb(np.tanh(x/np.abs(x).max()*2.5),1.0,.22),.75,True)
    for i in range(3): d=1.9; x=throat(d,interp(d,[(0,84),(.6,104+7*i),(1.9,68)]),[(360,4,1),(760,5,.55),(2300,5,.12)],.55,.35)*interp(d,[(0,0),(.5,1),(1.2,.7),(1.9,0)]); save('Moan_%d'%i,verb(x*(1+.35*filt(R.standard_normal(n_(d)),6,14)*8),2.0,.4,.03,2500),.6,True)
    for i in range(2): d=.75; save('Gasp_%d'%i,verb(throat(d,interp(d,[(0,170),(.1,220+20*i),(.75,95)]),[(620,3,1),(1200,3,.6),(2600,4,.25)],.6,.6)*env(d,.03,.17),.8,.2),.75,True)
def amb():
    d=32; t=T(d); lf=lambda s:(lambda q:q/np.abs(q).max())(filt(R.standard_normal(len(t)),None,s)); 
    w=np.stack([filt(noise(d),120,700)*(1+.75*lf(.25))+.6*bp(noise(d),620,3)*np.clip(lf(.2)+.25,0,1)*2+.22*bp(noise(d),1450,7)*np.clip(lf(.3),0,1)*3 for _ in (0,1)],1); loop('Amb_Wind',w,3,.55)
    dr=lambda fs: sum(np.sin(2*np.pi*f*t+k)*(1+.5*np.sin(2*np.pi*(.05+.013*k)*t)) for k,f in enumerate(fs)); 
    c=np.stack([dr([41.2,61.9+s*.2,82.6,123.6])*.30+filt(noise(d),60,320)*(1+.6*lf(.2))*.7+bp(noise(d),380,5)*np.clip(lf(.15),0,1)*.9 for s in (0,1)],1)
    for o,f in ((5,196),(19,185)): m=(t>o); q=np.clip(t-o,0,99); c+= (sum(np.sin(2*np.pi*f*r*q)*np.exp(-q*(.45+.35*k))/(k+1.4) for k,r in enumerate((.5,1,1.19,1.5,2.0,2.74)))*m*.18)[:,None]
    loop('Amb_City',verb(c,3,.35)[:len(c)],3,.55)
    c=np.stack([dr([36.7,55.1+s*.15,73.4])*.35+filt(noise(d),40,220)*.7 for s in (0,1)],1)
    for o in R.uniform(1,29,16): q=np.clip(t-o,0,9); c[:,R.integers(2)]+=np.sin(2*np.pi*R.uniform(900,1900)*q*(1+q*2))*np.exp(-q*42)*(t>o)*.35
    loop('Amb_Cave',verb(c,3.5,.5)[:len(c)],3,.5)
NOTE=lambda m:440*2**((m-69)/12)
def strings(notes,d,a=.9,r=1.4,bright=1500,det=5):
    t=T(d+r); o=np.zeros((len(t),2)); e=np.clip(t/a,0,1)**1.4*np.clip((d+r-t)/r,0,1)**1.3
    for m in notes:
        for k in range(det):
            f=NOTE(m)*(1+.0022*(k-det//2)); ph=(f*t+.0025*np.sin(2*np.pi*(4.6+.3*k)*t+k)*f/50+R.random())%1; s=(2*ph-1); p=.5+.4*(k-det//2)/(det/2); o[:,0]+=s*(1-p); o[:,1]+=s*p
    return np.stack([filt(o[:,i],60,bright,.6) for i in (0,1)],1)*e[:,None]/len(notes)**.6
def drum(f=52,d=1.6,n=.25): t=T(d); return np.sin(2*np.pi*np.cumsum(f*(1+1.6*np.exp(-t*24)))/SR)*np.exp(-t*3.6)+filt(noise(d),60,500)*np.exp(-t*16)*n*4
def pluck(m,d=2.2): t=T(d); f=NOTE(m); return sum(np.sin(2*np.pi*f*k*t*(1+.0004*k*k))*np.exp(-t*(1.6+1.1*k))/k**1.1 for k in range(1,9))
def choir(notes,d,a=1.4,r=1.8,vow=((620,5,1),(1050,6,.5),(2700,7,.12))):
    t=T(d+r); o=np.zeros((len(t),2)); e=np.clip(t/a,0,1)**1.3*np.clip((d+r-t)/r,0,1)
    for m in notes:
        for k in range(4):
            f=NOTE(m)*(1+.003*(k-1.5))*(1+.006*np.sin(2*np.pi*(4.9+.4*k)*t+k*2)); ph=np.cumsum(f)/SR+R.random(); s=sum(np.sin(2*np.pi*h*ph)/h for h in range(1,14)); s=sum(q_a*bp(s,c,q) for c,q,q_a in vow); p=.2+.2*k; o[:,0]+=s*(1-p); o[:,1]+=s*p
    return o*e[:,None]/len(notes)**.6
def mixer(d): return np.zeros((n_(d),2))
def put(M,x,at,g=1.0,pan=.5):
    x=np.asarray(x); x=np.stack([x*(1-pan)*1.4,x*pan*1.4],1) if x.ndim==1 else x; i=n_(at)
    if i>=len(M): return
    e=min(len(M),i+len(x)); M[i:e]+=x[:e-i]*g
def nz(x): return x/np.abs(x).max()
def score():
    # D minor. slow, dark; loops
    prog=[[38,50,53,57],[34,46,53,58],[36,48,55,60],[33,45,52,57]]; mel=[74,72,69,65,67,69,70,69]
    def song(name,bar,drums,choirs,plk,bright,peak=.62,reps=2,trans=0):
        L=bar*4*reps; M=mixer(L+3)
        for r in range(reps):
            for i,ch in enumerate(prog):
                at=(r*4+i)*bar; c=[x+trans for x in ch]; put(M,nz(strings(c,bar,1.1,1.6,bright)),at,.55); 
                if choirs: put(M,nz(choir([x+12 for x in c[1:]],bar)),at,.20*choirs)
                if plk:
                    for k in range(8): put(M,pluck([c[1],c[2],c[3],c[2]][k%4]+12),at+k*bar/8,.10*plk,.35+.3*(k%2))
                if r%2==1: m=mel[(i*2)%8]+trans; put(M,nz(strings([m],bar*.95,.6,1.2,2600,3)),at,.22); put(M,nz(strings([mel[(i*2+1)%8]+trans],bar*.45,.3,.8,2600,3)),at+bar*.5,.0)
                if drums:
                    b=bar/8
                    for k,g in ((0,1),(3,.55),(4,.85),(6,.45),(7,.6)): put(M,drum(50 if k in(0,4) else 74,1.2),at+k*b,.42*drums*g)
                    for k in range(16): put(M,filt(noise(.09),2500,8000)*np.exp(-T(.09)*60),at+k*b/2,.020*drums*(1.6 if k%4==0 else 1),.6)
                else: put(M,drum(44,2.2,.1),at,.18)
        loop(name,verb(M,2.8,.32,.03,4200)[:len(M)],3,peak)
    if 'shore' in which: song('Mus_Shore',8,0,1.0,.8,1100,.55)
    if 'city' in which: song('Mus_City',7,0,1.3,0,800,.55,2,-2)
    if 'winter' in which: song('Mus_Winter',7.5,0,.7,.5,1300,.55,2,3)
    if 'boss' in which: song('Mus_Boss',3.4,1.1,1.0,.4,2200,.8,4)
    if 'title' in which: song('Mus_Title',8,0,1.4,1.0,1200,.55,2,0)
for f in ('sfx','beasts','amb'):
    if f in which: globals()[f]()
score(); print('done',which)
