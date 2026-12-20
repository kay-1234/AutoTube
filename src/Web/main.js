import '@angular/compiler';
import {Component, provideZonelessChangeDetection} from '@angular/core';
import {bootstrapApplication} from '@angular/platform-browser';

class Studio {}
Component({selector:'auto-tube', template:'<h1>AutoTube</h1>サンプル専用 · 手動承認'})(Studio);
bootstrapApplication(Studio, {providers:[provideZonelessChangeDetection()]});
