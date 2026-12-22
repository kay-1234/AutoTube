from datetime import datetime,timezone,timedelta
from uuid import uuid4
from api import api
from studio import channel
from playwright.sync_api import expect


def exercise_selection(page):
    name=channel()
    root="/channels/"+name
    config=api(root)
    policy=dict(minViews=160000,minGain=10000,maxMinutes=120,repeatDays=7)
    api(root,dict(config,selection=dict(policy,maxMinutes=0)),400,"PUT")
    updated=api(root,dict(config,selection=policy,keywords=["月","星"]),method="PUT")
    rev=updated["revision"]
    def search():
        for term in ("月","星"):
            api(root+"/searches",dict(region="JP",term=term,since="2026-01-01T00:00:00Z",until="2026-02-01T00:00:00Z"))
    def choose():
        return api(root+f"/selections?revision={rev}",{})
    def by_id(report,video):
        return next(x for x in report["rows"] if x["id"]=="yt-"+video)
    assert choose()["skipReason"]=="empty"
    search()
    assert api(root+"/topics")["selection"] is None
    api(root+"/selections?revision=2",{},409)
    api(root+"/x-fixtures",dict(job=str(uuid4()),revision=rev,region="JP",regional=True,
        counts=False,mockKey=True,simulate429=False))
    expenses=api(root+"/reservations")
    first=choose()
    assert first==choose()==api(root+"/topics")["selection"]
    assert first["skipReason"] is None
    assert first["selected"]==["yt-moon","yt-orbit"]
    assert by_id(first,"orbit")["reasons"]==["popular"]
    moon=by_id(first,"moon")
    assert moon["reasons"]==["growth"] and any(x.startswith("rss-") for x in moon["sources"])
    assert any(x.startswith("x-") for x in moon["sources"])
    assert expenses==api(root+"/reservations")
    page.get_by_role("button",name="企画候補",exact=True).click()
    page.get_by_label("制作チャンネル").select_option(name)
    expect(page.get_by_text(f"{name} · 設定版 {rev}",exact=True)).to_be_visible()
    page.get_by_role("button",name="候補を自動選定").click()
    expect(page.get_by_text("推薦 2件",exact=False)).to_be_visible()
    for width in (1280,360):
        page.set_viewport_size(dict(width=width,height=900))
        assert page.evaluate("document.documentElement.scrollWidth<=innerWidth")
        page.screenshot(path=f"artifacts/selection-{width}.png",full_page=True)
    api(root+"/topics/yt-orbit/decisions",dict(action="hold",reason="手動保留"))
    assert by_id(choose(),"orbit")["reasons"]==["held"]
    api(root+"/topics/yt-moon/decisions",dict(action="accept",reason="図形"))
    api(f"/workspaces/{name}/revisions/{rev}/drafts",dict(job=str(uuid4()),topic="yt-moon",scenario="normal"))
    assert by_id(choose(),"moon")["reasons"]==["repeat"]
    before=api(root+"/reservations")
    now=datetime.now(timezone.utc)-timedelta(seconds=10)
    for index,count in enumerate([100,None,10,15000,None]):
        api("/videos/stars/observations",dict(observedAt=(now+timedelta(seconds=index)).isoformat(),viewCount=count,hidden=index==4))
        result=choose()
        if index==4:
            assert all(x["id"]!="yt-stars" for x in result["rows"])
        else:
            assert ("growth" in by_id(result,"stars")["reasons"])==(index==3)
    updated=api(root,dict(updated,genre="nature"),method="PUT")
    rev=updated["revision"]
    search()
    assert api(root+"/topics")["selection"] is None
    assert choose()["skipReason"]=="ineligible"
    updated=api(root,dict(updated,genre="science.space",exclude=["月","星"]),method="PUT")
    rev=updated["revision"]
    search()
    skipped=choose()
    assert skipped["skip"] and not skipped["rows"] and skipped["skipReason"]=="excluded"
    assert api(root+"/topics")["selection"]==skipped
    page.get_by_label("制作チャンネル").select_option("space-demo")
    expect(page.get_by_text("space-demo · 設定版 ",exact=False)).to_be_visible()
    page.get_by_label("制作チャンネル").select_option(name)
    expect(page.get_by_text("除外語に一致したため、対象動画が残りませんでした。",exact=True)).to_be_visible()
    assert before==api(root+"/reservations") and not api("/library?workspace="+name)
