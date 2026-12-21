from api import sign_in
"""Offline browser test. Install Playwright and Chromium before running."""
import shutil
from pathlib import Path
from playwright.sync_api import sync_playwright

base = "http://127.0.0.1:8080"
with sync_playwright() as pw:
    browser = pw.chromium.launch(executable_path=shutil.which("google-chrome") or shutil.which("chromium"))
    page = browser.new_page(viewport={"width":1280,"height":820})
    page.on("pageerror", lambda error: print(error.name))
    page.route("**/*", lambda route: route.continue_() if route.request.url.startswith(base+"/") else route.abort())
    orders = []
    page.on("request", lambda req: orders.append(req.url) if req.url == base+"/productions" else None)
    page.goto(base)
    sign_in(page)
    page.get_by_text("サンプル生成").wait_for(timeout=6000)
    page.get_by_role("button",name="サンプル生成",exact=True).evaluate("b=>{b.click(); b.click();}")
    page.locator("video").wait_for(timeout=180000)
    assert len(orders)==1
    page.locator("video").evaluate("async v=>{v.muted=true;await v.play()}")
    page.wait_for_function("document.querySelector('video').currentTime > 1")
    page.locator("video").evaluate("v=>v.pause()")
    with page.expect_download() as download:
        page.locator("a").click()
    assert "夜空に円をひとつ" in Path(download.value.path()).read_text()
    for width in [1280,360]:
        page.set_viewport_size({"width":width,"height":820})
        assert page.evaluate("document.documentElement.scrollWidth<=innerWidth")
        page.screenshot(path=f"artifacts/preview-{width}.png",full_page=True)
    page.route("**/productions/*",lambda route: route.fulfill(json={"state":"failed","stage":2}))
    page.reload()
    page.get_by_text("動画の書き出しで失敗しました。").wait_for(timeout=5000)
    browser.close()
