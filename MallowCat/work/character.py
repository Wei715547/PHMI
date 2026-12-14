import bpy as b, numpy as np, os, sys, random
from math import *
from mathutils import Vector as V, Matrix as M, Euler
b.ops.wm.read_factory_settings(use_empty=True)
S=b.context.scene
random.seed(10)
def group(name):
 global C
 C=b.data.collections.new(name);S.collection.children.link(C)
def mat(name,h,rough=.5,metal=0,glow=0):
 m=b.data.materials.new(name);m.use_nodes=True
 p=m.node_tree.nodes.get('Principled BSDF')
 rgb=tuple((v/255)**2.2 for v in bytes.fromhex(h))+(1,)
 m.diffuse_color=rgb;p.inputs['Base Color'].default_value=rgb;p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
 if glow:p.inputs['Emission'].default_value=tuple(x*glow for x in rgb)
 return m
T=M.Identity(4)
def obj(name,d):
 o=b.data.objects.new(name,d);C.objects.link(o);return o
def mesh(name,v,f,m,edge=0,smooth=True):
 d=b.data.meshes.new(name);d.from_pydata(v,[],f);d.update()
 o=obj(name,d);o.matrix_world=T;d.materials.append(m)
 if smooth:d.polygons.foreach_set('use_smooth',[True]*len(f))
 if edge:
  a=o.modifiers.new('Soft edge','BEVEL');a.width=edge;a.segments=3;a.limit_method='ANGLE'
  d.use_auto_smooth=True;d.auto_smooth_angle=pi;o.modifiers.new('Normals','WEIGHTED_NORMAL')
 return o
def interp(P,k):
 if k==1:return np.array(P)
 a=np.array([P[0]]+P+[P[-1]],float);p,q,r,s=a[:-3],a[1:-2],a[2:-1],a[3:]
 u=np.arange(k)[None,:,None]/k
 return np.vstack(((q[:,None]+.5*u*((r-p)[:,None]+u*((2*p-5*q+4*r-s)[:,None]+u*(3*q-p-3*r+s)[:,None]))).reshape(-1,a.shape[1]),a[-1]))
def rings(name,v,n,m,edge=0):
 L=len(v)-n
 f=[(i,i+1 if (i+1)%n else i+1-n,(i+1 if (i+1)%n else i+1-n)+n,i+n) for i in range(L)]
 return mesh(name,v,f+[tuple(reversed(range(n))),tuple(range(L,L+n))],m,edge)
def power(x,p):return copysign(abs(x)**p,x)
def loft(name,m,P,k=5,n=40,p=1,edge=0,mods=None):
 v=[]
 for z,x,y,w,h in interp(P,k):
  for i in range(n):
   a=i*tau/n
   v.append((x+w*power(cos(a),p),y+h*power(sin(a),p),z))
 o=rings(name,v,n,m,edge)
 if mods:
  o.data.materials.append(mods)
  for f in o.data.polygons:
   if f.index%n%8 in (0,1):f.material_index=1
 return o
def ball(m,c,r,name='Detail',rot=(0,0,0),n=24):
 R=Euler(rot).to_matrix();v=[]
 for j in range(17):
  t=(j-8)*1.569/8
  for i in range(n):
   a=tau*i/n;v.append(tuple(V(c)+R@V((r[0]*cos(a)*cos(t),r[1]*sin(a)*cos(t),r[2]*sin(t)))))
 return rings(name,v,n,m)
def path(m,P,w=None,name='Fillet',flat=1,axis=None,n=12,k=5,ridge=False):
 A=interp([(*q,w) for q in P] if w!=None else P,k)
 v=[];last=None
 for j,q in enumerate(A):
  t=V(A[min(j+1,len(A)-1)][:3]-A[max(0,j-1)][:3]).normalized()
  u=last if last!=None else V(axis) if axis else t.orthogonal()
  u=(u-t*u.dot(t)).normalized();last=u;h=t.cross(u)
  for i in range(n):
   a=i*tau/n;d=max(.001,q[3])*(1+.054*cos(a*6) if ridge else 1)
   v.append(tuple(V(q[:3])+u*(d*cos(a))+h*(d*flat*sin(a))))
 o=rings(name,v,n,m)
 if ridge:
  o.data.materials.append(hair[0])
  for f in o.data.polygons:
   if f.index%n in (0,n//2):f.material_index=1
 return o
S.render.fps=24;S.frame_start=1;S.frame_end=120
group('01  |  Rig')
A=b.data.armatures.new('Mallow • controls')
rig=obj('Mallow | Rig',A);rig.show_in_front=True;A.display_type='OCTAHEDRAL'
b.context.view_layer.objects.active=rig;rig.select_set(True)
b.ops.object.mode_set(mode='EDIT')
def bone(n,c,d,parent=None,deform=True):
 a=A.edit_bones.new(n);a.head=c;a.tail=d;a.use_deform=deform
 if parent:a.parent=A.edit_bones[parent]
 return a
bone('Root',(0,0,0),(0,0,.335),None,False)
bone('Body',(0,0,.339),(0,0,1.108),'Root')
bone('Head',(0,0,1.108),(0,0,2.387),'Body')
bone('Tail',(0,.483,.456),(0,.797,.36),'Body')
bone('Tail.tip',(0,.797,.36),(0,1.158,.302),'Tail')
sides=[(1,'.L'),(-1,'.R')]
for s,k in sides:
 bone('Arm'+k,(s*.7,-.031,1.017),(s*1.169,-.128,1.006),'Body')
 bone('Foot'+k,(s*.156,-.02,.314),(s*.156,-.117,.056),'Root')
 bone('Ear'+k,(s*.663,.013,2.665),(s*.699,.013,3.097),'Head')
 bone('Tip'+k,(s*.684,.013,2.894),(s*.699,.013,3.097),'Ear'+k)
b.ops.object.mode_set(mode='OBJECT')
PB=rig.pose.bones
PB['Head'].bone.use_inherit_scale=False
def rot(name,frames):
 a=PB[name];B=a.bone.matrix_local.to_3x3()
 for f,rx,ry,rz in frames:
  a.rotation_quaternion=(B.inverted()@Euler(tuple(radians(v) for v in (rx,ry,rz))).to_matrix()@B).to_quaternion()
  a.keyframe_insert(data_path='rotation_quaternion',frame=f,group=name)
def loc(name,frames):
 a=PB[name];B=a.bone.matrix_local.to_3x3()
 for f,x,y,z in frames:
  a.location=B.inverted()@V((x,y,z));a.keyframe_insert(data_path='location',frame=f,group=name)
def scale(name,frames):
 a=PB[name]
 for f,z in frames:
  a.scale=(1/sqrt(z),z,1/sqrt(z));a.keyframe_insert(data_path='scale',frame=f,group=name)
loc('Root',[(1,0,0,0),(48,0,0,0),(55,0,0,0),(57,-.012,0,.22),(60,-.041,0,.419),(62,-.055,0,.458),(64,-.079,0,.425),(67,-.104,0,.224),(69,-.11,0,0),(74,-.11,0,0),(84,-.075,0,0),(98,0,0,0),(121,0,0,0)])
scale('Body',[(1,1),(10,1.023),(17,.973),(27,1.037),(34,1.003),(42,1.036),(47,1),(52,.853),(55,1.084),(59,1.048),(63,1),(68,1.042),(71,.856),(75,1.052),(80,.989),(90,1.014),(99,.956),(108,1.015),(116,1),(121,1)])
rot('Head',[(1,0,0,0),(10,-3,0,0),(17,3,-4,-6),(24,-5,-12,8),(29,-3,-8,6),(36,-2,-13,9),(44,-4,-7,6),(52,8,-7,-6),(57,-7,4,-4),(63,-5,-5,1),(68,0,6,3),(71,8,7,6),(76,-4,-5,1),(82,1,0,0),(91,-5,-13,-14),(100,5,-9,-9),(108,-3,3,3),(115,0,0,0),(121,0,0,0)])
for s,k in sides:
 poses=[(1,0,0),(15,8,12),(21,19,40),(26,54,49),(32,18,43),(38,59,47),(43,21,43),(49,-17,18),(53,-28,8),(57,27,29),(62,42,38),(68,25,25),(71,-34,11),(76,7,17),(82,0,9),(93,-10,16),(102,-8,15),(114,0,0),(121,0,0)]
 if s<0:poses=[(1,0,0),(15,-5,12),(22,-29,22),(34,-24,12),(46,-14,8)]+poses[9:14]+[(76,13,20),(83,0,4),(93,16,36),(102,-4,25),(114,0,0),(121,0,0)]
 rot('Arm'+k,[(f,0,-s*u*.71,-s*v*.53) for f,u,v in poses])
 loc('Arm'+k,[(f,s*max(0,u)*.004,-max(0,u)*.002,-max(0,u)*.00148) for f,u,v in poses])
 loc('Foot'+k,[(1,0,0,0),(55,0,0,0),(62,s*.045,-.015,-.019),(68,0,0,0),(121,0,0,0)])
 rot('Foot'+k,[(1,0,0,0),(54,0,0,0),(60,9*s,-s*14,0),(65,12*s,-s*12,0),(69,0,0,0),(121,0,0,0)])
rot('Tail',[(1,0,0,0),(16,21,0,34),(28,5,0,-46),(42,24,0,36),(53,8,0,-22),(62,37,0,-46),(73,11,0,26),(92,25,0,52),(109,2,0,-26),(121,0,0,0)])
rot('Tail.tip',[(1,0,0,0),(20,14,0,22),(32,25,0,-22),(46,18,0,21),(61,4,0,-29),(80,17,0,21),(96,4,0,27),(114,9,0,-12),(121,0,0,0)])
rig.animation_data.action.name='01 | Hello & Hop • 5 s'
for f,n in [(1,'Hello'),(23,'Wave'),(52,'Squash'),(62,'Air'),(71,'Land'),(92,'Curious'),(115,'Rest')]:S.timeline_markers.new(n,frame=f)
S.frame_set(1)
group('02  |  Ear physics')
proxies=[]
for s,k in sides:
 d=b.data.meshes.new('Spring cage'+k)
 tip=V((s*.699,.013,3.097));base=V((s*.663,.013,2.665))
 d.from_pydata([base+V((.203*cos(a),.187*sin(a),0)) for a in (0,pi/2,pi,pi*1.5)]+[tip],[(i,4) for i in range(4)],[])
 o=obj('Ear spring'+k,d);proxies.append(o);o.hide_render=True;o.display_type='WIRE'
 o.parent=rig;o.parent_type='BONE';o.parent_bone='Head';o.matrix_parent_inverse=(rig.matrix_world@PB['Head'].matrix@M.Translation((0,PB['Head'].length,0))).inverted()
 pin=o.vertex_groups.new(name='Pinned base');pin.add([0,1,2,3],1,'REPLACE');pin.add([4],.83,'REPLACE')
 o.vertex_groups.new(name='Response').add([4],1,'REPLACE')
 mod=o.modifiers.new('Ear • inertia','SOFT_BODY');q=mod.settings
 q.vertex_group_goal=pin.name;q.use_goal=True;q.goal_friction=6;q.goal_spring=.83;q.friction=1.4;q.mass=.115 if s>0 else .123
 q.effector_weights.gravity=0;q.pull=.69;q.push=.69;q.damping=2;q.step_min=12;q.step_max=160
 pc=mod.point_cache;pc.frame_start=1;pc.frame_end=120;pc.frame_step=1;pc.use_disk_cache=False
 a=PB['Ear'+k];con=a.constraints.new('DAMPED_TRACK');con.name='Dynamic tip';con.target=o;con.subtarget='Response';con.track_axis='TRACK_Y'
 con.influence=.965
rig['Ear controls']='Ear spring.L / .R > Physics > Soft Body. Free All Bakes before editing; Bake All Dynamics after editing.'
rig['Motion']='24 fps, 1-120. Head tilt, wave, bounce, smile, settling.'
rig.select_set(False)
b.context.view_layer.update()

group('03  |  Mochi')
white=mat('Milk mochi','fffaf6',.78);blue=mat('Cornflower','619bc9',.72);pink=mat('Blush','f49fa7',.78);brown=mat('Cocoa','45282e',.53);glint=mat('Twinkle','ffffff',.4,0,.32)
for m in [brown,white,blue,pink]:m.node_tree.nodes['Principled BSDF'].inputs['Specular'].default_value=.18
def bind(o,name):
 o.parent=rig
 if name:o.vertex_groups.new(name=name).add(list(range(len(o.data.vertices))),1,'REPLACE')
 mod=o.modifiers.new('Pose','ARMATURE');mod.object=rig;mod.use_deform_preserve_volume=True
 return o
def blend(o,W):
 for name,w in W.items():
  g=o.vertex_groups.new(name=name)
  vals=np.round(np.clip(w,0,1)*160).astype(int)
  for val in np.unique(vals):
   if val>0:g.add(np.nonzero(vals==val)[0].tolist(),val/160,'REPLACE')
 bind(o,None)
def smooth(x):
 x=np.clip(x,0,1);return x*x*(3-2*x)
headprofile=[(.935,0,.017,.01,.01),(.974,0,.013,.476,.435),(1.074,0,.012,.807,.682),(1.235,0,.009,1.028,.841),(1.472,0,.0,1.203,.938),(1.738,0,-.006,1.268,.987),(1.937,0,0,1.259,.99),(2.18,0,.0,1.202,.935),(2.42,0,.008,1.076,.835),(2.634,0,.015,.856,.673),(2.769,0,.026,.582,.474),(2.856,0,.032,.283,.234),(2.876,0,.035,.01,.01)]
cat=loft('Marshmallow | seamless skin',white,headprofile,6,104,.955)
loft('Belly',white,[(.189,0,0,.02,.02),(.211,0,-.022,.347,.335),(.278,0,-.038,.581,.498),(.428,0,-.043,.736,.617),(.663,0,-.026,.814,.684),(.881,0,-.004,.821,.661),(1.132,0,.011,.777,.605),(1.361,0,.011,.594,.495),(1.471,0,0,.274,.262)],6,64,.97)
for s,k in sides:
 loft('Triangular ear',white,[(z,x*s,.013,w,d) for z,x,w,d in [(2.44,.617,.284,.324),(2.555,.625,.345,.385),(2.713,.654,.314,.318),(2.842,.677,.244,.256),(2.977,.701,.159,.179),(3.071,.71,.074,.094),(3.09,.707,.013,.024)]],6,52)
 path(white,[(s*.623,-.033,1.027,.073),(s*.821,-.082,.995,.123),(s*1.018,-.12,.987,.127),(s*1.124,-.126,.987,.089),(s*1.18,-.124,.986,.008)],None,'Mitten',.94,(0,0,1),32,7)
 loft('Bootie',white,[(z,(x+.018)*s,y,w,d) for z,x,y,w,d in [(.005,.16,-.139,.049,.065),(.026,.159,-.138,.107,.135),(.088,.154,-.129,.143,.182),(.191,.154,-.066,.148,.167),(.295,.158,-.016,.144,.146),(.366,.15,0,.103,.124)]],6,32)
for o in C.objects:o.select_set(True)
b.context.view_layer.objects.active=cat;b.ops.object.join()
cat.data.remesh_voxel_size=.0145;cat.data.use_remesh_preserve_volume=True
b.ops.object.voxel_remesh()
a=cat.modifiers.new('Blend transitions','SMOOTH');a.factor=.86;a.iterations=16
b.ops.object.modifier_apply(modifier=a.name)
import bmesh
def coords(o):
 ar=np.empty(len(o.data.vertices)*3,dtype='f');o.data.vertices.foreach_get('co',ar);return ar.reshape(-1,3)
def hairline(x,y):return 2.462+.169*(1-abs(x)/.796)**2+.022*y
v=coords(cat);v[:,2]-=hairline(v[:,0],v[:,1]);cat.data.vertices.foreach_set('co',v.ravel())
bm=bmesh.new();bm.from_mesh(cat.data)
bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],dist=.00001,plane_co=(0,0,0),plane_no=(0,0,1))
cat.data.materials.append(blue)
for f in bm.faces:
 f.smooth=True
 f.material_index=1 if f.calc_center_median().z>0 else 0
print('Main mesh:',len(bm.verts),'nonmanifold:',sum(not e.is_manifold for e in bm.edges))
bm.to_mesh(cat.data);bm.free()
v=coords(cat);x,y,z=v.T
z+=hairline(x,y)
cat.data.vertices.foreach_set('co',v.ravel());cat.data.update()
ax=abs(x)
ears=smooth((z-2.591)/.38)*smooth((ax-.286)/.32)*smooth((.566-abs(y))/.27)
tips=ears*smooth((z-2.862)/.22)*.71
arms=smooth((ax-.685)/.215)*smooth((1.154-z)/.083)*smooth((z-.785)/.112)*smooth((.406-abs(y+.121))/.179)
feet=smooth((.293-z)/.154)*smooth((.37-ax)/.111)*smooth(ax/.118)
head=smooth((z-.948)/.286)*(1-arms)
W={'Head':np.maximum(head-ears,0),'Body':1-head-feet-arms}
for s,k in sides:
 W['Foot'+k]=feet*(x*s>=0);W['Ear'+k]=(ears-tips)*(x*s>=0);W['Tip'+k]=tips*(x*s>=0);W['Arm'+k]=arms*(x*s>=0)
blend(cat,W);cat.select_set(False)
tail=path(blue,[(0,.512,.476,.067),(0,.643,.415,.104),(0,.827,.337,.099),(0,1.052,.323,.085),(0,1.117,.331,.067),(0,1.151,.333,.012)],None,'Short tail',1,None,32,7)
w=smooth((coords(tail)[:,1]-.688)/.258);blend(tail,{'Tail':1-w,'Tail.tip':w})
group('04  |  Expression')
from mathutils.bvhtree import BVHTree
bm=bmesh.new();bm.from_mesh(cat.data);tree=BVHTree.FromBMesh(bm);bm.free()
def front(x,z):
 hit=tree.ray_cast((x,-2,z),(0,1,0))[0]
 return hit.y
def patch(name,m,func,depth,blink=False):
 n=56;v=[];closed=[];f=[]
 for j in range(10):
  r=.0003+.9997*j/9
  for i in range(n):
   a=tau*i/n;u=r*cos(a);w=r*sin(a)
   x,z=func(u,w)
   y=front(x,z)-depth-.002*(1-r*r)
   v.append((x,y,z))
   if blink:
    z=1.909+.044*(1-((abs(x)-.43)/.158)**2)+(z-1.928)*.092
    if m==glint:
     x=copysign(.429,x)+.0003*u;z=1.953+.0002*w
    closed.append((x,front(x,z)-depth,z))
   if j:
    l=(j-1)*n+i;d=(j-1)*n+(i+1)%n
    f.append((l,l+n,d+n,d))
 o=mesh(name,v,f+[tuple(range(n))],m)
 if blink:
  o.shape_key_add(name='Open');key=o.shape_key_add(name='Smile blink')
  for a,co in zip(key.data,closed):a.co=co
  for t in [14,52,71,102]:
   for f,w in [(t-2,0),(t,1),(t+2,1),(t+4,0)]:
    key.value=w;key.keyframe_insert(data_path='value',frame=f)
 bind(o,'Head')
def line(name,m,P,r,h=.008):
 pts=[(x,front(x,z)-h,z) for x,z in interp(P,5)]
 bind(path(m,pts,r,name,n=12,k=1),'Head')
 for pt in [pts[0],pts[-1]]:bind(ball(m,pt,(r,r,r),name,n=12),'Head')
for s,k in sides:
 patch('Rosy cheek'+k,pink,lambda u,w:(s*.805+u*.199,1.721+w*.161),.004)
 patch('Cocoa eye'+k,brown,lambda u,w:(s*.429+u*.159,1.93+w*.166),.008,True)
 patch('Catchlight'+k,glint,lambda u,w:(s*.429+u*.068,1.992+w*.061),.014,True)
 patch('Moon glint'+k,glint,lambda u,w:(s*.429+u*.081,1.841+.033*u*u+w*.021),.014,True)
 line('Brow'+k,brown,[(s*.429,2.347),(s*.57,2.341)],.012)
 for j in range(4):
  x=s*(.666+j*.083);l=.035+.029*sin(j*pi/3)
  line('Whisker'+k,brown,[(x-s*.021,1.72+l),(x+s*.003,1.73),(x+s*.021,1.72-l)],.01+.003*sin(j*pi/3))
 line('Smile'+k,brown,[(0,1.655),(s*.007,1.61),(s*.044,1.582),(s*.102,1.584),(s*.14,1.603),(s*.153,1.624)],.016)
patch('Nose',brown,lambda u,w:(u*(.024+.005*w),1.667+.024*w),.029)
line('Chin',brown,[(-.034,1.493),(0,1.488),(.034,1.493)],.012)

group('05  |  Studio')
def focus(o,c,target):
 o.location=c;o.rotation_euler=(V(target)-V(c)).to_track_quat('-Z','Y').to_euler()
def camera(n,c,target,size):
 d=b.data.cameras.new(n);d.type='ORTHO';d.ortho_scale=size
 o=obj(n,d);focus(o,c,target);return o
S.camera=camera('Hello',(0,-14,2.2),(0,0,1.791),4.096)
camera('Side',(13,.001,1.95),(0,0,1.569),3.76)
camera('Back',(0,14,2.16),(0,0,1.569),3.76)
camera('ThreeQuarter',(6,-12,3.78),(0,0,1.73),4.26)
for c,size,power,color in [((-3.4,-4.7,6.5),4.65,384,(1,.907,.84)),((4.6,-2.5,4.8),4,157,(.84,.926,1)),((1.5,2,5.6),3.5,286,(.824,.927,1))]:
 d=b.data.lights.new('Softbox','AREA');d.shape='DISK';d.size=size;d.energy=power;d.color=color
 focus(obj('Softbox',d),c,(0,0,1.51))
ground=mat('Pearl paper','f6f0ed',.94,0,.23)
g=mesh('Backdrop',[(-260,-260,-.005),(260,-260,-.005),(260,260,-.005),(-260,260,-.005)],[(0,1,2,3)],ground)
S.world=b.data.worlds.new('Day');S.world.use_nodes=True
S.world.node_tree.nodes['Background'].inputs[0].default_value=(.47,.473,.515,1)
S.render.engine='CYCLES';S.cycles.samples=24;S.cycles.max_bounces=3;S.render.resolution_percentage=100;S.render.resolution_x=960;S.render.resolution_y=960
# Soft ambient contact along the jaw and paws
for ma in [white,blue]:
 t=ma.node_tree;ao=t.nodes.new('ShaderNodeAmbientOcclusion');ao.samples=5;ao.inputs['Distance'].default_value=.32
 mix=t.nodes.new('ShaderNodeMixRGB');mix.inputs[1].default_value=tuple(c*.48 for c in ma.diffuse_color);mix.inputs[2].default_value=ma.diffuse_color
 t.links.new(ao.outputs['AO'],mix.inputs[0]);t.links.new(mix.outputs[0],t.nodes['Principled BSDF'].inputs[0])
 ao.location=(-590,10);mix.location=(-310,70)
S.view_settings.view_transform='Filmic';S.view_settings.look='Medium High Contrast'
S.use_nodes=True;t=S.node_tree;dn=t.nodes.new('CompositorNodeDenoise')
t.links.new(t.nodes.get('Render Layers').outputs[0],dn.inputs[0]);t.links.new(dn.outputs[0],t.nodes.get('Composite').inputs[0]);dn.location=(260,200);t.nodes.get('Composite').location=(533,200)
S.render.filepath='//Mallow.png'
for a in b.context.screen.areas:
 if a.type=='VIEW_3D':
  v=a.spaces.active;v.overlay.show_overlays=False;v.shading.color_type='MATERIAL';v.shading.light='STUDIO';v.shading.studio_light='studio.sl'
  v.region_3d.view_perspective='CAMERA';v.region_3d.view_camera_zoom=2;v.region_3d.view_location=(0,0,1.63);v.region_3d.view_distance=4.87
b.context.preferences.filepaths.save_version=0
b.context.view_layer.objects.active=rig;rig.select_set(True)
S.sync_mode='FRAME_DROP'
note=b.data.texts.new('使用说明 | Readme')
note.write('小猫 · 招手与小跳  /  24 fps · 1–120 帧循环\n空格播放。Shift+Alt+Z 切换叠加层，选中 Mallow | Rig 后 Ctrl+Tab 切换姿态模式。\n耳朵使用原生 Soft Body。Ear spring.L、Ear spring.R 的根部固定，Response 组控制 Ear.L 和 Ear.R 骨骼的阻尼追踪，Tip.L 和 Tip.R 可手动调整。\n已经缓存双耳模拟。修改动作时请先选中弹簧物体，到物理属性 > 软体 > 缓存，释放全部烘焙。改完从第 1 帧重新烘焙所有动力学。\n眨眼使用 Expression 集合里的 Smile blink 形态键。无需插件。')
S.frame_set(1)
print('physics:',b.ops.ptcache.bake_all(bake=True))
S.frame_set(1)
b.ops.wm.save_as_mainfile(filepath=os.path.abspath('Mallow.blend'),compress=True)

