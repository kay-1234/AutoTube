from api import api
from uuid import uuid4
from concurrent.futures import ThreadPoolExecutor

key=uuid4().hex
config=dict(api("/channels/space-demo"),id=key,revision=0)
config["budget"].update(monthlyLimit=100,maxRetries=0)
api("/channels/"+key,config,method="PUT")
path="/channels/"+key+"/reservations"
def reserve(job):
    return api(path,dict(job=job,revision=1,units=80,product="fixture"))
jobs=[str(uuid4()),str(uuid4())]
with ThreadPoolExecutor(2) as pool:
    results=list(pool.map(reserve,jobs))
assert sorted(r["state"] for r in results)==["budget","reserved"]
winner=next(r for r in results if r["state"]=="reserved")
assert reserve(winner["job"])==winner
url=path+"/"+winner["job"]
api(url,dict(actual=None),method="PUT")
assert reserve(str(uuid4()))["state"]=="budget"
for _ in range(2):
    api(url,dict(actual=20),method="PUT")
assert len(api(path))==1 and reserve(str(uuid4()))["state"]=="reserved"
api(url,dict(actual=10),409,"PUT")
api(path,dict(job=str(uuid4()),revision=1,units=1,product="fixture",attempt=1),400)
api(path,dict(job=str(uuid4()),revision=2,units=1,product="fixture"),409)
