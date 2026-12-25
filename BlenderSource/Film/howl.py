# a wolf's howl built like a throat: glottal harmonics through a moving mouth, gravel at both ends, a voice break, breath, uneven pitch
import sys,json; S=sys.argv[1]; sys.argv=['x',S+'/aud/out']; exec(open(S+'/aud.py').read().split("for f in ('sfx'")[0])
def wob(d,lo,hi): x=filt(R.standard_normal(n_(d)),lo,hi); return x/(np.std(x)+1e-9)
def howl(d,pts,amp,mouth,scale=1.,grit=1.):
    t=T(d); f=np.exp(np.interp(t,[p[0] for p in pts],np.log([p[1]*scale for p in pts]))); f=f*(1+.013*wob(d,None,2.2)+.0045*wob(d,5,9)+.006*grit*wob(d,15,60)); ph=2*np.pi*np.cumsum(f)/SR
    e=interp(d,amp); r=np.clip(interp(d,[(0,1),(.45,.75),(.8,.42),(d*.5,.30),(d*.8,.4),(d,1)])*grit,0,1.3)      # roughness: strong at the start and the end
    F1=interp(d,[(m[0],m[1]) for m in mouth]); F2=interp(d,[(m[0],m[2]) for m in mouth]); res=lambda q,c,b:1/np.sqrt(1+((q-c)/b)**2); x=np.zeros(len(t))
    sh=1+.10*wob(d,8,40)+.12*wob(d,None,4)
    for k in range(1,22):
        q=f*k; a=k**-1.0*(res(q,F1,130)*1.0+res(q,F2,230)*.75+res(q,2500,420)*.12+.035)*(q<7000); x+=a*np.sin(k*ph+.7*k)*(1+.10*wob(d,3,14)); x+=a*.55*r*np.sin((k-.5)*ph+k*1.3)       # the half-tones between are the growl in the voice
    br=noise(d); br=sum(bp(br,c,3)*g for c,g in ((560,1),(1150,.8),(2600,.5))); br/=np.std(br); x/=np.std(x*e)+1e-9; x=x*sh*(1+.55*r*np.clip(wob(d,24,70),-1.4,1.4))
    x=x*e+br*(.05+.16*r)*np.sqrt(e)*(1+.4*wob(d,10,50)); return np.tanh(x*.55)
A1=[(0,0),(.12,.35),(.45,.5),(.62,.85),(1.5,1),(2.9,.95),(3.9,.7),(4.8,.38),(5.5,0)]
P1=[(0,118),(.30,150),(.50,205),(.60,318),(1.0,352),(1.9,392),(2.75,384),(2.95,372),(3.05,338),(3.9,318),(4.6,232),(5.1,165),(5.5,120)]
M1=[(0,420,900),(.5,680,1150),(1.4,640,1060),(2.8,560,960),(3.8,520,900),(5.5,340,700)]
low=howl(5.5,P1,A1,M1); body=filt(low,None,240); save('Howl',verb(low+.35*body,4.2,.42,.10,3000),.92)
far=np.zeros((n_(8.0),2))
for k,(o,sc,g,pan) in enumerate(((0,1.0,1,.42),(.9,1.21,.55,.75),(1.7,.86,.6,.2),(2.3,1.38,.3,.62))):   # the pack answers, never in tune with each other
    s=1+.06*k; y=howl(5.0,[(a/5.5*5.0,b*(1+.05*np.sin(3*k+a))) for a,b in P1],[(a/5.5*5.0,b) for a,b in A1],[(a/5.5*5.0,b,c) for a,b,c in M1],sc,.7)*g; i=n_(o); y=y[:len(far)-i]; far[i:i+len(y),0]+=y*np.sqrt(1-pan); far[i:i+len(y),1]+=y*np.sqrt(pan)
far=np.stack([filt(far[:,c],110,1500) for c in (0,1)],1); save('HowlFar',verb(far,5.5,1.1,.18,1700),.55)
for n in ('Howl','HowlFar'):
    w=wave.open(S+'/aud/out/'+n+'.wav'); z=np.frombuffer(w.readframes(-1),'<i2').reshape(-1,2).mean(1); L=json.dumps; print(n,round(len(z)/SR,1),'s'); 
    for a in (.2,.8,2,4): q=np.abs(np.fft.rfft(z[n_(a):n_(a)+8192]*np.hanning(8192))); fr=np.fft.rfftfreq(8192,1/SR); top=q[:1100].argmax(); print('  t',a,'peak',int(fr[top]),'Hz, energy outside strongest tone %.0f%%'%(100*(1-(q[max(0,top-4):top+5]**2).sum()/(q**2).sum())))
