"""Only the isolated fixture Compose project. No endpoint triggers the scheduler."""
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime,timedelta,timezone
import math,os,subprocess,time
from api import api,login
from urllib.request import urlopen
from studio import channel
from playwright.sync_api import expect

def until(probe,seconds=45):
    end=time.monotonic()+seconds
    while time.monotonic()<end:
        value=probe()
        if value: return value
        time.sleep(.4)
    raise AssertionError(probe)

def exercise_daily(page):
    name,other=channel(),channel()
    root="/channels/"+name
    def own(path,*args,**kwargs):
        return api(path+("&" if "?" in path else "?")+"workspace="+name,*args,**kwargs)
    def ops(): return own("/operations")
    def clock(seconds):
        return datetime.fromisoformat(own("/channels/space-demo/clock",dict(seconds=seconds))["now"])
    def config(**kw):
        return api(root,dict(api(root),**kw),method="PUT")
    initial=api("/operations?workspace="+other)
    assert ops()["daily"] is None
    c=config(keywords=["月","星"],selection=dict(minViews=1,minGain=1,maxMinutes=120,repeatDays=7))
    options=dict(revision=c["revision"],minutes=60,lessons=True)
    path="/operations/daily"
    own(path,dict(options,revision=2),409,"PUT")
    own(path,dict(options,lessons=False),422,"PUT")
    own(path,dict(options,minutes=0),422,"PUT")
    now=clock(0).astimezone(timezone(timedelta(hours=9)))
    start=(now+timedelta(days=1)).replace(hour=4,minute=30,second=0,microsecond=0)
    clock(math.ceil((start-now).total_seconds())-1)
    def slots(n=0): return own("/slots?date="+(start+timedelta(days=n)).date().isoformat())
    def entries(): return api(root+"/reservations")
    page.get_by_role("button",name="本日の運営",exact=True).click()
    page.get_by_label("運営チャンネル").select_option(name)
    expect(page.get_by_role("heading",name=name+" · "+name)).to_be_visible()
    page.get_by_text("定時制作の設定",exact=True).click()
    page.get_by_label("自作教材の定時制作を許可").check()
    page.get_by_role("button",name="定時制作を開始",exact=True).click()
    expect(page.get_by_text("定時制作中",exact=True)).to_be_visible()
    for w in (360,1280):
        page.set_viewport_size(dict(width=w,height=900))
        assert page.evaluate("document.documentElement.scrollWidth<=innerWidth")
    until(lambda:len(slots())==3)
    assert not entries() and all(not s["production"] for s in slots())
    first=ops()["daily"]["collected"]
    assert first
    # Two instances share the same PostgreSQL and media. The extra instance has no published port.
    compose=["docker","compose"]
    ci=os.environ.get("GITHUB_ACTIONS")=="true" and not os.environ.get("TEST_LOG")
    extra=None
    try:
        if ci:
            extra=subprocess.check_output(compose+["run","--no-deps","-d","api"],text=True).strip().splitlines()[-1]
            until(lambda:subprocess.run(["docker","exec",extra,"curl","-fsS","http://localhost:8080/health/ready"],
                stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL).returncode==0)
        with ThreadPoolExecutor(3) as pool:
            list(pool.map(lambda _:own(path,options,method="PUT"),range(3)))
        clock(1)
        job=until(lambda:slots()[0]["production"])
        before=entries()
        assert len(before)==3 and ops()["daily"]["collected"]==first
        if ci:
            subprocess.run(compose+["restart","api"],check=True)
            login.cache_clear()
            def ready():
                try:
                    with urlopen("http://127.0.0.1:8080/health/ready",timeout=2) as response:
                        return response.status==200
                except OSError: return False
            until(ready)
    finally:
        if extra: subprocess.run(["docker","rm","-f",extra],check=True)
    until(lambda:slots()[0]["dailyStatus"]=="review",240)
    assert entries()==before and slots()[0]["production"]==job and not slots()[0]["starts"]
    assert len(own("/library"))==1
    def grant():
        state=own("/channels/space-demo/authorizations",dict(destination="demo-alt"))["state"]
        return own("/channels/space-demo/callbacks",dict(state=state,destination="demo-alt"))
    grant()
    s=slots()[0]
    consent=dict(ids=[s["id"]],destination="demo-alt",daily=1,until=s["at"],visibility="private",terms=True)
    own("/automation",consent)
    assert own("/automation/runs",{})["scheduled"]==0
    ticks=ops()["daily"]["ticks"]
    until(lambda:ops()["daily"]["ticks"]>ticks)
    assert not slots()[0]["starts"]
    own("/automation",method="DELETE")
    item=own("/library")[0]
    own("/productions/"+job+"/reviews",dict(action="approve",edition=item["edition"],title=item["title"],
        description="自作教材",destination="demo-alt",at=s["at"],visibility="private",kids=False,
        disclosed=True,reason="確認済み"))
    until(lambda:slots()[0]["dailyStatus"]=="permission")
    assert not slots()[0]["starts"]
    own("/automation",consent)
    until(lambda:slots()[0]["state"]=="scheduled")
    assert slots()[0]["starts"]==slots()[0]["scheduleCalls"]==1
    own("/automation",method="DELETE")
    api("/workspaces/"+name+"/stop",dict(stopped=True))
    clock(5*3600)
    until(lambda:ops()["daily"]["status"]=="paused")
    assert entries()==before
    clock(3*3600)
    api("/workspaces/"+name+"/stop",dict(stopped=False))
    until(lambda:slots()[1]["state"]=="missed")
    assert slots()[0]["publications"]==1 and entries()==before
    assert not slots()[1]["starts"]
    # Advance to the next day's first start. Yesterday's grant is not reusable.
    clock(16*3600)
    next_job=until(lambda:len(slots(1))==3 and slots(1)[0]["production"])
    assert next_job!=job and len(entries())==6 and not slots(1)[0]["starts"]
    assert ops()["daily"]["collected"]!=first
    assert slots()[0]["scheduleCalls"]==1
    until(lambda:slots(1)[0]["dailyStatus"]=="review",240)
    assert not slots(1)[0]["starts"]
    config(genre="nature")
    until(lambda:ops()["daily"]["status"]=="revision")
    own(path,method="DELETE")
    assert ops()["daily"] is None
    assert initial["daily"] is None and not api("/library?workspace="+other)
    assert not api("/channels/"+other+"/reservations")
