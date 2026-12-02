// Help and Persian menu checks. Run from the MovieShelf folder:  node --test tests/i18n.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';

const read = p => fs.readFileSync(new URL('../app/web/' + p, import.meta.url), 'utf8');
const sectionIds = html => [...html.matchAll(/<section id="([^"]+)">/g)].map(m => m[1]);
const headings = html => [...html.matchAll(/<h[23]>/g)].length;

// Both apps have their own help (the Python app's in app/web/help, the Windows app's in native/MovieShelf.App/Help): the same checks for each.
const HELPS = [['Python app', 'app/web/help/'], ['Windows app', 'native/MovieShelf.App/Help/']];
const readHelp = (dir, f) => fs.readFileSync(new URL('../' + dir + f, import.meta.url), 'utf8');

for (const [app, dir] of HELPS) {
  test(`${app}: the English and Persian help have the same topics in the same order`, () => {
    const en = readHelp(dir, 'en.html'), fa = readHelp(dir, 'fa.html');
    assert.deepEqual(sectionIds(fa), sectionIds(en));
    assert.ok(sectionIds(en).length >= 12);
    assert.equal(headings(fa), headings(en), 'every heading is translated');
  });

  test(`${app}: both help files are balanced and have no leftovers`, () => {
    for (const f of ['en.html', 'fa.html']) {
      const h = readHelp(dir, f);
      for (const tag of ['section', 'table', 'ul', 'ol', 'dl', 'tr']) {
        const open = (h.match(new RegExp(`<${tag}[ >]`, 'g')) || []).length, close = (h.match(new RegExp(`</${tag}>`, 'g')) || []).length;
        assert.equal(open, close, `${dir}${f}: <${tag}> balanced`);
      }
      assert.ok(!/TODO|lorem/i.test(h), dir + f);
    }
  });

  test(`${app}: code and shortcut examples are identical in both languages`, () => {
    const codes = h => [...h.matchAll(/<code>([^<]*)<\/code>/g)].map(m => m[1]).sort();
    const en = codes(readHelp(dir, 'en.html')), fa = codes(readHelp(dir, 'fa.html'));
    const missing = en.filter(c => !fa.includes(c));
    assert.deepEqual(missing, [], 'every command or file name in the English help also appears in the Persian help');
  });
}

test("both apps' help have the same topics", () => {
  assert.deepEqual(sectionIds(readHelp(HELPS[1][1], 'en.html')), sectionIds(readHelp(HELPS[0][1], 'en.html')));
});

test('every marked menu text has a Persian translation', () => {
  const ctx = {};
  vm.createContext(ctx);
  const FA = vm.runInContext(read('i18n.js') + '\n;FA', ctx);
  const html = read('index.html');
  const need = new Set();
  for (const m of html.matchAll(/<[^<>]*?data-i18n(?:\s[^<>]*)?>\s*(?:<svg.*?<\/svg>\s*)?([^<>]+?)\s*</gs)) need.add(m[1].trim());
  for (const m of html.matchAll(/<[^<>]*?data-i18n-attr="([^"]+)"[^<>]*>/g)) {
    for (const a of m[1].split(' ')) { const v = new RegExp(`\\s${a}="([^"]*)"`).exec(m[0]); if (v) need.add(v[1].replace(/&gt;/g, '>')); }
  }
  const missing = [...need].filter(k => k && !(k in FA));
  assert.deepEqual(missing, []);
  assert.ok(need.size > 60);
});

test('every translation is used by the page or the app', () => {
  const ctx = {};
  vm.createContext(ctx);
  const FA = vm.runInContext(read('i18n.js') + '\n;FA', ctx);
  const source = (read('index.html') + read('help.html')).replace(/&gt;/g, '>').replace(/&amp;/g, '&') + read('app.js') + read('help.js');
  const unused = Object.keys(FA).filter(k => !source.includes(k) && !['English', 'Persian', 'Poster'].includes(k));
  assert.deepEqual(unused, [], 'remove translations nobody asks for');
});
