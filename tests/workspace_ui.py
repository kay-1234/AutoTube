from api import sign_in
from playwright.sync_api import sync_playwright,expect
import shutil
from uuid import uuid4
with sync_playwright() as p:
    b=p.chromium.launch(executable_path=shutil.which("google-chrome") or shutil.which("chromium"))
    page=b.new_page()
    page.goto("http://127.0.0.1:8080/")
    sign_in(page)
    def click(name): page.get_by_role("button",name=name,exact=True).click(timeout=5000)
    click("チャンネル")
    name="test-"+uuid4().hex[:5]
    page.get_by_label("複製先 ID").fill(name)
    click("設定だけ複製")
    expect(page.get_by_label("編集対象")).to_have_value(name)
    page.get_by_label("ジャンル").fill("science.demo")
    page.get_by_text("企画の選定条件",exact=True).click()
    page.get_by_label("対象語（カンマ区切り）").fill("月、星、月")
    page.get_by_label("除外語（カンマ区切り）").fill("未確認,速報")
    page.get_by_label("累計再生数の下限").fill("160000")
    page.get_by_label("同じ切り口を見送る日数").fill("5")
    click("設定を保存")
    expect(page.get_by_text("設定 第2版")).to_be_visible()
    expect(page.get_by_label("対象語（カンマ区切り）")).to_have_value("月, 星")
    expect(page.get_by_label("除外語（カンマ区切り）")).to_have_value("未確認, 速報")
    expect(page.get_by_label("同じ切り口を見送る日数")).to_have_value("5")
    for w in (1280,360):
        page.set_viewport_size(dict(width=w,height=870))
        assert page.evaluate("document.documentElement.scrollWidth<=innerWidth")
        page.screenshot(path=f"artifacts/channels-{w}.png",full_page=True)
    b.close()
