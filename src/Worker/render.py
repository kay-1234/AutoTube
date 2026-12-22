"""Render only the validated, local fixture. Run in the production directory."""
import json
from stills import prepare
from speech import synthesize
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
    timing=synthesize(story,Path("voice.wav"),story.get("dictionary",{"夜空":"よぞら"}))
    Path("timing.json").write_text(json.dumps(timing,ensure_ascii=False))
    if timing["state"]!="ok":
        sys.exit(2)
    ff("-i","voice.wav","-f","lavfi","-i","sine=f=220:r=48000",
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
events=json.loads(Path("timing.json").read_text())["events"]
width=max(1,min(12,story.get("lineWidth",12)))
for i,(scene,event) in enumerate(zip(scenes,events,strict=True),1):
    a,b=event["start"],event["end"]
    caption=scene["caption"]
    lines=r"\N".join(caption[n:n+width] for n in range(0,len(caption),width))
    ass += f"Dialogue: 0,0:00:{a:05.2f},0:00:{b:05.2f},Default,,0,0,0,,{lines}\n"
    times=f"00:00:{a:06.3f} --> 00:00:{b:06.3f}".replace(".",",")
    srt += f"{i}\n{times}\n"+lines.replace(r"\N","\n")+"\n\n"
Path("video.ass").write_text(ass)
Path("video.srt").write_text(srt)
plan=Path("plan.json")
seconds=json.loads(plan.read_text())["seconds"] if plan.exists() else 0
filters="fps=24,"
if seconds:
    # Keep the full canvas covered when rotating a gradient-backed lesson.
    framed=scenes[0]["asset"].startswith(("orbit-","stars-"))
    if framed:
        filters+="scale=1184:2104,"
    filters+=f"rotate='0.05*sin(2*PI*t/5)*lt(t,{seconds})':c=0x101b3e,"
    if framed:
        filters+="crop=1080:1920,"
audio=["-an"] if plan.exists() and json.loads(plan.read_text())["missingAudio"] else ["-c:a","aac"]
ff("-f","concat","-i","frames.txt","-i","mix.wav","-vf",filters+"ass=video.ass",
   "-t",str(duration),"-pix_fmt","yuv420p","-c:v","libx264","-threads","3","-preset","veryfast",
   *audio,"-movflags","+faststart","video.mp4")
from media_check import inspect_media
report=inspect_media("video.mp4")
Path("quality.json").write_text(json.dumps(dict(report,seconds=seconds)))
