from library import api,approve,library
from slots import slots,bind
from oauth import link

def ready():
    return next(i for i in library() if i["ready"])
def authorize(s,item):
    bind(s,item)
    api("/productions/"+item["id"]+"/reviews",approve(item,s["at"]))
def upload(s,outcome="ok",status=200,destination="demo-jp"):
    return api("/slots/"+s["id"]+"/uploads",dict(outcome=outcome,destination=destination),status)
if __name__=="__main__":
    link()
    item=ready()
    a,b,c=slots(3)
    bind(a,item)
    upload(a,status=409)
    authorize(a,item)
    upload(a,status=409,destination="demo-alt")
    paused=upload(a,"disconnect")
    assert paused["offset"]>0 and paused["starts"]==1
    done=upload(a)
    assert done["session"]==paused["session"] and done["state"]=="private" and done["starts"]==1
    assert upload(a)["video"]==done["video"]
    link()
    authorize(b,item)
    lost=upload(b,"lost")
    assert lost["state"]=="unknown" and upload(b)==lost
    assert api("/slots/"+b["id"]+"/reconciliations",{})["starts"]==1
