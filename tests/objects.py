from api import api,login
from oauth import advance
from security import check
from library import library
from urllib.request import urlopen,Request
import hashlib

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
