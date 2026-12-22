"""Offline comparison only. No credentials, provider calls or spending authorization."""
import argparse
from decimal import Decimal as D
import json
from pathlib import Path

RATES=Path(__file__).resolve().parents[1]/"examples"/"costs.json"

def load_rates(path=RATES):
    return json.loads(path.read_text(encoding="utf-8"),parse_float=D)

def estimate(rates,n,seconds,*,fx=D(150),extra=0,used=0,fixed=None,limit=None):
    if rates["currency"]!="USD" or seconds not in (0,5,30) or n not in (1,3,90):
        raise ValueError("unsupported scenario")
    p=rates["perShort"]
    counts=[extra,used,rates["freeSpeechCharacters"],*p.values()]
    if any(type(v)!=int or v<0 for v in counts) or extra>2:
        raise ValueError("invalid usage or retry count")
    if any(v is not None and (not v.is_finite() or v<0) for v in (fx,fixed,limit)) or fx==0:
        raise ValueError("invalid exchange rate, fixed cost or cap")
    attempts=n*(1+extra)
    chars=attempts*p["characters"]
    over=max(0,chars-max(0,rates["freeSpeechCharacters"]-used))
    units={"inputMillion":D(attempts*p["inputTokens"])/1000000,
           "outputMillion":D(attempts*p["outputTokens"])/1000000,
           "image":attempts*p["images"],"videoSecond":seconds*attempts,
           "speechMillion":D(over)/1000000}
    lines={}
    for key,qty in units.items():
        rate=rates["usd"].get(key)
        price=D(rate) if rate is not None else None
        if price is not None and (not price.is_finite() or price<=0):
            raise ValueError(key)
        lines[key]=D(0) if qty==0 else None if price is None else price*qty
    usd=None if None in lines.values() else sum(lines.values())
    variable=usd*fx if usd is not None and fx is not None else None
    allocation=fixed*n/90 if fixed is not None else None
    total=variable+allocation if variable is not None and allocation is not None else None
    status="hold" if total is None or limit is None else "over" if total>limit else "estimate"
    return dict(version=rates["version"],checked=rates["checked"],units=units,linesUsd=lines,
                attempts=attempts,tts_over=over,usd=usd,fx=fx,variableJpy=variable,fixedJpy=allocation,
                jpy=total,status=status,authorized=False)

def main():
    ap=argparse.ArgumentParser(description="30秒ショートの試算。送信機能なし")
    ap.add_argument("--rates",type=Path,default=RATES)
    ap.add_argument("--fx",type=D,default=D(150),help="仮定の円/USD")
    ap.add_argument("--fixed",type=D,help="月額固定費の合計（円）")
    ap.add_argument("--limit",type=D,help="月額上限（円）")
    ap.add_argument("--extra",type=int,choices=[0,1,2],default=0,help="全工程を追加で作り直す回数")
    ap.add_argument("--used",type=int,default=0,help="同じ月の他のTTS利用文字数")
    ap.add_argument("--json",action="store_true")
    a=ap.parse_args()
    rates=load_rates(a.rates)
    rows=[]
    for sec in (0,5,30):
        for n in (1,3,90):
            row=estimate(rates,n,sec,fx=a.fx,extra=a.extra,used=a.used,fixed=a.fixed,
                         limit=None if a.limit is None else a.limit*n/90)
            rows.append(dict(seconds=sec,shorts=n,**row))
    if a.json:
        print(json.dumps(dict(rates=rates,monthlyLimitJpy=a.limit,used=a.used,rows=rows),
                         ensure_ascii=False,default=str,indent=2))
        return
    def show(v): return "保留" if v is None else f"{v:,.2f}"
    print("動画秒数 / 本数 / API米ドル / API円 / 固定費配賦円 / 合計円 / 月上限の按分比較（送信不可）")
    for row in rows:
        state={"estimate":"試算内","over":"超過","hold":"保留"}[row["status"]]
        print(row["seconds"],row["shorts"],*(show(row[k]) for k in ("usd","variableJpy","fixedJpy","jpy")),state,sep=" / ")

if __name__=="__main__":
    main()
