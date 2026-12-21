import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';

test('Angular bootstrap is bundled with the page', () => {
  const page = readFileSync('dist/index.html','utf8');
  const script = readFileSync('dist/main.js','utf8');
  assert.ok(page.includes('/main.js') && page.includes('<auto-tube>') && script.includes('auto-tube'));
});

import {localTime,count,change} from './format.js';
test('JST and measured changes distinguish missing counts and corrections',()=>{
  assert.equal(localTime('2026-01-01T16:00:00Z'),'1/2 01:00');
  assert.equal(count(0),'0回');
  assert.equal(change(null),'未観測');
  assert.equal(change({seconds:3780,delta:30000}),'63分で＋30,000回');
  assert.equal(change({seconds:60,delta:-3000,status:'correction'}),'訂正 · 1分で-3,000回');
});
