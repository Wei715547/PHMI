import bpy
def play():
 if not bpy.context.screen.is_animation_playing:
  bpy.ops.screen.animation_play()
 return None
bpy.app.timers.register(play,first_interval=1.0)
