from api import api
from datetime import datetime, timezone, timedelta
from uuid import uuid4

url="/videos/"+uuid4().hex+"/observations"
now=datetime.now(timezone.utc)
def observe(minutes, count, hidden=False):
    return api(url,dict(observedAt=(now-timedelta(minutes=minutes)).isoformat(),viewCount=count,hidden=hidden))

observe(50000,90000)
assert observe(100,120000)["delta"] is None
second=observe(37,150000)
assert second["delta"]==30000 and second["seconds"]==3780
assert observe(36,149000)["status"]=="correction"
assert observe(35,None)["status"]=="missing"
assert observe(34,0)["delta"]==-149000
assert observe(33,None,True)["status"]=="private"
assert len(api(url))==6
