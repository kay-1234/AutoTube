import time
from api import api
from drafts import make_draft
from motion import request

draft=make_draft()
motion=request(draft,"intro")
path="/productions/"+motion["task"]
order=dict(sourceVerified=True,rightsKnown=True,disclosed=True)
assert api(path+"/edits",dict(order,missingAudio=True))["id"]==motion["task"]
assert api(path+"/edits",dict(order,missingAudio=True))["id"]==motion["task"]
for _ in range(480):
    job=api(path)
    assert job["state"]!="failed"
    if job["state"]=="complete":
        break
    time.sleep(.5)
else:
    raise TimeoutError()
review=api(path+"/quality")
assert review["rework"]==["speech"] and not review["publishable"]
before=api(path+"/assets")
assert api(path+"/repairs",dict(stage="speech"))["edition"]==2
for _ in range(480):
    repaired=api(path)
    assert repaired["state"]!="failed"
    if repaired["state"]=="complete":
        break
    time.sleep(.5)
else:
    raise TimeoutError()
assert job["steps"][:2]==repaired["steps"][:2]
assert job["steps"]==repaired["steps"][:3] and len(repaired["steps"])==4
job=repaired
def frames(items):
    return {a["name"]:a["hash"] for a in items if a["name"].endswith(".png")}
assert len(frames(before))==6 and frames(before)==frames(api(path+"/assets"))
review=api(path+"/quality")
assert review["state"]=="awaitingApproval" and not review["publishable"]
assert review["seconds"]==5 and review["audio"] and not review["black"]
files=api(path+"/assets")
assert {"video.mp4","video.srt","quality.json","plan.json","stills.json"} <= {f["name"] for f in files}
for flag,stage in [("sourceVerified","script"),("rightsKnown","images"),("disclosed","disclosure")]:
    bad=api(path+"/quality",dict(order,**{flag:False}),method="PUT")
    assert bad["rework"]==[stage] and not bad["publishable"]
    assert api(path+"/quality",order,method="PUT")["state"]=="awaitingApproval"
assert api(path)["steps"]==job["steps"]
duplicate=request(make_draft(),"still")
api("/productions/"+duplicate["task"]+"/edits",order,409)
