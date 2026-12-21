from api import sign_in
from playwright.sync_api import sync_playwright
import shutil
from uuid import uuid4
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=shutil.which("google-chrome") or shutil.which("chromium"))
    page=browser.new_page()
    origin="http://127.0.0.1:8080"
    page.route("**/*",lambda r:r.continue_() if r.request.url.startswith(origin+"/") else r.abort())
    page.goto(origin+"/")
    sign_in(page)
    page.get_by_role("button",name="企画候補").click(timeout=3000)
    page.get_by_role("button",name="収集サンプルを表示").click(timeout=3000)
    moon=page.locator("article").filter(has_text="150,000回").first
    moon.get_by_text("63分で＋30,000回").wait_for(timeout=5000)
    assert "新着 / 人気" in moon.inner_text()
    assert "日本時間" in page.locator("body").inner_text()
    assert "未観測" in page.locator("body").inner_text()
    assert "Google Trends" in page.locator("body").inner_text()
    assert "viewCount" not in page.locator("body").inner_text()
    for width in (1280,360):
        page.set_viewport_size(dict(width=width,height=850))
        assert page.evaluate("document.documentElement.scrollWidth<=innerWidth")
        page.screenshot(path=f"artifacts/board-{width}.png",full_page=True)
    term="月面"+uuid4().hex[:5]
    page.get_by_label("企画名").fill(term)
    page.get_by_role("button",name="追加").click()
    row=page.locator("article").filter(has_text=term)
    row.get_by_label("理由").fill("観測中")
    row.get_by_role("button",name="保留").click()
    row.get_by_text("保留済み").wait_for()
    browser.close()
