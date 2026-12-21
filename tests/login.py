from playwright.sync_api import sync_playwright
from api import sign_in
import shutil
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=shutil.which("google-chrome") or shutil.which("chromium"))
    page=browser.new_page()
    page.goto("http://127.0.0.1:8080/")
    for width in (1280,360):
        page.set_viewport_size(dict(width=width,height=780))
        page.get_by_label("管理者キー").wait_for()
        assert page.evaluate("document.documentElement.scrollWidth<=innerWidth")
        page.screenshot(path=f"artifacts/login-{width}.png")
    sign_in(page)
    page.get_by_role("button",name="終了").click()
    page.get_by_label("管理者キー").wait_for()
    browser.close()
