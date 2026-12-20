from drafts import make_draft
from api import api
from concurrent.futures import ThreadPoolExecutor

def request(draft,mode,timeout=False):
    path="/drafts/"+draft["input"]["job"]+"/motions"
    data=dict(mode=mode,timeout=timeout)
    with ThreadPoolExecutor(2) as pool:
        a,b=pool.map(lambda _:api(path,data),range(2))
    assert a==b
    task=api(path+"/"+a["task"])
    assert task["seconds"]=={"still":0,"intro":5,"full":30}[mode]
    assert task["state"]==("confirmFallback" if timeout else "ready")
    assert api(path,data)["task"]==a["task"]
    return task
if __name__=="__main__":
    draft=make_draft()
    for mode in ("still","intro","full"):
        request(draft,mode)
    request(make_draft(),"intro",True)
