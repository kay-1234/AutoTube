from comparison import screen,expect
from api import api
from uuid import uuid4
import time

scope="study-"+uuid4().hex[:8]
path="/analytics/experiments?workspace="+scope
jobs="/workspaces/"+scope+"/jobs"
def produce():
    key=str(uuid4())
    api(jobs,dict(key=key))
    return key

def hashes(key):
    for _ in range(240):
        state=api("/productions/"+key+"?workspace="+scope)["state"]
        assert state!="failed"
        if state=="complete":
            return {a["name"]:a["hash"] for a in api(jobs+"/"+key+"/assets")}
        time.sleep(1)
    raise TimeoutError()

def test(p,width):
    def wait(): p.locator("insight-page h1[aria-busy=false]").wait_for()
    def click(name):
        p.get_by_role("button",name=name,exact=True).click()
        wait()
    p.get_by_label("チャンネル",exact=True).select_option(scope)
    wait()
    p.get_by_label("仮説").fill("短い字幕で読みやすくなる")
    click("差分をプレビュー")
    expect(p.get_by_text("12文字 → 6文字",exact=False).first).to_be_visible()
    draft=api(path)
    assert draft["width"]==12
    if width==1280: keys.append(produce())
    click("判断保留")
    assert api(path)["width"]==12
    click("手動承認して適用")
    api(path,dict(version=draft["version"],action="approve"),409)
    assert api(path)["width"]==6
    assert api("/analytics/experiments")["width"]==12
    if width==1280: keys.append(produce())
    click("評価を保留")
    assert api(path)["width"]==6
    click("前版に戻す")
    assert api(path)["width"]==12
    if width==1280: keys.append(produce())

if __name__=="__main__":
    api("/workspaces",dict(source="space-demo",id=scope))
    assert api(path)["width"]==12
    keys=[]
    screen("experiment",test)
    a,b,c=map(hashes,keys)
    for file in ("video.srt","video.mp4"):
        assert a[file]==c[file] and a[file]!=b[file]
    assert hashes(keys[0])==a
    from trial_history import run
    run(scope,keys)
