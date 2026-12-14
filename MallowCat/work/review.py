import bpy as b,os
S=b.context.scene
S.render.resolution_percentage=48;S.cycles.samples=6
for view,f in [('Hello',1),('Hello',55),('Hello',63),('Hello',26),('Hello',62),('Hello',71),('Hello',38),('Hello',72)]:
 S.frame_set(f);S.camera=b.data.objects[view];S.render.filepath=os.path.abspath(view+str(f)+'.png');b.ops.render.render(write_still=True)

