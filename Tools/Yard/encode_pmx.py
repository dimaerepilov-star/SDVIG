"""Blender 4.5 in background mode. Encode the Unity lab capture at native size."""
from pathlib import Path
import bpy

root = Path(__file__).resolve().parents[2] / "artifacts"
proof = root / "Lab201/Proof"
frames = proof / "PMX"
scene = bpy.context.scene
scene.frame_start, scene.frame_end = 1, 390
r = scene.render
r.resolution_x, r.resolution_y, r.resolution_percentage = 1920, 1080, 100
r.fps = 30
r.use_sequencer = True
scene.view_settings.view_transform = "Standard"
r.image_settings.file_format = "FFMPEG"
r.ffmpeg.format = "MPEG4"
r.ffmpeg.codec = "H264"
r.ffmpeg.constant_rate_factor = "HIGH"
r.ffmpeg.ffmpeg_preset = "GOOD"
r.ffmpeg.audio_codec = "AAC"
r.filepath = str(root / "SDVIG-PMX-1080p.mp4")
tracks = scene.sequence_editor_create().strips
strip = tracks.new_image("Unity", str(frames / "0000.jpg"), 1, 1)
for i in range(1,391):
    p = frames / f"{i-1:04}.jpg"
    if not p.is_file():
        raise FileNotFoundError(p)
    if i > 1:
        strip.elements.append(p.name)
strip.frame_final_duration = 390
for f in (192,299):
    tracks.new_sound("PMX", str(proof / "Replay.wav"), 2, f)
bpy.ops.render.render(animation=True)
