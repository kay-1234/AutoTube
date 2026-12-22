import {Component,signal} from '@angular/core';
import {call} from './library.js';
export class Channels{
  ids=signal([]); current=signal(null); note=signal('');
  async ngOnInit(){await this.open('space-demo');}
  async open(id){
    this.ids.set(await call('/workspaces'));
    this.current.set(await call('/workspaces/'+id));
  }
  async change(action,value){
    const w=this.current(), c=w.config, path='/workspaces/'+c.id;
    try{
      if(action==='copy'){
        await call('/workspaces',{source:c.id,id:value});
        await this.open(value);
      }else{
        if(action==='save'){
          if(!value.reportValidity())return;
          const data=Object.fromEntries(new FormData(value));
          const words=text=>[...new Set(text.split(/[,、]/).map(t=>t.trim()).filter(Boolean))];
          await call('/channels/'+c.id,{...c,genre:data.genre,name:data.name,
            keywords:words(data.keywords),exclude:words(data.exclude),
            selection:{minViews:Number(data.minViews),minGain:Number(data.minGain),
              maxMinutes:Number(data.maxMinutes),repeatDays:Number(data.repeatDays)},
            budget:{...c.budget,monthlyLimit:Number(data.limit)},
            schedule:{...c.schedule,times:data.times.split(',').map(t=>t.trim())}},'PUT');
        }
        if(action==='stop')await call(path+'/stop',{stopped:!w.stopped});
        if(action==='job')await call(path+'/jobs',{key:crypto.randomUUID()});
        if(action==='link'){
          const url=step=>'/channels/space-demo/'+step+'?workspace='+encodeURIComponent(c.id);
          if(w.connected)await call(url('connection'),undefined,'DELETE');
          else{
            const destination='demo-alt';
            const {state}=await call(url('authorizations'),{destination});
            await call(url('callbacks'),{state,destination});
          }
        }
        await this.open(c.id);
      }
      this.note.set('更新しました');
    }catch{this.note.set('ID・対象語・設定版・時刻の重複・残予算を確認してください');}
  }
}
Component({selector:'channel-settings',template:`
<h1>チャンネル設定</h1>
<p>この画面の編集・制作対象を切り替えます。運営画面では対象を別途選択します。</p>
@if(current();as w){
<label>編集対象<select (change)="open($event.target.value)">
@for(id of ids();track id){<option [selected]="id===w.config.id">{{id}}</option>}</select></label>
<label>複製先 ID<input #dest placeholder="sky-demo"></label>
<button (click)="change('copy',dest.value)">設定だけ複製</button>
<p role="status">{{note()}}</p>
<form #f>
<h2>設定 第{{w.config.revision}}版</h2>
<label>名称<input name="name" [value]="w.config.name"></label>
<label>ジャンル<input name="genre" [value]="w.config.genre"></label>
<details>
<summary>企画の選定条件</summary>
<p>直近の増加または累計の条件を満たす候補を推薦します。現在の自作教材は science.space 用です。</p>
<label>対象語（カンマ区切り）<input name="keywords" [value]="w.config.keywords.join(', ')"></label>
<label>除外語（カンマ区切り）<input name="exclude" [value]="w.config.exclude.join(', ')"></label>
<label>累計再生数の下限<input name="minViews" type="number" required min="1" [value]="w.config.selection?.minViews??100000"></label>
<label>増加数の下限<input name="minGain" type="number" required min="1" [value]="w.config.selection?.minGain??10000"></label>
<label>観測間隔の上限（分）<input name="maxMinutes" type="number" required min="1" max="1440" [value]="w.config.selection?.maxMinutes??120"></label>
<label>同じ切り口を見送る日数<input name="repeatDays" type="number" required min="1" max="30" [value]="w.config.selection?.repeatDays??7"></label>
</details>
<label>日本時間（3枠）<input name="times" [value]="w.config.schedule.times.join(', ')"></label>
<label>月上限（円）<input name="limit" type="number" min="0" [value]="w.config.budget.monthlyLimit"></label>
<button type="button" (click)="change('save',f)">設定を保存</button>
</form>
<p>{{w.connected?'疑似接続中':'未接続'}} · 手動承認</p>
@if(w.config.id!=='space-demo'){<button (click)="change('link')">{{w.connected?'解除':'疑似接続'}}</button>}
<button (click)="change('stop')">{{w.stopped?'再開':'このチャンネルを停止'}}</button>
<button [disabled]="w.stopped" (click)="change('job')">テスト制作</button>
@for(job of w.jobs;track job.id){<p>{{job.id}} · {{job.state}}</p>}
}`,styles:[`
:host{display:block;max-width:650px;margin:20px auto;overflow-wrap:anywhere}
form{padding:14px;border:1px solid #d1e0ea;border-radius:12px}
input,select,button{display:block;box-sizing:border-box;width:100%;border:1px solid #cadae1;border-radius:8px;font:inherit;padding:10px;margin:6px 0 12px}
button{background:#12665e;color:white;cursor:pointer}button:disabled{opacity:.5}`]})(Channels);
