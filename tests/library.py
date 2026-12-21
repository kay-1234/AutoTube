from oauth import api,link,advance
from datetime import datetime,timedelta

def now():
    return datetime.fromisoformat(advance(0))
def library():
    return api("/library")
def approve(item,at,**changes):
    return dict(dict(edition=item["edition"],title="月の図形",description="図形テスト",destination="demo-jp",
                     at=at,visibility="private",kids=False,disclosed=True,action="approve",reason="確認"),**changes)

if __name__=="__main__":
    link()
    item=next(i for i in library() if i["ready"])
    path="/productions/"+item["id"]+"/reviews"
    data=approve(item,(now()+timedelta(hours=2)).isoformat())
    api(path,dict(data,kids=None),422)
    api(path,dict(data,edition=0),409)
    api(path,data)
    api(path,data,409)
    api(path,dict(data,action="edit",title="改訂"))
    assert not next(i for i in library() if i["id"]==item["id"])["approved"]
    api(path,dict(data,action="return"))
    assert len(api(path))>=3
