import bpy as b
from mathutils import Vector as V
from math import degrees
S=b.context.scene;rig=b.data.objects['Mallow | Rig'];PB=rig.pose.bones
S.frame_set(1)
if not b.data.objects['Ear spring.L'].modifiers[0].point_cache.is_baked:
 print('bake',b.ops.ptcache.bake_all(bake=True))
for k in ['.L','.R']:
 o=b.data.objects['Ear spring'+k]
 print('baked?',o.modifiers[0].point_cache.is_baked)
 for f in range(1,121):
  S.frame_set(f)
  obj=o.evaluated_get(b.context.evaluated_depsgraph_get())
  ear=PB['Ear'+k];head=PB['Head'];d=head.matrix@head.bone.matrix_local.inverted()
  delta=d.inverted()@ear.tail-ear.bone.tail_local
  angle=degrees((ear.tail-ear.head).angle((d.to_3x3()@(ear.bone.tail_local-ear.bone.head_local))))
  print('TEST',k,f,' '.join('%.3f'%v for v in delta),round(angle,2),round((obj.matrix_world@obj.data.vertices[4].co-ear.tail).length,3))
S.frame_set(1)

