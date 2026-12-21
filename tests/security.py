from urllib.request import Request,urlopen
from urllib.error import HTTPError
from uuid import uuid4
import subprocess,os,json
from pathlib import Path

def check(path,expected,headers={},body=None):
    try:
        with urlopen(Request("http://127.0.0.1:8080"+path,body,headers)) as r:
            assert r.status==expected
    except HTTPError as e:
        assert e.code==expected,(e.code,expected)
if __name__=="__main__":
    p="/productions/"+str(uuid4())
    for path in [p,p+"/assets",p+"/files/video.mp4",p+"/files/video.srt",p+"/quality","/channels/space-demo"]:
        check(path,401)
    check("/productions",401,body=b"{}")
    from api import api,login,key
    other=login("limited")
    for path in [p,p+"/files/video.mp4",p+"/files/video.srt","/channels/space-demo"]:
        check(path,403,other)
    headers=login("admin")
    check("/productions",403,{"Cookie":headers["Cookie"]},b"{}")
    check("/sessions",401,{"Content-Type":"application/json","X-Login":"1"},b'{"password":"dummy-marker-546"}')
    logs=Path(os.environ["TEST_LOG"]).read_text() if "TEST_LOG" in os.environ else subprocess.check_output(["docker","compose","logs","api"],text=True)
    audit=api("/audit")
    assert any(a["status"]==403 for a in audit)
    for value in [key("admin"),"dummy-marker-546"]:
        assert value not in logs+json.dumps(api("/channels/space-demo"))+json.dumps(audit)
