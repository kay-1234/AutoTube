from api import sign_in
from library import now
from datetime import timedelta,timezone
from playwright.sync_api import sync_playwright,expect
import shutil
from uuid import uuid4
title="保存タイトル"+uuid4().hex[:6]
when=(now().astimezone(timezone(timedelta(hours=9)))+timedelta(days=2)).strftime("%Y-%m-%dT%H:%M")
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=shutil.which("google-chrome") or shutil.which("chromium"))
    page=browser.new_page()
    page.goto("http://127.0.0.1:8080/")
    sign_in(page)
    def click(name,scope=page):
        scope.get_by_role("button",name=name,exact=True).click(timeout=4000)
    click("ライブラリ")
    with page.expect_response("**/callbacks?workspace=space-demo"):
        click("疑似連携 · demo-jp")
    page.wait_for_load_state("networkidle")
    row=page.locator("article").filter(has_text="品質確認済み").first
    row.get_by_label("タイトル").fill(title)
    row.get_by_label("公開日時").fill(when)
    row.get_by_label("子ども向け").select_option("no")
    row.get_by_label("合成表示").check()
    row.get_by_label("判断理由").fill("出典と表示を確認")
    click("編集保存",row)
    expect(row.get_by_role("heading")).to_have_text(title,timeout=2500)
    click("承認",row)
    expect(row).to_contain_text("承認済み")
    page.reload()
    click("ライブラリ")
    page.get_by_label("検索").fill(title)
    click("検索")
    expect(page.locator("article")).to_have_count(1)
    expect(row.get_by_label("公開日時")).to_have_value(when)
    expect(row.get_by_label("子ども向け")).to_have_value("no")
    expect(row.get_by_label("合成表示")).to_be_checked()
    expect(row.get_by_label("判断理由")).to_have_value("出典と表示を確認")
    expect(row).to_contain_text("demo-jp")
    for w in (1280,360):
        page.set_viewport_size(dict(width=w,height=850))
        assert page.evaluate("document.documentElement.scrollWidth<=innerWidth")
        page.screenshot(path=f"artifacts/review-{w}.png",full_page=True)
    production=row.locator("small").inner_text()
    row.get_by_label("タイトル").fill("編集後")
    click("編集保存",row)
    expect(page.get_by_label("検索")).to_have_value(production)
    expect(row.locator("small")).to_have_text(production)
    expect(row.get_by_role("heading")).to_have_text("編集後")
    expect(row).not_to_contain_text("承認済み")
    click("疑似連携 · demo-jp")
    expect(row.get_by_label("合成表示")).not_to_be_checked()
    browser.close()
