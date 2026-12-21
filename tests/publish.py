from uploads import authorize,ready,upload,link,api
from slots import slots
from library import now,approve
from oauth import advance
from datetime import datetime,timedelta

def command(s,name="schedules",outcome="ok",code=200,at=None):
    return api("/slots/"+s["id"]+"/"+name,dict(outcome=outcome,at=at or s["at"]),code)
def private(s):
    link()
    authorize(s,ready())
    return upload(s)
def reconcile(s):
    return api("/slots/"+s["id"]+"/reconciliations",{})
def reach(s):
    seconds=int((datetime.fromisoformat(s["at"])-now()).total_seconds())+1
    while seconds>0:
        advance(min(600000,seconds))
        seconds-=600000
if __name__=="__main__":
    a,b,c=slots(6)
    private(a)
    pending=command(a,outcome="lost",code=202)
    assert pending["warning"] and command(a,code=202)["scheduleCalls"]==1
    assert reconcile(a)["state"]=="scheduled"
    assert command(a)["state"]=="scheduled"
    assert command(a,"cancellations","lost",202)["warning"]
    assert reconcile(a)["state"]=="cancelled"
    private(b)
    assert command(b)["state"]=="scheduled"
    other=(datetime.fromisoformat(b["at"])+timedelta(minutes=10)).isoformat()
    command(b,at=other,code=409)
    item=ready()
    for action in ["edit","approve"]:
        api("/productions/"+item["id"]+"/reviews",approve(item,other,action=action))
    assert command(b,at=other)["publishAt"]==other
    b["at"]=other
    reach(b)
    assert reconcile(b)["state"]=="published"
    assert reconcile(b)["publications"]==1
    private(c)
    reach(c)
    command(c,code=409)
    assert reconcile(c)["state"]=="private"
