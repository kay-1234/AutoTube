from api import api
from slots import slots,bind
from library import now,library
from oauth import link,advance,revoke
from datetime import timedelta

def consent(group,**options):
    return dict(dict(ids=[s["id"] for s in group],destination="demo-jp",daily=3,
        until=(now()+timedelta(days=4)).isoformat(),visibility="private",terms=True),**options)

def run():
    link()
    group=slots(3)
    items=[i for i in library() if i["ready"]]
    assert len(items)>=3
    for s,item in zip(group,items):
        bind(s,item)
    path="/automation"
    def execute(): return api(path+"/runs",{})
    assert not api(path)["enabled"]
    api(path,consent(group,terms=False),422)
    api(path,consent(group,destination="demo-alt"),409)
    api(path,consent(group,until=(now()+timedelta(seconds=10)).isoformat()))
    advance(11)
    assert execute()["state"]=="manual"
    api(path,consent(group))
    revoke()
    assert execute()["state"]=="manual"
    link()
    api(path,consent(group))
    assert execute()["scheduled"]==3
    assert execute()["scheduled"]==0
    assert all(s["starts"]==1 and s["scheduleCalls"]==1 for s in slots(3))
    api(path,method="DELETE")
    assert not api(path)["enabled"]
    assert any(a["operation"]=="POST /automation/runs" for a in api("/audit"))
if __name__=="__main__": run()
