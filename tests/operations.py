from publish import slots,private,command,api,ready,upload
from uuid import uuid4
from api import sign_in
from playwright.sync_api import sync_playwright,expect
import shutil

if __name__=="__main__":
    for n in range(2,30):
        a,b,c=slots(n)
        if all(s["state"]=="planned" and not s["production"] for s in (a,b,c)): break
    private(a)
    api("/slots/"+a["id"]+"/stop",dict(stopped=True))
    command(a,code=409)
    api("/slots/"+a["id"]+"/stop",dict(stopped=False))
    command(a)
    api("/operations/stop",dict(stopped=True))
    try:
        key=str(uuid4())
        api("/productions",dict(key=key,channelId="space-demo",revision=1),409)
        api("/productions/"+key,status=404)
        upload(b,status=409)
        assert any(s["id"]==a["id"] for s in api("/operations")["external"])
    finally:
        api("/operations/stop",dict(stopped=False))
    with sync_playwright() as p:
        browser=p.chromium.launch(executable_path=shutil.which("google-chrome") or shutil.which("chromium"))
        page=browser.new_page()
        page.goto("http://127.0.0.1:8080/")
        sign_in(page)
        def click(name,scope=page):
            scope.get_by_role("button",name=name,exact=True).click(timeout=5000)
            page.locator('h1[aria-busy="false"]').wait_for(timeout=5000)
        click("本日の運営")
        click("疑似連携")
        expect(page.get_by_text("接続済み · demo-jp")).to_be_visible()
        page.get_by_label("対象日").fill(b["date"])
        click("表示")
        row=page.locator("article").filter(has_text="12:00").first
        row.get_by_label("制作を選択").select_option(ready()["id"])
        row.get_by_label("出典・権利・合成表示を確認").check()
        row.get_by_label("子ども向け").select_option("no")
        click("手動承認",row)
        click("非公開送信",row)
        click("模擬予約",row)
        expect(row).to_contain_text("予約済み")
        for w in (1280,360):
            page.set_viewport_size(dict(width=w,height=860))
            assert page.evaluate("document.documentElement.scrollWidth<=innerWidth")
            page.screenshot(path=f"artifacts/operations-{w}.png",full_page=True)
        click("予約取消",row)
        click("照合",row)
        expect(row).to_contain_text("取消済み")
        browser.close()
