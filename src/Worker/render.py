"""Render only the validated, local fixture. Run in the production directory."""
import json
import math
import subprocess
import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

FONT = "/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc"
story = json.loads(Path("story.json").read_text())
scenes = story["scenes"]


def ff(*args):
    subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-y", *args], check=True)


def draw(asset, path):
    sky = "#101b3e"
    image = Image.new("RGB", (1080, 1920), sky)
    canvas = ImageDraw.Draw(image)
    index = ["circle", "mask", "crescent", "star", "stars", "sky"].index(asset)
    canvas.ellipse((212, 510, 812, 1110), fill="#ffdf92")
    if index:
        shift = 242 if index == 1 else 130
        canvas.ellipse((212+shift, 427, 812+shift, 1027), fill=sky)
    points = [(766,680,68),(888,1102,30),(221,369,27),(410,1265,15),(603,288,33)]
    for x,y,r in points[:[0,0,0,1,4,5][index]]:
        canvas.polygon([(x+math.sin(i*math.pi/4)*r*s, y+math.cos(i*math.pi/4)*r*s)
                        for i,s in enumerate([1,.28]*4)], fill="#a4eaff")
    canvas.text((92,160), f"LUNAR   /   0{index+1}", font=ImageFont.truetype(FONT,36), fill="#a4eaff")
    image.save(path)


if "--captions-only" not in sys.argv:
    Path("frames.txt").write_text("".join(
        f"file frame{i}.png\nduration {s['end']-s['start']}\n" for i,s in enumerate(scenes))
        + f"file frame{len(scenes)-1}.png\n")
    for i, scene in enumerate(scenes):
        draw(scene["asset"], f"frame{i}.png")
    ff("-f","lavfi","-i","sine=f=440:r=48000","-f","lavfi","-i","sine=f=220:r=48000",
       "-filter_complex","[1:a]volume=0.15[bg];[0:a][bg]amix=inputs=2:normalize=0",
       "-t",str(story["duration"]),"mix.wav")

duration = float(subprocess.check_output(["ffprobe","-v","error","-show_entries",
    "format=duration","-of","csv=p=0","mix.wav"]))
assert duration == story["duration"]
ass = """[Script Info]
ScriptType: v4.00+
PlayResX: 1080
PlayResY: 1920
[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Default,Noto Sans CJK JP,70,&H00FFFFFF,&H00FFFFFF,&H00101930,&H00000000,0,0,0,0,100,100,0,0,1,3,0,2,90,90,400,1
[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
"""
srt = ""
for i, scene in enumerate(scenes,1):
    a,b = scene["start"], min(scene["end"],int(duration))
    caption = scene["caption"]
    lines = r"\N".join(caption[n:n+12] for n in range(0,len(caption),12))
    ass += f"Dialogue: 0,0:00:{a:02}.00,0:00:{b:02}.00,Default,,0,0,0,,{lines}\n"
    srt += f"{i}\n00:00:{a:02},000 --> 00:00:{b:02},000\n{caption}\n\n"
Path("video.ass").write_text(ass)
Path("video.srt").write_text(srt)
ff("-f","concat","-i","frames.txt","-i","mix.wav","-vf","fps=24,ass=video.ass",
   "-t",str(duration),"-pix_fmt","yuv420p","-c:v","libx264","-threads","3","-preset","veryfast",
   "-c:a","aac","-movflags","+faststart","video.mp4")
