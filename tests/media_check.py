import sys,subprocess
from pathlib import Path
from tempfile import TemporaryDirectory
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"src/Worker"))
from media_check import inspect_media
with TemporaryDirectory() as tmp:
    path=Path(tmp)/"silent.mp4"
    subprocess.run(["ffmpeg","-v","error","-f","lavfi","-i","color=black:s=160x240:d=1",str(path)],check=True)
    result=inspect_media(path)
    assert result["black"] and not result["audio"] and not result["volumeOk"]
