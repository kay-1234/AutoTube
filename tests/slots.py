from library import api,now,library
from datetime import timedelta,timezone,datetime
from concurrent.futures import ThreadPoolExecutor

def day(n):
    return (now().astimezone(timezone(timedelta(hours=9))).date()+timedelta(days=n)).isoformat()
def slots(n):
    return api("/slots",dict(date=day(n)))
def bind(slot,item,status=200):
    return api("/slots/"+slot["id"]+"/production",dict(production=item["id"]),status,"PUT")

if __name__=="__main__":
    with ThreadPoolExecutor(3) as pool:
        sets=list(pool.map(slots,[1]*3))
    assert sets[0]==sets[1]==sets[2] and len(sets[0])==3
    morning=sets[0][0]
    assert morning["at"].startswith(day(0)+"T22:00")
    assert morning["start"].startswith(day(0)+"T19:30")
    assert all(s["state"]=="missed" for s in slots(-1))
    item=library()[0]
    bind(morning,item)
    assert slots(1)[0]["production"]==item["id"]
    bind(slots(-1)[0],item,409)
