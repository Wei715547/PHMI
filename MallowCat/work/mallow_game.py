import bpy as b, os, math
from mathutils import Euler, Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform
from math import sin, cos, pi, radians
s=b.context.scene
dest=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
rig=next(o for o in s.objects if o.type=='ARMATURE')
# Sample the supplied greeting before removing physics and reducing the mesh.
# Keep its timeline separate so FBX samples the original blinks only in Hello.
hello_start=101
hello_frames=[]
eye=s.objects['Cocoa eye.L'].data.shape_keys.key_blocks['Smile blink']
for frame in range(1,122):
 s.frame_set(frame)
 pose={}
 for bone in rig.pose.bones:
  local=bone.matrix_basis.copy()
  if bone.constraints:
   local=rig.convert_space(pose_bone=bone,matrix=bone.matrix,from_space='POSE',to_space='LOCAL')
  pose[bone.name]=local
 hello_frames.append((pose,eye.value))
s.frame_set(1)
rig.animation_data_clear()
rig.name='MallowRig'
for p in rig.pose.bones:
 for c in list(p.constraints):p.constraints.remove(c)
 p.matrix_basis.identity()
for a in list(b.data.actions):b.data.actions.remove(a)

# Transfer the original closed eyelids and both highlights to the simplified
# face. Blender's Decimate modifier cannot run with shape keys attached.
def capture_blink(mesh):
 key=mesh.shape_keys.key_blocks.get('Smile blink') if mesh.shape_keys else None
 if key is None:return None
 mesh.calc_loop_triangles()
 triangles=[tuple(t.vertices) for t in mesh.loop_triangles]
 opened=[v.co.copy() for v in mesh.vertices]
 closed=[v.co.copy() for v in key.data]
 tree=BVHTree.FromPolygons(opened,triangles,all_triangles=True)
 def project(position):
  hit,_,index,_=tree.find_nearest(position)
  a,c,d=triangles[index]
  return barycentric_transform(hit,opened[a],opened[c],opened[d],closed[a],closed[c],closed[d])
 return project

meshes=[]
before=0
for o in list(s.objects):
 if o==rig:continue
 if o.type!='MESH' or o.hide_render or o.name=='Backdrop':
  b.data.objects.remove(o,do_unlink=True)
  continue
 meshes.append(o)
 before+=sum(len(f.vertices)-2 for f in o.data.polygons)
 project=capture_blink(o.data)
 if o.data.shape_keys:o.shape_key_clear()
 b.context.view_layer.objects.active=o
 dec=o.modifiers.new('Game','DECIMATE')
 dec.ratio=.032 if o.name.startswith('Marshmallow') else (.115 if o.name.startswith('Short') else .14)
 dec.use_collapse_triangulate=True
 b.ops.object.modifier_move_up(modifier=dec.name)
 b.ops.object.modifier_apply(modifier=dec.name)
 if project:
  o.shape_key_add(name="Basis",from_mix=False)
  blink=o.shape_key_add(name="Smile blink",from_mix=False)
  for vertex,target in zip(o.data.vertices,blink.data):
   target.co=project(vertex.co)
b.ops.object.select_all(action='DESELECT')
for o in meshes:o.select_set(True)
cat=max(meshes,key=lambda o:len(o.data.vertices))
b.context.view_layer.objects.active=cat
cat.shape_key_add(name="Basis",from_mix=False)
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
hello=b.data.actions.new("Hello")
hello.use_fake_user=True
rig.animation_data.action=hello
for i,(pose,_) in enumerate(hello_frames):
 for p in rig.pose.bones:
  p.matrix_basis=pose[p.name]
  for prop in ('location','rotation_quaternion','scale'):
   p.keyframe_insert(data_path=prop,frame=hello_start+i,group=p.name)
for p in rig.pose.bones:p.matrix_basis.identity()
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
# All FBX takes sample this timeline. Walk ends at frame 17, before
# the 2-frame close, 1-frame hold and 3-frame release in Idle (24 fps).
blink=cat.data.shape_keys.key_blocks["Smile blink"]
for frame,value in [(1,0),(30,0),(32,1),(33,1),(36,0),(65,0)]:
 blink.value=value
 blink.keyframe_insert(data_path="value",frame=frame)
for i,(_,value) in enumerate(hello_frames):
 blink.value=value
 blink.keyframe_insert(data_path="value",frame=hello_start+i)
s.frame_start=1;s.frame_end=65;s.frame_set(1)
b.context.preferences.filepaths.save_version=0
for t in list(b.data.texts):b.data.texts.remove(t)
for a in b.context.screen.areas:
 if a.type=='VIEW_3D':a.spaces.active.region_3d.view_perspective='PERSP'
b.ops.wm.save_as_mainfile(filepath=os.path.join(dest,'MallowLow.blend'),compress=True)
cat.data.materials.clear()
cat.data.materials.append(b.data.materials['Milk mochi'])
b.ops.export_scene.fbx(filepath=os.path.join(dest,'MallowLow.fbx'),object_types={'MESH','ARMATURE'},add_leaf_bones=False,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=True,bake_anim_simplify_factor=.1,axis_forward='-Z',axis_up='Y')
