from api import api
from uuid import uuid4

path="/channels/space-demo"
def make_draft():
    topic=next(t for t in api(path+"/topics")["items"] if t["id"]=="yt-moon")
    api(path+"/topics/"+topic["id"]+"/decisions",dict(action="accept",reason="図形の例"))
    def create(case):
        req=dict(job=str(uuid4()),topic=topic["id"],scenario=case)
        result=api(path+"/drafts",req)
        assert api(path+"/drafts",req)==result
        return result
    for case in ["malformed","unsupported","instruction"]:
        bad=create(case)
        assert bad["state"]=="blocked" and bad["attempts"]<=3 and bad["plan"] is None
    fixed=create("repair")
    assert fixed["state"]=="review" and fixed["attempts"]==2
    draft=create("normal")
    assert draft["state"]=="review" and draft["plan"]["source"]=="moon"
    assert len(draft["plan"]["story"]["scenes"])==6
    return draft
if __name__=="__main__":
    make_draft()
