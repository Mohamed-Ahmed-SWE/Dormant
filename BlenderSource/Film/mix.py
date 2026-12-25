import sys; S=sys.argv[1]; exec(open(S+'/edl.py').read()); sys.argv=['x',S+'/film']
exec(open(S+'/aud.py').read().split("for f in ('sfx'")[0]); import json
def rd(p):
    w=wave.open(p,'rb'); x=np.frombuffer(w.readframes(w.getnframes()),'<i2').astype(float)/32768; return x.reshape(-1,w.getnchannels()) if w.getnchannels()==2 else x
A=lambda n: rd(S+'/aud/out/'+n+'.wav'); at={s[0]:s[1] for s in EDL}
M=mixer(END+1); X=mixer(END+1); V=mixer(END+1)
# ---- score
def pad(ch,t,d,g=.5,b=1000,ch2=0): put(M,nz(strings(ch,d,1.6,2.0,b)),t,g); ch2 and put(M,nz(choir([x+12 for x in ch[1:]],d)),t,ch2)
pad([26,38,45],0.0,8.5,.40,500); pad([38,50,57],8.3,4.4,.34,700); pad([34,46,53,58],12.5,5.8,.42,1100,.12); pad([33,45,52,57],18.3,6.6,.46,1400,.18)
pad([38,50,53,57],24.8,5.4,.34,800,.12); pad([37,49,52,58],30.1,4.9,.50,1500); pad([38,50,51,57],35.1,2.6,.6,2300)
for i,(c,t) in enumerate((([38,50,53,57],37.8),([36,48,52,55],40.0))): pad(c,t,2.2,.58,2000,.16)
for k in range(9): put(M,drum(54 if k%2==0 else 46,1.4,.3),37.8+k*.5,.50); put(M,filt(noise(.12),1800,7000)*np.exp(-T(.12)*40),38.05+k*.5,.03)
pad([34,46,53,58],42.1,4.3,.42,900,.20); pad([33,45,52,55],46.4,4.6,.50,1300,.1); pad([32,44,50,53],51.0,3.4,.66,2300,.16)
for k in range(5): put(M,drum(40,2.0,.3),46.6+k*1.0,.62)
for i,(c,t,d) in enumerate((([38,50,53,57],54.4,3.4),([34,46,50,58],57.8,3.4),([36,48,52,55],61.2,3.3))): pad(c,t,d,.30,900,.18); [put(M,pluck([c[1],c[2],c[3],c[2]][k%4]+12),t+k*d/4,.13,.35+.3*(k%2)) for k in range(4)]
pad([33,45,49,52,57],64.4,3.2,.46,1500,.2); pad([33,45,49,57,64],67.4,2.5,.72,3000,.35)
r=T(2.4); put(M,filt(noise(2.4),300,5000)*(r/2.4)**3,67.55,.25)
b=A('Mus_Boss'); i0=n_(3.4*4); g=b[i0:i0+n_(12.5)].copy(); g[-n_(.3):]*=np.linspace(1,0,n_(.3))[:,None]; put(M,g,70.0,1.15)
for t in (70.0,73.0,75.0,76.9,78.4): put(M,drum(46,1.8,.35),t,.75)
pad([38,50,57],82.4,3.2,.40,900,.26); pad([34,46,53,58,65],85.5,3.2,.60,1900,.38); pad([33,45,51],88.6,5.2,.36,650,.12); [put(M,A('Heartbeat'),88.9+k*.95,.7) for k in range(6)]
put(M,A('BossSting'),TITLE[0]+.1,1.0); pad([38,50,57,62],TITLE[0]+.1,4.0,.42,1600,.4)
# ---- effects
w=A('Amb_Wind'); wind=np.vstack([w]*4)[:n_(END)]; wg=np.interp(np.arange(len(wind))/SR,[0,1.5,12,25,30,37,55,70,83,95,101],[0,.55,.75,.5,.3,.45,.6,.3,.55,.35,.1]); put(X,wind*wg[:,None],0,.8)
P=lambda n,t,g=1.,pan=.5: put(X,A(n),t,g,pan)
P('Growl_0',at['eye']+1.5,.75); P('Howl',at['howl']+1.25,1.0); P('HowlFar',at['howl2']+.5,1.1)
P('StepSnow_0',at['leap']+.15,.6); P('StepSnow_1',at['leap']+.4,.6); P('SwishHeavy_0',at['leap']+.75,.55); P('BodyFall',at['leap']+2.25,.5); P('Growl_1',at['leap']+1.0,.5)
for k in range(6): P('Swish_%d'%(k%4),at['dreamers']+2.7+k*.18,.12,.3+.08*k)
P('Moan_0',at['dreamers']+3.6,.4,.3); P('Moan_1',at['risen']+.4,.6,.3); P('Moan_2',at['risen']+1.5,.6,.7); P('Screech_0',at['risen']+2.4,.55,.3); P('Screech_1',at['risen']+3.4,.7,.6); P('Growl_2',at['risen']+3.9,.6)
P('Roar_1',at['warden']+.9,.85); P('Screech_2',at['warden']+1.5,.5)
for k in range(9):
    for j in range(3): P('StepSnow_%d'%((k+j)%4),at['army']+k*.5+R.uniform(0,.06),.42,R.uniform(.15,.85))
for k in range(14): P('Clang_%d'%(k%3),at['army']+R.uniform(.1,4.4),.045,R.uniform(.1,.9))
for k in range(8): P('StepSnow_%d'%(k%4),at['field']+.4+k*.48,.22,.3+.05*k)
P('Growl_0',at['field']+1.8,.5,.3); [P('BodyFall',at['king']+.25+k*1.0,.8) for k in range(5)]; P('Growl_2',at['king']+2.4,.6); P('Roar_0',at['roar']+1.0,1.15)
for k in range(9): P('StepStone_%d'%(k%4),at['caravan']+k*.55,.35,.3+.04*k); P('Clang_%d'%(k%3),at['caravan']+.2+k*.55,.05,.4)
for k in range(5): P('StepStone_%d'%(k%4),at['raise']+.2+k*.55,.6)
P('SwishHeavy_1',at['raise']+3.1,.7); P('Parry',at['raise']+3.75,.75)
c=at['fight_combo']
for t in (.45,1.15,1.9): P('SwishHeavy_%d'%(int(t*10)%2),c+t,.8)
for k,t in enumerate((.72,1.42,2.2)): P('Flesh_%d'%k,c+t,1.0); P('Yelp_%d'%(k%2),c+t+.05,.7)
P('Bark_0',c+.1,.6); P('Bark_1',c+.9,.5); k0=at['fight_kick']-.2; P('SwishHeavy_0',k0+.7,.8); P('Flesh_1',k0+1.0,1.1); P('BodyFall',k0+1.5,.8); P('Gasp_0',k0+1.0,.7); h0=at['fight_head']-.2; P('Flesh_2',h0+1.02,1.2); P('Gasp_1',h0+1.05,.8); P('BodyFall',h0+1.7,.7)
r0=at['fight_roll']; P('Bark_2',r0+.05,.8); P('Swish_1',r0+.25,.7); P('StepSand_0',r0+.6,.6); P('Growl_1',r0+.8,.7); B=at['fight_boss']; P('Roar_0',B+.1,.7); P('SwishHeavy_1',B+1.2,1.0,.3); P('SwishHeavy_0',B+1.7,1.0,.7); P('Parry',B+2.9,.6); P('SwishHeavy_0',B+2.75,.8)
P('Growl_0',at['stand']+.8,.5,.3); P('Moan_0',at['stand']+1.8,.35,.7); P('Growl_2',at['stand']+2.6,.55,.6); P('SwishHeavy_1',at['stand']+2.8,.6); P('Parry',at['stand']+3.5,.5); P('Roar_1',at['stand']+4.3,.7); P('SpellChime',at['wear']+1.8,.35); P('HowlFar',TITLE[0]+1.4,.9)
for n,t in NAR: put(V,rd(S+'/tts/out/%s.wav'%n),t,1.0)
M=verb(M,2.4,.22,.03,4500)[:len(M)]; e=np.abs(V).max(1); k=n_(.05); e=np.convolve(e,np.ones(k)/k,'same')[:len(V)]; e=filt(e,None,2.0)[:len(V)]; d=1/(1+5.0*np.clip(e,0,None))
rms=lambda x: np.sqrt((x**2).mean()); print('rms',rms(M),rms(X),rms(V))
Y=M*(.115/rms(M))*d[:,None]*.80+X*(.095/rms(X))*(.5+.5*d[:,None])+V*(.115/rms(V[e>.02]))*1.25; Y=Y[:n_(END)]; f=n_(1.2); Y[-f:]*=np.linspace(1,0,f)[:,None]; g=1.0/np.percentile(np.abs(Y),99.9)*.80; Y=np.tanh(Y*g); Y*=.93/np.abs(Y).max(); w=wave.open(S+'/film/mix.wav','wb'); w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((Y*32767).astype('<i2').tobytes()); w.close(); print('mix',len(Y)/SR,'rms dB',20*np.log10(rms(Y)))
