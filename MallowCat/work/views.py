import bpy as b,os
from math import pi
from mathutils import Matrix as M
S=b.context.scene;S.frame_set(1)
D=b.context.evaluated_depsgraph_get()
meshes=[o for c in S.collection.children if c.name[:2] in ['03','04'] for o in c.objects if o.type=='MESH']
for o in meshes:
 m=b.data.meshes.new_from_object(o.evaluated_get(D),depsgraph=D)
 o.hide_render=True
 for x,a in [(-2.712,0),(0,-pi/2),(2.712,pi)]:
  p=b.data.objects.new(o.name,m);S.collection.objects.link(p);p.matrix_world=M.Translation((x,0,0))@M.Rotation(a,4,'Z')
S.render.resolution_x=1632;S.render.resolution_y=702;S.camera.location=(0,-14,1.556);S.camera.rotation_euler=(pi/2,0,0)
S.camera.data.ortho_scale=8.631
for o in S.objects:
 if o.type=='LIGHT':o.data.size*=1.56;o.data.energy*=1.31
S.cycles.samples=18;S.render.filepath=os.path.abspath('Views.png');b.ops.render.render(write_still=True)

