import {Component,signal,computed} from '@angular/core';
import {call} from './library.js';

export class Insights {
  ids=signal([]); scope=signal('space-demo'); data=signal(null); busy=signal(false); error=signal('');
  day=signal(''); mode=signal(''); hour=signal(''); seconds=signal(''); elapsed=signal(1);
  labels={still:'静止画',intro:'冒頭動画',full:'全編動画'};
  jst(value,n=0){return new Date(Date.parse(value)+32400000+n*86400000).toISOString().slice(0,16).replace('T',' ');}
  width=signal(''); trial=signal(null); job=signal(''); status=signal('');
  states={preview:'確認待ち',hold:'判断保留',defer:'評価保留',approve:'試行中',adopt:'採用',rollback:'復元済み'};
  async decide(action,extra={}){
    if(this.busy())return;
    this.busy.set(true);this.error.set('');
    const id=this.scope();
    try{
      this.trial.set(await call('/analytics/experiments?workspace='+id,
        {action,version:this.trial().version,...extra}));
    }catch{this.error.set('変更できません。仮説・期間・最新版を確認して再読込してください。');}
    finally{this.busy.set(false);}
  }
  async create(){
    if(this.busy())return;
    this.busy.set(true);this.error.set('');
    const id=this.scope(),key=crypto.randomUUID();
    this.job.set('');this.status.set('制作中…');
    try{
      await call('/workspaces/'+id+'/jobs',{key});
      for(let i=0;i<240;i++){
        const {state}=await call('/productions/'+key+'?workspace='+id);
        if(state==='failed')throw Error();
        if(state==='complete'){this.job.set(key);this.status.set('制作完了');return;}
        await new Promise(resolve=>setTimeout(resolve,1000));
      }
      this.status.set('時間超過・チャンネルで確認してください');
    }catch{this.status.set('制作を確認できません。停止状態・予算を確認してください。');}
    finally{this.busy.set(false);}
  }
  async sample(){
    if(this.busy())return;
    this.busy.set(true);this.error.set('');
    let id;
    try{
      ({id}=await call('/analytics/samples',{}));
      const link=(path,body)=>call('/channels/space-demo/'+path+'?workspace='+id,body);
      const destination='demo-alt';
      const {state}=await link('authorizations',{destination});
      await link('callbacks',{state,destination});
    }catch{this.error.set('サンプルを準備できませんでした。');return;}
    finally{this.busy.set(false);}
    await this.load('',id);
  }
  async ngOnInit(){await this.load();}
  async load(action='',id=this.scope()){
    if(this.busy())return;
    this.busy.set(true);this.error.set('');
    if(id!==this.scope()){
      this.trial.set(null);this.job.set('');this.status.set('');this.data.set(null);this.day.set('');
      this.hour.set('');this.mode.set('');this.seconds.set('');this.width.set('');this.elapsed.set(1);
      this.scope.set(id);
    }
    const get=(path,body)=>call('/analytics/'+path+'?workspace='+encodeURIComponent(id),body);
    try{
      if(action==='advance')await call('/channels/space-demo/clock?workspace='+id,{seconds:86400});
      if(action==='sync')await get('sync',{day:this.day(),mode:'updated'});
      if(action==='yes'||action==='no')await get('consents',{read:action==='yes'});
      this.ids.set(await call('/workspaces'));
      const data=await get('comparisons');
      this.trial.set(await get('experiments'));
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
    const reason=this.width() && v.captionWidth!==Number(this.width())?'字幕幅':this.hour() && time!==this.hour()?'投稿時刻':this.mode() && v.mode!==this.mode()?'冒頭形式':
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
<button class="sample" [disabled]="busy()" (click)="sample()">独立サンプルを作成・疑似連携</button>
@if(data()?.sample){<p>練習用チャンネル · demo-alt ／ 架空の履歴4本 · 現在 {{jst(data().now)}}（JST）</p>}
<p>模擬データ · 日本時間　公開翌日を1日目とし、各動画の同じ経過日の0時から翌0時まで（JST・24時間）を比較します。公開当日、進行中の日、日中の取得値は除外します。</p>
<fieldset [disabled]="busy()">
<label>チャンネル<select aria-label="チャンネル" (change)="load('', $event.target.value)">@for(id of ids();track id){<option [selected]="scope()===id">{{id}}</option>}</select></label>
<label>観測日<input type="date" [value]="day()" (change)="day.set($event.target.value)"></label>
<button (click)="load(data()?.consented?'no':'yes')">{{data()?.consented?'同意解除':'読取に同意'}}</button>
<button [disabled]="!data()?.consented" (click)="load('sync')">模擬同期</button>
</fieldset>
@if(error()){<p role="alert">{{error()}}</p>}
@if(data()){
<fieldset>
<label>経過日（翌日＝1）<input type="number" min="1" max="365" value="1" (input)="elapsed.set(+$event.target.value)"></label>
<label>投稿時刻<select (change)="hour.set($event.target.value)"><option value="">すべて</option>
@for(t of times();track t){<option>{{t}}</option>}</select></label>
<label>冒頭形式<select (change)="mode.set($event.target.value)"><option value="">すべて</option><option value="still">静止画</option><option value="intro">冒頭動画</option><option value="full">全編動画</option></select></label>
<label>制作時の字幕幅<select aria-label="制作時の字幕幅" (change)="width.set($event.target.value)"><option value="">すべて</option><option value="6">6文字</option><option value="12">12文字</option></select></label>
<label>生成秒数<input type="number" min="0" placeholder="すべて" (input)="seconds.set($event.target.value)"></label>
</fieldset>
<h2>比較対象 {{targets().length}} / {{rows().length}} 本</h2>
@if(targets().length<5){<strong>小標本（5本未満）・結論は保留</strong>}
<p>次回案 · {{targets().length?'同じ時刻・形式で字幕幅だけを変えて比較':'公開済みの動画を同期して観測日をそろえましょう'}}</p>
@if(trial();as t){
<aside><h2>比較実験 · 字幕の折り返し</h2>
<p>現在は1行 {{t.width}}文字まで。承認後の新規制作に適用し、過去の動画は保持します。</p>
<fieldset [disabled]="busy()">
<label>仮説<input #idea maxlength="160" placeholder="短い字幕で読みやすくなる"></label>
<label>評価期間（日）<input #days type="number" value="7" min="1" max="90"></label>
<button [disabled]="t.current?.state==='approve'||t.current?.state==='defer'" (click)="decide('preview',{hypothesis:idea.value,days:+days.value})">差分をプレビュー</button>
@if(data().sample){<button (click)="load('advance')">仮想時計を1日進める（連携失効）</button>}
<button (click)="create()">現設定で模擬制作</button>
</fieldset>
@if(t.current;as c){
<b>{{states[c.state]}} ／ {{c.hypothesis}}</b>
<p>提案　{{c.before}}文字 → {{c.after}}文字 · {{c.days}}日間</p>
@if(c.started){<p>評価　{{jst(c.started)}} 〜 {{jst(c.until)}}（JST）</p>}
<fieldset [disabled]="busy()">
@if(c.state==='preview'||c.state==='hold'){
<button (click)="decide('approve')">手動承認して適用</button>
@if(c.state==='preview'){<button (click)="decide('hold')">判断保留</button>}
}
@if(c.state==='approve'||c.state==='adopt'||c.state==='defer'){
<button (click)="decide('rollback')">前版に戻す</button>
@if(c.state==='approve'){<button (click)="decide('defer')">評価を保留</button>}
@if(c.state!=='adopt'){<button [disabled]="data().now<c.until" (click)="decide('adopt')">評価後に採用</button>}
}
</fieldset>}
<p aria-live="polite">{{status()}}</p>
@if(job()){<video style="width:min(100%,240px)" controls [src]="'/productions/'+job()+'/files/video.mp4?workspace='+scope()"></video>}
</aside>}
<section>@for(v of rows();track v.id){
<article><b>{{v.reason?'除外・'+v.reason:'比較対象'}}</b>
<h3>{{v.title}}</h3>{{jst(v.publishAt)}} · {{labels[v.mode]}} {{v.seconds}}秒 · 字幕 {{v.captionWidth}}文字
<p>媒体指標 ／ {{v.day}}</p>
@if(!v.reason){エンゲージビュー {{v.m.engagedViews.toLocaleString()}}回<br>平均再生率 {{v.m.averagePercentage}}% · 登録増 {{v.m.subscribersGained}}人
<small>取得 {{jst(v.m.retrieved)}}</small>}
<footer>内部原価　{{v.cost===null?'未確定・台帳なし':v.cost+'円'}}</footer></article>
}</section>
}
`,styles:[`
:host{display:block;max-width:1080px;margin:auto;padding:16px;color:#1a3451}
fieldset,section{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(200px,100%),1fr));gap:12px;border:0;padding:12px 0;align-items:end;min-width:0}
button,input,select{width:100%;box-sizing:border-box;font:inherit;border:1px solid #bbcdda;border-radius:9px;padding:10px;background:white;color:inherit}
button{background:#12655f;color:white;cursor:pointer}button.sample{width:auto;max-width:100%}button:disabled{opacity:.55}
aside{padding:16px;margin-bottom:18px;border-radius:12px;background:#e2f2ef;overflow-wrap:anywhere}article{background:white;padding:18px;border-radius:14px;overflow-wrap:anywhere;align-self:stretch;border:1px solid #cfdfeb}
footer,small{display:block;margin-top:14px}footer{border-top:1px solid #dde6ea;padding-top:12px}strong,b{color:#964516}
`]})(Insights);
