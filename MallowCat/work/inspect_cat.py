import bpy as b
for o in b.context.scene.objects:
 if o.type=='MESH':print(o.name,len(o.data.polygons),list(m.name for m in o.data.materials),[m.type for m in o.modifiers],o.parent_type, bool(o.data.shape_keys),o.hide_render)
for m in b.data.materials:print(m.name,list(m.diffuse_color))
