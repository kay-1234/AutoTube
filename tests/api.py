import json
import uuid
from urllib.request import Request, urlopen
from urllib.error import HTTPError
from functools import lru_cache
from pathlib import Path
import subprocess,os

def key(role):
    path="/tmp/autotube-auth/"+role
    if "TEST_LOG" in os.environ:
        return Path(path).read_text()
    return subprocess.check_output(["docker","compose","exec","-T","api","cat",path],text=True)

@lru_cache
def login(role):
    req=Request("http://127.0.0.1:8080/sessions",json.dumps(dict(password=key(role))).encode(),
                {"Content-Type":"application/json","X-Login":"1"})
    with urlopen(req) as r:
        return {"Cookie":r.headers["Set-Cookie"].split(";")[0],"X-CSRF":json.load(r)["csrf"]}

def sign_in(page):
    page.get_by_label("管理者キー").fill(key("admin"))
    page.get_by_role("button",name="ログイン").click()
    page.get_by_role("button",name="企画候補").wait_for()


def api(path, data=None, status=200, method=None):
    req = Request("http://127.0.0.1:8080" + path,
                  json.dumps(data).encode() if data is not None else None,
                  {"Content-Type": "application/json", **login("admin")}, method=method)
    try:
        with urlopen(req, timeout=10) as r:
            assert r.status == status
            return json.load(r)
    except HTTPError as e:
        assert e.code == status, (e.code, status)
        return json.load(e) if e.headers.get_content_type() == "application/json" else None


if __name__ == "__main__":
    channel_key = uuid.uuid4().hex
    path = "/channels/" + channel_key
    config = dict(api("/channels/space-demo?revision=1"), id=channel_key, revision=0)
    for patch in [{"name": ""}, {"budget": dict(config["budget"], monthlyLimit=-1)},
                  {"schedule": dict(config["schedule"], times=["07:00"]*3)}]:
        api(path, config | patch, 400, "PUT")
    first = api(path, config, method="PUT")
    assert api(path, dict(first, name="変更"), method="PUT")["revision"] == 2
    api(path, first, 409, "PUT")
    assert api(path+"?revision=1") == first
    assert api(path)["name"] == "変更"
