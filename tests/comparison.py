from api import api,sign_in
from playwright.sync_api import sync_playwright,expect
from pathlib import Path
import shutil

def screen(name,test):
    with sync_playwright() as p:
        browser=p.chromium.launch(executable_path=shutil.which("google-chrome") or shutil.which("chromium"))
        for width in (1280,360):
            page=browser.new_page(viewport={"width":width,"height":920})
            page.set_default_timeout(5000)
            page.goto("http://127.0.0.1:8080/")
            sign_in(page)
            page.get_by_role("button",name="実績比較").click()
            page.locator('insight-page h1[aria-busy=false]').wait_for()
            test(page,width)
            assert page.evaluate("document.documentElement.scrollWidth<=innerWidth")
            Path("artifacts").mkdir(exist_ok=True)
            page.screenshot(path=f"artifacts/{name}-{width}.png",full_page=True)
            page.close()

def test(p,width):
    def click(name):
        p.get_by_role("button",name=name,exact=True).click()
        p.locator('insight-page h1[aria-busy=false]').wait_for()
    click("読取に同意")
    p.get_by_label("観測日").fill(first.isoformat())
    click("模擬同期")
    expect(p.locator("article").first).to_contain_text("エンゲージビュー")
    expect(p.locator("article").first).to_contain_text("内部原価")
    p.get_by_label("投稿時刻").select_option("07:00")
    expect(p.get_by_text("除外・投稿時刻").first).to_be_visible()
    p.get_by_label("投稿時刻").select_option("")
    p.get_by_label("生成秒数").fill("999")
    expect(p.get_by_text("除外・生成秒数").first).to_be_visible()
    p.get_by_label("生成秒数").fill("")
    p.get_by_label("冒頭形式").select_option("full")
    expect(p.get_by_text("除外・冒頭形式").first).to_be_visible()
    p.get_by_label("冒頭形式").select_option("")
    p.get_by_label("経過日").fill("2")
    expect(p.get_by_text("除外・欠測").first).to_be_visible()
    p.get_by_label("経過日").fill("0")
    expect(p.get_by_text("除外・公開当日").first).to_be_visible()
    p.get_by_label("経過日").fill("365")
    expect(p.get_by_text("除外・期間未終了").first).to_be_visible()
    p.get_by_label("経過日").fill("1")
    click("同意解除")

if __name__=="__main__":
    from oauth import advance,link
    from slots import day
    from datetime import datetime,timedelta,timezone
    latest=max(datetime.fromisoformat(v["publishAt"]) for v in api("/analytics/comparisons")["videos"])
    first=latest.astimezone(timezone(timedelta(hours=9))).date()+timedelta(days=1)
    if day(0)<=(first+timedelta(days=1)).isoformat():
        advance(259200)
    link()
    api("/analytics/consents",dict(read=True))
    api("/analytics/sync",dict(day=first.isoformat(),mode="updated"))
    api("/analytics/consents",dict(read=False))
    rows=api("/analytics/comparisons")
    assert len(rows["videos"])>=3
    assert not api("/analytics/comparisons?workspace=limited")["videos"]
    screen("compare",test)
