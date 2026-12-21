"""Can run directly after initial startup, without day.py or previous CI steps."""
from comparison import screen,expect
from api import api

def test(p,width):
    def click(name):
        p.get_by_role("button",name=name,exact=True).click()
        p.locator("insight-page h1[aria-busy=false]").wait_for()
    click("独立サンプルを作成・疑似連携")
    channel=p.get_by_label("チャンネル",exact=True)
    scope=channel.input_value()
    assert scope.startswith("sample-")
    suffix="?workspace="+scope
    assert not api("/analytics"+suffix)
    expect(p.get_by_role("button",name="模擬同期")).to_be_disabled()
    click("読取に同意")
    click("模擬同期")
    expect(p.get_by_text("比較対象 3 / 4 本")).to_be_visible()
    expect(p.get_by_text("除外・期間未終了")).to_be_visible()
    expect(p.locator("article").filter(has_text="内部原価 7円").first).to_be_visible()
    p.get_by_label("仮説").fill("字幕を短く折り返すと平均再生率が上がる")
    p.get_by_label("評価期間（日）").fill("1")
    click("差分をプレビュー")
    click("手動承認して適用")
    assert api("/analytics/experiments"+suffix)["width"]==6
    click("評価を保留")
    from pathlib import Path
    Path("artifacts").mkdir(exist_ok=True)
    p.screenshot(path=f"artifacts/summary-{width}.png",full_page=True)
    click("同意解除")
    adopt=p.get_by_role("button",name="評価後に採用")
    expect(adopt).to_be_disabled()
    click("仮想時計を1日進める（連携失効）")
    expect(adopt).to_be_enabled()
    click("評価後に採用")
    assert api("/analytics/experiments"+suffix)["current"]["state"]=="adopt"
    click("前版に戻す")
    assert api("/analytics/experiments"+suffix)["width"]==12
    assert not api("/analytics/comparisons"+suffix)["consented"]
    assert len(api("/analytics"+suffix))==4

if __name__=="__main__":
    before=api("/analytics")
    screen("sample",test)
    assert api("/analytics")==before
