import {Component,signal} from '@angular/core';
const path='/channels/space-demo/topics';
export class Board {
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
<p>宇宙図鑑　/　直近24時間　·　投稿なし</p>
<input #name aria-label="企画名" placeholder="企画名" maxlength="120">
<button (click)="refresh({term:name.value})">追加</button>
<p role="alert">{{error()}}</p>
@for(t of items();track t.id){
  <article>
    <small>{{t.source}}　/　{{t.genre}}</small><h2>{{t.term}}</h2>
    <p>{{t.reference}}　·　{{t.at}}</p>
    @if(t.source==='youtube'){
      <p>{{t.routes.join(' / ')}}　累計 {{t.views ?? '未観測'}}　増分 {{t.growth?.delta ?? '未観測'}}</p>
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
