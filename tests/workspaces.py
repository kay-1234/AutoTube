from api import api,login
from security import check
from uuid import uuid4
import time
def clone(name):
    return api("/workspaces",dict(source="space-demo",id=name))
if __name__=="__main__":
    name="limited"
    config=clone(name)
    url="/workspaces/"+name
    assert not api(url)["connected"] and not api(url)["jobs"]
    assert not api("/channels/limited/reservations")
    assert config["publishing"]["credentialRef"] is None
    config.update(genre="nature",name="自然")
    config["schedule"]["times"]=["06:00","13:00","21:00"]
    config["budget"]["monthlyLimit"]=0
    config=api("/channels/limited",config,method="PUT")
    assert api("/channels/space-demo")["genre"]!=config["genre"]
    assert api("/channels/space-demo")["schedule"]["times"]!=config["schedule"]["times"]
    api(url+"/stop",dict(stopped=True))
    assert not api("/workspaces/space-demo")["stopped"]
    api(url+"/stop",dict(stopped=False))
    api(url+"/jobs",dict(key=str(uuid4())),409)
    assert api("/channels/space-demo")["budget"]["monthlyLimit"]>0
    config["budget"]["monthlyLimit"]=100
    api("/channels/limited",config,method="PUT")
    key=str(uuid4())
    api(url+"/jobs",dict(key=key))
    check("/workspaces/space-demo",403,login("limited"))
    check("/workspaces/limited",200,login("limited"))
    for _ in range(240):
        job=next(j for j in api(url)["jobs"] if j["id"]==key)
        assert job["state"]!="failed"
        if job["state"]=="complete": break
        time.sleep(1)
    else: raise TimeoutError()
    assert api(url+"/jobs/"+key+"/assets")
    api("/workspaces/space-demo/jobs/"+key+"/assets",status=404)
