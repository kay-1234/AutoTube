"""PostgreSQL barrier, using only the local Compose test database."""
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime,timedelta,timezone
from subprocess import Popen,PIPE
from uuid import uuid4
import time,os
from api import api

def ordered(channel,first,second,global_stop=False):
    cmd=[os.environ["AT_TEST_PSQL"]] if "AT_TEST_PSQL" in os.environ else [
        "docker","compose","exec","-T","db","psql","-XqAt","-U","postgres"]
    with Popen(cmd,stdin=PIPE,stdout=PIPE,text=True) as db,ThreadPoolExecutor(2) as pool:
        def sql(query):
            print(query+";",file=db.stdin,flush=True)
            return db.stdout.readline().strip()
        key="35::bigint" if global_stop else f"35,hashtext('{channel}')"
        sql("select pg_advisory_lock("+key+")")
        queue=[]
        try:
            for action in (first,second):
                queue.append(pool.submit(action))
                end=time.monotonic()+6
                while int(sql("select count(*) from pg_locks where locktype='advisory' and not granted and (classid=35 or (classid=0 and objid=35))"))<len(queue):
                    if queue[-1].done():
                        queue[-1].result()
                        raise AssertionError("request bypassed DB ordering")
                    assert time.monotonic()<end
                    time.sleep(.01)
        finally:
            sql("select pg_advisory_unlock("+key+")")
            db.stdin.close()
        return [f.result() for f in queue]

def run():
    id="race-"+uuid4().hex[:8]
    channel="/channels/"+id
    workspace="/workspaces/"+id
    config=dict(api("/channels/space-demo"),id=id,revision=0)
    config["budget"]["monthlyLimit"]=14
    api(channel,config,method="PUT")
    job=dict(key=str(uuid4()))
    def start(status=200): return api(workspace+"/jobs",job,status)
    def stop(flag): return api(workspace+"/stop",dict(stopped=flag))
    ordered(id,lambda:stop(True),lambda:start(409))
    assert not api(workspace)["jobs"]
    stop(False)
    try:
        ordered(id,lambda:api("/operations/stop",dict(stopped=True)),lambda:start(409),True)
    finally: api("/operations/stop",dict(stopped=False))
    with ThreadPoolExecutor(4) as pool:
        assert all(x==job for x in pool.map(lambda _:start(),range(4)))
    budget=channel+"/reservations"
    assert len(api(budget))==1
    for _ in range(240):
        state=api(workspace)["jobs"][0]["state"]
        assert state!="failed"
        if state=="complete": break
        time.sleep(1)
    else: raise TimeoutError()
    def send(path,*args,**kw): return api(path+"?workspace="+id,*args,**kw)
    base="/channels/space-demo"
    target=dict(destination="demo-alt")
    def link():
        state=send(base+"/authorizations",target)["state"]
        return send(base+"/callbacks",dict(**target,state=state))
    grant=link()
    now=datetime.fromisoformat(grant["now"])
    day=(now.astimezone(timezone(timedelta(hours=9))).date()+timedelta(days=1)).isoformat()
    slots=send("/slots",dict(date=day))
    prod="/productions/"+job["key"]
    proof=dict(sourceVerified=True,rightsKnown=True,disclosed=True)
    def quality(): return send(prod+"/quality",proof,method="PUT")
    quality()
    for slot in slots:
        send("/slots/"+slot["id"]+"/production",dict(production=job["key"]),method="PUT")
    a,b,c=["/slots/"+s["id"] for s in slots]
    def review(action):
        return send(prod+"/reviews",dict(action=action,title="月",description="図形",edition=1,at=slots[0]["at"],
            kids=False,disclosed=True,visibility="private",reason="試験",**target))
    def upload(status=200): return send(a+"/uploads",dict(outcome="ok",**target),status)
    review("approve")
    ordered(id,lambda:review("return"),lambda:upload(409))
    review("approve")
    ordered(id,quality,lambda:upload(409))
    review("approve")
    ordered(id,lambda:send(base+"/connection",method="DELETE"),lambda:upload(409))
    link()
    review("approve")
    assert api("/slots?date="+day+"&workspace="+id)[0]["starts"]==0
    with ThreadPoolExecutor(3) as pool:
        assert all(r["starts"]==1 for r in pool.map(lambda _:upload(),range(3)))
    def schedule(status=200): return send(a+"/schedules",dict(at=slots[0]["at"],outcome="ok"),status)
    def reserve():
        return api(budget,dict(job=str(uuid4()),revision=1,units=7,product="fixture"))
    with ThreadPoolExecutor(2) as pool:
        entries=list(pool.map(lambda _:reserve(),range(2)))
    assert sorted(e["state"] for e in entries)==["budget","reserved"]
    schedule(409)
    charge=next(e["job"] for e in entries if e["state"]=="reserved")
    api(budget+"/"+charge,dict(actual=0),method="PUT")
    with ThreadPoolExecutor(3) as pool:
        assert all(r["scheduleCalls"]==1 for r in pool.map(lambda _:schedule(),range(3)))
    stop(True)
    try:
        api("/operations/stop",dict(stopped=True))
        assert send(a+"/cancellations",dict(at=slots[0]["at"],outcome="ok"))["state"]=="cancelled"
        assert send(a+"/reconciliations",{})["state"]=="cancelled"
    finally:
        api("/operations/stop",dict(stopped=False))
        stop(False)
    policy=dict(ids=[slots[1]["id"]],until=(now+timedelta(days=3)).isoformat(),daily=3,terms=True,visibility="private",**target)
    def run_auto(): return send("/automation/runs",{})
    send("/automation",dict(policy,ids=[slots[1]["id"],slots[2]["id"]]),422)
    send("/automation",policy)
    # Recreate a legacy consent that includes the same production twice.
    cmd=[os.environ["AT_TEST_PSQL"]] if "AT_TEST_PSQL" in os.environ else [
        "docker","compose","exec","-T","db","psql","-XqAt","-U","postgres"]
    import subprocess
    subprocess.run(cmd,input=f"""UPDATE fixture_state SET body=jsonb_set(jsonb_set(body::jsonb,'{{Consent,Input,Ids}}', (body::jsonb#>'{{Consent,Input,Ids}}') || to_jsonb('{slots[2]["id"]}'::text)), '{{Consent,Targets,{slots[2]["id"]}}}',body::jsonb#>'{{Consent,Targets,{slots[1]["id"]}}}')::text WHERE id='operations:{id}';
""",text=True,check=True)
    assert len(send("/automation")["consent"]["input"]["ids"])==2
    assert not run_auto()["scheduled"]
    send("/automation",policy)
    assert not ordered(id,quality,run_auto)[1]["scheduled"]
    send("/automation",policy)
    assert not ordered(id,lambda:stop(True),run_auto)[1]["scheduled"]
    stop(False)
    pending=reserve()["job"]
    assert not ordered(id,lambda:api(budget+"/"+pending,dict(actual=8),method="PUT"),run_auto)[1]["scheduled"]
    config["revision"]=1
    config["budget"]["monthlyLimit"]=100
    assert not ordered(id,lambda:api(channel,config,method="PUT"),run_auto)[1]["scheduled"]
    assert all(e["job"]!=job["key"] for e in api("/channels/space-demo/reservations"))
    assert api("/slots?date="+day+"&workspace="+id)[1]["starts"]==0

if __name__=="__main__": run()
