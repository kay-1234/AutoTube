import {Component,signal,computed} from '@angular/core';
import {call} from './library.js';

export class Insights {
  ids=signal([]); scope=signal('space-demo'); data=signal(null); busy=signal(false); error=signal('');
  day=signal(''); mode=signal(''); hour=signal(''); seconds=signal(''); elapsed=signal(1);
  labels={still:'静止画',intro:'冒頭動画',full:'全編動画'};
  jst(value,n=0){return new Date(Date.parse(value)+32400000+n*86400000).toISOString().slice(0,16).replace('T',' ');}
  async ngOnInit(){await this.load();}
  async load(action='',id=this.scope()){
    if(this.busy())return;
    this.busy.set(true);this.error.set('');
    if(id!==this.scope()){this.data.set(null);this.day.set('');this.scope.set(id);}
    const get=(path,body)=>call('/analytics/'+path+'?workspace='+encodeURIComponent(id),body);
    try{
      if(action==='sync')await get('sync',{day:this.day(),mode:'updated'});
      if(action==='yes'||action==='no')await get('consents',{read:action==='yes'});
      this.ids.set(await call('/workspaces'));
      const data=await get('comparisons');
      this.data.set(data);
      if(!this.day())this.day.set(this.jst(data.now,-1).slice(0,10));
    }catch{this.error.set('本日の運営で疑似連携し、観測日と同意を確認してください。');}
    finally{this.busy.set(false);}
  }
  rows=computed(()=> (this.data()?.videos||[]).map(v=>{
    const time=this.jst(v.publishAt).slice(11);
    const n=this.elapsed();
    const day=this.jst(v.publishAt,Number.isInteger(n) && n>=1 && n<=365?n:0).slice(0,10);
    const m=v.observations.find(x=>x.day===day);
    const reason=this.hour() && time!==this.hour()?'投稿時刻':this.mode() && v.mode!==this.mode()?'冒頭形式':
      this.seconds()!=='' && v.seconds!==Number(this.seconds())?'生成秒数':n===0?'公開当日':
      !Number.isInteger(n)||n<1||n>365?'経過日が範囲外':
      day>=this.jst(this.data().now).slice(0,10)?'期間未終了':
      !m?'欠測':this.jst(m.retrieved).slice(0,10)<=day?'終日分の再取得待ち':m.engagedViews===null?'未確定':'';
    return {...v,time,day,m,reason};
  }));
  times=computed(()=>[...new Set(this.rows().map(v=>v.time))].sort());
  targets=computed(()=>this.rows().filter(v=>!v.reason));
}
Component({selector:'insight-page',template:`
<h1 [attr.aria-busy]="busy()">実績比較</h1>
<p>模擬データ · 日本時間　公開翌日を1日目とし、各動画の同じ経過日の0時から翌0時まで（JST・24時間）を比較します。公開当日、進行中の日、日中の取得値は除外します。</p>
<fieldset [disabled]="busy()">
<label>チャンネル<select (change)="load('', $event.target.value)">@for(id of ids();track id){<option [selected]="scope()===id">{{id}}</option>}</select></label>
<label>観測日<input type="date" [value]="day()" (change)="day.set($event.target.value)"></label>
<button (click)="load(data()?.consented?'no':'yes')">{{data()?.consented?'同意解除':'読取に同意'}}</button>
<button [disabled]="!data()?.consented" (click)="load('sync')">模擬同期</button>
</fieldset>
@if(error()){<p role="alert">{{error()}}</p>}
<fieldset>
<label>経過日（翌日＝1）<input type="number" min="1" max="365" value="1" (input)="elapsed.set(+$event.target.value)"></label>
<label>投稿時刻<select (change)="hour.set($event.target.value)"><option value="">すべて</option>
@for(t of times();track t){<option>{{t}}</option>}</select></label>
<label>冒頭形式<select (change)="mode.set($event.target.value)"><option value="">すべて</option><option value="still">静止画</option><option value="intro">冒頭動画</option><option value="full">全編動画</option></select></label>
<label>生成秒数<input type="number" min="0" placeholder="すべて" (input)="seconds.set($event.target.value)"></label>
</fieldset>
<h2>比較対象 {{targets().length}} / {{rows().length}} 本</h2>
@if(targets().length<5){<strong>小標本（5本未満）・結論は保留</strong>}
<p>次回案 · {{targets().length?'冒頭形式をそろえ、投稿時刻だけを変えて比較':'公開済みの動画を同期して観測日をそろえましょう'}}</p>
<section>@for(v of rows();track v.id){
<article><b>{{v.reason?'除外・'+v.reason:'比較対象'}}</b>
<h3>{{v.title}}</h3>{{jst(v.publishAt)}} · {{labels[v.mode]}} {{v.seconds}}秒
<p>媒体指標 ／ {{v.day}}</p>
@if(!v.reason){エンゲージビュー {{v.m.engagedViews.toLocaleString()}}回<br>平均再生率 {{v.m.averagePercentage}}% · 登録増 {{v.m.subscribersGained}}人
<small>取得 {{jst(v.m.retrieved)}}</small>}
<footer>内部原価　{{v.cost===null?'未確定・台帳なし':v.cost+'円'}}</footer></article>
}</section>
`,styles:[`
:host{display:block;max-width:1080px;margin:auto;padding:16px;color:#1a3451}
fieldset,section{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(200px,100%),1fr));gap:12px;border:0;padding:12px 0;align-items:end;min-width:0}
button,input,select{width:100%;box-sizing:border-box;font:inherit;border:1px solid #bbcdda;border-radius:9px;padding:10px;background:white;color:inherit}
button{background:#12655f;color:white;cursor:pointer}button:disabled{opacity:.55}
article{background:white;padding:18px;border-radius:14px;overflow-wrap:anywhere;align-self:stretch;border:1px solid #cfdfeb}
footer,small{display:block;margin-top:14px}footer{border-top:1px solid #dde6ea;padding-top:12px}strong,b{color:#964516}
`]})(Insights);
