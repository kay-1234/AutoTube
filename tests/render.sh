#!/bin/sh
set -eu
root=$PWD
dir=$(mktemp -d)
trap 'rm -rf "$dir"' EXIT
cp examples/story.json "$dir/"
cd "$dir"
python3 "$root/src/Worker/render.py"
ffprobe -v error -show_streams -show_format -of json video.mp4 > probe.json
python3 - <<'PY'
import json
probe=json.load(open("probe.json"))
v,a=probe["streams"]
assert (v["width"],v["height"],v["codec_name"],a["codec_name"])==(1080,1920,"h264","aac")
assert abs(float(probe["format"]["duration"])-30)<.2
import subprocess
from PIL import Image
ranges=subprocess.check_output(["fc-query","-i","0","--format=%{charset}",
    "/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc"],text=True).split()
glyphs=set()
for item in ranges:
    pair=item.split("-")
    glyphs.update(range(int(pair[0],16),int(pair[-1],16)+1))
for scene in json.load(open("story.json"))["scenes"]:
    assert all(ord(c) in glyphs for c in scene["caption"])
    subprocess.run(["ffmpeg","-loglevel","error","-y","-ss",str(scene["start"]+1),
        "-i","video.mp4","-frames:v","1","frame.png"],check=True)
    box=Image.open("frame.png").crop((0,1340,1080,1920)).convert("L").point(lambda x:255 if x>200 else 0).getbbox()
    assert box and box[0]>80 and box[2]<1000 and box[1]>0 and box[3]<400
PY
grep -q "00:00:00,250" video.srt
grep -q "0:00:00.25" video.ass
sha256sum *.png mix.wav > hashes
sed -i 's/夜空に円をひとつ/字幕を変更/' story.json
python3 "$root/src/Worker/render.py" --captions-only
grep -q 字幕を変更 video.srt
sha256sum -c hashes
