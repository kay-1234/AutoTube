import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';

test('Angular bootstrap is bundled with the page', () => {
  const page = readFileSync('dist/index.html','utf8');
  const script = readFileSync('dist/main.js','utf8');
  assert.ok(page.includes('/main.js') && page.includes('<auto-tube>') && script.includes('auto-tube'));
});
