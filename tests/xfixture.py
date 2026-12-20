from api import api
from uuid import uuid4

def channel(limit):
    config=dict(api("/channels/space-demo"),id=uuid4().hex,revision=0)
    config["budget"]["monthlyLimit"]=limit
    api("/channels/"+config["id"],config,method="PUT")
    return "/channels/"+config["id"]

root=channel(5)
path=root+"/x-fixtures"
q=dict(job=str(uuid4()),revision=1,region="JP",regional=True,counts=False,mockKey=True,simulate429=False)
assert api(path,dict(q,regional=False))["calls"]==0
assert api(path,dict(q,mockKey=False))["calls"]==0
assert api(root+"/reservations")==[]
assert api(path,q)["calls"]==1
assert api(path,q)["calls"]==0
assert api(path,dict(q,regional=False,counts=True,job=str(uuid4())))["calls"]==1
assert sum(e["actual"] for e in api(root+"/reservations"))==5
assert api(path,dict(q,job=str(uuid4())))["state"]=="budget"
assert {t["source"] for t in api(root+"/topics")["items"] if t["source"].startswith("x-")}=={"x-region","x-count"}
path=channel(10)+"/x-fixtures"
api(path,dict(q,simulate429=True),429)
api(path,dict(q,job=str(uuid4())),429)
