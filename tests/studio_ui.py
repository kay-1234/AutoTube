from studio import channel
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
    browser.close()
