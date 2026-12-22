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
  draft=signal(null); motion=signal(null); checked=signal(false); file=signal(''); note=signal('');
  items=signal([]); error=signal('');
  labels={accept:'採用済み',hold:'保留済み'};
  path(suffix){return '/channels/'+this.id()+suffix+'?revision='+this.revision();}
  studio(){return '/workspaces/'+this.id()+'/revisions/'+this.revision();}
  clear(){
    this.draft.set(null);this.motion.set(null);this.file.set('');this.checked.set(false);this.note.set('');
  }
  async run(work){
    if(this.loading())return;
    this.loading.set(true);this.error.set('');
    try{await work();}
    catch{this.note.set('');this.error.set('操作を保留しました。設定版・採用状態・停止・予算・同じ企画の制作履歴を確認してください。');}
    finally{this.loading.set(false);}
  }
  ngOnInit(){this.open(this.id());}
  open(id){return this.run(async()=>{
    this.clear();this.items.set([]);this.revision.set(0);this.id.set(id);
    this.ids.set(await call('/workspaces'));
    const result=await call('/channels/'+id+'/topics');
    this.items.set(result.items);this.revision.set(result.revision);
  });}
  collect(){return this.run(async()=>{
      const search=await call(this.path('/searches'),{region:'JP',term:'月',since:'2026-01-01T00:00:00Z',until:'2026-02-01T00:00:00Z'});
      const url='/videos/moon/observations';
      for(const [minutes,viewCount] of [[63,120000],[0,150000]]){
        const observedAt=new Date(Date.parse(search.observedAt)-minutes*60000).toISOString();
        await call(url,{observedAt,viewCount,hidden:false});
      }
      await call('/feeds/JP',{xml:'<rss><channel><item><title>月</title><link>https://example.invalid/moon</link></item></channel></rss>'});
      this.items.set((await call(this.path('/topics'))).items);
  });}
  refresh(data,suffix=''){return this.run(async()=>{
    await call(this.path('/topics'+suffix),data);
    this.clear();
    this.items.set((await call(this.path('/topics'))).items);
  });}
  review(topic){return this.run(async()=>{
    this.clear();
    const draft=await call(this.studio()+'/drafts',{job:crypto.randomUUID(),topic,scenario:'normal'});
    if(!draft.plan)throw Error();
    this.draft.set(draft);
  });}
  prepare(){return this.run(async()=>{
    if(!this.checked())return;
    const path=this.studio()+'/drafts/'+this.draft().input.job+'/motions';
    const {task}=await call(path,{mode:'intro',timeout:false});
    const asset=await call(path+'/'+task);
    if(asset.state!=='ready')throw Error();
    this.motion.set(task);
  });}
  render(){return this.run(async()=>{
    const path='/productions/'+this.motion();
    await call(this.studio()+path+'/edits',{sourceVerified:true,rightsKnown:true,disclosed:true});
    this.note.set('動画と字幕を書き出しています…');
    for(let i=0;i<240;i++){
      const job=await call(path+'?workspace='+this.id());
      if(job.channel!==this.id()||job.revision!==this.revision()||job.state==='failed')throw Error();
      if(job.state==='complete'){
        this.file.set(path+'/files/video.');
        this.note.set('制作完了 · 公開は未承認');return;
      }
      await new Promise(resolve=>setTimeout(resolve,1000));
    }
    throw Error();
  });}
}
Component({selector:'topic-board',template:`
<h1>トレンドと企画</h1>
<label>制作チャンネル <select aria-label="制作チャンネル" [disabled]="loading()" (change)="open($event.target.value)">
@for(n of ids();track n){<option [value]="n" [selected]="n===id()">{{n}}</option>}</select></label>
<p>{{id()}} · 設定版 {{revision()}}</p>
<p>直近24時間 · 日本時間 ／ 自作の月教材・模擬制作</p>
<fieldset [disabled]="loading() || !revision()">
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
    @if(t.id==='yt-moon' && t.last?.action==='accept'){
      @if(!draft()){<button (click)="review(t.id)">台本を確認</button>}
      @if(draft()?.plan;as plan){
        <section>
        <h3>{{plan.angle}}</h3><p>出典　{{plan.source}} · {{plan.fact}}</p>
        <ol>@for(scene of plan.story.scenes;track scene.start){
          <li>{{scene.start}}秒　{{scene.narration}}</li>
        }</ol>
        <label><input type="checkbox" [disabled]="!!motion()" (change)="checked.set($event.target.checked)"> 台本・出典・権利を確認</label><br>
        @if(!motion()){<button [disabled]="!checked()" (click)="prepare()">冒頭5秒の素材を準備</button>}
        @else if(!file()){<button (click)="render()">編集して書き出す</button>}
        <p aria-live="polite">{{note()}}</p>
        @if(file()){
          <video controls playsinline [src]="file()+'mp4?workspace='+id()"></video>
          <a download="video.srt" [href]="file()+'srt?workspace='+id()">字幕を保存</a>
        }
        </section>
      }
    }
  </article>
} @empty {<p>候補なし。制作を見送ります。</p>}
</fieldset>
`,styles:[`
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
