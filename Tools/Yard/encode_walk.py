"""Blender 4.5 in background mode. Mux the Unity -yardFilm recording without retiming it."""
from pathlib import Path
from array import array
import sys
import wave
import bpy

args = sys.argv[sys.argv.index('--') + 1:]
native_mix = '--native-mix' in args
folder, target = (Path(arg).resolve() for arg in args if arg not in ('--native-mix', '--short'))
frames = sorted(folder.glob('*.jpg'))
minimum = 90 if '--short' in args else 600
if not minimum <= len(frames) <= 4200 or [frame.name for frame in frames] != [f'{i:04d}.jpg' for i in range(len(frames))]:
    raise ValueError(f'Expected {minimum} to 4200 ordered Yard 17 frames')
if target.suffix.lower() != '.mp4' or target.exists():
    raise ValueError('Choose an unused .mp4 output path')
target.parent.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.frame_start, scene.frame_end = 1, len(frames)
render = scene.render
render.fps = 30
render.fps_base = 1
seq = scene.sequence_editor_create()
clip = seq.strips.new_image('Unity', str(frames[0]), 1, 1)
for frame in frames[1:]:
    clip.elements.append(frame.name)
render.resolution_x = clip.elements[0].orig_width
render.resolution_y = clip.elements[0].orig_height
render.resolution_percentage = 100
render.use_sequencer = True
scene.view_settings.view_transform = 'Standard'
render.filepath = str(target)
render.image_settings.file_format = 'FFMPEG'
render.ffmpeg.format = 'MPEG4'
render.ffmpeg.codec = 'H264'
render.ffmpeg.constant_rate_factor = 'HIGH'
render.ffmpeg.ffmpeg_preset = 'GOOD'
audio = folder / 'game.wav'
if audio.exists():
    with wave.open(str(audio)) as wav:
        if abs(wav.getnframes()/wav.getframerate() - len(frames)/render.fps) > 1/render.fps:
            raise ValueError('Unity audio duration differs from video')
        peak = max(map(abs, array('h', wav.readframes(wav.getnframes()))))
        if not peak:
            raise ValueError('Silent game mix')
    sound = seq.strips.new_sound('Unity game mix', str(audio), 2, 1)
    sound.volume = 1.0 if native_mix else min(4.0, 27000/peak)
    render.ffmpeg.audio_codec = 'AAC'
    render.ffmpeg.audio_bitrate = 192
    render.ffmpeg.audio_channels = 'STEREO'

bpy.ops.render.render(animation=True)
movie = bpy.data.movieclips.load(str(target))
if tuple(movie.size) != (render.resolution_x, render.resolution_y) or movie.frame_duration != len(frames):
    raise ValueError('Encoded size or duration mismatch')
print('PASS', target.name, tuple(movie.size), movie.frame_duration, 'frames, sound', audio.exists())
