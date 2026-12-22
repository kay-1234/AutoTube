from studio import channel,prepare,wait
from datetime import datetime,timedelta,timezone
from uuid import uuid4
from api import api,sign_in
from playwright.sync_api import sync_playwright,expect
from pathlib import Path
import shutil

with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=shutil.which("google-chrome") or shutil.which("chromium"))
    page=browser.new_page()
    page.set_default_timeout(8000)
    names=[channel(),channel()]
    page.goto("http://127.0.0.1:8080/")
    sign_in(page)
    def click(label):
        page.get_by_role("button",name=label,exact=True).click()
    click("企画候補")
    previous=None
    for width,name in zip([1280,360],names):
        page.set_viewport_size(dict(width=width,height=900))
        page.get_by_label("制作チャンネル").select_option(name)
        expect(page.get_by_text(name+" · 設定版 2",exact=True)).to_be_visible()
        expect(page.locator("video")).to_have_count(0)
        click("収集サンプルを表示")
        moon=page.locator("article").filter(has_text="出典　moon")
        moon.get_by_label("理由").fill("自作の月教材")
        moon.get_by_role("button",name="採用",exact=True).click()
        click("台本を確認")
        expect(page.locator("ol li")).to_have_count(6)
        page.get_by_label("台本・出典・権利を確認").check()
        click("冒頭5秒の素材を準備")
        click("編集して書き出す")
        video=page.locator("video")
        video.wait_for(timeout=240000)
        assert "workspace="+name in video.get_attribute("src")
        video.evaluate("v=>{v.muted=true;return v.play()}")
        page.wait_for_function("document.querySelector('video').currentTime>0.2")
        video.evaluate("v=>v.pause()")
        with page.expect_download() as download:
            page.get_by_role("link",name="字幕を保存").click()
        assert "夜空" in download.value.path().read_text()
        assert page.evaluate("document.documentElement.scrollWidth<=innerWidth")
        Path("artifacts").mkdir(exist_ok=True)
        page.screenshot(path=f"artifacts/studio-{width}.png",full_page=True)
        items=api("/library?workspace="+name)
        assert len(items)==1 and items[0]["id"]!=previous
        previous=items[0]["id"]
        assert len(api("/channels/"+name+"/reservations"))==3
    # A dedicated silent first edition, separate from the normal studio runs.
    silent=channel()
    prepare(silent)
    root=f"/workspaces/{silent}/revisions/2"
    key=str(uuid4())
    api(root+"/drafts",dict(job=key,topic="yt-moon",scenario="normal"))
    task=api(root+"/drafts/"+key+"/motions",dict(mode="intro",timeout=False))["task"]
    path="/productions/"+task
    api(root+path+"/edits",dict(sourceVerified=True,rightsKnown=True,disclosed=True,missingAudio=True))
    wait(path+"?workspace="+silent)
    baseline=api("/library?workspace="+names[0])
    original=api("/channels/space-demo/connection")["grant"]
    click("ライブラリ")
    picker=page.get_by_label("ライブラリのチャンネル")
    picker.select_option(silent)
    row=page.locator("article").filter(has_text=task)
    expect(row.get_by_role("button",name="承認",exact=True)).to_be_disabled()
    with page.expect_response("**/repairs") as response:
        click("音声を再編集")
    assert response.value.ok
    expect(row).to_contain_text("第 2 版",timeout=240000)
    expect(row).to_contain_text("品質確認済み")
    expect(row.get_by_role("button",name="音声を再編集")).to_have_count(0)
    row.get_by_text("初版と比較").click()
    for i,version in enumerate([2,1]):
        src=row.locator("video").nth(i).get_attribute("src")
        assert "workspace="+silent in src and "version="+str(version) in src
    with page.expect_download() as download:
        row.get_by_role("link",name="字幕を保存").click()
    assert "夜空" in download.value.path().read_text()
    click("疑似連携 · demo-alt")
    expect(page.get_by_text("宛先　demo-alt",exact=False)).to_be_visible()
    when=(datetime.now(timezone(timedelta(hours=9)))+timedelta(days=1)).strftime("%Y-%m-%dT%H:%M")
    row.get_by_label("公開日時").fill(when)
    row.get_by_label("判断理由").fill("音声を再確認")
    click("承認")
    expect(page.get_by_role("status")).to_contain_text("区分と合成表示")
    expect(row.get_by_label("判断理由")).to_have_value("音声を再確認")
    assert api(path+"/reviews?workspace="+silent)==[]
    row.get_by_label("子ども向け").select_option("no")
    row.get_by_label("合成表示").check()
    click("承認")
    expect(row).to_contain_text("承認済み")
    row.get_by_label("タイトル").fill("月の新版")
    click("編集保存")
    expect(row.get_by_role("heading")).to_have_text("月の新版")
    expect(row).not_to_contain_text("承認済み")
    click("差し戻す")
    expect(page.locator('h1[aria-busy="false"]')).to_be_visible()
    reviews=api(path+"/reviews?workspace="+silent)
    assert [r["data"]["action"] for r in reviews]==["approve","edit","return"]
    assert all(r["data"]["edition"]==2 and r["data"]["destination"]=="demo-alt" for r in reviews)
    api(path+"/reviews?workspace="+names[0],status=404)
    search=page.get_by_label("検索",exact=True)
    search.fill(task)
    click("検索")
    expect(page.locator('h1[aria-busy="false"]')).to_be_visible()
    expect(row).to_be_visible()
    for width in (1280,360):
        page.set_viewport_size(dict(width=width,height=900))
        assert page.evaluate("document.documentElement.scrollWidth<=innerWidth")
        page.screenshot(path=f"artifacts/library-channel-{width}.png",full_page=True)
    row.get_by_label("判断理由").fill("この画面だけの入力")
    picker.select_option(names[0])
    expect(page.get_by_text(baseline[0]["id"],exact=True)).to_be_visible()
    expect(search).to_have_value("")
    expect(page.get_by_label("判断理由")).to_have_value("")
    expect(row).to_have_count(0)
    expect(page.get_by_text("宛先　未接続",exact=False)).to_be_visible()
    assert api("/library?workspace="+names[0])==baseline
    assert api("/channels/space-demo/connection")["grant"]==original
    from three_topics import exercise
    exercise(page,names[0])
    from selection import exercise_selection
    exercise_selection(page)
    from daily import exercise_daily
    exercise_daily(page)
    browser.close()
