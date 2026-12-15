"""Render the small, pre-mixed Yard 17 banks. Inputs and credits are in UnityYard/ASSETS.md.
blender -b --factory-startup --disable-autoexec --python-exit-code 1 --python Tools/Yard/prepare_foley.py -- source_directory
"""
from functools import lru_cache
from pathlib import Path
import sys
import wave

import aud
import numpy as np

source = Path(sys.argv[sys.argv.index("--") + 1])
output = Path(__file__).resolve().parents[2] / "UnityYard/Assets/Sdvig/Resources/Foley"
rate = 48000


@lru_cache(None)
def read(asset):
    sound = aud.Sound(str((source / asset).resolve()))
    hz, channels = sound.specs
    samples = sound.data().reshape(-1, int(channels)).mean(axis=1)
    return samples, hz


def layer(asset, level, speed=1, delay=0, start=0, end=550, low=65, high=5600):
    # Times in milliseconds. Taper before and after the filter, including a short
    # preroll, so trimming a noisy recording cannot click or wrap its tail.
    a, hz = read(asset)
    a = a[round(hz*start/1000):round(hz*end/1000)]
    a = np.interp(np.arange(0, len(a), speed*hz/rate), np.arange(len(a)), a)
    a -= a.mean()
    a[:85] *= np.linspace(0, 1, 85)
    fade = min(len(a)//3, 1440)
    a[-fade:] *= np.linspace(1, 0, fade)**2
    padded = np.pad(a, (1200, 1200))
    f = np.fft.rfftfreq(len(padded), 1/rate)
    gain = (f*f/(f*f+low*low)) / np.sqrt(1+(f/high)**6)
    a = np.fft.irfft(np.fft.rfft(padded)*gain, len(padded))[1200:-1200]
    a[:75] *= np.linspace(0, 1, 75)
    a[-384:] *= np.linspace(1, 0, 384)
    return np.pad(a*(level/np.linalg.norm(a)), (round(delay*rate/1000), 0))


def render(bank, i, volume, *layers):
    a = np.zeros(max(map(len, layers)))
    for part in layers:
        a[:len(part)] += part
    # Constant energy per contact, with small differences between feet. Use a
    # soft peak limit so that a single buckle or a grain of gravel never spikes.
    a *= volume*np.sqrt(rate*.20)/np.linalg.norm(a)
    peak = volume*6.4
    a = peak*np.tanh(a/peak)
    a[-384:] *= np.linspace(1, 0, 384)
    folder = output / bank
    folder.mkdir(parents=True, exist_ok=True)
    with wave.open(str(folder / f"{bank}-{i+1:02}.wav"), "wb") as stream:
        stream.setparams((1, 2, rate, 0, 'NONE', 'not compressed'))
        stream.writeframes(np.rint(a*32767).astype("<i2").tobytes())


def surface(name, n):
    return f"footsteps/{name}/{n}.ogg"


def pocket(name):
    return f"inventory_sound_effects/{name}.wav"


def parachute():
    # One spatial take for the descent and settling tail. The game seeks into
    # it on reconnect so a player arriving late does not hear a new opening.
    rng = np.random.default_rng(1174)
    samples = rate*17
    t = np.arange(samples)/rate
    f = np.fft.rfftfreq(samples, 1/rate)
    wind = np.fft.rfft(rng.standard_normal(samples))
    wind *= (f*f/(f*f+86**2))/np.sqrt(1+(f/590)**4)
    air = np.fft.irfft(wind, samples)
    air *= (.73+.16*np.sin(2.42*t)+.09*np.sin(4.2*t)+.06*np.sin(10.3*t))
    air *= np.minimum(1, t/.4)*np.clip((16.65-t)/1.5, 0, 1)
    air /= np.linalg.norm(air)
    for pos in (25, 930, 3510, 3960, 6140, 8400, 10730, 11166, 13170, 14690, 16040):
        flutter = layer(pocket("cloth-inventory"), rng.uniform(.15, .26),
                        rng.uniform(.48, .82), pos, 58, 462, 125, 2340)
        air[:len(flutter)] += flutter
    render("Canopy", 0, .071, air)


parachute()
if "--canopy-only" in sys.argv:
    sys.exit(0)


for i in range(8):
    speed = (.93, .97, .9, 1.01, .95, .91, .99, .94)[i]
    shoe = surface("boots", i)
    sub = ("01-footstep_0.ogg", "02-footstep.ogg", "03-footstep.ogg",
           "04-footstep.ogg", "05-footstep.ogg", "06-footstep.ogg")[i % 6]
    contact = layer(shoe, .74, speed*.82, 8, high=3100)
    leather = layer(sub, .44, speed*.93, 0, (62, 0, 35, 0, 45, 0)[i % 6], 219, 100, 3100)
    scuff = layer("Fantozzi-footsteps/flac/Fantozzi-Stone" + "LR"[i%2] +
                  str(i//2%3+1) + ".flac", .35, speed*.95, 29+i%4*6, high=2600)
    level = (.017, .0158, .0174, .016, .0166, .0156, .017, .0161)[i]
    render("Concrete", i, level, contact, leather*.75, scuff,
           layer(shoe, .21, .99*speed, 81+i%3*9, high=2100))
    render("Metal", i, level*.95, contact, leather*.53, scuff*.65,
           layer(surface("metal", i), .64, speed*.78, 20, high=2600))
    grit = layer(surface("gravel", (0, 3, 2, 4, 5, 6, 8, 7)[i]), .43, speed*.9, 21, high=3200)
    sand = layer("Fantozzi-footsteps/flac/Fantozzi-Sand" + "LR"[i%2] +
                 str(i//2%3+1) + ".flac", .42, speed, 0, high=4500)
    turf = layer(surface("grass", i), .76, speed*.91, 0, low=115, high=3900)
    render("Earth", i, level*.94, contact*.79, grit, sand)
    render("Grass", i, level*.91, contact*.44, turf, sand*.65, leather*.38)
    render("Crawl", i, .015, turf*.45, sand, layer(pocket("cloth-inventory"),
           .8, speed*.69, 36, 45+i*6, 457, high=3300))

for i, speed in enumerate((.92, 1.04, .98, .87)):
    cloth = layer(pocket("cloth-inventory"), .72, speed, 0, 70 if i%2 else 245,
                  247 if i%2 else 483, high=4900)
    buckle = layer(pocket("leather_inventory"), .87, speed, 10, 248, 577, high=5100)
    slide = layer(f"qubodupItemHandling/qubodupItemHandling{(4,5,3,1)[i]}.flac",
                  .57, speed*.85, 0, high=4700)
    base = layer(surface("boots", i+2), .64, .79*speed, 57, high=2450)
    tick = layer(f"metal_steps_{(3,10,19,23)[i]:02}.wav", .61, speed*.91, 56, high=5400)
    ring = layer(pocket("ring_inventory"), .17, speed*.63, 81, end=168, high=4600)
    parts = layer(pocket("metal-clash"), .24, speed*.60, 32, 11, 175, high=3400)
    paper = layer(pocket("turn_page"), .73, speed, 0, 246, 553, high=5300)
    render("Fabric", i, .025, cloth, slide*.65, base*.50)
    render("Tools", i, .024, base, slide*.68, tick, parts, buckle*.45)
    render("Glass", i, .023, cloth*.56, tick, ring, base*.61)
    render("Packed", i, .025, base, buckle, slide*.65)
    render("Paper", i, .023, slide*.55, paper, base*.44)
    render("Case", i, .024, base, slide, tick*.66)
    render("Open", i, .027, slide, layer(pocket("leather_inventory"), .6, speed,
           92, 216, 675, high=4600), cloth*.66)
