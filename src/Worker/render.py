"""Render only the validated, local fixture. Run in the production directory."""
import json
from stills import prepare
import subprocess
import sys
from pathlib import Path


story = json.loads(Path("story.json").read_text())
scenes = story["scenes"]


def ff(*args):
    subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-y", *args], check=True)


if "--captions-only" not in sys.argv:
    Path("frames.txt").write_text("".join(
        f"file frame{i}.png\nduration {s['end']-s['start']}\n" for i,s in enumerate(scenes))
        + f"file frame{len(scenes)-1}.png\n")
    prepare(story,Path.cwd())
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
