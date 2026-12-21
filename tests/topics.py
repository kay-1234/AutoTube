from api import api
from uuid import uuid4

url="/channels/space-demo/topics"
items=api(url)["items"]
moon=[i for i in items if i["term"]=="月"]
assert {"youtube","rss"} <= {i["source"] for i in moon}
key=uuid4().hex
config=dict(api("/channels/space-demo"),id=key,revision=0,keywords=["火星"],exclude=["禁止"])
api("/channels/"+key,config,method="PUT")
url="/channels/"+key+"/topics"
assert api(url)["skip"]
for term in ["禁止","火星禁止"]:
    api(url,dict(term=term),400)
manual=api(url,dict(term="火星の朝"))
path=url+"/"+manual["id"]+"/decisions"
for action in ["hold","accept","reject"]:
    api(path,dict(action=action,reason="確認"))
assert api(url)["skip"]
assert len(api(path))==3
