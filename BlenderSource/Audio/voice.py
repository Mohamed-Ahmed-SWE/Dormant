import sys,json,wave,numpy as np
S=sys.argv[1]; sys.argv=['x',S+'/tts/tmp']; exec(open(S+'/aud.py').read().split("for f in ('sfx'")[0]); O=sys.argv[1]; 
def rd(p):
    w=wave.open(p,'rb'); r=w.getframerate(); x=np.frombuffer(w.readframes(w.getnframes()),'<i2').astype(float)/32768; x=x.reshape(-1,w.getnchannels()).mean(1); n=int(len(x)*SR/r); return np.interp(np.arange(n)*r/SR,np.arange(len(x)),x)
def slow(x,k): return np.interp(np.arange(0,len(x)-1,k),np.arange(len(x)),x)   # k<1 : deeper and slower
def trim(x): e=np.where(np.abs(x)>.008)[0]; return x[max(0,e[0]-800):e[-1]+3000]
def comp(x): e=np.sqrt(np.maximum(filt(x*x,None,9),1e-7)); return x/(e+.045)**.55
dur={}
for l in json.load(open(S+'/tts/list.json',encoding='utf-8')):
    if l['who']=='nar':
        x=trim(rd(S+'/tts/raw/%s_Mark.wav'%l['id'])); x=slow(x,.885); x=comp(x); y=filt(x,65,9000)+.55*filt(x,70,210); y=np.concatenate([y,np.zeros(n_(.6))]); y=verb(y,1.7,.11,.03,3800); O=S+'/tts/out'
    else:
        a=slow(comp(trim(rd(S+'/tts/raw/%s_Zira.wav'%l['id']))),.93); b=slow(comp(trim(rd(S+'/tts/raw/%s_David.wav'%l['id']))),.80); b=np.interp(np.linspace(0,len(b)-1,len(a)),np.arange(len(b)),b) if abs(len(b)-len(a))<len(a)*.06 else b; n=max(len(a),len(b))+n_(1.2); m=np.zeros((n,2)); m[:len(a),0]+=a; d=n_(.011); m[d:d+len(a),1]+=a; m[:len(a)]+=(.35*np.convolve(filt(a,2500),np.ones(1),'same'))[:,None]; bb=filt(a if len(b)>n else slow(a,1.0),80,380); m[:len(bb)]+=.45*bb[:,None]; y=verb(m,2.6,.34,.02,6500)
    import os; O=S+'/tts/out'; os.makedirs(O,exist_ok=True); save(l['id'],y,.88,l['who']=='nar'); dur[l['id']]=round(len(y)/SR,2)
json.dump(dur,open(S+'/tts/dur.json','w')); print({k:v for k,v in dur.items() if k[0]!='v'})
