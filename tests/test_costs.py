"""Regression cases for the offline planning estimate, without provider access."""
from decimal import Decimal as D
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"tools"))
from costs import load_rates, estimate

def test_costs():
    rates=load_rates()
    def cost(seconds=0,n=1,**kw):
        return estimate(rates,n,seconds,**kw)
    assert cost()["usd"]==D("0.30165")
    assert cost(5,3)["usd"]==D("1.65495")
    assert cost(30,90)["usd"]==D("162.1485")
    assert cost(5,90,extra=1)["usd"]==cost(5,90)["usd"]*2
    assert cost(0,1,used=999900)["tts_over"]==50
    assert cost(0,1,used=1000000)["usd"]==D("0.30615")
    assert cost(fx=D("160"),fixed=D("900"))["jpy"]==D("58.264")
    assert cost()["jpy"] is None and cost()["status"]=="hold"
    assert cost(fixed=D(0),limit=D(0))["status"]=="over"
    assert cost(fixed=D(0),limit=D(100))["status"]=="estimate"
    rates["usd"]["videoSecond"]=None
    assert cost(5)["usd"] is None and cost(5)["status"]=="hold"
    assert cost()["usd"]==D("0.30165")
    for bad in [dict(extra=-1),dict(fx=D("NaN")),dict(used=-1),dict(fixed=D(-1))]:
        try: cost(**bad)
        except ValueError: continue
        raise AssertionError(bad)

if __name__=="__main__":
    test_costs()
    print("OK offline costs")
