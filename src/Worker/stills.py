import hashlib
import shutil
import json
import math
from PIL import Image, ImageDraw, ImageFont

FONT = "/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc"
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


def prepare(story, folder, previous=None, provider=draw, model="local-shapes-v1"):
    """Write into an unpublished edition. Prior editions are read only."""
    old = json.loads((previous/"stills.json").read_text()) if previous else []
    records = []
    for i,scene in enumerate(story["scenes"]):
        name=f"frame{i}.png"
        dest=folder/name
        temp=folder/f"new-{name}"
        inputs=dict(asset=scene["asset"],ratio="9:16",model=model,revision=story["revision"])
        reused=i<len(old) and old[i]["inputs"]==inputs
        try:
            if reused:
                shutil.copyfile(previous/name,temp)
            else:
                provider(scene["asset"],temp)
            with Image.open(temp) as img:
                if img.size!=(1080,1920) or img.format!="PNG":
                    raise OSError("invalid frame")
                img.verify()
            digest=hashlib.sha256(temp.read_bytes()).hexdigest()
            if reused and digest!=old[i]["hash"]:
                raise OSError("source changed")
            temp.replace(dest)
        finally:
            temp.unlink(missing_ok=True)
        records.append(dict(name=name,inputs=inputs,hash=digest,reused=reused,
                            license="fixture-only",cost=0 if reused else 1))
    (folder/"stills.json").write_text(json.dumps(records))
    return records
