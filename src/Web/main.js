import {Insights} from "./insights.js";
import {Channels} from './channels.js';
import {Operations} from './operations.js';
import {Library} from './library.js';
import {localFetch as fetch,session} from "./session.js";
import {Board} from './board.js';
import '@angular/compiler';
import {Component, provideZonelessChangeDetection, signal} from '@angular/core';
import {bootstrapApplication} from '@angular/platform-browser';

async function request(path, options) {
  const response = await fetch(path, options);
  if (!response.ok) throw new Error('Request failed');
  if (response.headers.get('content-type')?.includes('json')) return response.json();
}

class Studio {
  async logout(){await fetch("/sessions",{method:"DELETE"}); location.reload();}
  insights=signal(false); settings=signal(false); ops=signal(false); board=signal(false); library=signal(false);
  stages = ['設定の確認','台本の検証','動画の書き出し','プレビュー'];
  stage = signal(0);
  state = signal('idle');
  id = signal(localStorage.getItem('production'));
  missing = signal([]);
  path() { return '/productions/'+this.id(); }
  ngOnInit() {
    if (this.id()) this.start('resume');
  }
  async start(mode) {
    if (this.state()==='busy') return;
    this.state.set('busy');
    this.missing.set([]);
    try {
      if (mode==='new') {
        this.stage.set(0);
        this.id.set(crypto.randomUUID());
        localStorage.setItem('production',this.id());
      }
      if (mode==='retry') {
        await request(this.path()+'/retry',{method:'POST'});
      } else {
        await request('/productions',{method:'POST',headers:{'Content-Type':'application/json'},
          body:JSON.stringify({key:this.id(),channelId:'space-demo',revision:1})});
      }
      for (;;) {
        const job = await request(this.path());
        this.stage.set(job.stage);
        if (job.state==='complete') {
          const files = await request(this.path()+'/assets');
          const missing = files.filter(f=>f.missing).map(f=>f.name);
          if (!files.length) missing.push('manifest.json');
          this.missing.set(missing);
          this.state.set(missing.length?'missing':'done');
          return;
        }
        if (job.state==='failed') {
          this.state.set('failed');
          return;
        }
        await new Promise(resolve=>setTimeout(resolve,800));
      }
    } catch {
      this.state.set('offline');
    }
  }
}

Component({selector:'studio-page', imports:[Insights,Board,Library,Operations,Channels], template:`
<header><strong>◐　AutoTube</strong><button style="width:auto;padding:8px" (click)="insights.set(!insights());settings.set(false);ops.set(false);board.set(false);library.set(false)">{{insights()?"制作へ":"実績比較"}}</button><button style="width:auto;padding:8px" (click)="insights.set(false);settings.set(!settings());library.set(false);board.set(false);ops.set(false)">{{settings()?"制作へ":"チャンネル"}}</button><button style="width:auto;padding:8px" (click)="insights.set(false);settings.set(false);library.set(false);board.set(false);ops.set(!ops())">{{ops()?"制作":"本日の運営"}}</button><button style="width:auto;padding:8px" (click)="insights.set(false);settings.set(false);ops.set(false);board.set(false);library.set(!library())">{{library()?"制作へ":"ライブラリ"}}</button><button style="width:auto;padding:9px 16px" (click)="insights.set(false);settings.set(false);ops.set(false);library.set(false);board.set(!board())">{{board()?'制作に戻る':'企画候補'}}</button><button style="width:auto;padding:8px;font-size:12px" (click)="insights.set(false);logout()">終了</button></header>
@if(insights()){<insight-page/>} @else if(settings()){<channel-settings></channel-settings>} @else if(ops()){<operation-page></operation-page>} @else if(library()){<video-library></video-library>} @else if(board()){<topic-board></topic-board>} @else {<main>
<section>
  <label>SPACE DEMO　 /　 01</label>
  <h1>月を描く30秒の<br>図形テスト</h1>
  <p>図形が三日月に変わる様子を、日本語字幕とテスト音で確認できます。</p>
  <dl>
    <div><dt>映像</dt><dd>1080 × 1920　·　30 秒</dd></div>
    <div><dt>台本</dt><dd>第 1 版　·　6 シーン</dd></div>
    <div><dt>公開設定</dt><dd>手動承認　·　dryRun</dd></div>
    <div><dt>制作費</dt><dd>¥0</dd></div>
  </dl>
  <div aria-live="polite">
    @switch (state()) {
      @case ('busy') { <progress max="4" [value]="stage()+1"></progress><button disabled>{{stages[stage()]}}中…</button> }
      @case ('failed') { <p>{{stages[stage()]}}で失敗しました。</p><button (click)="start('retry')">この工程から再試行</button> }
      @case ('offline') { <p>接続を確認してください。</p><button (click)="start('resume')">再接続</button> }
      @case ('done') { <a [href]="path()+'/files/video.srt'" download>字幕を保存 ↓　SRT</a> }
      @case ('missing') { <p>素材が欠損しています。{{missing().join('、')}}</p> }
      @default { <button (click)="start('new')">サンプル生成</button> }
    }
  </div>
  @if (state()==='done' || state()==='missing') {
    <button class="again" (click)="start('new')">別の制作として再生成</button>
  }
  @if (id()) { <small>制作 ID　{{id()}}</small> }
</section>
<aside>
  @if (state()==='done') {
    <video controls playsinline [src]="path()+'/files/video.mp4'"></video>
  } @else {
    <div class="moon"></div><span>✦</span><b>PREVIEW　 /　 9 : 16</b>
  }
</aside>
</main>}`, styles:[`
:host{display:block;color:#142346;font:16px system-ui;max-width:1020px;margin:auto;padding:0 5%}
header,dl div{display:flex;align-items:center;justify-content:space-between;border-bottom:1px solid #d7dfe9;padding:14px 0}
header{min-height:46px;flex-wrap:wrap;gap:4px}strong{font-size:21px}small{display:block;color:#516384;font-size:12px;overflow-wrap:anywhere}
main{display:flex;align-items:center;justify-content:space-evenly;gap:36px;padding:6vh 0;flex-wrap:wrap}
section{width:min(390px,100%)}label,b{font:600 12px monospace;letter-spacing:2px;color:#246158}
h1{font-size:clamp(30px,4vw,44px);line-height:1.3;margin:15px 0}
p,dt{color:#52617c;line-height:1.8}dl{margin:22px 0 32px}dd{font-weight:600;margin:0}
button,a{font:600 16px system-ui;display:block;text-decoration:none;box-sizing:border-box;width:100%;background:#12665e;color:white;padding:16px;border:0;border-radius:10px;text-align:center;cursor:pointer}
button:disabled{cursor:wait}.again{background:none;color:#12665e}progress{width:100%;accent-color:#12665e}
section small{margin-top:16px}aside{position:relative;width:min(324px,100%);aspect-ratio:9/16;border-radius:23px;overflow:hidden;background:#101b3e;box-shadow:0 16px 40px #18295525}
video{display:block;width:100%;height:100%}.moon{position:absolute;width:52%;aspect-ratio:1;border-radius:50%;top:23%;left:29%;box-shadow:-37px 23px #ffdf92}
span,b{position:absolute;color:#a4eaff}span{top:26%;right:20%;font-size:48px}b{bottom:10%;width:100%;text-align:center}
@media(max-width:720px){main{padding:28px 0}header small{font-size:10px}dl div{padding:8px 0}}
`]})(Studio);
class Admin {
  signed=signal(false);
  error=signal(false);
  async ngOnInit(){this.signed.set(await session());}
  async login(input){
    const ok=await session(input.value);
    input.value='';
    this.error.set(!ok);
    this.signed.set(ok);
  }
}
Component({selector:'auto-tube',imports:[Studio],template:`
@if(signed()){<studio-page></studio-page>} @else {
<form (submit)="$event.preventDefault();login(key)">
  <strong>◐　AutoTube</strong><h1>管理者ログイン</h1>
  <label>管理者キー<input type="password" #key required autocomplete="off"></label>
  <button>ログイン</button>
  @if(error()){<p role="alert">キーを確認してください。</p>}
</form>}`,styles:[`
form{max-width:360px;margin:12vh auto;padding:24px;font:16px system-ui;color:#142346}
input,button{width:100%;box-sizing:border-box;padding:14px;margin:10px 0;border-radius:8px;border:1px solid #a6baca;font:inherit}
button{color:white;background:#12665e;cursor:pointer}`]})(Admin);
bootstrapApplication(Admin,{providers:[provideZonelessChangeDetection()]});
