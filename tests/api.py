import json
import uuid
from urllib.request import Request, urlopen
from urllib.error import HTTPError


def api(path, data=None, status=200, method=None):
    req = Request("http://127.0.0.1:8080" + path,
                  json.dumps(data).encode() if data is not None else None,
                  {"Content-Type": "application/json"}, method=method)
    try:
        with urlopen(req, timeout=10) as r:
            assert r.status == status
            return json.load(r)
    except HTTPError as e:
        assert e.code == status, (e.code, status)
        return json.load(e) if e.headers.get_content_type() == "application/json" else None


if __name__ == "__main__":
    key = uuid.uuid4().hex
    path = "/channels/" + key
    config = dict(api("/channels/space-demo?revision=1"), id=key, revision=0)
    for patch in [{"name": ""}, {"budget": dict(config["budget"], monthlyLimit=-1)},
                  {"schedule": dict(config["schedule"], times=["07:00"]*3)}]:
        api(path, config | patch, 400, "PUT")
    first = api(path, config, method="PUT")
    assert api(path, dict(first, name="変更"), method="PUT")["revision"] == 2
    api(path, first, 409, "PUT")
    assert api(path+"?revision=1") == first
    assert api(path)["name"] == "変更"
