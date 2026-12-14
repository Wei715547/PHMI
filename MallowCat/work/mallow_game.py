import bpy as b, os, math
from mathutils import Euler, Vector
from math import sin, cos, pi, radians
s=b.context.scene
dest=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
rig=next(o for o in s.objects if o.type=='ARMATURE')
rig.animation_data_clear()
rig.name='MallowRig'
for p in rig.pose.bones:
 for c in list(p.constraints):p.constraints.remove(c)
 p.matrix_basis.identity()
for a in list(b.data.actions):b.data.actions.remove(a)
meshes=[]
before=0
for o in list(s.objects):
 if o==rig:continue
 if o.type!='MESH' or o.hide_render or o.name=='Backdrop':
  b.data.objects.remove(o,do_unlink=True)
  continue
 meshes.append(o)
 before+=sum(len(f.vertices)-2 for f in o.data.polygons)
 if o.data.shape_keys:o.shape_key_clear()
 b.context.view_layer.objects.active=o
 dec=o.modifiers.new('Game','DECIMATE')
 dec.ratio=.032 if o.name.startswith('Marshmallow') else (.115 if o.name.startswith('Short') else .14)
 dec.use_collapse_triangulate=True
 b.ops.object.modifier_move_up(modifier=dec.name)
 b.ops.object.modifier_apply(modifier=dec.name)
b.ops.object.select_all(action='DESELECT')
for o in meshes:o.select_set(True)
cat=max(meshes,key=lambda o:len(o.data.vertices))
b.context.view_layer.objects.active=cat
b.ops.object.join()
cat.name='Mallow'
print('TRIANGLES',before,sum(len(f.vertices)-2 for f in cat.data.polygons))
# Store the original palette in UV0 for a single material in the game.
while cat.data.uv_layers:cat.data.uv_layers.remove(cat.data.uv_layers[0])
uv=cat.data.uv_layers.new(name='Palette')
names=['Milk mochi','Cornflower','Cocoa','Blush','Twinkle']
for f in cat.data.polygons:
 idx=names.index(cat.data.materials[f.material_index].name)
 for j in f.loop_indices:
  x,y,z=cat.data.vertices[cat.data.loops[j].vertex_index].co
  v=.5
  if idx<2:
   # Keep the source forehead boundary independent of decimated triangle edges.
   v=max(.05,min(.95,.5+z-2.462-.169*(1-abs(x)/.796)**2-.022*y))
   if idx==1 and z<1.5:v=.95
  uv.data[j].uv=((idx+.5)/5,v)
rig.animation_data_create()
s.render.fps=24
for name,frames in [('Walk',16),('Idle',64)]:
 a=b.data.actions.new(name)
 a.use_fake_user=True
 rig.animation_data.action=a
 for i in range(frames+1):
  t=2*pi*i/frames
  walk=name=='Walk'
  for p in rig.pose.bones:
   n=p.name
   side=1 if n.endswith('.L') else -1
   x=y=z=rx=ry=rz=0
   if n=='Body':
    z=.063*sin(t)**2 if walk else .023*sin(t)
    x=.038*cos(t) if walk else 0
    rx=4 if walk else 0
    ry=3*cos(t) if walk else 0
    rz=5*sin(t) if walk else 0
   if n=='Head':
    rx=-4+2*cos(2*t) if walk else 2.4*sin(t-.4)
    ry=-2*cos(t) if walk else 3*sin(t)
    rz=-4*sin(t) if walk else 4*cos(t)
   if n.startswith('Foot') and walk:
    y=-side*.31*cos(t)
    z=.148*max(0,-side*sin(t))
    rx=-side*13*cos(t)
   if n.startswith('Arm'):
    ry=side*(19+3*sin(t))
    rz=34*cos(t) if walk else -side*5
   if n.startswith('Ear'):ry=side*5*sin(t+.7)
   if n.startswith('Tail'):
    rz=14*sin(t-(.6 if n=='Tail.tip' else 0))
    rx=9+6*cos(t)
   B=p.bone.matrix_local.to_3x3()
   p.rotation_mode='QUATERNION'
   p.rotation_quaternion=(B.inverted()@Euler(tuple(map(radians,(rx,ry,rz)))).to_matrix()@B).to_quaternion()
   p.location=B.inverted()@Vector((x,y,z))
   for prop in ('location','rotation_quaternion'):p.keyframe_insert(data_path=prop,frame=i+1,group=n)
s.frame_start=1;s.frame_end=65;s.frame_set(1)
b.context.preferences.filepaths.save_version=0
for t in list(b.data.texts):b.data.texts.remove(t)
for a in b.context.screen.areas:
 if a.type=='VIEW_3D':a.spaces.active.region_3d.view_perspective='PERSP'
b.ops.wm.save_as_mainfile(filepath=os.path.join(dest,'MallowLow.blend'),compress=True)
cat.data.materials.clear()
cat.data.materials.append(b.data.materials['Milk mochi'])
b.ops.export_scene.fbx(filepath=os.path.join(dest,'MallowLow.fbx'),object_types={'MESH','ARMATURE'},add_leaf_bones=False,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=True,bake_anim_simplify_factor=.1,axis_forward='-Z',axis_up='Y')
