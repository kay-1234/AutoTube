from api import api,sign_in
from datetime import datetime,timedelta
from playwright.sync_api import sync_playwright,expect
import shutil

def limited(path,*args,**kw):
    return api(path+("&" if "?" in path else "?")+"workspace=limited",*args,**kw)
if __name__=="__main__":
    own=limited("/library")
    foreign=api("/library")
    assert own and not {i["id"] for i in own}&{i["id"] for i in foreign}
    limited("/channels/space-demo/clock",dict(seconds=86400))
    date=(datetime.fromisoformat(limited("/operations")["now"])+timedelta(days=4)).date().isoformat()
    s=limited("/slots",dict(date=date))[0]
    path="/slots/"+s["id"]
    limited(path+"/production",dict(production=foreign[0]["id"]),404,"PUT")
    limited(path+"/uploads",dict(outcome="ok",destination="demo-alt"),409)
    assert limited("/slots?date="+date)[0]["starts"]==0
    api("/workspaces/limited/stop",dict(stopped=True))
    try:
        limited("/slots",dict(date=date),409)
        assert len(api("/slots",dict(date=date)))==3
    finally: api("/workspaces/limited/stop",dict(stopped=False))
    api("/operations/stop",dict(stopped=True))
    try:
        for send in (limited,api): send("/slots",dict(date=date),409)
    finally: api("/operations/stop",dict(stopped=False))
    with sync_playwright() as p:
        browser=p.chromium.launch(executable_path=shutil.which("google-chrome") or shutil.which("chromium"))
        page=browser.new_page()
        page.goto("http://127.0.0.1:8080/")
        sign_in(page)
        def wait(): page.locator('h1[aria-busy="false"]').wait_for(timeout=6000)
        def click(name,scope=page):
            scope.get_by_role("button",name=name,exact=True).click(timeout=5000)
            wait()
        click("本日の運営")
        page.get_by_label("運営チャンネル").select_option("limited")
        wait()
        click("疑似連携")
        expect(page.get_by_text("接続済み · demo-alt")).to_be_visible()
        page.get_by_label("対象日").fill(date)
        click("表示")
        row=page.locator("article").first
        expect(row).to_contain_text("06:00")
        row.get_by_label("制作を選択").select_option(own[0]["id"])
        row.get_by_label("出典・権利・合成表示を確認").check()
        row.get_by_label("子ども向け").select_option("no")
        for op in ["手動承認","非公開送信","模擬予約"]: click(op,row)
        expect(row).to_contain_text("予約済み")
        for w in (1280,360):
            page.set_viewport_size(dict(width=w,height=820))
            assert page.evaluate("document.documentElement.scrollWidth<=innerWidth")
            page.screenshot(path=f"artifacts/multi-{w}.png",full_page=True)
        click("予約取消",row)
        click("照合",row)
        expect(row).to_contain_text("取消済み")
        page.get_by_label("運営チャンネル").select_option("space-demo")
        wait()
        assert own[0]["id"] not in page.content()
        browser.close()
