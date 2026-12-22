import {Component,signal} from '@angular/core';
import {call as request} from './library.js';

export class Operations {
  lessons=signal(false);
  scope=signal('space-demo'); ids=signal([]);
  async switchTo(id){
    if(this.busy())return;
    this.lessons.set(false);this.scope.set(id);this.rows.set([]);this.items.set([]);this.info.set(null);this.link.set(null);
    this.date.set('');this.target.set('');
    await this.run();
  }
  date=signal(''); link=signal(null); info=signal(null); rows=signal([]); items=signal([]);
  error=signal(''); busy=signal(false); target=signal('');
  names={planned:'準備中',missed:'見送り',private:'非公開',scheduled:'予約済み',published:'公開済み',
    interrupted:'通信断',unknown:'送信結果不明',cancelled:'取消済み',cancelPending:'取消確認中',schedulePending:'予約確認中'};
  dailyNames={waiting:'開始待ち',running:'稼働中',paused:'停止中',revision:'設定版が変わりました。停止して再設定してください。',
    error:'要確認',render:'制作中',review:'手動承認待ち',permission:'模擬予約の許可待ち',quality:'品質の確認が必要',
    empty:'収集した対象動画なし',ineligible:'条件に合う教材なし',excluded:'除外語に一致',repeat:'最近制作した教材',
    duplicate:'制作済み',budget:'予算不足',reconcile:'模擬受信側と照合'};
  jst(value){return new Date(Date.parse(value)+32400000).toISOString().slice(0,16).replace('T',' ');}
  async ngOnInit(){await this.run();}
  async run(action,s,form){
    if(this.busy())return;
    this.busy.set(true); this.error.set('');
    const scope=this.scope();
    const call=(url,...args)=>request(url+(url.includes('?')?'&':'?')+'workspace='+encodeURIComponent(scope),...args);
    const root='/channels/space-demo/';
    const path='/slots/'+s?.id+'/';
    try{
      if(action==='enableDaily')await call('/operations/daily',{revision:this.info().revision,minutes:Number(form.value),lessons:true},'PUT');
      if(action==='disableDaily'){this.lessons.set(false);await call('/operations/daily',undefined,'DELETE');}
      if(action==='permit')await call('/automation',{ids:[s.id],destination:this.link().destination,
        daily:3,until:s.at,visibility:'private',terms:true});
      if(action==='revoke')await call('/automation',undefined,'DELETE');
      if(action==='link'){
        const destination=scope==='space-demo'?'demo-jp':'demo-alt';
        const {state}=await call(root+'authorizations',{destination});
        await call(root+'callbacks',{state,destination});
      }
      if(action==='channelStop')await request('/workspaces/'+scope+'/stop',{stopped:!this.info().paused});
      if(action==='make')await call('/slots',{date:this.date()});
      if(action==='stop')await call('/operations/stop',{stopped:!this.info().stopped});
      if(action==='pause')await call(path+'stop',{stopped:!s.stopped});
      if(action==='approve'){
        const data=Object.fromEntries(new FormData(form));
        const item=this.items().find(i=>i.id===data.production);
        if(!item || !data.checked || !data.kids || !this.link()?.valid)throw Error();
        const prefix='/productions/'+item.id;
        await call(path+'production',{production:item.id},'PUT');
        if(!item.ready)await call(prefix+'/quality',{sourceVerified:true,rightsKnown:true,disclosed:true},'PUT');
        await call(prefix+'/reviews',{action:'approve',edition:item.edition,title:item.title,
          description:item.last?.data.description??'自作図形とテスト音',destination:this.link().destination,
          expectedGrant:this.link().grant,at:s.at,visibility:'private',kids:data.kids==='yes',
          disclosed:true,reason:'出典・権利・表示を手動確認'});
      }
      if(action==='retry')await call('/productions/'+s.production+'/retry',{});
      if(action==='upload')await call(path+'uploads',{destination:this.link().destination,outcome:'ok'});
      if(action==='schedules'||action==='cancellations')await call(path+action,{at:s.at,outcome:'ok'});
      if(action==='check')await call(path+'reconciliations',{});
    }catch{this.error.set('操作を保留しました。宛先・承認・時刻・品質を確認してください。');}
    try{
      this.ids.set(await request('/workspaces'));
      const info=await call('/operations');
      if(!this.date())this.date.set(this.jst(info.now).slice(0,10));
      this.info.set(info);
      this.items.set(await call('/library'));
      this.rows.set(await call('/slots?date='+this.date()));
      this.link.set(await call(root+'connection'));
    }finally{this.busy.set(false);}
  }
  production(s){return this.items().find(i=>i.id===s.production);}
}
Component({selector:'operation-page',template:`
<h1 [attr.aria-busy]="busy()">本日の運営</h1>
<label>運営チャンネル<select [disabled]="busy()" (change)="switchTo($event.target.value)">@for(id of ids();track id){<option [value]="id" [selected]="id===scope()">{{id}}</option>}</select></label>
<h2>{{info()?.name}} · {{scope()}}</h2>
<button class="stop" (click)="run('channelStop')">{{info()?.paused?'このチャンネルを再開':'このチャンネルを停止'}}</button>
<p>日本時間 · 模擬運用　{{link()?.valid?'':'宛先未接続'}}</p>
@if(link()?.valid){<strong>接続済み · {{link().destination}}</strong>}
<div><button (click)="run('link')">疑似連携</button>
<button class="stop" (click)="run('stop')">{{info()?.stopped?'新規処理を再開':'新規処理を停止'}}</button></div>
<details>
<summary>定時制作の設定</summary>
<p>宇宙教材のみ。対象は {{scope()}} の設定第{{info()?.revision}}版です。承認・予約許可は別に必要です。</p>
@if(info()?.daily;as d){
  <strong>{{d.status==='running'||d.status==='waiting'?'定時制作中':'定時制作を保留'}}</strong>
  <p>{{dailyNames[d.status]}} · {{d.minutes}}分ごとに収集 · 最終確認 {{d.collected?jst(d.collected):'未収集'}}</p>
  <button [disabled]="busy()" (click)="run('disableDaily')">定時制作を停止</button>
  <p>停止後も開始済みの編集・既存の予約は残ります。</p>
  <button [disabled]="busy()" (click)="run('revoke')">このチャンネルの模擬予約許可を解除</button>
}@else{
  <label>収集間隔（分）<input #interval type="number" min="1" max="1440" value="60"></label>
  <label><input type="checkbox" [checked]="lessons()" (change)="lessons.set($event.target.checked)">自作教材の定時制作を許可</label>
  <button [disabled]="busy()||!lessons()" (click)="run('enableDaily',null,interval)">定時制作を開始</button>
}
</details>
<label>対象日<input type="date" [value]="date()" (change)="date.set($event.target.value)"></label>
<button (click)="run()">表示</button><button (click)="run('make')">3枠を作成</button>
<label>宛先<select [value]="target()" (change)="target.set($event.target.value)"><option value="">すべて</option><option>demo-jp</option><option>demo-alt</option></select></label>
<p role="alert">{{error()}}</p>
@if(info()?.stopped){<p>新規処理を停止中。登録済みの予約は別途取り消してください。</p>}
@for(s of rows();track s.id){
@if(!target()||target()===(s.bound?.data.destination??link()?.destination)){
<article>
<h2>{{jst(s.at).slice(11)}}　{{names[s.state]}}</h2>
<p>制作開始 {{jst(s.start)}}　{{s.warning}}</p>
@if(s.dailyStatus && s.state==='planned'){<p>定時制作 · {{dailyNames[s.dailyStatus]}}</p>}
@if(info()?.daily && s.dailyJob && s.dailyStatus==='permission' && production(s)?.approved && link()?.valid){
  <p>現在の許可をこの1枠に置き換えます。{{link().destination}}・非公開・1日最大3枠・{{jst(s.at)}}まで。</p>
  <button [disabled]="busy()" (click)="run('permit',s)">この枠だけ模擬予約を許可</button>
}
<button (click)="run('pause',s)">{{s.stopped?'枠を再開':'枠を停止'}}</button>
@if(s.production){<details><summary>制作詳細 · {{production(s)?.state}}</summary>
{{s.production}}　{{production(s)?.title}}
@if(production(s)?.state==='failed'){<button (click)="run('retry',s)">再処理</button>}
@else{<video controls preload="none" [src]="'/productions/'+s.production+'/files/video.mp4?workspace='+scope()"></video>}</details>}
@if(s.state==='planned'&&!s.stopped&&!info()?.stopped&&!info()?.paused){
<form #f><label>制作を選択<select name="production"><option value="">選択してください</option>
@for(i of items();track i.id){@if(i.state==='complete'){<option [value]="i.id" [selected]="i.id===s.dailyJob && i.id===s.production">{{i.title}} · {{i.id.slice(0,6)}}</option>}}</select></label>
<label>子ども向け<select name="kids"><option value="">未判定</option><option value="no">いいえ</option><option value="yes">はい</option></select></label>
<label><input name="checked" type="checkbox">出典・権利・合成表示を確認</label>
<button type="button" (click)="run('approve',s,f)">手動承認</button></form>}
@if(s.production && (s.state==='planned'||s.state==='interrupted')){<button (click)="run('upload',s)">非公開送信</button>}
@if(s.state==='private'){<button (click)="run('schedules',s)">模擬予約</button>}
@if(s.state==='scheduled'){<button (click)="run('cancellations',s)">予約取消</button>}
<button (click)="run('check',s)">照合</button>
</article>}}
<h2>登録済み・確認中の外部予約（模擬）</h2>
@for(s of info()?.external;track s.id){<p>{{jst(s.publishAt??s.requestedAt)}}　{{s.bound.data.destination}}　{{names[s.state]}}
<button (click)="date.set(s.date);run()">枠を開く</button></p>} @empty {<p>登録なし</p>}
`,styles:[`
:host{display:block;max-width:850px;margin:24px auto;overflow-wrap:anywhere}
article{padding:18px;border:1px solid #cadae1;border-radius:16px;margin:12px 0}
button,select,input{max-width:100%;padding:9px;border-radius:7px;border:1px solid #ccd9e4;font:inherit;box-sizing:border-box;margin:4px 2px}
button{background:#12665e;color:white;cursor:pointer}.stop,[role=alert]{color:#943822;background:#fff1e9}
label{display:block}video{display:block;width:160px}h2{font-size:20px;margin-top:6px}`]})(Operations);
