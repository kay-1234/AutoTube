from api import sign_in
from playwright.sync_api import sync_playwright
import shutil
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=shutil.which("google-chrome") or shutil.which("chromium"))
    page=browser.new_page()
    page.goto("http://127.0.0.1:8080/")
    sign_in(page)
    page.get_by_role("button",name="ライブラリ").click(timeout=3000)
    page.get_by_text("品質確認済み",exact=False).first.wait_for()
    page.wait_for_function("document.querySelector('video')?.readyState>=1")
    for w in (1280,360):
        page.set_viewport_size(dict(width=w,height=820))
        assert page.evaluate("document.documentElement.scrollWidth<=innerWidth")
        page.screenshot(path=f"artifacts/library-{w}.png",full_page=True)
    browser.close()
