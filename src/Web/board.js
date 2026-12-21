import {localFetch as fetch} from "./session.js";
import {count,change,localTime} from './format.js';
import {Component,signal} from '@angular/core';
const path='/channels/space-demo/topics';
export class Board {
  time=localTime;
  count=count;
  change=change;
  loading=signal(false);
  sources={rss:'Google Trends',youtube:'YouTube',manual:'手入力','x-count':'X 件数','x-region':'X 地域'};
  async collect(){
    if(this.loading())return;
    this.loading.set(true);
    try{
      const send=async(url,data)=>{
        const r=await fetch(url,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(data)});
        if(!r.ok)throw new Error();
        return r.json();
      };
      const search=await send('/channels/space-demo/searches',{region:'JP',term:'月',since:'2026-01-01T00:00:00Z',until:'2026-02-01T00:00:00Z'});
      const url='/videos/moon/observations';
      for(const [minutes,viewCount] of [[63,120000],[0,150000]]){
        const observedAt=new Date(Date.parse(search.observedAt)-minutes*60000).toISOString();
        await send(url,{observedAt,viewCount,hidden:false});
      }
      await send('/feeds/JP',{xml:'<rss><channel><item><title>月</title><link>https://example.invalid/moon</link></item></channel></rss>'});
      await this.refresh();
    } catch {this.error.set('サンプルを取得できません。検索枠と接続を確認してください。');}
    finally {this.loading.set(false);}
  }
  items=signal([]);
  error=signal('');
  labels={accept:'採用済み',hold:'保留済み'};
  ngOnInit(){this.refresh();}
  async refresh(data,suffix=''){
    this.error.set('');
    try {
      if(data){
        const response=await fetch(path+suffix,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(data)});
        if(!response.ok) throw new Error();
      }
      const response=await fetch(path);
      this.items.set((await response.json()).items);
    } catch {this.error.set('入力内容と接続を確認してください。');}
  }
}
Component({selector:'topic-board',template:`
<h1>トレンドと企画</h1>
<p>宇宙図鑑　/　直近24時間　·　日本時間</p>
<button (click)="collect()" [disabled]="loading()">収集サンプルを表示</button><br>
<input #name aria-label="企画名" placeholder="企画名" maxlength="120">
<button (click)="refresh({term:name.value})">追加</button>
<p role="alert">{{error()}}</p>
@for(t of items();track t.id){
  <article>
    <small>{{sources[t.source]}}　/　{{time(t.growth?.observation?.observedAt ?? t.at)}}</small><h2>{{t.term}}</h2>
    <p>出典　{{t.reference}}</p>
    @if(t.source==='youtube'){
      <p>{{t.routes.includes('date')?'新着':''}}{{t.routes.length>1?' / ':''}}{{t.routes.includes('viewCount')?'人気':''}}</p>
      <p>累計 {{count(t.views)}}</p><strong>{{change(t.growth)}}</strong>
    }
    @if(t.last){<strong>{{labels[t.last.action]}}</strong>　{{t.last.reason}}}
    <div><input #why aria-label="理由" placeholder="判断の理由" maxlength="300">
    @for(a of ['accept','hold','reject'];track a){
      <button (click)="refresh({action:a,reason:why.value},'/'+t.id+'/decisions')">{{a==='accept'?'採用':a==='hold'?'保留':'却下'}}</button>
    }</div>
  </article>
} @empty {<p>候補なし。制作を見送ります。</p>}
`,styles:[`
:host{display:block;max-width:780px;margin:36px auto;overflow-wrap:anywhere}
article{padding:20px;border:1px solid #cedbe4;border-radius:14px;margin:14px 0}
small,strong{color:#12665e}p{font-size:14px;color:#516384}h2{margin:10px 0}
input,button{padding:10px;border:1px solid #cedbe4;border-radius:7px;font:inherit;max-width:100%;box-sizing:border-box;margin:5px 5px 0 0}
button{background:#12665e;color:white;cursor:pointer}
`]})(Board);
