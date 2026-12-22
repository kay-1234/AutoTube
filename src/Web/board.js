import {call} from './library.js';
import {count,change,localTime} from './format.js';
import {Component,signal} from '@angular/core';

export class Board {
  time=localTime;
  count=count;
  change=change;
  loading=signal(false);
  sources={rss:'Google Trends',youtube:'YouTube',manual:'手入力','x-count':'X 件数','x-region':'X 地域'};
  ids=signal([]); id=signal('space-demo'); revision=signal(0);
  selection=signal(null);
  skipReasons={empty:'直近24時間に選定できる動画がありません。収集結果を確認してください。',
    ineligible:'推薦条件を満たす動画がありません。各候補の見送り理由を確認してください。',
    excluded:'除外語に一致したため、対象動画が残りませんでした。'};
  reasons={growth:'直近増加',popular:'累計上位',keyword:'対象語なし',genre:'ジャンル対象外',
    unsupported:'教材の出典なし',repeat:'同じ切り口の台本あり',accepted:'採用済み',held:'手動保留',
    below:'条件未達',stale:'観測期限切れ'};
  evidence(id){return this.items().find(t=>t.id===id);}
  details(id){return this.selection()?.rows.find(x=>x.id===id);}
  selectTopics(){return this.run(async()=>{
    this.selection.set(null);
    await call(this.path('/selections'),{});
    const snapshot=await call(this.path('/topics'));
    this.items.set(snapshot.items);
    this.selection.set(snapshot.selection);
    if(!snapshot.selection)this.error.set('観測が更新されました。再度選定してください。');
  });}
  work=signal({}); notice=signal('');
  items=signal([]); error=signal('');
  labels={accept:'採用済み',hold:'保留済み'};
  path(suffix){return '/channels/'+this.id()+suffix+'?revision='+this.revision();}
  studio(){return '/workspaces/'+this.id()+'/revisions/'+this.revision();}
  update(topic,entry){this.work.set({...this.work(),[topic]:entry});}
  confirm(topic,checked){this.update(topic,{...this.work()[topic],checked});}
  async run(work){
    if(this.loading())return;
    this.loading.set(true);this.error.set('');
    try{await work();}
    catch{this.error.set('操作を保留しました。設定版・採用状態・停止・予算・同じ企画の制作履歴を確認してください。');}
    finally{this.loading.set(false);}
  }
  ngOnInit(){this.open(this.id());}
  open(id){return this.run(async()=>{
    this.selection.set(null);this.work.set({});this.notice.set('');this.items.set([]);this.revision.set(0);this.id.set(id);
    this.ids.set(await call('/workspaces'));
    const result=await call('/channels/'+id+'/topics');
    this.selection.set(result.selection??null);this.items.set(result.items);this.revision.set(result.revision);
  });}
  collect(){return this.run(async()=>{
    this.selection.set(null);
    this.notice.set('');
    const limits=[];
    for(const term of ['月','星']){
      let result;
      try{
        result=await call(this.path('/searches'),{region:'JP',term,since:'2026-01-01T00:00:00Z',until:'2026-02-01T00:00:00Z'});
      }catch(e){
        if(e.message!=='429')throw e;
        limits.push(term+'は検索上限に到達');
        continue;
      }
      if(result.limited)limits.push(term+'は一部取得（次回 '+this.time(result.nextAt)+'）');
      if(result.items.some(hit=>hit.video.id==='moon')){
        for(const [minutes,viewCount] of [[63,120000],[0,150000]]){
          const observedAt=new Date(Date.parse(result.observedAt)-minutes*60000).toISOString();
          await call('/videos/moon/observations',{observedAt,viewCount,hidden:false});
        }
      }
    }
    this.notice.set(limits.join(' ／ '));
    await call('/feeds/JP',{xml:'<rss><channel><item><title>月</title><link>https://example.invalid/moon</link></item></channel></rss>'});
    this.items.set((await call(this.path('/topics'))).items);
  });}
  refresh(data,suffix='',topic){return this.run(async()=>{
    await call(this.path('/topics'+suffix),data);
    this.selection.set(null);
    if(topic && data.action!=='accept')this.update(topic,null);
    this.items.set((await call(this.path('/topics'))).items);
  });}
  review(topic){return this.run(async()=>{
    if(this.work()[topic])return;
    const draft=await call(this.studio()+'/drafts',{job:crypto.randomUUID(),topic,scenario:'normal'});
    if(!draft.plan || draft.input.topic!==topic || draft.plan.source!==topic.slice(3))throw Error();
    this.selection.set(null);
    this.update(topic,{draft,checked:false});
  });}
  prepare(topic){return this.run(async()=>{
    const entry=this.work()[topic];
    if(!entry?.checked || entry.motion)return;
    const path=this.studio()+'/drafts/'+entry.draft.input.job+'/motions';
    const {task}=await call(path,{mode:'intro',timeout:false});
    const asset=await call(path+'/'+task);
    if(asset.state!=='ready'||asset.draft!==entry.draft.input.job)throw Error();
    this.update(topic,{...entry,motion:task});
  });}
  render(topic){return this.run(async()=>{
    const entry=this.work()[topic];
    if(!entry?.checked || !entry.motion || entry.file)return;
    const path='/productions/'+entry.motion;
    await call(this.studio()+path+'/edits',{sourceVerified:true,rightsKnown:true,disclosed:true});
    this.update(topic,{...entry,note:'動画と字幕を書き出しています…'});
    try{
      for(let i=0;i<240;i++){
        const job=await call(path+'?workspace='+this.id());
        if(job.channel!==this.id()||job.revision!==this.revision()||job.state==='failed')throw Error();
        if(job.state==='complete'){
          this.update(topic,{...entry,file:path+'/files/video.',note:'制作完了 · 公開は未承認'});
          return;
        }
        await new Promise(resolve=>setTimeout(resolve,1000));
      }
      throw Error();
    }catch(e){
      this.update(topic,{...entry,note:'ライブラリで制作状態を確認してください。'});
      throw e;
    }
  });}
}
Component({selector:'topic-board',template:`
<h1>トレンドと企画</h1>
<label>制作チャンネル <select aria-label="制作チャンネル" [disabled]="loading()" (change)="open($event.target.value)">
@for(n of ids();track n){<option [value]="n" [selected]="n===id()">{{n}}</option>}</select></label>
<p>{{id()}} · 設定版 {{revision()}}</p>
<p>直近24時間 · 日本時間 ／ 月・月の軌道・星の自作教材・模擬制作</p>
<fieldset [disabled]="loading() || !revision()">
<button (click)="collect()" [disabled]="loading()">収集サンプルを表示</button>
<button (click)="selectTopics()">候補を自動選定</button>
@if(selection();as report){
  <section aria-label="選定結果">
    @if(report.skip){<strong>今回は見送り</strong><p>{{skipReasons[report.skipReason]}}</p>}
    @else{
      <strong>推薦 {{report.selected.length}}件</strong>
      <ol>@for(id of report.selected;track id){<li>{{evidence(id)?.term}}</li>}</ol>
      <p>推薦は未承認です。下の各候補で出典と採否を確認してください。</p>
    }
  </section>
}
<br>
<input #name aria-label="企画名" placeholder="企画名" maxlength="120">
<button (click)="refresh({term:name.value})">追加</button>
<p role="status">{{notice()}}</p>
<p role="alert">{{error()}}</p>
@for(t of items();track t.id){
  <article>
    <small>{{sources[t.source]}}　/　{{time(t.growth?.observation?.observedAt ?? t.at)}}</small><h2>{{t.term}}</h2>
    <p>出典　{{t.reference}}</p>
    @if(t.source==='youtube'){
      <p>{{t.routes.includes('date')?'新着':''}}{{t.routes.length>1?' / ':''}}{{t.routes.includes('viewCount')?'人気':''}}</p>
      <p>累計 {{count(t.views)}}</p><strong>{{change(t.growth)}}</strong>
    }
    @if(details(t.id);as row){
      <aside>
        <b>{{selection().selected.includes(t.id)?'推薦':'見送り'}}</b>
        @for(code of row.reasons;track code){<span>　{{reasons[code]}}</span>}
        @for(id of row.sources;track id){
          @if(evidence(id);as peer){<p>同じ語の出典　{{sources[peer.source]}} · {{time(peer.at)}} · {{peer.reference}}</p>}
        }
      </aside>
    }
    @if(t.last){<strong>{{labels[t.last.action]}}</strong>　{{t.last.reason}}}
    <div><input #why aria-label="理由" placeholder="判断の理由" maxlength="300">
    @for(a of ['accept','hold','reject'];track a){
      <button (click)="refresh({action:a,reason:why.value},'/'+t.id+'/decisions',t.id)">{{a==='accept'?'採用':a==='hold'?'保留':'却下'}}</button>
    }</div>
    @if(t.last?.action==='accept'){
      @if(work()[t.id];as entry){
        <section>
        <h3>{{entry.draft.plan.angle}}</h3><p>出典　{{entry.draft.plan.source}} · {{entry.draft.plan.fact}}</p>
        <ol>@for(scene of entry.draft.plan.story.scenes;track scene.start){
          <li>{{scene.start}}秒　{{scene.narration}}</li>
        }</ol>
        <label><input type="checkbox" [checked]="entry.checked" [disabled]="!!entry.motion" (change)="confirm(t.id,$event.target.checked)"> 台本・出典・権利を確認</label><br>
        @if(!entry.motion){<button [disabled]="!entry.checked" (click)="prepare(t.id)">冒頭5秒の素材を準備</button>}
        @else if(!entry.file){<button (click)="render(t.id)">編集して書き出す</button>}
        <p aria-live="polite">{{entry.note}}</p>
        @if(entry.file){
          <p>{{entry.draft.plan.story.title}} · {{entry.motion.slice(0,6)}}</p>
          <video controls playsinline [src]="entry.file+'mp4?workspace='+id()"></video>
          <a download="video.srt" [href]="entry.file+'srt?workspace='+id()">字幕を保存</a>
        }
        </section>
      }@else if(t.id==='yt-moon'||t.id==='yt-orbit'||t.id==='yt-stars'){
        <button (click)="review(t.id)">台本を確認</button>
      }@else{<p>対応する教材の出典がないため制作を保留します。</p>}
    }
  </article>
} @empty {<p>候補なし。制作を見送ります。</p>}
</fieldset>
`,styles:[`
aside{margin-top:12px;padding:10px;border-left:3px solid #12665e;background:#edf7f5}
fieldset{min-width:0;border:0;padding:0;margin:0}
select{max-width:100%;padding:8px;border:1px solid #bccbd6;border-radius:8px}
section{background:#e8f6f3;border-radius:14px;padding:14px;margin-top:16px}
ol{padding-left:22px;line-height:1.7;font-size:14px}
video{display:block;width:min(100%,260px);margin:12px auto;border-radius:10px}
a{color:#075b54;font-weight:bold}button:disabled{opacity:.6}

:host{display:block;max-width:780px;margin:36px auto;overflow-wrap:anywhere}
article{padding:20px;border:1px solid #cedbe4;border-radius:14px;margin:14px 0}
small,strong{color:#12665e}p{font-size:14px;color:#516384}h2{margin:10px 0}
input,button{padding:10px;border:1px solid #cedbe4;border-radius:7px;font:inherit;max-width:100%;box-sizing:border-box;margin:5px 5px 0 0}
button{background:#12665e;color:white;cursor:pointer}
`]})(Board);
