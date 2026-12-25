import bpy,sys,os,glob
a=sys.argv[sys.argv.index('--')+1:]; S,OUT=a[0],a[1]; still=[int(x) for x in a[2:]]
exec(open(S+'/edl.py').read()); FD=S+'/film/final'; FONT=a and S+'/fonts'
sc=bpy.context.scene; sc.render.resolution_x=1920; sc.render.resolution_y=1080; sc.render.resolution_percentage=100; sc.render.fps=FPS; sc.frame_start=1; sc.frame_end=int(END*FPS); sc.view_settings.view_transform='Standard'; sc.render.use_sequencer=True; sc.render.use_compositing=False
se=sc.sequence_editor_create(); st=se.strips; F=lambda t:int(round(t*FPS))+1
prev=None
for k,(n,t,l,f0,x) in enumerate(EDL):
    fs=sorted(glob.glob(f'{FD}/{n}_0*.jpg'))[f0:]; end=F(t+l); nx=EDL[k+1] if k+1<len(EDL) else None; ch=2+k%2
    s=st.new_image(n,fs[0],ch,F(t)); [s.elements.append(os.path.basename(f)) for f in fs[1:]]; s.frame_final_duration=min(len(fs),end-F(t)) if len(fs)<end-F(t) else end-F(t); s.colorspace_settings.name='sRGB' if hasattr(s,'colorspace_settings') else 'sRGB'; s.transform.scale_x=s.transform.scale_y=1; s.blend_type='ALPHA_OVER'
    if x>0 and k: s.blend_alpha=0; s.keyframe_insert('blend_alpha',frame=F(t)); s.blend_alpha=1; s.keyframe_insert('blend_alpha',frame=F(t+x))
    if n=='peaks': s.blend_alpha=0; s.keyframe_insert('blend_alpha',frame=F(t)); s.blend_alpha=1; s.keyframe_insert('blend_alpha',frame=F(t+1.6))
    if n in('peaks','roar'): s.keyframe_insert('blend_alpha',frame=F(t+l-.35)); s.blend_alpha=0; s.keyframe_insert('blend_alpha',frame=F(t+l)-1)
    if n=='wear': s.blend_alpha=1; s.keyframe_insert('blend_alpha',frame=F(t+4.6)); s.blend_alpha=0; s.keyframe_insert('blend_alpha',frame=F(t+5.35))
def text(s,t,l,size,y,font,col,ch,fi=.3,fo=.3,sp=0):
    x=st.new_effect(name='t'+s[:12],type='TEXT',channel=ch,frame_start=F(t),length=max(2,int(l*FPS))); x.text=s; x.font_size=size; x.color=col; x.font=font; x.location=(.5,y); x.anchor_x='CENTER'; x.anchor_y='CENTER'; x.alignment_x='CENTER'; x.blend_type='ALPHA_OVER'; x.blend_alpha=0; x.keyframe_insert('blend_alpha',frame=F(t)); x.blend_alpha=1; x.keyframe_insert('blend_alpha',frame=F(t+fi)); x.keyframe_insert('blend_alpha',frame=F(t+l-fo)); x.blend_alpha=0; x.keyframe_insert('blend_alpha',frame=F(t+l)); return x
P=os.environ['DFONTS']; ci=bpy.data.fonts.load(P+'/Cinzel.ttf'); eb=bpy.data.fonts.load(P+'/EBGaramond.ttf')
for n,t in NAR:
    for s,a0,b0 in CAP[n]: text(s,t+a0,b0-a0,46,.064,eb,(.90,.90,.87,1),6)
text('D O R M A N T',TITLE[0]+.1,TITLE[1]-.2,150,.535,ci,(.93,.92,.96,1),5,.9,1.0); text('THE  SPELL  IS  WATCHING',TITLE[0]+1.6,TITLE[1]-1.8,36,.40,ci,(.75,.62,.92,1),6,.9,.9)
if still:
    sc.render.image_settings.file_format='JPEG'
    for f in still: sc.frame_set(f); sc.render.filepath=f'{OUT}_{f:04d}.jpg'; bpy.ops.render.render(write_still=True)
else:
    st.new_sound('mix',S+'/film/mix.wav',1,1); im=sc.render.image_settings
    if hasattr(im,'media_type'): im.media_type='VIDEO'
    im.file_format='FFMPEG'; ff=sc.render.ffmpeg; ff.format='MPEG4'; ff.codec='H264'; ff.constant_rate_factor='HIGH'; ff.ffmpeg_preset='GOOD'; ff.gopsize=30; ff.audio_codec='AAC'; ff.audio_bitrate=192; ff.audio_mixrate=44100; sc.render.filepath=OUT; sc.render.use_file_extension=False
    bpy.ops.render.render(animation=True)
print('CUT OK')
