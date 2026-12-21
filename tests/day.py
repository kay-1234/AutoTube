from publish import *
from slots import bind
from oauth import base
from uuid import uuid4

def unavailable(slot):
    return api("/slots/"+slot["id"]+"/reconciliations",dict(outcome="unavailable"),202)

def receiver():
    a,b,c=slots(10)
    private(a)
    command(a,outcome="invalid",code=400)
    assert reconcile(a)["scheduleCalls"]==0
    command(a,outcome="failed",code=409)
    assert reconcile(a)["state"]=="private"
    pending=command(a,outcome="notReached",code=202)
    assert unavailable(a)["state"]=="schedulePending"
    assert command(a,code=202)["scheduleCalls"]==pending["scheduleCalls"]
    assert reconcile(a)["state"]=="private"
    command(a)
    command(a,"cancellations","invalid",400)
    command(a,"cancellations","failed",409)
    assert reconcile(a)["state"]=="scheduled"
    command(a,"cancellations","notReached",202)
    assert unavailable(a)["warning"]
    assert reconcile(a)["state"]=="scheduled"
    command(a,"cancellations","lost",202)
    assert unavailable(a)["state"]=="cancelPending"
    assert reconcile(a)["state"]=="cancelled"
    private(b)
    command(b,outcome="lost",code=202)
    assert unavailable(b)["state"]=="schedulePending"
    assert reconcile(b)["state"]=="scheduled"
    reach(b)
    command(b,"cancellations",code=409)
    assert reconcile(b)["state"]=="published"

if __name__=="__main__":
    receiver()

def exercise():
    from uploads import authorize
    from datetime import timezone
    items=[]
    for item in api("/library"):
        if item["state"]!="complete": continue
        url="/productions/"+item["id"]
        if not any(f["name"]=="quality.json" for f in api(url+"/assets")): continue
        report=api(url+"/quality",dict(sourceVerified=True,rightsKnown=True,disclosed=True),method="PUT")
        assert report["state"]=="awaitingApproval"
        items.append(item)
    assert len(items)>=3
    group=slots(1)
    assert [datetime.fromisoformat(s["at"]).astimezone(timezone(timedelta(hours=9))).hour for s in group]==[7,12,20]
    for i,(s,item) in enumerate(zip(group,items)):
        link()
        bind(s,item)
        upload(s,status=409)
        authorize(s,item)
        if i==0:
            advance(3601)
            upload(s,status=409)
            api(base+"/refreshes",{})
        if i==1:
            url=base+"/reservations"
            used=sum(e["estimate"] if e["actual"] is None else e["actual"] for e in api(url)
                     if e["month"]==datetime.now(timezone(timedelta(hours=9))).strftime("%Y-%m"))
            job=str(uuid4())
            api(url,dict(job=job,revision=1,units=15000-used,product="fixture"))
            try:
                upload(s,status=409)
            finally:
                api(url+"/"+job,dict(actual=0),method="PUT")
        if i==2:
            upload(s,"disconnect")
        assert upload(s)["starts"]==1
        command(s)
        reach(s)
        assert reconcile(s)["publications"]==1
        assert reconcile(s)["publications"]==1

if __name__=="__main__":
    exercise()
