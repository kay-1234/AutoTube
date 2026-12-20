"""Inspect the rendered file, independently of the generation flags."""
import json
import re
import subprocess


def inspect_media(path):
    probe=json.loads(subprocess.check_output(["ffprobe","-v","error","-show_streams",
        "-show_format","-of","json",str(path)]))
    audio=any(s["codec_type"]=="audio" for s in probe["streams"])
    cmd=["ffmpeg","-nostdin","-hide_banner","-threads","2","-i",str(path),
         "-vf","blackdetect=d=0.5:pix_th=0.05"]
    if audio:
        cmd+=["-af","volumedetect"]
    log=subprocess.run(cmd+["-f","null","-"],stderr=subprocess.PIPE,text=True,check=True).stderr
    mean=re.search(r"mean_volume: ([-0-9.]+) dB",log)
    return dict(audio=audio,black="black_start:" in log,
                volumeOk=bool(mean and -45<=float(mean[1])<=-6),
                durationOk=abs(float(probe["format"]["duration"])-30)<=.2)
