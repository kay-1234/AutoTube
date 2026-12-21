from datetime import datetime,timedelta,timezone
from api import api
from comparison import screen,expect

def run(scope,keys):
    def call(path,*args,**kw):
        return api(path+"?workspace="+scope,*args,**kw)
    base="/channels/space-demo/"
    def link():
        target=dict(destination="demo-alt")
        state=call(base+"authorizations",target)["state"]
        return call(base+"callbacks",dict(**target,state=state))
    def date(now):
        return datetime.fromisoformat(now).astimezone(timezone(timedelta(hours=9))).date()
    path="/analytics/experiments"
    def decide(action,status=200,**extra):
        return call(path,dict(action=action,version=call(path)["version"],**extra),status)
    decide("preview",hypothesis="評価期限の確認",days=1)
    decide("approve")
    decide("adopt",409)
    call(base+"clock",dict(seconds=86401))
    assert decide("adopt")["current"]["state"]=="adopt"
    assert decide("rollback")["width"]==12
    grant=link()
    tomorrow=date(grant["now"])+timedelta(days=1)
    slots=call("/slots",dict(date=tomorrow.isoformat()))
    for i,(s,key) in enumerate(zip(slots,keys,strict=True)):
        item="/productions/"+key
        url="/slots/"+s["id"]
        call(url+"/production",dict(production=key),method="PUT")
        call(item+"/quality",dict(sourceVerified=True,rightsKnown=True,disclosed=True),method="PUT")
        call(item+"/reviews",dict(action="approve",edition=1,title="字幕実験"+str(i+1),
             description="自作図形",destination="demo-alt",expectedGrant=grant["grant"],at=s["at"],
             visibility="private",kids=False,disclosed=True,reason="模擬確認"))
        call(url+"/uploads",dict(outcome="ok",destination="demo-alt"))
        call(url+"/schedules",dict(outcome="ok",at=s["at"]))
    call(base+"clock",dict(seconds=259200))
    link()
    for s in slots:
        assert call("/slots/"+s["id"]+"/reconciliations",{})["state"]=="published"
    call("/analytics/consents",dict(read=True))
    call("/analytics/sync",dict(day=(tomorrow+timedelta(days=1)).isoformat(),mode="updated"))
    check(scope)

def check(scope):
    videos=api("/analytics/comparisons?workspace="+scope)["videos"]
    assert [v["captionWidth"] for v in sorted(videos,key=lambda v:v["title"])]==[12,6,12]
    def verify(p,width):
        channel=p.get_by_label("チャンネル",exact=True)
        def select(id):
            channel.select_option(id)
            p.locator('insight-page h1[aria-busy=false]').wait_for()
        select(scope)
        field=p.get_by_label("制作時の字幕幅")
        for n,total in [(12,2),(6,1)]:
            field.select_option(str(n))
            expect(p.get_by_text(f"比較対象 {total} / 3 本")).to_be_visible()
        expect(p.locator("article").filter(has_text="字幕実験2")).to_contain_text("字幕 6文字")
        p.get_by_label("仮説").fill("チャンネル固有の仮説")
        select("space-demo")
        expect(field).to_have_value("")
        expect(p.get_by_label("仮説")).to_have_value("")
        expect(p.get_by_text("字幕実験2")).to_have_count(0)
        expect(p.get_by_text("評価期限の確認",exact=False)).to_have_count(0)
        select(scope)
        field.select_option("6")
    screen("history",verify)
