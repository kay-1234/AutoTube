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
  async ngOnInit(){await this.load();}
  async load(query=''){
    this.link.set(await call('/channels/space-demo/connection'));
    this.items.set(await call('/library?q='+encodeURIComponent(query)));
  }
  async connect(){
    const base='/channels/space-demo/';
    const destination='demo-jp';
    const {state}=await call(base+'authorizations',{destination});
    await call(base+'callbacks',{state,destination});
    await this.load();
  }
  async decide(item,form,action){
    const fields=Object.fromEntries(new FormData(form));
    if(!fields.at || !fields.reason)return this.note.set('日時と理由を入力してください');
    try {
      await call('/productions/'+item.id+'/reviews',{...fields,expectedGrant:this.link()?.grant,action,edition:item.edition,
        at:new Date(fields.at+':00+09:00').toISOString(),destination:this.link()?.destination??'',
        visibility:'private',kids:fields.kids===''?null:fields.kids==='yes',disclosed:fields.disclosed==='on'});
      this.note.set('記録しました');
      await this.load();
    } catch {this.note.set('版、認可、品質、日時と未判定項目を確認してください');}
  }
}
Component({selector:'video-library',template:`
<h1>動画ライブラリ</h1>
<input aria-label="検索" placeholder="タイトル・制作 ID" #q><button (click)="load(q.value)">検索</button>
<button (click)="connect()">疑似連携 · demo-jp</button>
<p>宛先　{{link()?.valid?link().destination:'未接続'}}　/　非公開・手動承認</p>
<p role="status">{{note()}}</p>
@for(item of items();track item.id+link()?.grant+item.edition+item.compatible){
<article>
<section>
<h2>{{item.title}}</h2>
<small>{{item.id}}</small>
<p>第 {{item.edition}} 版　{{item.ready?'品質確認済み':'要確認'}}　{{item.approved?'承認済み':''}}</p>
@if(item.state==='complete'){
<video controls preload="metadata" [src]="'/productions/'+item.id+'/files/video.mp4'"></video>
@if(item.edition>1){<details><summary>初版と比較</summary><video controls [src]="'/productions/'+item.id+'/files/video.mp4?version=1'"></video></details>}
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
} @empty {<p>動画がありません</p>}
`,styles:[`
:host{display:block;margin:24px auto;max-width:850px;overflow-wrap:anywhere}
article{display:grid;grid-template-columns:1fr 1fr;gap:20px;border-top:1px solid #ccd9e4;padding:18px 0}
section,form{min-width:0}video{display:block;width:180px;max-width:100%;border-radius:14px}
label{display:block;margin:10px 0}input,button,select{border:1px solid #b5c9da;border-radius:7px;padding:9px;font:inherit;max-width:100%;box-sizing:border-box}
label input:not([type=checkbox]),select{display:block;width:100%}
button{margin:4px;background:#12665e;color:white;cursor:pointer}button:disabled{background:#66788c}
@media(max-width:700px){article{grid-template-columns:1fr}}
`]})(Library);
