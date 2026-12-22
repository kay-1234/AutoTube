from api import api
from uuid import uuid4
import time

def channel(limit=100):
    name="moon-"+uuid4().hex[:8]
    c=api("/workspaces",dict(source="space-demo",id=name))
    c["budget"]["monthlyLimit"]=limit
    api("/channels/"+name,c,method="PUT")
    return name

def prepare(name):
    root="/channels/"+name
    api(root+"/searches?revision=2",dict(region="JP",term="月",since="2026-01-01T00:00:00Z",until="2026-02-01T00:00:00Z"))
    api(root+"/topics/yt-moon/decisions?revision=2",dict(action="accept",reason="自作教材"))

def wait(item):
    for _ in range(240):
        state=api(item)["state"]
        assert state!="failed"
        if state=="complete":return
        time.sleep(1)
    raise TimeoutError()

if __name__=="__main__":
    a,b=channel(),channel(0)
    for name in (a,b): prepare(name)
    prefix=lambda name:"/workspaces/"+name+"/revisions/2"
    x,y=prefix(a),prefix(b)
    api("/channels/"+a+"/topics?revision=1",status=409)
    api("/channels/"+a+"/topics/yt-moon/decisions?revision=1",dict(action="accept",reason="旧版"),409)
    key=str(uuid4())
    body=dict(job=key,topic="yt-moon",scenario="normal")
    draft=api(x+"/drafts",body)
    assert draft["plan"]["story"]["channelId"]==a and draft["plan"]["story"]["revision"]==2
    api(y+"/drafts",body,409)
    api(x+"/drafts?workspace="+b,body,409)
    api("/channels/space-demo/drafts?workspace="+a,body,409)
    api(x.replace("revisions/2","revisions/1")+"/drafts",body,409)
    path="/drafts/"+key+"/motions"
    motion=dict(mode="intro",timeout=False)
    api(y+path,motion,404)
    for stop in ("/workspaces/"+a+"/stop","/operations/stop"):
        api(stop,dict(stopped=True))
        try: api(x+path,motion,409)
        finally: api(stop,dict(stopped=False))
    task=api(x+path,motion)["task"]
    assert api(x+path,motion)["task"]==task
    api(y+path+"/"+task,status=404)
    item="/productions/"+task
    proof=dict(sourceVerified=True,rightsKnown=True,disclosed=True,missingAudio=True)
    api(y+item+"/edits",proof,404)
    api(x+item+"/edits",proof)
    api(x+item+"/edits",proof)
    data=api("/channels/"+a+"/reservations")
    assert [e["units"] for e in data]==[1,5,7] and all(e["revision"]==2 for e in data)
    assert not api("/channels/"+b+"/reservations")
    wait(item+"?workspace="+a)
    api(y+item+"/repairs",dict(stage="speech"),404)
    repair=dict(stage="speech")
    for stop in ("/workspaces/"+a+"/stop","/operations/stop"):
        api(stop,dict(stopped=True))
        try:
            api(item+"/repairs?workspace="+a,repair,409)
            api(x+item+"/repairs",repair,409)
        finally: api(stop,dict(stopped=False))
    api(x.replace("revisions/2","revisions/1")+item+"/repairs",repair,409)
    first=api("/library?workspace="+a)[0]
    assert first["repairable"] and first["revision"]==2 and not first["ready"]
    api(x+item+"/repairs",repair)
    api(x+item+"/repairs",repair,409)
    wait(item+"?workspace="+a)
    second=api("/library?workspace="+a)[0]
    assert second["edition"]==2 and second["ready"] and not second["repairable"]
    assert not api("/library?workspace="+b)
    api(item+"/files/video.srt?workspace="+b,status=404)
    api(item+"/files/video.mp4",status=404)
