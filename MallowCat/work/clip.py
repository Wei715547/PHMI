import bpy as b,os,sys
S=b.context.scene
if '--gpu' in sys.argv:
 prefs=b.context.preferences.addons['cycles'].preferences
 prefs.compute_device_type='CUDA'
 for d in prefs.get_devices()[0]:d.use=d.type=='CUDA'
 S.cycles.device='GPU';S.render.tile_x=256;S.render.tile_y=256
S.render.resolution_x=720;S.render.resolution_y=720;S.cycles.samples=8;S.cycles.max_bounces=2
if '--test' in sys.argv:
 for f in (32,70):
  S.frame_set(f);S.render.filepath=os.path.abspath('Check'+str(f)+'.png');b.ops.render.render(write_still=True)
else:
 S.render.image_settings.file_format='FFMPEG';S.render.ffmpeg.format='MPEG4';S.render.ffmpeg.codec='H264';S.render.ffmpeg.constant_rate_factor='HIGH';S.render.ffmpeg.ffmpeg_preset='GOOD';S.render.ffmpeg.audio_codec='NONE'
 S.render.filepath=os.path.abspath('Hello.mp4');b.ops.render.render(animation=True)

