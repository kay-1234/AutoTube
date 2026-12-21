from api import api,login
from oauth import advance
from security import check
from library import library
from urllib.request import urlopen,Request
import hashlib
from uuid import uuid4

item=next(i for i in library() if i["ready"])
path="/workspaces/space-demo/jobs/"+item["id"]
url=api(path+"/links",dict(name="video.srt",seconds=30))["url"]
files=api(path+"/assets")
with urlopen(Request("http://127.0.0.1:8080"+url,headers=login("admin"))) as r:
    assert hashlib.sha256(r.read()).hexdigest().upper()==next(a["hash"] for a in files if a["name"]=="video.srt")
check(url,403,login("limited"))
check(url.replace("space-demo","limited"),403,login("admin"))
advance(31)
check(url,403,login("admin"))

# Both paths have their own virtual clock. The wall clock remains a hard limit.
other=next(j for j in api("/workspaces/limited")["jobs"] if j["state"]=="complete")
prefix="/workspaces/limited/jobs/"+other["id"]
second=api(prefix+"/links",dict(name="video.srt",seconds=120))["url"]
check(second,200,login("admin"))
advance(121)
check(second,200,login("admin"))
api("/channels/space-demo/clock?workspace=limited",dict(seconds=121))
check(second,403,login("admin"))

# The fixed script and sample routes must not write to the default workspace
# when a different channel was selected. The per-workspace jobs route remains valid.
key=str(uuid4())
suffix="?workspace=limited"
api("/productions"+suffix,dict(key=key,channelId="space-demo",revision=1),409)
api("/productions/"+key,status=404)
api("/channels/space-demo/drafts"+suffix,dict(job=key,topic="demo",scenario="ok"),409)
api("/drafts/"+key+"/motions"+suffix,dict(mode="still",timeout=False),409)
api("/drafts/"+key+"/motions/"+key+suffix,status=409)
api("/productions/"+key+"/edits"+suffix,dict(sourceVerified=True,rightsKnown=True,disclosed=True),409)
