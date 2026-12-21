from api import api
from oauth import advance,link,revoke
from slots import day

def run():
    link()
    if any(m["day"]==day(0) for m in api("/analytics")):
        advance(86400)
        link()
    period=day(0)
    def sync(mode,status=200):
        return api("/analytics/sync",dict(day=period,mode=mode),status)
    sync("pending",409)
    api("/analytics/consents",dict(read=True))
    rows=sync("pending")
    assert rows and all(r["engagedViews"] is None for r in rows)
    assert all(r["engagedViews"]==0 for r in sync("zero"))
    advance(2)
    updated=sync("updated")
    assert len(updated)==len(rows) and updated[0]["retrieved"]!=rows[0]["retrieved"]
    assert updated[0]["engagedViews"]>0 and sync("pending")==updated
    sync("unknown",422)
    assert not api("/analytics?workspace=limited")
    api("/analytics/consents",dict(read=False))
    sync("updated",409)
    api("/analytics/consents",dict(read=True))
    revoke()
    sync("updated",409)
    link()
    sync("updated",409)
    assert [m for m in api("/analytics") if m["day"]==period]==updated
if __name__=="__main__": run()
