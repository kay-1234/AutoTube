"""Run from studio_ui.py on the isolated Compose database and simulated receiver."""
from datetime import datetime,timedelta,timezone
from uuid import uuid4
from playwright.sync_api import expect
from api import api
from studio import channel


def exercise(page,other):
    workspace=channel()
    owner="/channels/"+workspace
    studio=f"/workspaces/{workspace}/revisions/2"
    def own(path,*args,**options):
        return api(path+("&" if "?" in path else "?")+"workspace="+workspace,*args,**options)
    def snapshot():
        return [api("/library?workspace="+other),api("/channels/"+other+"/reservations"),
                api("/operations?workspace="+other)["external"]]
    def click(name,scope=page):
        scope.get_by_role("button",name=name,exact=True).click()
    def idle():
        page.locator('h1[aria-busy="false"]').wait_for()
    untouched=snapshot()
    assert not own("/library")
    click("企画候補")
    page.get_by_label("制作チャンネル").select_option(workspace)
    expect(page.get_by_text(workspace+" · 設定版 2",exact=True)).to_be_visible()
    click("収集サンプルを表示")
    # tests/search.py and the studio share the same three calls. Stars has one route.
    expect(page.get_by_role("status")).to_contain_text("一部取得")
    keys=["moon","orbit","stars"]
    def card(key):
        return page.locator("article").filter(has_text="出典　"+key)
    for key in keys:
        row=card(key)
        row.get_by_label("理由").fill("独自図形で説明 "+key)
        click("採用",row)
        expect(row).to_contain_text("採用済み")
    for key in keys:
        click("台本を確認",card(key))
        expect(card(key).locator("ol li")).to_have_count(6)
        expect(card(key).locator("section")).to_contain_text("出典　"+key)
    assert len(set(page.locator("article h3").all_text_contents()))==3
    videos=[]
    for key,width in zip(keys,(1280,360,360)):
        page.set_viewport_size(dict(width=width,height=900))
        row=card(key)
        row.get_by_label("台本・出典・権利を確認").check()
        click("冒頭5秒の素材を準備",row)
        click("編集して書き出す",row)
        video=row.locator("video")
        video.wait_for(timeout=240000)
        src=video.get_attribute("src")
        assert "workspace="+workspace in src
        videos.append(src.split("/productions/")[1].split("/")[0])
        assert page.evaluate("document.documentElement.scrollWidth<=innerWidth")
    assert len(set(videos))==3
    items=own("/library")
    assert len(items)==3 and all(i["ready"] and not i["approved"] for i in items)
    assert len({i["title"] for i in items})==3
    assets=[own("/productions/"+v+"/assets") for v in videos]
    for file in ("video.mp4","video.srt","frame0.png"):
        assert len({next(a["hash"] for a in files if a["name"]==file) for files in assets})==3
    assert len(api(owner+"/reservations"))==9
    # A manually supplied title is not a trusted script source.
    topic=api(owner+"/topics",dict(term="星"))["id"]
    api(owner+"/topics/"+topic+"/decisions",dict(action="accept",reason="手入力"))
    blocked=api(studio+"/drafts",dict(job=str(uuid4()),topic=topic,scenario="normal"))
    assert blocked["state"]=="blocked" and blocked["plan"] is None
    assert len(api(owner+"/reservations"))==9
    click("本日の運営")
    idle()
    page.get_by_label("運営チャンネル").select_option(workspace)
    idle()
    def operate(label,scope=page):
        click(label,scope)
        idle()
        expect(page.get_by_role("alert")).to_have_text("")
    operate("疑似連携")
    now=datetime.fromisoformat(own("/operations")["now"])
    day=(now.astimezone(timezone(timedelta(hours=9))).date()+timedelta(days=1)).isoformat()
    page.get_by_label("対象日").fill(day)
    operate("3枠を作成")
    slots=own("/slots?date="+day)
    assert len(slots)==3
    first="/slots/"+slots[0]["id"]
    own(first+"/production",dict(production=videos[0]),method="PUT")
    own(first+"/uploads",dict(outcome="ok",destination="demo-alt"),409)
    assert own("/slots?date="+day)[0]["starts"]==0
    for i,(video,hour) in enumerate(zip(videos,["07:00","12:00","20:00"])):
        row=page.locator("article").nth(i)
        expect(row).to_contain_text(hour)
        row.get_by_label("制作を選択").select_option(video)
        row.get_by_label("子ども向け").select_option("no")
        row.get_by_label("出典・権利・合成表示を確認").check()
        for label in ("手動承認","非公開送信","模擬予約","照合"):
            operate(label,row)
        expect(row).to_contain_text("予約済み")
        own("/slots/"+slots[i]["id"]+"/schedules",dict(outcome="ok",at=slots[i]["at"]))
    operate("3枠を作成")
    final=own("/slots?date="+day)
    assert [s["production"] for s in final]==videos
    assert all(s["state"]=="scheduled" and s["starts"]==s["scheduleCalls"]==1 for s in final)
    assert len({s["video"] for s in final})==3
    for width in (360,1280):
        page.set_viewport_size(dict(width=width,height=900))
        assert page.evaluate("document.documentElement.scrollWidth<=innerWidth")
        page.screenshot(path=f"artifacts/three-slots-{width}.png",full_page=True)
    assert snapshot()==untouched
