import hashlib
import shutil
import json
import math
from PIL import Image, ImageDraw, ImageFont

FONT = "/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc"
def lesson(key, step, path):
    orbit = key == "orbit"
    ink, accent = ("#83eedc","#ffce83") if orbit else ("#b59cff","#ffdd8c")
    tint = "#10304a" if orbit else "#28194b"
    gradient = Image.linear_gradient("L").resize((1080,1920))
    image = Image.composite(Image.new("RGB",gradient.size,"#080d26"),
                            Image.new("RGB",gradient.size,tint),gradient)
    c = ImageDraw.Draw(image)

    def dot(x,y,r,fill):
        c.ellipse((x-r,y-r,x+r,y+r),fill=fill)

    def spoke(angle,radius):
        return (540+radius*math.cos(angle),820+radius*math.sin(angle))

    for i in range(93):
        x,y=(i*457+137)%1080,(i*i*47+13)%1820
        if 285<y<1330 and math.hypot(x-540,y-820)>412:
            dot(x,y,1+i%3,"#647e9a")
    c.text((90,155),"ORBIT" if orbit else "STAR PATTERNS",
           font=ImageFont.truetype(FONT,42),fill=ink)
    c.text((874,166),f"0{step} / 06",font=ImageFont.truetype(FONT,30),fill=ink)
    for i in range(6):
        x=90+i*151
        c.rounded_rectangle((x,250,x+132,258),radius=4,fill=ink if i<step else "#445071")
    if orbit:
        for r in (142,177,355):
            c.ellipse((540-r,820-r,540+r,820+r),outline="#2c5366",width=2)
        dot(540,820,122,ink)
        dot(540,820,116,"#2b88db")
        for offset in [-48,0,48]:
            half=math.sqrt(116**2-offset**2)
            c.line((540-half,820+offset,540+half,820+offset),fill="#85dbee",width=3)
        c.ellipse((482,704,598,936),outline="#85dbee",width=3)
        c.line((540,704,540,936),fill="#85dbee",width=3)
        if step>1:
            end=(step-2)*90
            if end:
                c.arc((185,465,895,1175),-end,0,fill=accent,width=7)
                for i in range(step-2):
                    dot(*spoke(-i*math.pi/2,355),12,accent)
            x,y=spoke(-math.radians(end),355)
            dot(x,y,57,"#182639")
            dot(x,y,48,"#fff7d8")
            for dx,dy,r in [(-18,-10,10),(0,22,11),(19,-20,6)]:
                dot(x+dx,y+dy,r,"#e5dcb6")
    else:
        points=[spoke(2*math.pi*i/5-math.pi/2,364) for i in range(5)]
        order=[0,1,2,3,4,0] if step<4 else [0,2,4,1,3,0]
        count=[0,1,5,1,3,5][step-1]
        for a,b in zip(order[:count],order[1:]):
            c.line([points[a],points[b]],fill=ink,width=9)
        for x,y in points:
            dot(x,y,42,"#47385f")
            c.polygon([(x+math.cos(i*math.pi/4)*r,y+math.sin(i*math.pi/4)*r)
                       for i,r in enumerate([54,15]*4)],fill=accent)
            dot(x,y,10,"#fffaf0")
    image.save(path)


def draw(asset, path):
    key, _, number = asset.partition("-")
    if key in ("orbit","stars") and number in ("1","2","3","4","5","6"):
        return lesson(key,int(number),path)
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
