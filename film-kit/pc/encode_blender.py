# ffmpeg is not on the PC. Blender is, and it can turn the pictures of a take into videos:
#   blender.exe -b --factory-startup --python encode_blender.py -- <take folder> name:from:to,name:from:to,...
# from and to are seconds in the shot. Writes <take>\enc\<name>.mp4 and copies the sound log next to it.
import bpy,os,shutil,sys
take,jobs=sys.argv[sys.argv.index("--")+1:][:2]
enc=os.path.join(take,"enc");os.makedirs(enc,exist_ok=True)
for job in jobs.split(","):
    name,a,b=job.split(":");a=round(float(a)*60);b=round(float(b)*60)
    folder=os.path.join(take,name)
    files=[f for f in sorted(os.listdir(folder)) if f.endswith(".jpg") and a<=int(f[:-4])<b]
    if not files: print("ENC missing",name);continue
    s=bpy.data.scenes.new(name)
    ed=s.sequence_editor_create();strips=ed.strips if hasattr(ed,"strips") else ed.sequences
    strip=strips.new_image(name,os.path.join(folder,files[0]),1,1,fit_method="ORIGINAL")
    for f in files[1:]: strip.elements.append(f)
    strip.frame_final_duration=len(files)
    s.frame_start=1;s.frame_end=len(files)
    r=s.render;r.fps=60;r.fps_base=1;r.resolution_x=1920;r.resolution_y=1080;r.resolution_percentage=100
    r.use_sequencer=True;r.use_compositing=False
    s.display_settings.display_device="sRGB";s.view_settings.view_transform="Standard";s.view_settings.look="None"
    s.view_settings.exposure=0;s.view_settings.gamma=1;s.sequencer_colorspace_settings.name="sRGB"
    i=r.image_settings
    if hasattr(i,"media_type"): i.media_type="VIDEO"
    i.file_format="FFMPEG";i.color_mode="RGB"
    f=r.ffmpeg;f.format="MPEG4";f.codec="H264";f.constant_rate_factor="HIGH";f.ffmpeg_preset="GOOD";f.gopsize=30;f.audio_codec="NONE"
    r.use_file_extension=False;r.filepath=os.path.join(enc,name+".mp4")
    bpy.ops.render.render(animation=True,scene=s.name)
    log=os.path.join(take,name+".tsv")
    if os.path.exists(log): shutil.copy(log,enc)
    print("ENC",name,len(files),files[0],os.path.getsize(r.filepath)//1024,"KB")
