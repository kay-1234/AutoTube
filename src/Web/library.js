import {Component,signal} from '@angular/core';
import {localFetch} from './session.js';

export async function call(path,body,method=body?'POST':'GET'){
  const response=await localFetch(path,{method,headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});
  if(!response.ok)throw new Error(String(response.status));
  return response.json();
}
export class Library {
  items=signal([]); link=signal(null); note=signal('');
  jst(at){return new Date(Date.parse(at)+9*3600000).toISOString().slice(0,16);}
  ids=signal([]); scope=signal('space-demo'); busy=signal(false);
  query=''; closed=false;
  ngOnDestroy(){this.closed=true;}
  destination(){return this.scope()==='space-demo'?'demo-jp':'demo-alt';}
  scoped(path){return path+(path.includes('?')?'&':'?')+'workspace='+encodeURIComponent(this.scope());}
  media(item,ext,version){
    return this.scoped('/productions/'+item.id+'/files/video.'+ext+'?version='+version);
  }
  ngOnInit(){return this.open(this.scope());}
  async run(work){
    if(this.busy()||this.closed)return;
    this.busy.set(true);this.note.set('');
    try{await work();}
    catch(error){
      if(error.message==='422'){
        this.note.set('タイトル、説明、未来の公開日時、区分と合成表示を確認してください。');
        return;
      }
      this.link.set(null);this.items.set([]);
      this.note.set('状態を確認できません。対象を確認して検索し直してください。設定版、認可、品質、停止状態、日時も確認してください。');
    }finally{this.busy.set(false);}
  }
  open(id){return this.run(async()=>{
    this.scope.set(id);this.items.set([]);this.link.set(null);this.query='';
    this.ids.set(await call('/workspaces'));
    await this.refresh();
  });}
  async refresh(){
    const base='/channels/space-demo/';
    this.link.set(await call(this.scoped(base+'connection')));
    this.items.set(await call(this.scoped('/library?q='+encodeURIComponent(this.query))));
  }
  load(query){return this.run(async()=>{this.query=query;await this.refresh();});}
  connect(){return this.run(async()=>{
    const base='/channels/space-demo/';
    const destination=this.destination();
    const {state}=await call(this.scoped(base+'authorizations'),{destination});
    if(this.closed)return;
    await call(this.scoped(base+'callbacks'),{state,destination});
    await this.refresh();
  });}
  repair(item){return this.run(async()=>{
    if(!item.repairable||!this.items().includes(item))return;
    const path='/productions/'+item.id;
    const target='/workspaces/'+encodeURIComponent(this.scope())+'/revisions/'+item.revision;
    const {edition}=await call(target+path+'/repairs',{stage:'speech'});
    this.note.set('音声と動画を再編集中です。完了後に品質を再確認します。');
    for(let i=0;i<240&&!this.closed;i++){
      const job=await call(this.scoped(path));
      if(job.channel!==this.scope()||job.revision!==item.revision||job.state==='failed')throw Error();
      if(job.state==='complete'){
        await this.refresh();
        const result=this.items().find(x=>x.id===item.id);
        if(result?.edition!==edition)throw Error();
        this.note.set(result.ready?'再編集が完了しました。新版を確認し、改めて承認してください。':'再編集後の品質を確認してください。');
        return;
      }
      await new Promise(resolve=>setTimeout(resolve,1000));
    }
    if(!this.closed)throw Error();
  });}
  decide(item,form,action){
    const fields=Object.fromEntries(new FormData(form));
    if(!fields.at || !fields.reason)return this.note.set('日時と理由を入力してください');
    return this.run(async()=>{
      if(!this.items().includes(item))return;
      await call(this.scoped('/productions/'+item.id+'/reviews'),{...fields,expectedGrant:this.link()?.grant,action,edition:item.edition,
        at:new Date(fields.at+':00+09:00').toISOString(),destination:this.link()?.destination??'',
        visibility:'private',kids:fields.kids===''?null:fields.kids==='yes',disclosed:fields.disclosed==='on'});
      // A title change may invalidate the active search. Follow the same production.
      const follow=!!this.query && fields.title!==item.title && this.query!==item.id;
      if(follow)this.query=item.id;
      await this.refresh();
      this.note.set(follow?'記録しました。改題後も同じ動画を表示するため制作 ID で検索しています。':'記録しました');
    });
  }
}
Component({selector:'video-library',template:`
<h1 [attr.aria-busy]="busy()">動画ライブラリ</h1>
<label>ライブラリのチャンネル
<select aria-label="ライブラリのチャンネル" [disabled]="busy()" (change)="q.value='';open($event.target.value)">
@for(id of ids();track id){<option [value]="id" [selected]="id===scope()">{{id}}</option>}
</select></label>
<fieldset [disabled]="busy()">
<input aria-label="検索" [value]="query" placeholder="タイトル・制作 ID" #q><button (click)="load(q.value)">検索</button>
<button (click)="connect()">疑似連携 · {{destination()}}</button>
<p>宛先　{{link()?.valid?link().destination:'未接続'}}　/　非公開・手動承認</p>
<p role="status" aria-live="polite">{{note()}}</p>
@for(item of items();track item.id+link()?.grant+item.edition+item.compatible+item.last?.recorded){
<article>
<section>
<h2>{{item.title}}</h2>
<small>{{item.id}}</small>
<p>第 {{item.edition}} 版　{{item.ready?'品質確認済み':'要確認'}}　{{item.approved?'承認済み':''}}</p>
@if(item.state==='complete'){
<video controls playsinline preload="metadata" [src]="media(item,'mp4',item.edition)"></video>
<a download="video.srt" [href]="media(item,'srt',item.edition)">字幕を保存</a>
@if(item.repairable){
  <p>初版に音声がありません。画像を再利用してテスト音付きの新版を作成します。</p>
  <button type="button" (click)="repair(item)">音声を再編集</button>
}
@if(item.edition>1){<details><summary>初版と比較</summary><video controls playsinline preload="none" [src]="media(item,'mp4',1)"></video></details>}
}
</section>
<form #f>
@if(item.last){<p>保存時の第 {{item.last.data.edition}} 版 · {{item.last.data.destination}}<br>
{{jst(item.last.data.at).replace('T',' ')}} 日本時間 · 非公開<br>
子ども向け {{item.last.data.kids===null?'未判定':item.last.data.kids?'はい':'いいえ'}} · 合成表示 {{item.last.data.disclosed?'確認済み':'未確認'}}<br>
理由　{{item.last.data.reason}}</p>
@if(!item.compatible){<p>版または認可を再確認してください。</p>}}
<label>タイトル<input name="title" [value]="item.last?.data.title??item.title"></label>
<label>説明<input name="description" [value]="item.last?.data.description??'図形とテスト音'"></label>
<label>公開日時（日本時間）<input type="datetime-local" name="at" [value]="item.compatible?jst(item.last.data.at):''"></label>
<label>子ども向け<select name="kids" [value]="!item.compatible||item.last.data.kids===null?'':item.last.data.kids?'yes':'no'"><option value="">未判定</option><option value="no">いいえ</option><option value="yes">はい</option></select></label>
<label><input type="checkbox" name="disclosed" [checked]="item.compatible&&item.last.data.disclosed">合成表示を確認</label>
<label>判断理由<input name="reason" [value]="item.compatible?item.last.data.reason:''"></label>
<button type="button" (click)="decide(item,f,'edit')">編集保存</button>
<button type="button" (click)="decide(item,f,'return')">差し戻す</button>
<button type="button" [disabled]="!item.ready||item.approved||!link()?.valid" (click)="decide(item,f,'approve')">承認</button>
</form></article>
} @empty {@if(!busy()){<p>動画がありません</p>}}
</fieldset>
`,styles:[`
:host{display:block;margin:24px auto;max-width:850px;overflow-wrap:anywhere}
fieldset{min-width:0;margin:0;padding:0;border:0}
a,summary{color:#075b54;font-weight:bold;display:block;margin:12px 0;cursor:pointer}
article{display:grid;grid-template-columns:1fr 1fr;gap:20px;border-top:1px solid #ccd9e4;padding:18px 0}
section,form{min-width:0}video{display:block;width:180px;max-width:100%;border-radius:14px}
label{display:block;margin:10px 0}input,button,select{border:1px solid #b5c9da;border-radius:7px;padding:9px;font:inherit;max-width:100%;box-sizing:border-box}
label input:not([type=checkbox]),select{display:block;width:100%}
button{margin:4px;background:#12665e;color:white;cursor:pointer}button:disabled{background:#66788c}
@media(max-width:700px){article{grid-template-columns:1fr}}
`]})(Library);
