"""Restore the soundtrack from a verified, previously generated mix."""
import json
import subprocess
from pathlib import Path
from media_check import inspect_media

subprocess.run(["ffmpeg","-nostdin","-loglevel","error","-y","-i","video.mp4",
                "-i","mix.wav","-map","0:v","-map","1:a","-c:v","copy","-c:a","aac",
                "-movflags","+faststart","fixed.mp4"],check=True)
Path("fixed.mp4").replace("video.mp4")
report=inspect_media("video.mp4")
seconds=json.loads(Path("plan.json").read_text())["seconds"]
Path("quality.json").write_text(json.dumps(dict(report,seconds=seconds)))
