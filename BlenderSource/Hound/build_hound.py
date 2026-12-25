import bpy,sys,math,time
import numpy as np, openvdb
from mathutils import Vector,Quaternion,Matrix
OUT=sys.argv[-1]; LODF=1.0 if 'hero' in OUT else .42; RS=1 if LODF==1 else 1.5; T=time.time(); rng=np.random.default_rng(7)
bpy.ops.wm.read_factory_settings(use_empty=True)
P=lambda f,x,z: np.array([x,-f,z],float)
# ---- primitives: (a,b,ra,rb,(sx,sy,sz) squash)
def both(L): 
    o=[]
    for a,b,ra,rb in L: o+= [(a,b,ra,rb),(a*[-1,1,1],b*[-1,1,1],ra,rb)]
    return o
body=[(P(-.60,0,.86),P(-.10,0,.86),.150,.150),(P(-.10,0,.85),P(.34,0,.82),.155,.200),(P(.30,0,.98),P(.52,0,.98),.13,.125),(P(.40,0,.80),P(.50,0,.86),.17,.14),(P(.46,0,.97),P(.80,0,1.19),.150,.108),(P(.50,0,.86),P(.76,0,1.09),.11,.075),
 (P(-.70,0,.90),P(-.93,0,.76),.050,.062),(P(-.93,0,.76),P(-1.10,0,.53),.062,.056),(P(-1.10,0,.53),P(-1.20,0,.34),.056,.015)]
body+=both([(P(.34,.115,.88),P(.38,.150,.70),.095,.095),(P(.38,.150,.70),P(.27,.155,.50),.090,.060),(P(.27,.155,.50),P(.33,.150,.23),.052,.036),(P(.33,.150,.23),P(.355,.150,.075),.036,.036),
 (P(-.55,.09,.82),P(-.47,.135,.62),.135,.105),(P(-.50,.135,.66),P(-.40,.145,.47),.105,.066),(P(-.40,.145,.47),P(-.68,.140,.285),.058,.036),(P(-.68,.140,.285),P(-.63,.140,.075),.036,.034)])
def paw(f0,s,xc,zk):
    o=[(P(f0-.01,s*xc,.085),P(f0+.02,s*xc,.045),.038,.036),(P(f0-.015,s*xc,.030),P(f0+.03,s*xc,.030),.028,.030)]
    for k in range(4):
        dx=(k-1.5)*.025; fr=f0+.092-.016*abs(k-1.5); o+=[(P(f0+.03,s*xc+dx*.7,.042),P(fr-.02,s*xc+dx,.040),.021,.0205),(P(fr-.02,s*xc+dx,.036),P(fr,s*xc+dx*1.05,.024),.0195,.0165)]
    return o
head=[(P(.80,0,1.20),P(.90,0,1.245),.100,.100),(P(.93,0,1.262),P(1.00,0,1.232),.082,.062),(P(.98,0,1.215),P(1.205,0,1.176),.060,.030),(P(1.00,0,1.245),P(1.21,0,1.198),.034,.024),(P(1.212,0,1.188),P(1.228,0,1.188),.023,.018)]
head+=both([(P(.86,.060,1.20),P(.955,.052,1.175),.058,.044),(P(1.00,.038,1.262),P(.93,.060,1.288),.017,.024),(P(1.00,.038,1.200),P(1.19,.024,1.166),.028,.024)])
jaw=[(P(.90,0,1.128),P(1.04,0,1.128),.042,.034),(P(1.04,0,1.128),P(1.185,0,1.126),.034,.021)]+both([(P(.88,.042,1.150),P(1.15,.015,1.124),.026,.015)])
def field(prims,X,Y,Z,k):
    d=None
    for a,b,ra,rb in prims:
        ab=b-a; L=ab@ab+1e-9; t=np.clip(((X-a[0])*ab[0]+(Y-a[1])*ab[1]+(Z-a[2])*ab[2])/L,0,1)
        q=np.sqrt((X-a[0]-t*ab[0])**2+(Y-a[1]-t*ab[1])**2+(Z-a[2]-t*ab[2])**2)-(ra+(rb-ra)*t)
        if d is None: d=q
        else: h=np.clip(k-np.abs(d-q),0,None)/k; d=np.minimum(d,q)-h*h*k*.25
    return d
def surf(prims,lo,hi,res,k,mod=None):
    lo=np.array(lo,float); n=np.ceil((np.array(hi)-lo)/res).astype(int); g=[(lo[i]+np.arange(n[i])*res).astype(np.float32) for i in range(3)]
    X,Y,Z=np.meshgrid(*g,indexing='ij',sparse=True); d=field(prims,X,Y,Z,k)
    if mod: d=mod(d,X,Y,Z)
    d=np.clip(np.broadcast_to(d,n),-3*res,3*res).astype(np.float32); gr=openvdb.FloatGrid(3*res); gr.copyFromArray(d,tolerance=0); v,q=gr.convertToQuads(0.0); return v*res+lo,q[:,::-1]
def eyes_mod(d,X,Y,Z):
    for s in (-1,1):
        c=P(1.012,s*.050,1.236); e=np.sqrt((X-c[0])**2+((Y-c[1]))**2+((Z-c[2])*1.35)**2)-.0165; h=np.clip(.012-np.abs(d+e),0,None)/.012; d=np.maximum(d,-e)+h*h*.003
        n=P(1.244,s*.010,1.186); e=np.sqrt((X-n[0])**2+(Y-n[1])**2+(Z-n[2])**2)-.0065; d=np.maximum(d,-e)
    for s in (-1,1):
        a=P(1.045,s*.024,1.249);b=P(.970,s*.068,1.268);ab=b-a;t=np.clip(((X-a[0])*ab[0]+(Y-a[1])*ab[1]+(Z-a[2])*ab[2])/(ab@ab),0,1);q=np.sqrt((X-a[0]-t*ab[0])**2+(Y-a[1]-t*ab[1])**2+(Z-a[2]-t*ab[2])**2)-.0135;h=np.clip(.010-np.abs(d-q),0,None)/.010;d=np.minimum(d,q)-h*h*.0025
    m=np.maximum(np.abs(X)-.034,np.maximum(np.maximum(-Y-1.20,Y+.95),np.abs(Z-1.146)-.016)); return np.maximum(d,-m)
V=[];F=[];K=[];BN=[];NR=[];n0=0   # verts, faces, kind(u,v), fixed bone, normals
def add(v,f,kind,bone=None,nr=None):
    global n0
    v=np.asarray(v,float); V.append(v); F.extend([[int(i)+n0 for i in q] for q in f]); K.append(kind if np.ndim(kind)==2 else np.tile(kind,(len(v),1))); BN.extend([bone]*len(v)); NR.append(nr if nr is not None else np.zeros((len(v),3))); n0+=len(v)
# atlas rows (v): fur .1, belly .3, skin .5, tooth .7, mouth .9 ; u = value
def norms(v,f):
    f=np.asarray(f); a=v[f[:,0]];b=v[f[:,1]];c=v[f[:,2]];d=v[f[:,3]]; n=np.cross(c-a,d-b); o=np.zeros_like(v)
    for i in range(4): np.add.at(o,f[:,i],n)
    return o/np.maximum(np.linalg.norm(o,axis=1,keepdims=True),1e-12)
bv,bf=surf(body,(-.36,-.72,-.02),(.36,1.26,1.32),.0175*RS,.075); hv,hf=surf(head,(-.16,-1.28,1.04),(.16,-.72,1.40),.0060*(1.25 if RS>1 else 1),.030,eyes_mod); jv,jf=surf(jaw,(-.10,-1.23,1.05),(.10,-.82,1.20),.0065*(1.2 if RS>1 else 1),.022)
PAW=[(surf(paw(f0,s,xc,0),(s*xc-.09,-f0-.14,-.01),(s*xc+.09,-f0+.08,.14),.0062*RS,.012),b+('L' if s>0 else 'R')) for f0,xc,b in ((.355,.150,'FPaw_'),(-.63,.140,'HPaw_')) for s in (-1,1)]
bn=norms(bv,bf); hn=norms(hv,hf); jn=norms(jv,jf)
if (bn[np.argmax(bv[:,2])][2]<0): bf=bf[:,::-1];hf=hf[:,::-1];jf=jf[:,::-1]; bn=-bn;hn=-hn;jn=-jn
print('surf',len(bv),len(hv),len(jv),round(time.time()-T))
def tone(v,n): # belly/chest/inner lighter
    f=-v[:,1]; low=np.clip(-n[:,2]*.8+.1,0,1)*(v[:,2]>.35); return low
def furuv(v,n,base): t=tone(v,n); return np.column_stack([np.clip(base+.10*rng.random(len(v)),0,1),np.where(t>.45,.3,.1)])
add(bv,bf,furuv(bv,bn,.12),None,bn)
f=-hv[:,1]; k=furuv(hv,hn,.10); nose=(f>1.218)&(hv[:,2]>1.174); k[nose]=(.10,.5); mouth=(np.abs(hv[:,0])<.0325)&(f<1.199)&(f>.951)&(hv[:,2]<1.163)&(hv[:,2]>1.129)&(hn[:,2]<.6); k[mouth]=(.4,.9)
sock=np.min([np.linalg.norm(hv-P(1.012,s*.050,1.236),axis=1) for s in (-1,1)],axis=0)<.026; k[sock]=(.02,.5); add(hv,hf,k,'Head',hn)
k=furuv(jv,jn,.22); k[(jn[:,2]>.55)&(np.abs(jv[:,0])<.035)]=(.35,.9); k[-jv[:,1]>1.185]=(.12,.5); add(jv,jf,k,'Jaw',jn)
for (pv,pf),b in PAW:
    pn=norms(pv,pf)
    if pn[np.argmax(pv[:,2])][2]<0: pf=pf[:,::-1]; pn=-pn
    add(pv,pf,np.column_stack([np.clip(.14+.12*rng.random(len(pv))-.1*(pv[:,2]<.02),0,1),np.full(len(pv),.1)]),b,pn); PAWS=globals().setdefault('PAWS',[]); PAWS.append((pv,pf,pn,b))
def lathe(path,rad,kind,bone,seg=8):
    path=np.array(path); vs=[];fs=[]; m=len(path)
    for i in range(m):
        t=path[min(i+1,m-1)]-path[max(i-1,0)]; t/=np.linalg.norm(t); u=np.cross(t,[1,0,0.01]); u/=np.linalg.norm(u); w=np.cross(t,u)
        for j in range(seg): a=2*math.pi*j/seg; vs.append(path[i]+rad[i]*(math.cos(a)*u+math.sin(a)*w))
    for i in range(m-1):
        for j in range(seg): fs.append([i*seg+j,(i+1)*seg+j,(i+1)*seg+(j+1)%seg,i*seg+(j+1)%seg])
    vs=np.array(vs); nn=vs-np.repeat(path,seg,axis=0); nn/=np.maximum(np.linalg.norm(nn,axis=1,keepdims=True),1e-9); add(vs,fs,kind,bone,nn)
def tooth(base,tip,r,bone):
    base=np.array(base);tip=np.array(tip); bend=np.array([0,.25*np.linalg.norm(tip-base),0]); path=[base+(tip-base)*t+bend*t*t*.5 for t in (0,.35,.7,1)]; lathe(path,[r,r*.82,r*.45,.0004],np.array((.75,.7)),bone,7)
for s in (-1,1):
    tooth(P(1.180,s*.027,1.158),P(1.186,s*.030,1.102),.0085,'Head'); tooth(P(1.166,s*.019,1.128),P(1.172,s*.024,1.176),.0075,'Jaw')
    for i in range(6): fr=1.150-i*.030; tooth(P(fr,s*(.030+.0025*i),1.158),P(fr,s*(.031+.0025*i),1.136-.006*(i==3)),.0065,'Head'); tooth(P(fr-.012,s*(.022+.0025*i),1.132),P(fr-.012,s*(.025+.0025*i),1.153),.006,'Jaw')
    for i in range(3): tooth(P(1.204-.004*i,s*(.005+.0075*i),1.156),P(1.208-.004*i,s*(.005+.0075*i),1.140),.0038,'Head'); tooth(P(1.186-.004*i,s*(.004+.006*i),1.132),P(1.189-.004*i,s*(.004+.006*i),1.147),.0034,'Jaw')
    for fx,zz,xc in ((.440,.026,.150),(-.545,.026,.140)):
        for i in range(4): dx=(i-1.5)*.0262; q=P(fx-.016*abs(i-1.5),s*xc+dx,zz); lathe([q,q+P(.022,0,-.004),q+P(.040,0,-.022)],[.008,.006,.0005],np.array((.12,.5)),('FPaw_' if fx>0 else 'HPaw_')+('L' if s>0 else 'R'),6)
    # ears
    e=P(.865,s*.068,1.315); tip=P(.835,s*.100,1.418); vs=[];fs=[];kk=[]; NN=9
    for i in range(6):
        t=i/5; c=e+(tip-e)*t; ww=.058*(1-t**1.5)**.9+.001
        for j in range(NN):
            a=math.radians(-115+230*j/(NN-1)); vs.append(c+np.array([math.sin(a)*ww*1.0+s*math.cos(a)*ww*.15,math.cos(a)*ww*.62,0]))
    for i in range(5):
        for j in range(NN-1): fs.append([i*NN+j,i*NN+j+1,(i+1)*NN+j+1,(i+1)*NN+j])
    vs=np.array(vs); cc=np.repeat([e+(tip-e)*i/5 for i in range(6)],NN,axis=0); on=vs-cc; on/=np.maximum(np.linalg.norm(on,axis=1,keepdims=True),1e-9); add(vs,fs,np.array((.2,.1)),'Ear_'+('L' if s>0 else 'R'),on); ce=(vs-cc)*.86+cc-np.array([0,.002,0]); add(ce,[q[::-1] for q in fs],np.array((.18,.5)),'Ear_'+('L' if s>0 else 'R'),-on)
lathe([P(.96,0,1.146),P(1.04,0,1.151),P(1.12,0,1.148),P(1.165,0,1.143)],[.016,.020,.017,.004],np.array((.75,.9)),'Jaw',10)
# ---- fur tufts
def tufts(v,fq,n,count,lenf,bone):
    count=int(count*LODF)
    fq=np.asarray(fq); c=v[fq].mean(1); ar=np.linalg.norm(np.cross(v[fq[:,2]]-v[fq[:,0]],v[fq[:,3]]-v[fq[:,1]]),axis=1); L=lenf(c,n[fq].mean(1)); p=ar*np.where(L>0,1/np.maximum(L,.02)**.9,0); p/=p.sum(); ix=rng.choice(len(fq),count,p=p)
    w=rng.dirichlet(np.ones(4),count); root=(v[fq[ix]]*w[...,None]).sum(1); nn=n[fq[ix]].mean(1); nn/=np.linalg.norm(nn,axis=1,keepdims=True); l=L[ix]*rng.uniform(.65,1.25,count)
    fr=-root[:,1]; flow=np.tile([0,1.0,-.35],(count,1)); leg=root[:,2]<.60; flow[leg]=[0,.25,-1]; tail=fr<-.78; flow[tail]=[0,.55,-.75]; hd=fr>.80; flow[hd]=[0,1,.12]; flow[:,0]+=np.sign(root[:,0])*np.where(hd,.35,.05); flow+=rng.normal(0,.16,flow.shape)
    flow-=nn*(flow*nn).sum(1,keepdims=True); flow/=np.maximum(np.linalg.norm(flow,axis=1,keepdims=True),1e-6); side=np.cross(nn,flow); lift=np.where(hd&(l<.045),1.5,1)*np.where(hd,.30,np.where(leg,.30,.48))*rng.uniform(.6,1.3,count)
    W=np.clip(l*.20,.0040,.017)*(1 if LODF==1 else 1.45); t=tone(root,nn)>.45; vs=np.empty((count,5,3)); 
    for i,(s_,wd) in enumerate(((0,-1),(0,1),(.5,-.72),(.5,.72),(1,0))):
        q=root-nn*np.minimum(.006,l*.10)[:,None]+flow*(l*s_)[:,None]+nn*(l*lift*(s_-.45*s_*s_))[:,None]+np.array([0,0,-1])*(l*s_*s_*.18*np.where(hd,.15,1))[:,None]; vs[:,i]=q+side*(W*wd)[:,None]
    b=np.arange(count)[:,None]*5; fs=np.vstack([np.hstack([b,b+1,b+3,b+2])]).tolist()+np.hstack([b+2,b+3,b+4]).tolist()
    val=np.array([.05,.05,.38,.38,.92]); u=np.clip(val[None]*rng.uniform(.65,1.08,(count,1)),0,.97); k=np.dstack([u,np.repeat(np.where(t,.3,.1)[:,None],5,1)]).reshape(-1,2); nrm=np.repeat(nn+flow*.25,5,axis=0); nrm/=np.linalg.norm(nrm,axis=1,keepdims=True); add(vs.reshape(-1,3),fs,k,bone,nrm)
def Lb(c,n):
    f=-c[:,1]; z=c[:,2]; L=np.full(len(c),.060); L=np.where((f>.30)&(z>.72),.115,L); L=np.where((f>.55)&(z>.9),.120,L); L=np.where((np.abs(c[:,0])<.07)&(n[:,2]>.6),L*1.12,L); L=np.where(f<-.74,.115,L); L=np.where((z<.62)&(z>.45),.050,L); L=np.where(z<=.45,.040,L); L=np.where(z<.12,.026,L); return L
def Lh(c,n):
    f=-c[:,1]; L=np.where(f<.86,.090,np.where(f<.92,.062,np.where(f<.98,.036,np.where(f<1.06,.022,.013)))); L=np.where((np.abs(c[:,0])>.045)&(f<.96)&(c[:,2]<1.24),.085,L); L=np.where(f>1.205,0,L); ed=np.min([np.linalg.norm(c-P(1.012,s*.050,1.236),axis=1) for s in (-1,1)],axis=0); L=np.where(ed<.029,0,L); return np.where((c[:,2]<1.165)&(f>.93)&(np.abs(c[:,0])<.036),0,L)
def Lj(c,n): return np.where((n[:,2]>.3)|(-c[:,1]>1.10),0,np.where(-c[:,1]<.99,.050,.014))
tufts(bv,bf,bn,11000,Lb,None); tufts(hv,hf,hn,5200,Lh,'Head'); tufts(jv,jf,jn,350,Lj,'Jaw')
for pv,pf,pn,b in PAWS: tufts(pv,pf,pn,160,lambda c,n: np.where((c[:,2]>.045)&(n[:,2]>-.2),.022,0),b)
print('fur',n0,len(F),round(time.time()-T))
V=np.vstack(V);K=np.vstack(K);NR=np.vstack(NR)
HB={'Head','Jaw','Ear_L','Ear_R'}
def warp(v):
    v=np.atleast_2d(np.array(v,float)).copy(); f=-v[:,1]; m=np.clip((f-.99)/.22,0,1); v[:,0]*=1+.12*np.clip((f-.99)/.06,0,1); f=np.where(f>.99,.99+(f-.99)*.74,f); c=P(.84,0,1.20); v[:,1]=-f; v[:,2]=np.where(m>0,1.17+(v[:,2]-1.17)*(1+.12*m),v[:,2]); return c+(v-c)*1.17
hm=np.array([b in HB for b in BN]); V[hm]=warp(V[hm])
# ---- armature
J={'Root':(None,P(0,0,0),P(.2,0,0)),'Hips':('Root',P(-.55,0,.86),P(-.20,0,.88)),'Spine':('Hips',P(-.20,0,.88),P(.12,0,.88)),'Chest':('Spine',P(.12,0,.88),P(.46,0,.95)),'Neck':('Chest',P(.46,0,.95),P(.82,0,1.20)),'Head':('Neck',P(.82,0,1.20),P(1.22,0,1.19)),'Jaw':('Head',P(.90,0,1.150),P(1.18,0,1.125)),
'Tail1':('Hips',P(-.68,0,.90),P(-.93,0,.76)),'Tail2':('Tail1',P(-.93,0,.76),P(-1.10,0,.53)),'Tail3':('Tail2',P(-1.10,0,.53),P(-1.20,0,.34))}
for s,n in ((1,'L'),(-1,'R')):
    J.update({'Ear_'+n:('Head',P(.865,s*.068,1.315),P(.845,s*.098,1.45)),'FUp_'+n:('Chest',P(.37,s*.14,.78),P(.27,s*.155,.50)),'FLo_'+n:('FUp_'+n,P(.27,s*.155,.50),P(.33,s*.15,.22)),'FPast_'+n:('FLo_'+n,P(.33,s*.15,.22),P(.35,s*.15,.06)),'FPaw_'+n:('FPast_'+n,P(.35,s*.15,.06),P(.46,s*.152,.03)),
    'HUp_'+n:('Hips',P(-.53,s*.12,.80),P(-.40,s*.145,.47)),'HLo_'+n:('HUp_'+n,P(-.40,s*.145,.47),P(-.68,s*.14,.285)),'HMeta_'+n:('HLo_'+n,P(-.68,s*.14,.285),P(-.63,s*.14,.065)),'HPaw_'+n:('HMeta_'+n,P(-.63,s*.14,.065),P(-.51,s*.142,.03))})
for n in ('Jaw','Ear_L','Ear_R'): J[n]=(J[n][0],warp(J[n][1])[0],warp(J[n][2])[0])
ad=bpy.data.armatures.new('HoundRig'); arm=bpy.data.objects.new('HoundRig',ad); sc=bpy.context.scene; sc.collection.objects.link(arm); bpy.context.view_layer.objects.active=arm; bpy.ops.object.mode_set(mode='EDIT')
for n,(p,a,b) in J.items(): e=ad.edit_bones.new(n); e.head=Vector(a); e.tail=Vector(b); e.parent=ad.edit_bones[p] if p else None
bpy.ops.object.mode_set(mode='OBJECT')
RAD=dict(Hips=.15,Spine=.15,Chest=.19,Neck=.13,Tail1=.06,Tail2=.06,Tail3=.04,FUp=.085,FLo=.045,FPast=.035,FPaw=.035,HUp=.11,HLo=.05,HMeta=.035,HPaw=.035); wb=[n for n in J if n.split('_')[0] in RAD]; D=np.empty((len(V),len(wb)))
for i,n in enumerate(wb): _,a,b=J[n]; ab=b-a; t=np.clip((V-a)@ab/(ab@ab),0,1); D[:,i]=np.linalg.norm(V-(a+t[:,None]*ab),axis=1)-RAD[n.split('_')[0]]
Wt=np.exp(-(D-D.min(1,keepdims=True))/.028); Wt[Wt<.04]=0
for i,n in enumerate(wb):   # legs only pull their own side
    if n.endswith('_L'): Wt[V[:,0]<0,i]=0
    if n.endswith('_R'): Wt[V[:,0]>0,i]=0
# tufts follow their root
Wt/=np.maximum(Wt.sum(1,keepdims=True),1e-9)
# ---- mesh
me=bpy.data.meshes.new('Hound'); me.from_pydata(V.tolist(),[],F); me.update(); ob=bpy.data.objects.new('Hound',me); sc.collection.objects.link(ob); uv=me.uv_layers.new(name='UVMap'); li=np.empty(len(me.loops),np.int32); me.loops.foreach_get('vertex_index',li); uv.data.foreach_set('uv',K[li].astype(np.float32).ravel())
for n in J: ob.vertex_groups.new(name=n)
fix=np.array([b or '' for b in BN]); 
for n in set(BN)-{None}: ob.vertex_groups[n].add(np.where(fix==n)[0].tolist(),1,'REPLACE')
fr=np.where(fix=='')[0]; bl=np.clip((-V[:,1]-.72)/.14,0,1)*(V[:,2]>1.0)
for i,n in enumerate(wb):
    g=ob.vertex_groups[n]; 
    for q in np.round(np.unique(np.round(Wt[fr,i],2)),2):
        if q>0: g.add(fr[np.round(Wt[fr,i],2)==q].tolist(),float(q),'REPLACE')
me.polygons.foreach_set('use_smooth',np.ones(len(me.polygons),bool)); me.normals_split_custom_set_from_vertices(NR.tolist())
m1=bpy.data.materials.new('Wolf'); m2=bpy.data.materials.new('WolfEyes'); me.materials.append(m1)
A=256; img=np.ones((A,A,4),np.float32); u=np.linspace(0,1,A)[None,:,None]; yy=(np.arange(A)/A); 
def ramp(cs): cs=np.array(cs)/255; x=np.linspace(0,1,len(cs)); return np.stack([np.interp(u[0,:,0],x,cs[:,i]) for i in range(3)],1)
for lo,hi,cs in ((0,.2,[(20,21,26),(34,35,42),(56,58,68),(96,100,112),(140,145,156)]),(.2,.4,[(44,42,44),(66,63,64),(98,94,92),(140,134,128),(176,170,160)]),(.4,.6,[(10,10,12),(34,28,30),(70,52,54)]),(.6,.8,[(140,120,86),(206,192,158),(236,228,204)]),(.8,1.01,[(26,6,8),(74,18,20),(134,50,52)])): r_=(yy>=lo)&(yy<hi); img[r_,:,:3]=ramp(cs)[None]
im=bpy.data.images.new('alb',A,A); im.pixels.foreach_set(img.ravel()); im.filepath_raw=OUT+'/Hound_albedo.png'; im.file_format='PNG'; im.save()
n=m1.node_tree if m1.use_nodes else None
m1.use_nodes=True; nt=m1.node_tree; tn=nt.nodes.new('ShaderNodeTexImage'); tn.image=im; nt.links.new(tn.outputs[0],nt.nodes['Principled BSDF'].inputs['Base Color']); nt.nodes['Principled BSDF'].inputs['Roughness'].default_value=.72
m2.use_nodes=True; em=m2.node_tree.nodes['Principled BSDF']; E=128; Y,X=np.mgrid[0:E,0:E]/(E-1)*2-1; d=np.hypot(X,Y); an=np.arctan2(Y,X); ei=np.ones((E,E,4),np.float32); ir=np.array([1.0,.62,.12])*(1.15-.75*np.clip(d,0,1))[...,None]*(1+.18*np.sin(an*31))[...,None]; ir=np.where((np.hypot(X,Y)<.27)[...,None],.004,ir); ir=np.where((d>.80)[...,None],np.array([.10,.05,.02]),ir); ei[...,:3]=np.clip(ir,0,1)
ie=bpy.data.images.new('eye',E,E); ie.pixels.foreach_set(ei.ravel()); ie.filepath_raw=OUT+'/Hound_eyes.png'; ie.file_format='PNG'; ie.save(); tn=m2.node_tree.nodes.new('ShaderNodeTexImage'); tn.image=ie; m2.node_tree.links.new(tn.outputs[0],em.inputs['Base Color']); m2.node_tree.links.new(tn.outputs[0],em.inputs['Emission Color']); em.inputs['Emission Strength'].default_value=1.2; em.inputs['Roughness'].default_value=.1
for s in (-1,1):
    r=.0185; bpy.ops.mesh.primitive_uv_sphere_add(segments=20,ring_count=14,radius=r,location=(0,0,0)); e=bpy.context.object; look=Vector((s*.55,-1,.05)).normalized(); q=Vector((0,-1,0)).rotation_difference(look); uvl=e.data.uv_layers.active; uvl.name='UVMap'
    for lp in e.data.loops: v=e.data.vertices[lp.vertex_index].co; uvl.data[lp.index].uv=(.5+v.x/(2*r)*1.15,.5+v.z/(2*r)*1.15) if v.y<0 else (.01,.01)
    c=Vector(P(1.004,s*.0455,1.236)); 
    for v in e.data.vertices: v.co=Vector(warp(np.array(q@v.co+c))[0])
    e.data.polygons.foreach_set('use_smooth',np.ones(len(e.data.polygons),bool)); e.data.materials.append(m2); e.vertex_groups.new(name='Head').add(range(len(e.data.vertices)),1,'REPLACE'); bpy.ops.object.select_all(action='DESELECT'); e.select_set(True); ob.select_set(True); bpy.context.view_layer.objects.active=ob; bpy.ops.object.join()
ob.parent=arm; md=ob.modifiers.new('Armature','ARMATURE'); md.object=arm; print('mesh',len(ob.data.vertices),sum(len(p.vertices)-2 for p in ob.data.polygons),round(time.time()-T))
# ---- animation : deg pitch(+ nose down / leg back), yaw, roll per bone
R3={b.name:b.matrix_local.to_3x3().to_quaternion() for b in ad.bones}; ax=[Vector((1,0,0)),Vector((0,0,1)),Vector((0,1,0))]; arm.animation_data_create()
def clip(name,n,fn):
    ac=bpy.data.actions.new(name); arm.animation_data.action=ac; ac.use_fake_user=True
    for fr_ in range(0,n+1,1 if n<30 else 2):
        d=fn(fr_/n); 
        for pb in arm.pose.bones:
            pb.rotation_mode='QUATERNION'; r=d.get(pb.name,(0,0,0)); r=r if isinstance(r,tuple) else (r,0,0); q=Quaternion()
            for a,v in zip(ax,r): q=Quaternion(a,math.radians(v))@q
            b=R3[pb.name]; pb.rotation_quaternion=b.inverted()@q@b; pb.keyframe_insert('rotation_quaternion',frame=fr_)
        loc=Vector(d.get('loc',(0,0,0))); rb=arm.pose.bones['Root']; rb.location=R3['Root'].inverted()@Vector((loc[1],-loc[0],loc[2])); rb.keyframe_insert('location',frame=fr_)
S=math.sin; PI=math.pi; C=math.cos
def ks(t,pts):
    for (a,va),(b,vb) in zip(pts,pts[1:]):
        if t<=b: k=(t-a)/(b-a); k=k*k*(3-2*k); return va+(vb-va)*max(0,k)
    return pts[-1][1]
def idle(t):
    w=2*PI*t; return dict(Chest=1.2*S(w),Neck=(2+2*S(w+.6),5*S(w),0),Head=(3-2*S(w+.9),4*S(w+.4),0),Jaw=2+2*S(2*w),Tail1=(0,8*S(w),0),Tail2=(0,9*S(w-.7),0),Tail3=(0,10*S(w-1.4),0),Ear_L=(0,0,6*max(0,S(3*w))),Ear_R=(0,0,-6*max(0,S(3*w+2))),loc=(0,0,-.004+.004*S(w)))
def leg(d,s,ph,Af,Ah,pf,pg,ff,fh):
    w=2*PI*pf; a=S(w); sw=max(0,C(w)); d['FUp_'+s]=-Af*a; d['FLo_'+s]=ff*sw; d['FPast_'+s]=ff*.8*sw; d['FPaw_'+s]=-ff*.3*sw
    w=2*PI*pg; a=S(w); sw=max(0,C(w)); d['HUp_'+s]=-Ah*a-fh*.45*sw; d['HLo_'+s]=fh*sw; d['HMeta_'+s]=-fh*.9*sw; d['HPaw_'+s]=fh*.5*sw
def walk(t):
    w=2*PI*t; d=dict(Hips=(0,3*S(w),2*S(w)),Chest=(1.5*S(2*w),-4*S(w),0),Neck=(9+2*S(2*w),0,0),Head=(-2-2*S(2*w),0,0),Tail1=(10,7*S(w),0),Tail2=(0,8*S(w-.8),0),Jaw=3,loc=(0,0,-.012+.010*S(2*w))); leg(d,'L',0,22,20,t+.25,t,42,30); leg(d,'R',0,22,20,t+.75,t+.5,42,30); return d
def run(t):
    w=2*PI*t; g=S(w); d=dict(Root=(-5*S(w+.5),0,0),Hips=(-12*g,0,0),Spine=(11*g,0,0),Chest=(9*g,0,0),Neck=(16-10*g,0,0),Head=(-14+3*g,0,0),Tail1=(-46+10*g,0,0),Tail2=(-14+12*S(w-.8),0,0),Tail3=(-8,0,0),Jaw=9+5*g,Ear_L=(28,0,0),Ear_R=(28,0,0),loc=(0,0,.045+.075*S(w+1.9))); leg(d,'L',0,46,44,t+.52,t+.02,70,48); leg(d,'R',0,46,44,t+.62,t+.12,70,48); return d
def attack(t):
    b=ks(t,[(0,0),(.28,1),(.48,-1),(.66,-.7),(1,0)]); j=ks(t,[(0,4),(.28,24),(.44,38),(.53,1),(.66,10),(1,2)]); l=ks(t,[(0,0),(.28,-.16),(.50,.42),(.70,.25),(1,0)]); u=ks(t,[(0,0),(.28,1),(.5,0),(1,0)]); s=max(0,-b)
    d=dict(Root=(9*u-9*s,0,0),Spine=(-4*b,0,0),Neck=(16*u+14*s,0,0),Head=(-14*u-10*s,0,ks(t,[(0,0),(.5,14),(.62,-16),(.75,10),(1,0)])),Jaw=j,Ear_L=(30*(u+s),0,0),Ear_R=(30*(u+s),0,0),Tail1=(-30*s,0,0),loc=(l,0,-.10*u+.10*S(PI*min(1,max(0,(t-.28)/.38)))))
    for q in 'LR': d['FUp_'+q]=-18*u-46*s; d['FLo_'+q]=34*u+28*s; d['FPast_'+q]=-10*u+30*s; d['HUp_'+q]=-22*u+34*s; d['HLo_'+q]=34*u-22*s; d['HMeta_'+q]=-24*u+14*s
    return d
def hit(t):
    b=ks(t,[(0,0),(.22,1),(1,0)]); d=dict(Root=(-8*b,0,8*b),Spine=(5*b,-8*b,0),Neck=(-22*b,24*b,0),Head=(10*b,18*b,12*b),Jaw=22*b,Tail1=(26*b,0,0),Ear_L=(35*b,0,0),Ear_R=(35*b,0,0),loc=(-.14*b,0,-.03*b))
    for q in 'LR': d['FUp_'+q]=-20*b; d['FLo_'+q]=30*b; d['HUp_'+q]=-14*b; d['HLo_'+q]=20*b; d['HMeta_'+q]=-14*b
    return d
def death(t):
    b=ks(t,[(0,0),(.30,.35),(.62,1),(1,1)]); r=ks(t,[(0,0),(.25,.06),(.66,1),(.74,.965),(.82,1),(1,1)]); h=ks(t,[(0,0),(.2,1),(.6,.2),(1,.1)])
    d=dict(Root=(0,0,86*r),Neck=(-20*h+18*b,-10*b,0),Head=(-10*h+10*b,-6*b,0),Jaw=30*h+14*b,Tail1=(24*b,0,0),Tail2=(-10*b,0,0),Spine=(6*b,0,0),loc=(0,.05*r,.155*r-.10*S(PI*min(1,t/.6))*(1-r)))
    for i,q in enumerate('LR'): d['FUp_'+q]=(-24+18*i)*b; d['FLo_'+q]=(26+16*i)*b; d['FPast_'+q]=26*b; d['HUp_'+q]=(12-26*i)*b; d['HLo_'+q]=(6+14*i)*b
    return d
def howl(t):
    h=ks(t,[(0,0),(.10,-.25),(.30,1),(.80,1),(1,0)]); hh=max(0,h); tr=S(2*PI*t*17)*.8*hh; d=dict(Root=(-6*hh,0,0),Spine=(-5*hh,0,0),Chest=(-9*hh,0,0),Neck=(-30*h,0,tr*.6),Head=(-34*h+tr,0,0),Jaw=ks(t,[(0,0),(.22,6),(.34,31),(.62,27),(.78,20),(.88,3),(1,0)])+tr,Ear_L=(48*hh,0,0),Ear_R=(48*hh,0,0),Tail1=(16*hh,6*S(4*PI*t),0),loc=(0,0,-.015*hh))
    for q in 'LR': d['FUp_'+q]=13*hh; d['FLo_'+q]=2*hh; d['HUp_'+q]=-6*hh; d['HLo_'+q]=16*hh; d['HMeta_'+q]=-6*hh
    return d
def leap(t):
    c=ks(t,[(0,0),(.24,1),(.38,0),(.80,0),(.88,.8),(1,0)]); a=ks(t,[(0,0),(.24,0),(.42,1),(.62,1),(.82,0),(1,0)]); p=ks(t,[(0,0),(.24,6),(.42,-20),(.66,10),(.84,8),(1,0)])
    d=dict(Root=(p,0,0),Spine=(-6*a+5*c,0,0),Neck=(10*c+10*a,0,0),Head=(-8*c-6*a,0,0),Jaw=6+22*a,Ear_L=(32*(a+c),0,0),Ear_R=(32*(a+c),0,0),Tail1=(-44*a,0,0),Tail2=(-14*a,0,0),loc=(0,0,-.17*c))
    for i,q in enumerate('LR'): d['FUp_'+q]=-24*c-(58-10*i)*a; d['FLo_'+q]=48*c+22*a; d['FPast_'+q]=-20*c+26*a; d['HUp_'+q]=-30*c+(50-8*i)*a; d['HLo_'+q]=46*c-24*a; d['HMeta_'+q]=-34*c+18*a
    return d
for n,fr_,fn in (('Idle',60,idle),('Walk',32,walk),('Run',15,run),('Attack',28,attack),('Hit',14,hit),('Death',44,death),('Howl',130,howl),('Leap',36,leap)): clip(n,fr_,fn)
sc.render.fps=30; bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); arm.select_set(True); bpy.context.view_layer.objects.active=arm; arm.animation_data.action=bpy.data.actions['Idle']
bpy.ops.export_scene.fbx(filepath=OUT+'/Hound.fbx',use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0,path_mode='STRIP',mesh_smooth_type='OFF',apply_scale_options='FBX_SCALE_ALL'); bpy.ops.wm.save_as_mainfile(filepath=OUT+'/Hound.blend'); print('WOLF',round(time.time()-T))
