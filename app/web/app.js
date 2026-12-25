'use strict';
const $ = (s, el = document) => el.querySelector(s);
const $$ = (s, el = document) => [...el.querySelectorAll(s)];
const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const fold = s => String(s ?? '').normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase()
  .replace(/[’'`´]/g, '').replace(/ي/g, 'ی').replace(/ك/g, 'ک')
  .replace(/\u200c/g, '').replace(/[۰-۹]/g, d => '۰۱۲۳۴۵۶۷۸۹'.indexOf(d));
const api = (u, body) => fetch(u, body === undefined ? {} : { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) }).then(r => r.json());
const fmtVotes = v => !v ? '' : v >= 1e6 ? (v / 1e6).toFixed(1) + 'M' : v >= 1e3 ? Math.round(v / 1e3) + 'k' : String(v);
const fmtRun = m => !m ? '' : m >= 60 ? `${Math.floor(m / 60)}h ${m % 60}m` : `${m}m`;
const ttUrl = k => `https://www.imdb.com/title/${k}/`;
// the magnifier next to a title in the problem list: the title and year searched on Google
const googleLink = (title, year) => { const q = [title, year, 'movie'].filter(Boolean).join(' '); return `<a class="iconlink" href="https://www.google.com/search?q=${encodeURIComponent(q)}" target="_blank" rel="noopener" title="Search Google" aria-label="Search Google for ${esc(q)}">${I('search', 'sm')}</a>`; };
const showInFolder = paths => (paths || []).map(p => `<span class="fpath"><span title="${esc(p)}">${esc(p)}</span><button type="button" class="link" data-reveal="${esc(p)}">Show in folder</button></span>`).join('');

// outline icon set (one family, 24px grid); decorative unless the caller adds a label
const ICONS = {
  heart: '<path d="M20.84 4.61a5.5 5.5 0 0 0-7.78 0L12 5.67l-1.06-1.06a5.5 5.5 0 0 0-7.78 7.78L12 21.23l8.84-8.84a5.5 5.5 0 0 0 0-7.78z"/>',
  check: '<path d="M20 6 9 17l-5-5"/>',
  alert: '<path d="M10.29 3.86 1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0zM12 9v4M12 17h.01"/>',
  x: '<path d="M18 6 6 18M6 6l12 12"/>',
  user: '<path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"/><circle cx="12" cy="7" r="4"/>',
  star: '<path d="m12 2 3.09 6.26L22 9.27l-5 4.87 1.18 6.88L12 17.77l-6.18 3.25L7 14.14 2 9.27l6.91-1.01z"/>',
  info: '<circle cx="12" cy="12" r="10"/><path d="M12 16v-4M12 8h.01"/>',
  ext: '<path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6M15 3h6v6M10 14 21 3"/>',
  file: '<path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><path d="M14 2v6h6M8 13h8M8 17h5"/>',
  folder: '<path d="M22 19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2z"/>',
  chev: '<path d="m6 9 6 6 6-6"/>',
  search: '<circle cx="11" cy="11" r="7"/><path d="m20 20-4-4"/>',
  clock: '<circle cx="12" cy="12" r="10"/><path d="M12 6v6l4 2"/>',
  sun: '<circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M6.34 17.66l-1.41 1.41M19.07 4.93l-1.41 1.41"/>',
  moon: '<path d="M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9z"/>',
  copy: '<rect x="9" y="9" width="13" height="13" rx="2"/><path d="M5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1"/>',
  plus: '<path d="M12 5v14M5 12h14"/>',
  edit: '<path d="M12 20h9M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4z"/>',
  download: '<path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4M7 10l5 5 5-5M12 15V3"/>',
  monitor: '<rect x="2" y="3" width="20" height="14" rx="2"/><path d="M8 21h8M12 17v4"/>',
};
const I = (n, cls = '') => `<svg class="i ${cls}" viewBox="0 0 24 24" aria-hidden="true">${ICONS[n]}</svg>`;

// ---------------- feedback: toasts and confirmation ----------------
// short confirmations that leave by themselves; errors stay longer and are announced as alerts
function toast(msg, kind = 'ok') {
  const box = $('#toasts');
  const el = document.createElement('div');
  el.className = `toast ${kind}`;
  el.innerHTML = `${I(kind === 'err' ? 'alert' : kind === 'info' ? 'info' : 'check')}<span>${esc(msg)}</span>`;
  if (kind === 'err') $('#alerts').textContent = msg;
  box.append(el);
  while (box.children.length > 3) box.firstChild.remove();
  setTimeout(() => { el.classList.add('out'); setTimeout(() => el.remove(), 200); }, kind === 'err' ? 7000 : 4000);
}

let cfmResolve = null, cfmFocus = null;
function confirmBox({ title, text, ok = 'Continue', danger = false }) {
  cfmFocus = document.activeElement;
  $('#cfm-t').textContent = title;
  $('#cfm-d').textContent = text;
  const yes = $('#cfm-yes');
  yes.textContent = ok;
  yes.className = 'btn' + (danger ? ' danger' : '');
  $('#cfm').classList.remove('hidden');
  (danger ? $('#cfm-no') : yes).focus();  // risky actions default to Cancel
  return new Promise(r => { cfmResolve = r; });
}
function closeConfirm(answer) {
  if (!cfmResolve) return;
  $('#cfm').classList.add('hidden');
  cfmResolve(answer); cfmResolve = null;
  cfmFocus?.focus();
}
$('#cfm-yes').addEventListener('click', () => closeConfirm(true));
$('#cfm-no').addEventListener('click', () => closeConfirm(false));
$('#cfm').addEventListener('click', e => { if (e.target === $('#cfm')) closeConfirm(false); });

const RT_FRESH = '<svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="14" r="8.5" fill="#fa320a"/><path d="M12 4.6l1.5 2.3 2.6-1-1.2 2.5 2.4 1.3-2.7.3-.4 2.7L12 10.8l-2.2 1.9-.4-2.7-2.7-.3 2.4-1.3-1.2-2.5 2.6 1z" fill="#2eb82e"/></svg>';
const RT_ROTTEN = '<svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 2.8c1.6 0 2.1 2.2 3.8 2.6 1.8.4 4.1-.2 4.8 1.6.7 1.7-1.3 2.8-1.2 4.5.1 1.8 2.2 2.8 1.2 4.5-1 1.7-3.1.7-4.5 1.7-1.4 1.1-1.5 3.6-3.4 3.6-2 0-1.9-2.6-3.3-3.6-1.4-1-3.4 0-4.4-1.7-1-1.6 1.1-2.7 1.2-4.5.1-1.8-1.9-2.8-1.2-4.5.7-1.8 3-1.2 4.8-1.6C10 5 10.4 2.8 12 2.8z" fill="#6bb52b"/><circle cx="21" cy="19.5" r="1.4" fill="#6bb52b"/><circle cx="3.4" cy="18.6" r="1.1" fill="#6bb52b"/></svg>';
const MC_ICON = '<svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="11" fill="#111"/><path d="M6.6 16.6V8l5.4 5.1L17.4 8v8.6" fill="none" stroke="#ffcc34" stroke-width="2.3" stroke-linecap="round" stroke-linejoin="round"/></svg>';
const rtIcon = v => v >= 60 ? RT_FRESH : RT_ROTTEN;
const rtHtml = v => v == null ? '' : `<span class="sc rt${v >= 60 ? ' fresh' : ''}" title="Rotten Tomatoes: ${v}% ${v >= 60 ? 'fresh' : 'rotten'}">${rtIcon(v)}<b>${v}%</b></span>`;
const mcHtml = v => v == null ? '' : `<span class="sc mc" title="Metacritic Metascore: ${v}">${MC_ICON}<span class="box ${v >= 61 ? 'mcg' : v >= 40 ? 'mcy' : 'mcr'}">${v}</span></span>`;
const pad7 = t => 'tt' + String(t).padStart(7, '0');

const RES_ORDER =['2160p', '1080p', '720p', '576p', '480p', 'SD'];
const TYPE_LABEL = { movie: 'Movie', tvMovie: 'TV movie', video: 'Video', short: 'Short', tvShort: 'TV short', tvSpecial: 'TV special', tvMiniSeries: 'Mini-series', tvSeries: 'TV series' };
const CONF_LABEL = { exact: ['Exact match', 'good'], good: ['Good match', 'good'], manual: ['Set by you', 'good'], online: ['Online match – check', 'warn'], noyear: ['No year in name – check', 'warn'], review: ['Ambiguous – check', 'warn'], fuzzy: ['Fuzzy match – check', 'warn'], none: ['Not found on IMDb', 'bad'] };
const NEEDS_REVIEW = new Set(['online', 'noyear', 'review', 'fuzzy', 'none']);

let ALL = [], VIEW = [], ROWS = [], version = -1, rendered = 0, viewMode = localStorage.getItem('view') || 'grid';
let GROUP = localStorage.getItem('group') || 'none', REV = localStorage.getItem('rev') === '1';
// the section: everything, films only, or TV series (and mini-series) only. The filters below work inside the section.
const isSeries = m => m.type === 'tvSeries' || m.type === 'tvMiniSeries';
let KIND = ['all', 'movies', 'series'].includes(localStorage.getItem('kind')) ? localStorage.getItem('kind') : 'all', POOL = [];
const inKind = m => KIND === 'all' || (KIND === 'series') === isSeries(m);
const yearSpan = m => !m.year ? '' : isSeries(m) && m.endyear && m.endyear !== m.year ? `${m.year}–${m.endyear}` : String(m.year);
const COLLAPSED = new Set();  // 'group:label' of collapsed group headers
const SET_KEYS = ['status', 'genre', 'decade', 'runtime', 'res', 'src', 'tech', 'type'];
const F = { q: '', status: new Set(), genre: new Set(), decade: new Set(), yMin: null, yMax: null, rMin: 0, rMax: 0, vMin: 0, vMax: 0, rtMin: 0, rtMax: 0, mcMin: 0, mcMax: 0, runtime: new Set(), res: new Set(), src: new Set(), tech: new Set(), type: new Set(), country: '', lang: '', person: null };
// the four score filters, each one track with two thumbs: [key, lowest, highest, top of the track, how a value is shown]; all the way right = no upper limit
const RANGES = [['r', 'rMin', 'rMax', 10, v => v], ['v', 'vMin', 'vMax', 6, v => fmtVotes(Math.pow(10, v))], ['rt', 'rtMin', 'rtMax', 100, v => v + '%'], ['mc', 'mcMin', 'mcMax', 100, v => v]];

// ---------------- data ----------------
async function load(keepScroll) {
  const scroll = $('#scroll').scrollTop, n = rendered;
  const d = await fetch('/api/movies').then(r => r.json());
  version = d.version;
  ALL = d.movies;
  ALL.forEach((m, i) => {
    m.idx = i;
    const people = [...(m.dir || []), ...(m.wri || []), ...(m.cast || [])].map(p => p[1]).join(' ');
    const chars = (m.cast || []).map(p => p[2] || '').join(' ');
    m.dt = shownTitle(m);  // the title shown: in the language of Settings -> Appearance -> Movie titles in, else the usual one
    m.hay = fold([m.title, m.en, m.orig, m.fa_t, (m.akas || []).join(' '), ...Object.values(m.trt || {}), m.ptitle, m.palt, m.year, m.tt,
      people, chars, (m.tcast || []).map(c => c.name).join(' '), m.files.map(f => f.raw).join(' '),
      (m.genres || []).join(' '), (m.countries || []).join(' '), m.coll].join(' | '));
    m.tkey = fold(m.en || m.title);
    m.fdir = joinNames(m.dir); m.fwri = joinNames(m.wri);
    m.fcast = fold([...(m.cast || []).map(p => p[1]), ...(m.tcast || []).map(c => c.name)].join(' | '));
    m.ftitle = fold([m.title, m.en, m.orig, m.fa_t, ...(m.akas || []), ...Object.values(m.trt || {})].join(' | '));
    m.ffile = fold(m.files.map(f => f.raw).join(' | '));
    m.faudio = fold(m.files.flatMap(f => f.alang || []).join(' | ')); m.fsubs = fold(m.files.flatMap(f => f.slang || []).join(' | '));
    m.decade = m.year ? Math.floor(m.year / 10) * 10 : null;
    m.pids = new Set([...(m.dir || []), ...(m.wri || []), ...(m.cast || []), ...(m.crew || [])].map(p => p[0]));
  });
  buildFacets();
  apply(keepScroll ? Math.max(n, 120) : 0);
  if (keepScroll) $('#scroll').scrollTop = scroll;
}

// ---------------- facets ----------------
function count(fn) { const c = new Map(); POOL.forEach(m => [].concat(fn(m) ?? []).forEach(v => v != null && v !== '' && c.set(v, (c.get(v) || 0) + 1))); return c; }

const chipBtn = (key, v, label, n) => `<button type="button" class="chip${F[key].has(String(v)) ? ' on' : ''}" aria-pressed="${F[key].has(String(v))}" data-k="${key}" data-v="${esc(v)}">${label}${n != null ? `<small>${n}</small>` : ''}</button>`;
function chipGroup(el, key, items, labelFn = v => v) {
  el.innerHTML = items.map(([v, n]) => chipBtn(key, v, esc(labelFn(v)), n)).join('');
}

function buildFacets() {
  POOL = ALL.filter(inKind);
  const nSeries = ALL.filter(isSeries).length;
  $$('#kind button').forEach(b => {
    const on = b.dataset.kind === KIND;
    b.classList.toggle('on', on); b.setAttribute('aria-pressed', on);
    $('small', b).textContent = (b.dataset.kind === 'all' ? ALL.length : b.dataset.kind === 'series' ? nSeries : ALL.length - nSeries).toLocaleString();
  });
  const st =[['fav', I('heart', 'sm') + tr('Favorites')], ['watched', I('check', 'sm') + tr('Watched')], ['unwatched', tr('Unwatched')], ['review', I('alert', 'sm') + tr('Needs review')], ['dupes', tr('Multiple files')], ['noposter', tr('No poster')], ['top', tr('Top rated 8+')]];
  const sc = { fav: POOL.filter(m => m.fav).length, watched: POOL.filter(m => m.watched).length, unwatched: POOL.filter(m => !m.watched).length, review: POOL.filter(m => NEEDS_REVIEW.has(m.conf)).length, dupes: POOL.filter(m => m.files.length > 1).length, noposter: POOL.filter(m => !m.poster).length, top: POOL.filter(m => m.rating >= 8).length };
  $('#f-status').innerHTML = st.map(([v, l]) => chipBtn('status', v, l, sc[v])).join('');
  chipGroup($('#f-genre'), 'genre', [...count(m => m.genres)].sort((a, b) => b[1] - a[1]));
  chipGroup($('#f-decade'), 'decade', [...count(m => m.decade)].sort((a, b) => a[0] - b[0]), v => v + 's');
  chipGroup($('#f-runtime'), 'runtime', [['short', null], ['90', null], ['120', null], ['150', null], ['long', null]],
    v => ({ short: '< 60m', 90: '60–90m', 120: '90–120m', 150: '2–2.5h', long: '> 2.5h' }[v]));
  chipGroup($('#f-res'), 'res', RES_ORDER.map(r => [r, POOL.filter(m => m.files.some(f => f.res === r)).length]).filter(x => x[1]));
  chipGroup($('#f-src'), 'src', [...count(m => [...new Set(m.files.map(f => f.src))])].sort((a, b) => b[1] - a[1]));
  const tech = [['fa', 'Farsi dubbed', f => f.fa], ['dual', 'Dual audio', f => f.dual], ['sub', 'Softsub', f => f.sub], ['x265', 'x265/HEVC', f => f.codec === 'x265'], ['b10', '10-bit', f => f.b10], ['hdr', 'HDR', f => f.hdr], ['51', '5.1+ audio', f => f.audio === '5.1' || f.audio === '7.1'], ['ed', 'Special edition', f => f.ed]];
  TECH = Object.fromEntries(tech.map(t => [t[0], t[2]]));
  $('#f-tech').innerHTML = tech.map(([v, l, fn]) => chipBtn('tech', v, tr(l), POOL.filter(m => m.files.some(fn)).length)).join('');
  chipGroup($('#f-type'), 'type', [...count(m => m.type || 'unknown')].sort((a, b) => b[1] - a[1]), v => tr(TYPE_LABEL[v] || 'Unmatched'));
  const cs = [...count(m => m.countries)].sort((a, b) => b[1] - a[1]);
  const ls = [...count(m => m.langs)].sort((a, b) => b[1] - a[1]);
  $('#sec-country').classList.toggle('hidden', !cs.length);
  $('#f-country').innerHTML = `<option value="">${tr('Any')}</option>` + cs.map(([v, n]) => `<option value="${esc(v)}"${F.country === v ? ' selected' : ''}>${esc(v)} (${n})</option>`).join('');
  $('#f-lang').innerHTML = `<option value="">${tr('Any')}</option>` + ls.map(([v, n]) => `<option value="${esc(v)}"${F.lang === v ? ' selected' : ''}>${esc(v)} (${n})</option>`).join('');
}
let TECH = {};

// ---------------- filtering ----------------
function runtimeOk(m) {
  const r = m.runtime; if (!r) return false;
  return [...F.runtime].some(v => v === 'short' ? r < 60 : v === '90' ? r >= 60 && r < 90 : v === '120' ? r >= 90 && r < 120 : v === '150' ? r >= 120 && r <= 150 : r > 150);
}

function saveFilters() {
  const o = {};
  for (const [k, v] of Object.entries(F)) if (k !== 'q') o[k] = v instanceof Set ? [...v] : v;
  try { localStorage.setItem('filters', JSON.stringify(o)); } catch { }
}
function restoreFilters() {
  let o; try { o = JSON.parse(localStorage.getItem('filters') || 'null'); } catch { }
  if (o) applyFilterObject(o);
}
function applyFilterObject(o) {
  for (const k of SET_KEYS) if (Array.isArray(o[k])) F[k] = new Set(o[k].map(String));
  for (const k of ['yMin', 'yMax', 'rMin', 'rMax', 'vMin', 'vMax', 'rtMin', 'rtMax', 'mcMin', 'mcMax', 'country', 'lang', 'person']) if (k in o) F[k] = o[k];
  $('#yMin').value = F.yMin || ''; $('#yMax').value = F.yMax || '';
  rangesSync();
}

function apply(keep = 0) {
  saveFilters();
  const Q = parseQuery(F.q);
  QOPS = Q.ops;
  const qn = Q.plain;
  VIEW = POOL.filter(m => {
    if (!Q.test(m)) return false;
    if (F.person && !m.pids.has(F.person.id)) return false;
    for (const s of F.status) {
      if (s === 'fav' && !m.fav) return false;
      if (s === 'watched' && !m.watched) return false;
      if (s === 'unwatched' && m.watched) return false;
      if (s === 'review' && !NEEDS_REVIEW.has(m.conf)) return false;
      if (s === 'dupes' && m.files.length < 2) return false;
      if (s === 'noposter' && m.poster) return false;
      if (s === 'top' && !(m.rating >= 8)) return false;
    }
    if (F.genre.size && ![...F.genre].every(g => m.genres.includes(g))) return false;
    if (F.decade.size && !F.decade.has(String(m.decade))) return false;
    if (F.yMin && !(m.year >= F.yMin)) return false;
    if (F.yMax && !(m.year <= F.yMax)) return false;
    if (F.rMin && !(m.rating >= F.rMin)) return false;
    if (F.rMax && !(m.rating <= F.rMax)) return false;
    if (F.vMin && !(m.votes >= Math.pow(10, F.vMin))) return false;
    if (F.vMax && !(m.votes <= Math.pow(10, F.vMax))) return false;
    if (F.rtMin && !(m.rt >= F.rtMin)) return false;
    if (F.rtMax && !(m.rt <= F.rtMax)) return false;
    if (F.mcMin && !(m.mc >= F.mcMin)) return false;
    if (F.mcMax && !(m.mc <= F.mcMax)) return false;
    if (F.runtime.size && !runtimeOk(m)) return false;
    if (F.res.size && !m.files.some(f => F.res.has(f.res))) return false;
    if (F.src.size && !m.files.some(f => F.src.has(String(f.src)))) return false;
    if (F.tech.size && ![...F.tech].every(t => m.files.some(TECH[t]))) return false;
    if (F.type.size && !F.type.has(m.type || 'unknown')) return false;
    if (F.country && !(m.countries || []).includes(F.country)) return false;
    if (F.lang && !(m.langs || []).includes(F.lang)) return false;
    return true;
  });
  const sort = $('#sort').value;
  const by = {
    title: (a, b) => a.tkey.localeCompare(b.tkey),
    year: (a, b) => (a.year || 9999) - (b.year || 9999) || a.tkey.localeCompare(b.tkey),
    'year-desc': (a, b) => (b.year || 0) - (a.year || 0) || a.tkey.localeCompare(b.tkey),
    rating: (a, b) => (b.rating || 0) - (a.rating || 0) || (b.votes || 0) - (a.votes || 0),
    votes: (a, b) => (b.votes || 0) - (a.votes || 0),
    rt: (a, b) => (b.rt ?? -1) - (a.rt ?? -1) || (b.votes || 0) - (a.votes || 0),
    mc: (a, b) => (b.mc ?? -1) - (a.mc ?? -1) || (b.votes || 0) - (a.votes || 0),
    runtime: (a, b) => (b.runtime || 0) - (a.runtime || 0),
    added: (a, b) => b.files[0].id - a.files[0].id,
    myrating: (a, b) => (b.myrating || 0) - (a.myrating || 0) || (b.rating || 0) - (a.rating || 0),
  }[sort];
  VIEW.sort(by);
  if (REV) VIEW.reverse();
  $$('#table th[data-sort]').forEach(th => {
    th.dataset.sort === sort ? th.setAttribute('aria-sort', (sort === 'title') !== REV ? 'ascending' : 'descending') : th.removeAttribute('aria-sort');
  });
  $('#sortDir').setAttribute('aria-pressed', REV);
  if (qn) { // titles that match the query float to the top
    const tm = m => [m.title, m.en, m.orig, m.fa_t, ...(m.akas || [])].some(t => fold(t).startsWith(qn)) ? 0 : [m.title, m.en, m.orig, m.fa_t].some(t => fold(t).includes(qn)) ? 1 : 2;
    VIEW = VIEW.map(m => [tm(m), m]).sort((a, b) => a[0] - b[0]).map(x => x[1]);
  }
  buildRows();
  render(keep);
  renderActive();
}

// ---------------- rendering ----------------
function posterHtml(m) {
  return m.poster ? `<img loading="lazy" decoding="async" src="/poster/${m.tt}.jpg" alt="">`
    : `<div class="ph">${esc(m.dt || m.en || m.title)}<small>${m.year || ''}</small></div>`;
}

function cardHtml(m) {
  const sub = m.orig && fold(m.orig) !== fold(m.en || m.title) ? m.orig : persianTitle(m);
  const anyFa = m.files.some(f => f.fa);
  const label = [m.en || m.title, m.year, m.rating && `rated ${m.rating.toFixed(1)}`, m.rt != null && `Rotten Tomatoes ${m.rt}%`, m.mc != null && `Metacritic ${m.mc}`, m.res, anyFa && 'Farsi dubbed',
    m.files.length > 1 && `${m.files.length} files`, m.fav && 'favorite', m.watched && 'watched', NEEDS_REVIEW.has(m.conf) && 'needs review'].filter(Boolean).join(', ');
  return `<article class="card${SEL.has(m.k) ? ' selected' : ''}" data-i="${m.idx}" data-k="${esc(m.k)}" tabindex="0" role="button" aria-label="${esc(label)}">
    <div class="pw" aria-hidden="true">${posterHtml(m)}
      ${m.rating ? `<span class="badge b-rate">${I('star', 'sm fill')}${m.rating.toFixed(1)}</span>` : ''}
      ${m.res ? `<span class="badge b-res${m.res === '2160p' ? ' r4k' : ''}">${m.res === '2160p' ? '4K' : m.res}</span>` : ''}
      ${NEEDS_REVIEW.has(m.conf) ? `<span class="badge b-flag" title="${CONF_LABEL[m.conf][0]}">${I('alert', 'sm')}</span>` : ''}
      ${anyFa ? '<span class="badge b-fa">FA</span>' : ''}
      ${m.rt != null || m.mc != null ? `<span class="badge b-sc">${m.rt != null ? `<span class="rt${m.rt >= 60 ? ' fresh' : ''}" title="Rotten Tomatoes">${rtIcon(m.rt)}${m.rt}%</span>` : ''}${m.mc != null ? `<span title="Metacritic">${MC_ICON}${m.mc}</span>` : ''}</span>` : ''}
      ${m.files.length > 1 ? `<span class="badge b-n">${m.files.length} files</span>` : ''}
      <div class="uflags">${m.fav ? `<span class="fav">${I('heart', 'sm fill')}</span>` : ''}${m.watched ? `<span class="seen">${I('check', 'sm')}</span>` : ''}</div>
    </div>
    <div class="t" title="${esc(m.dt || m.en || m.title)}" dir="auto">${esc(m.dt || m.en || m.title)}</div>
    ${sub ? `<div class="o" dir="auto" title="${esc(sub)}">${esc(sub)}</div>` : ''}
    <div class="m">${[yearSpan(m), isSeries(m) && m.runtime ? fmtRun(m.runtime) + ' / ep' : fmtRun(m.runtime), (m.genres || []).slice(0, 2).join(', ')].filter(Boolean).join(' · ')}</div>
  </article>`;
}

function rowHtml(m) {
  const q = qualityHtml(m.files[0]);
  return `<tr data-i="${m.idx}" data-k="${esc(m.k)}" tabindex="0"${SEL.has(m.k) ? ' class="selected"' : ''}>
    <td>${m.poster ? `<img loading="lazy" src="/poster/${m.tt}.jpg" alt="">` : '<div class="thumb"></div>'}</td>
    <td dir="auto"><b>${esc(m.dt || m.en || m.title)}</b>${NEEDS_REVIEW.has(m.conf) ? ` <span class="q warn" title="Needs review">${I('alert', 'sm')}<span class="sr-only">needs review</span></span>` : ''}${m.fav ? ` <span style="color:#ff6b81">${I('heart', 'sm fill')}</span><span class="sr-only">favorite</span>` : ''}${m.watched ? ` <span style="color:var(--good)">${I('check', 'sm')}</span><span class="sr-only">watched</span>` : ''}</td>
    <td class="dim" dir="auto">${esc(m.orig && m.orig !== (m.en || m.title) ? m.orig : '')}</td>
    <td>${yearSpan(m)}</td><td>${m.rating ? m.rating.toFixed(1) : ''}</td><td class="dim">${fmtVotes(m.votes)}</td>
    <td>${m.rt != null ? m.rt + '%' : ''}</td><td>${m.mc ?? ''}</td>
    <td class="dim">${m.runtime || ''}</td><td class="dim">${esc((m.genres || []).join(', '))}</td>
    <td>${esc((m.dir || []).map(d => d[1]).join(', '))}</td><td>${q}${m.files.length > 1 ? `<span class="q">+${m.files.length - 1}</span>` : ''}</td></tr>`;
}

function qualityHtml(f, full) {
  const q = [];
  if (f.res) q.push(`<span class="q hi">${f.res}</span>`);
  if (f.src) q.push(`<span class="q">${esc(f.src)}</span>`);
  if (f.codec) q.push(`<span class="q">${f.codec}</span>`);
  if (f.b10) q.push('<span class="q">10-bit</span>');
  if (f.hdr) q.push('<span class="q hi">HDR</span>');
  if (f.audio) q.push(`<span class="q">${f.audio}</span>`);
  if (f.fa) q.push('<span class="q fa">Farsi dubbed</span>');
  if (f.dual) q.push('<span class="q fa">Dual audio</span>');
  if (f.sub) q.push('<span class="q">Softsub</span>');
  if (f.ed) q.push(`<span class="q hi">${esc(f.ed)}</span>`);
  if (f.grp) q.push(`<span class="q">${esc(f.grp)}</span>`);
  if (full) {  // facts read from the real file with ffprobe
    if (f.dur) q.push(`<span class="q">${fmtRun(Math.round(f.dur / 60))}</span>`);
    if (f.w) q.push(`<span class="q">${f.w}×${f.h}</span>`);
    if (f.alang?.length) q.push(`<span class="q fa" title="Audio languages">Audio: ${esc(f.alang.join(', '))}</span>`);
    if (f.slang?.length) q.push(`<span class="q" title="Subtitles">Subs: ${esc(f.slang.join(', '))}</span>`);
  }
  return q.join('');
}

const PAGE = 150;
function render(keep = 0) {
  rendered = 0;
  $('#grid').innerHTML = '';
  $('#table tbody').innerHTML = '';
  $('#grid').classList.toggle('hidden', viewMode !== 'grid');
  $('#table').classList.toggle('hidden', viewMode !== 'list');
  $('#grid').setAttribute('aria-busy', 'false');
  $('#empty').classList.toggle('hidden', VIEW.length > 0);
  $('#empty').innerHTML = !ALL.length
    ? (LAST_JOB && !LAST_JOB.running && /No \.txt|no movie folder/.test(LAST_JOB.error || '')
      ? `<b>No movies yet</b>Give MovieShelf your movie folder and it finds the movies by itself, or load a list of movie names (a .txt or .csv file, one name per line).<br><button class="btn" id="emptySettings">Choose the movie folder</button> <button class="btn" id="emptyLoad">Load list</button> <button class="btn outline" data-emptyhelp>How to prepare a list</button>`
      : IMDB_WAIT && !LAST_JOB?.running
      ? `<b>${tr('The IMDb data is not downloaded yet')}</b>${tr('Press Update when you are ready: MovieShelf downloads the IMDb data (about 2 GB, 10 to 20 minutes, once) and then builds the library.')}<br><button class="btn" id="emptyUpdate">${tr('Update')}</button>`
      : `<b>Building your library…</b>The first run downloads IMDb data (about 1.9 GB) and matches your list. This takes around 10 minutes; progress shows at the top.`)
    : !POOL.length && KIND === 'series'
      ? `<b>No series in your library yet.</b>A series shows up here when a name in your list matches an IMDb TV series or mini-series, for example <code>Breaking.Bad.2008</code>.`
      : `<b>No ${KIND === 'series' ? 'series' : 'movies'} match these filters.</b><button class="btn ghost" id="emptyReset">Reset filters</button>`;
  const noun = KIND === 'series' ? 'series' : VIEW.length === 1 ? 'movie' : 'movies';
  $('#count').innerHTML = `${VIEW.length.toLocaleString()} ${tr(noun)}` + (VIEW.length !== POOL.length ? ` <small>${tr('of')} ${POOL.length.toLocaleString()}</small>` : '');
  more(Math.max(keep, PAGE));
  if (!keep) $('#scroll').scrollTop = 0;
}
function more(n = PAGE) {
  const slice = ROWS.slice(rendered, rendered + n);
  if (!slice.length) return;
  rendered += slice.length;
  const one = viewMode === 'grid' ? r => r.h !== undefined ? grpHtml(r) : cardHtml(r) : r => r.h !== undefined ? grpRowHtml(r) : rowHtml(r);
  (viewMode === 'grid' ? $('#grid') : $('#table tbody')).insertAdjacentHTML('beforeend', slice.map(one).join(''));
  if (SELMODE) paintSel();
}
new IntersectionObserver(e => e[0].isIntersecting && more(), { root: $('#scroll'), rootMargin: '1200px' }).observe($('#more'));

function renderActive() {
  const tags = [];
  QOPS.forEach(o => tags.push(['q:' + o.raw, o.raw, I('search', 'sm')]));
  if (F.person) tags.push(['person', F.person.name, I('user', 'sm')]);
  const chipText = (k, v) => { const c = $(`.chip[data-k="${k}"][data-v="${CSS.escape(v)}"]`); return c ? [...c.childNodes].filter(n => n.nodeType === 3).map(n => n.textContent).join('').trim() : v; };
  for (const k of ['status', 'genre', 'decade', 'runtime', 'res', 'src', 'tech', 'type']) F[k].forEach(v => tags.push([k + ':' + v, chipText(k, v) || v]));
  if (F.yMin || F.yMax) tags.push(['year', `${F.yMin || '…'}–${F.yMax || '…'}`]);
  if (F.rMin) tags.push(['rMin', `IMDb ≥ ${F.rMin}`]);
  if (F.rMax) tags.push(['rMax', `IMDb ≤ ${F.rMax}`]);
  if (F.vMin) tags.push(['vMin', `votes ≥ ${fmtVotes(Math.pow(10, F.vMin))}`]);
  if (F.vMax) tags.push(['vMax', `votes ≤ ${fmtVotes(Math.pow(10, F.vMax))}`]);
  if (F.rtMin) tags.push(['rtMin', `Rotten Tomatoes ≥ ${F.rtMin}%`]);
  if (F.rtMax) tags.push(['rtMax', `Rotten Tomatoes ≤ ${F.rtMax}%`]);
  if (F.mcMin) tags.push(['mcMin', `Metacritic ≥ ${F.mcMin}`]);
  if (F.mcMax) tags.push(['mcMax', `Metacritic ≤ ${F.mcMax}`]);
  if (F.country) tags.push(['country', F.country]);
  if (F.lang) tags.push(['lang', F.lang]);
  ACTIVE_LABELS = tags.map(t => t[1]);
  const cnt = {};
  const bump = (sec, n = 1) => n && (cnt[sec] = (cnt[sec] || 0) + n);
  for (const [k, sec] of Object.entries({ status: 'library', genre: 'genre', decade: 'year', runtime: 'runtime', res: 'quality', src: 'quality', tech: 'quality', type: 'type' })) bump(sec, F[k].size);
  bump('year', +!!(F.yMin || F.yMax)); bump('scores', +!!F.rMin + +!!F.rMax + +!!F.vMin + +!!F.vMax + +!!F.rtMin + +!!F.rtMax + +!!F.mcMin + +!!F.mcMax); bump('region', +!!F.country + +!!F.lang);
  $$('.n[data-n]').forEach(el => { el.textContent = cnt[el.dataset.n] || ''; });
  $('#active').innerHTML = tags.map(([k, l, ic]) => `<span class="tag">${ic || ''}${esc(l)}<button type="button" data-rm="${esc(k)}" aria-label="Remove filter ${esc(l)}">${I('x', 'sm')}</button></span>`).join('');
}

// ---------------- detail ----------------
function personChip(p, extra) { return `<button type="button" class="person" data-pid="${p[0]}" data-pname="${esc(p[1])}" title="Open the profile of ${esc(p[1])}">${esc(p[1])}${extra ? ` <small>· ${esc(extra)}</small>` : ''}</button>`; }

// ---------------- dialog ----------------
let lastFocus = null;
// ---------------- updates (GitHub releases; status.update) ----------------
const updText = u => !u ? '' : u.latest
  ? (u.newer ? tr('MovieShelf {0} is available; you have {1}.') : tr('You have the newest version, {1}.')).replace('{0}', u.latest).replace('{1}', u.current)
  : tr('You have MovieShelf {1}.').replace('{1}', u.current);
let UPD_TOASTED = false;
function showUpdate(u, force) {
  const el = $('#upd');
  if (!u) return;
  if (u.applied && u.applied === u.current && !UPD_TOASTED) {   // this start runs the version an update put in place
    UPD_TOASTED = true;
    toast(tr('MovieShelf was updated to {0}.').replace('{0}', u.current), 'info');
    api('/api/settings', { update_applied: '' });
  }
  let later = '';
  try { later = localStorage.getItem('updLater') || ''; } catch (e) { }
  let html = '';
  if (u.applied && u.applied !== u.current) {
    html = `<span class="msg">${esc(tr('MovieShelf {0} is installed. Restart MovieShelf to use it.').replace('{0}', u.applied))}</span>
      <button type="button" class="btn small" data-upd="restart">${tr('Restart now')}</button>`;
  } else if (u.newer && (force || later !== u.latest)) {
    html = `<span class="msg">${esc(tr('MovieShelf {0} is available; you have {1}.').replace('{0}', u.latest).replace('{1}', u.current))}</span>
      ${u.git ? `<span class="dim">${tr('This copy is a git clone: use git pull to update it.')}</span>` : u.can_apply ? `<button type="button" class="btn small" data-upd="apply">${tr('Update now')}</button>` : ''}
      <a class="btn outline small" href="${esc(u.url)}" target="_blank" rel="noopener">${tr('What’s new')}</a>
      ${u.can_apply && !u.auto ? `<label class="check"><input type="checkbox" data-upd="auto"><span>${tr('Install updates automatically')}</span></label>` : ''}
      <button type="button" class="link" data-upd="later">${tr('Later')}</button>`;
  }
  el.innerHTML = html;
  el.classList.toggle('hidden', !html);
  if (!$('#modal').classList.contains('hidden') && $('#modal').classList.contains('page')) placePage();
}
async function updApply(t) {
  t.disabled = true; t.textContent = tr('Updating…');
  const r = await api('/api/update/apply', {});
  if (r.error) { t.disabled = false; t.textContent = tr('Update now'); return toast(r.error, 'error'); }
  toast(tr('MovieShelf {0} is installed. Restart MovieShelf to use it.').replace('{0}', r.version), 'info');
  showUpdate(await api('/api/update'));
}
$('#upd').addEventListener('click', async e => {
  const t = e.target.closest('[data-upd]'); if (!t || t.tagName === 'INPUT') return;
  if (t.dataset.upd === 'apply') return updApply(t);
  if (t.dataset.upd === 'restart') {
    t.disabled = true; t.textContent = tr('Restarting…');
    await api('/api/restart', {});
    return;
  }
  if (t.dataset.upd === 'later') {
    try { localStorage.setItem('updLater', (await api('/api/update')).latest || ''); } catch (er) { }
    $('#upd').classList.add('hidden');
  }
});
$('#upd').addEventListener('change', async e => {
  if (e.target.dataset.upd !== 'auto') return;
  await api('/api/settings', { update_auto: e.target.checked });
  toast(e.target.checked ? tr('Updates will be installed automatically.') : tr('Setting saved'), 'info');
});

// ---------------- the first-run intro: five short steps ----------------
let INTRO_SHOWN = false;
const INTRO = [
  ['M4 4h3v16H4zM10 4h3v16h-3zM15.5 5.2l2.9-.8 3.7 15.5-2.9.7z', 'Welcome to MovieShelf',
    'MovieShelf turns your movie files and lists into a library with posters, IMDb ratings, cast, critics’ scores and quality. It only reads: nothing on your disk is changed.'],
  ['M3 6h18M3 12h18M3 18h18', 'Everything is on the left',
    'The navigation rail opens the library and the tools: Watch next, Wishlist, Collections, Statistics and Problems, then Check list, Rename plan and Backups. Help and Settings are at the bottom. Press ☰ to see the names; Back or Esc returns to the library.'],
  ['M11 4a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM20 20l-4-4', 'Find any movie',
    'Type in the search box: a title, a person, or a filter such as year:1999 rating:>8. Filters narrow by genre, year, rating and quality. Click a poster for the details, the cast, the trailer and your own rating and notes.'],
  ['m21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3zM12 9v4M12 17h.01', 'Fix what needs a look',
    'Problems lists names that could not be matched for sure, duplicates, low quality and possible wrong matches. Each row has its fix beside it, such as Fix match or Use the other title.'],
  ['M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6zM19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 1 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06A1.65 1.65 0 0 0 4.68 15a1.65 1.65 0 0 0-1.51-1H3a2 2 0 1 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06A1.65 1.65 0 0 0 9 4.68a1.65 1.65 0 0 0 1-1.51V3a2 2 0 1 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06A1.65 1.65 0 0 0 19.4 9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 1 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z', 'Make it yours',
    'In Settings, add your movie folders, free TMDB and OMDb keys for plots and critics’ scores, and an AI model for searching in your own words and for translations. MovieShelf can also keep itself up to date.'],
];
async function openIntro(step) {
  INTRO_SHOWN = true;
  const [ico, title, text] = INTRO[step], last = step === INTRO.length - 1;
  const u = last ? await api('/api/update') : null;
  $('#dlg').classList.remove('wide');
  $('#dlg').dataset.mode = 'intro';
  $('#dlg').dataset.step = step;
  $('#dlg').innerHTML = `${closeBtn}<div class="pad intro">
    <div class="intro-ico" aria-hidden="true"><svg class="i" viewBox="0 0 24 24"><path d="${ico}"/></svg></div>
    <h2 id="dlg-title" dir="auto">${tr(title)}</h2>
    <p dir="auto">${esc(tr(text))}</p>
    ${last && u?.can_apply ? `<label class="check intro-auto"><input type="checkbox" id="intro-auto" ${u.auto ? 'checked' : ''}><span>${tr('Install updates automatically (recommended)')}<br><small style="color:var(--muted-foreground)">${tr('A new version is downloaded, checked and put in place quietly; it starts the next time MovieShelf opens. Your library and settings are kept.')}</small></span></label>` : ''}
    <div class="intro-dots" aria-hidden="true">${INTRO.map((_, i) => `<i class="${i === step ? 'on' : ''}"></i>`).join('')}</div>
    <div class="btns intro-btns">
      <button type="button" class="link" data-intro="skip">${tr('Skip')}</button>
      <span class="sp"></span>
      ${step ? `<button type="button" class="btn outline" data-intro="back">${tr('Back')}</button>` : ''}
      <button type="button" class="btn" data-intro="${last ? 'done' : 'next'}">${tr(last ? 'Get started' : 'Next')}</button>
    </div>
  </div>`;
  showModal('dlg-title');
  $('[data-intro=next], [data-intro=done]').focus();
}
async function introDone() {
  const auto = $('#intro-auto');
  await api('/api/settings', { intro_seen: true, ...(auto ? { update_auto: auto.checked } : {}) });
  closeModal();
}

// Settings, Problems, Statistics and the other tools are pages: they fill the content area next to the navigation rail, the rail
// marks where you are, and Back (title bar) or Esc returns to the library. A movie, Fix match and other short tasks stay dialogs.
const PAGES = new Set(['settings', 'problems', 'stats', 'wish', 'coll', 'check', 'rename', 'help', 'person']);
function placePage() {
  const r = $('.layout').getBoundingClientRect(), m = $('#modal');
  m.style.setProperty('--page-top', r.top + 'px');
  m.style.setProperty('--page-left', r.left + 'px');
  m.style.setProperty('--page-width', r.width + 'px');
}
function markRail(page) {
  $$('#rail .ri').forEach(b => b.dataset.page === page ? b.setAttribute('aria-current', 'page') : b.removeAttribute('aria-current'));
}
function pageMode() {
  const mode = $('#dlg').dataset.mode, page = PAGES.has(mode) && !$('#modal').classList.contains('hidden');
  $('#modal').classList.toggle('page', page);
  $('#backBtn').classList.toggle('hidden', !page);
  if (page) placePage();
  markRail(page ? mode : 'library');
}
addEventListener('resize', () => { if ($('#modal').classList.contains('page')) placePage(); });
function railOpen(open) {
  $('#rail').classList.toggle('open', open);
  $('#railBtn').setAttribute('aria-expanded', open);
}
$('#railBtn').addEventListener('click', () => railOpen(!$('#rail').classList.contains('open')));
$('#backBtn').addEventListener('click', () => closeModal());
$('#rail').addEventListener('click', e => { if (e.target.closest('.ri')) railOpen(false); });
// the open rail is light-dismiss: a click elsewhere or Esc closes it
document.addEventListener('pointerdown', e => { if ($('#rail').classList.contains('open') && !e.target.closest('#rail, #railBtn')) railOpen(false); }, true);
document.addEventListener('keydown', e => { if (e.key === 'Escape' && $('#rail').classList.contains('open')) { railOpen(false); $('#railBtn').focus(); e.stopImmediatePropagation(); } }, true);
$('#navLib').addEventListener('click', () => { if (!$('#modal').classList.contains('hidden')) closeModal(); });
$('#navWatch').addEventListener('click', () => { if (!$('#modal').classList.contains('hidden')) closeModal(); openWatchNext(); });
$('#navRename').addEventListener('click', () => { RN.keys = null; openRename(); });
$('#navBackups').addEventListener('click', () => openSettings('maintenance'));
// typing a search from a page shows the library
$('#q').addEventListener('input', () => { if ($('#modal').classList.contains('page')) closeModal(); });

function showModal(labelId) {
  if ($('#modal').classList.contains('hidden')) lastFocus = document.activeElement;
  const d = $('#dlg');
  labelId ? d.setAttribute('aria-labelledby', labelId) : d.removeAttribute('aria-labelledby');
  $('#modal').classList.remove('hidden');
  pageMode();
  d.scrollTop = 0;
  ($('[data-close]', d) || d).focus();
}
function closeModal() {
  if (FIRST_RUN && $('#dlg').dataset.mode === 'welcome') return;   // the first-run steps stay until the library is set up
  if ($('#dlg').dataset.mode === 'intro') api('/api/settings', { intro_seen: true });
  $('#modal').classList.add('hidden');
  pageMode();
  $('#dlg').classList.remove('wide', 'help');
  delete $('#dlg').dataset.mode;
  clearTimeout(ckTimer);
  if (!lastFocus) return;
  // a background reload may have re-rendered the card that opened the dialog
  const el = document.contains(lastFocus) ? lastFocus
    : lastFocus.dataset?.i != null ? $(`${viewMode === 'grid' ? '.card' : 'tr'}[data-i="${lastFocus.dataset.i}"]`) : null;
  (el || $('#q')).focus();
}
const closeBtn = `<button type="button" class="close" data-close aria-label="Close">${I('x')}</button>`;

function openMovie(m) {
  const imgs = new Map((m.tcast || []).map(c => [fold(c.name), c.img]));
  const bg = m.backdrop || (m.poster ? `/poster/${m.tt}.jpg` : '');
  const conf = CONF_LABEL[m.conf] || ['', ''];
  const showOrig = m.orig && fold(m.orig) !== fold(m.en || m.title);
  const showPrim = m.title && fold(m.title) !== fold(m.en || m.title) && (!m.orig || fold(m.title) !== fold(m.orig));
  const crewGroups = {};
  (m.crew || []).forEach(c => (crewGroups[c[2]] = crewGroups[c[2]] || []).push(c));
  $('#dlg').innerHTML = `
    ${closeBtn}
    <div class="hero${m.backdrop ? ' bd' : ''}">
      <div class="bgimg" style="background-image:url('${esc(bg)}')"></div>
      <div class="poster">${m.poster ? `<img src="/poster/${m.tt}.jpg" alt="Poster of ${esc(m.en || m.title)}">` : posterHtml(m)}</div>
      <div class="info">
        <h1 id="dlg-title" dir="auto">${esc(m.dt || m.en || m.title)}</h1>
        ${m.dt && m.dt !== (m.en || m.title) ? `<div class="alt" dir="auto"><span>${tr('Title')}</span>${esc(m.en || m.title)}</div>` : ''}
        ${showOrig ? `<div class="alt" dir="auto"><span>Original</span>${esc(m.orig)}</div>` : ''}
        ${showPrim ? `<div class="alt" dir="auto"><span>IMDb</span>${esc(m.title)}</div>` : ''}
        ${m.tt ? faRow(m) : ''}
        <div class="meta">
          ${m.rating ? `<span class="stars">${I('star', 'fill')} ${m.rating.toFixed(1)} <small>/10 IMDb · ${fmtVotes(m.votes)} votes</small></span>` : ''}
          ${rtHtml(m.rt)}${mcHtml(m.mc)}
          ${m.year ? `<span>${m.year}${m.endyear ? '–' + m.endyear : ''}</span>` : ''}
          ${m.runtime ? `<span>${fmtRun(m.runtime)}${isSeries(m) ? ' / ep' : ''}</span>` : ''}
          ${m.type && m.type !== 'movie' ? `<span class="q">${TYPE_LABEL[m.type] || m.type}</span>` : ''}
          ${(m.genres || []).map(g => `<button type="button" class="chip" data-genre="${esc(g)}" title="Show all ${esc(g)} movies">${esc(g)}</button>`).join('')}
        </div>
        ${m.tagline ? `<div class="tagline">${esc(m.tagline)}</div>` : ''}
        ${m.tt ? '<div class="trrow" id="tr-saved" hidden></div>' : ''}
        ${AI_READY && m.tt && (m.plot || m.tagline) ? `<div class="trrow"><button type="button" class="link" data-tr="${+m.tt.slice(2)}">${tr('Translate')}</button> <span class="dim" id="tr-msg" role="status"></span></div>` : ''}
        ${m.tt ? '<div class="plot" id="tr-out" dir="auto" style="margin-bottom:12px" hidden></div>' : ''}
        ${m.plot ? `<div class="plot">${esc(m.plot)}</div>` : (m.tt ? '<div class="plot dim" style="color:var(--muted-foreground)">Add a free TMDB key in Settings to get plots, countries and cast photos.</div>' : '')}
        ${m.dir?.length ? `<h3 class="hh">Director</h3><div class="people">${m.dir.map(p => personChip(p)).join('')}</div>` : ''}
        <div class="ubar">
          <button type="button" class="tog${m.fav ? ' on' : ''}" data-u="fav" aria-pressed="${!!m.fav}">${I('heart')}Favorite</button>
          <button type="button" class="tog${m.watched ? ' on' : ''}" data-u="watched" aria-pressed="${!!m.watched}">${I('check')}Watched</button>${m.watched && m.watched_at ? `<small class="wdate">on ${m.watched_at.slice(0, 10)}</small>` : ''}
          <span class="myr" role="group" aria-label="My rating">${Array.from({ length: 10 }, (_, i) => `<button type="button" data-r="${i + 1}" class="${m.myrating > i ? 'on' : ''}" aria-label="Rate ${i + 1} of 10" aria-pressed="${m.myrating === i + 1}">${I('star', 'fill')}</button>`).join('')}<span class="lbl">${m.myrating ? m.myrating + '/10' : 'My rating'}</span></span>
        </div>
        <div class="links">
          ${m.tt ? `<a class="btn small" href="${ttUrl(m.tt)}" target="_blank">IMDb ${m.tt}</a>
          <a class="btn ghost small" href="https://letterboxd.com/imdb/${m.tt}/" target="_blank">Letterboxd</a>
          <a class="btn ghost small" href="https://www.themoviedb.org/redirect?external_source=imdb_id&external_id=${m.tt}" target="_blank">TMDB</a>
          <a class="btn ghost small" href="https://www.youtube.com/results?search_query=${encodeURIComponent((m.en || m.title) + ' ' + (m.year || '') + ' trailer')}" target="_blank">Trailer</a>
          <button type="button" class="btn ghost small" data-padd="${+m.tt.slice(2)}">${I('download', 'sm')}${m.poster ? 'Change poster' : 'Add poster'}</button>
          <button type="button" class="btn outline small" data-revise="1" title="This is the wrong IMDb title, for example one of two movies with the same name and year. Give it another IMDb link or number.">${tr('Revise IMDb match')}</button>` : ''}
          <button type="button" class="btn danger small" data-rmall="1" title="Take this movie out of your library. Your list files and movie files are not changed.">Remove from list</button>
        </div>
        ${m.tt ? `<div data-pbox="${+m.tt.slice(2)}"></div>` : ''}
      </div>
    </div>
    <div class="body">
      <div>
        ${m.cast?.length ? `<h3>Cast</h3><div class="castgrid">${m.cast.map(p => {
          const img = imgs.get(fold(p[1]));
          return `<button type="button" class="castm" data-pid="${p[0]}" data-pname="${esc(p[1])}" title="Open the profile of ${esc(p[1])}"><span class="ph2" aria-hidden="true" style="${img ? `background-image:url('${esc(img)}')` : ''}">${img ? '' : esc(p[1].split(' ').map(w => w[0]).slice(0, 2).join(''))}</span><span style="min-width:0"><b>${esc(p[1])}</b><small>${esc(p[2] || '')}</small></span></button>`;
        }).join('')}</div>` : ''}
        ${m.wri?.length ? `<h3>Writers</h3><div class="people">${m.wri.map(p => personChip(p)).join('')}</div>` : ''}
        ${Object.keys(crewGroups).length ? `<h3>Crew</h3><div class="people">${Object.entries(crewGroups).flatMap(([job, ps]) => ps.map(p => personChip(p, job))).join('')}</div>` : ''}
        ${m.akas?.length ? `<h3>Also known as</h3><div class="akas" dir="auto">${m.akas.map(esc).join(' · ')}</div>` : ''}
        <h3><label for="notes">Notes</label></h3>
        <textarea id="notes" placeholder="Your notes… (saved automatically)" dir="auto">${esc(m.notes || '')}</textarea>
      </div>
      <div>
        <h3>Details</h3>
        <dl class="kv">
          ${m.countries?.length ? `<dt>Country</dt><dd>${esc(m.countries.join(', '))}</dd>` : ''}
          ${m.langs?.length ? `<dt>Language</dt><dd>${esc(m.langs.join(', '))}</dd>` : ''}
          ${m.coll ? `<dt>Collection</dt><dd><a href="#" data-search="${esc(m.coll)}">${esc(m.coll)}</a></dd>` : ''}
          <dt>Match</dt><dd><span class="q ${conf[1]}">${conf[0]}</span></dd>
        </dl>
        <h3>Your files (${m.files.length})</h3>
        <div class="files">${m.files.map(f => `<div class="file"><code>${esc(f.raw)}</code>${qualityHtml(f, true)}${f.size ? `<span class="q">${fmtSize(f.size)}</span>` : ''}${(f.paths || []).map(p => `<div class="fpath"><span title="${esc(p)}">${esc(p)}</span><button type="button" class="link" data-reveal="${esc(p)}">Show in folder</button></div>`).join('')}
          <div style="margin-top:6px"><button class="btn ghost small" data-fix="${f.id}">${m.tt ? 'Wrong movie? Fix match' : 'Find on IMDb'}</button> <button type="button" class="btn ghost small" data-rm="${f.id}">Remove from list</button></div>
          <div class="fixbox" data-fixbox="${f.id}"></div></div>`).join('')}</div>
      </div>
    </div>`;
  $('#dlg').dataset.k = m.k;
  $('#dlg').dataset.mode = 'movie';
  showModal('dlg-title');
  if (!m.tt) openFix(m.files[0].id);
  else savedTr(m);
}
// The translations kept for a movie (batch or one by one), one button per language
let TRS = {};
async function savedTr(m) {
  const r = await api('/api/ai/text/' + +m.tt.slice(2)), el = $('#tr-saved');
  if (!el || $('#dlg').dataset.k !== m.k) return;
  TRS = r || {};
  const langs = Object.keys(TRS).filter(l => TRS[l].title || TRS[l].plot || TRS[l].tagline);
  el.hidden = !langs.length;
  el.innerHTML = `<span class="dim">${tr('Saved translations:')}</span> ` + langs.map(l => `<button type="button" class="chip" data-trl="${esc(l)}" aria-pressed="false">${esc(l)}</button>`).join(' ');
}
function showTr(lang) {
  const x = TRS[lang] || {}, out = $('#tr-out');
  out.textContent = [x.title, x.tagline, x.plot].filter(Boolean).join('\n\n');
  out.style.whiteSpace = 'pre-line';
  out.hidden = false;
  $$('[data-trl]').forEach(b => { const on = b.dataset.trl === lang; b.classList.toggle('on', on); b.setAttribute('aria-pressed', on); });
}

const faRow = m => `<div class="alt farow" data-tc="${m.tt.slice(2)}"><span>Persian</span><span class="fa-t" dir="rtl">${persianTitle(m) ? esc(persianTitle(m)) : '<i>none</i>'}</span> <button type="button" class="link" data-fa-edit>${tr('Edit')}</button></div>`;
function faEdit(row, m) {
  row.innerHTML = `<span>Persian</span><input type="text" class="fa-in" dir="rtl" value="${esc(persianTitle(m))}" placeholder="عنوان فارسی" aria-label="Persian title" lang="fa">
    <button type="button" class="btn small" data-fa-save>Save</button><button type="button" class="btn outline small" data-fa-reset title="Go back to the title from TMDB">Reset</button><button type="button" class="link" data-fa-cancel>Cancel</button>`;
  $('.fa-in', row).focus();
}
async function setUser(m, data) {
  Object.assign(m, data);
  if ('watched' in data) m.watched_at = data.watched ? (m.watched_at || new Date().toISOString().slice(0, 19).replace('T', ' ')) : null;
  await api('/api/user/' + m.k, data);
}

async function openFix(fid, q) {
  const box = $(`[data-fixbox="${fid}"]`);
  const f = ALL.flatMap(m => m.files).find(x => x.id === fid);
  box.innerHTML = `<div class="fix"><div class="row"><input type="text" aria-label="Search IMDb" placeholder="Title and year, or IMDb link / tt-number" value="${esc(q || '')}" data-fq="${fid}"><button class="btn small" data-fgo="${fid}">Search</button></div><div class="cands" aria-live="polite">Searching IMDb…</div></div>`;
  const input = $(`[data-fq="${fid}"]`, box);
  input.focus();
  const val = input.value.trim();
  if (/tt\d+/.test(val)) { box.querySelector('.cands').innerHTML = `<div class="cand"><div>${val.match(/tt\d+/)[0]}</div><button class="btn small" data-use="${val.match(/tt\d+/)[0]}" data-f="${fid}">Use this</button></div>`; return; }
  const res = await api(`/api/lookup/${fid}` + (val ? `?q=${encodeURIComponent(val)}` : ''));
  box.querySelector('.cands').innerHTML = (res.length ? res.map(c => `<div class="cand">
      ${c.image ? `<img src="${esc(c.image.replace('._V1_.', '._V1_QL50_UX80_.'))}" alt="">` : '<div class="ni"></div>'}
      <div><b>${esc(c.title)}</b> ${c.year || ''}<small>${esc([TYPE_LABEL[c.type] || c.type, c.orig && c.orig !== c.title ? c.orig : '', c.rating ? 'IMDb ' + c.rating : '', c.votes ? fmtVotes(c.votes) + ' votes' : '', c.stars || '', 'tt' + String(c.tconst).padStart(7, '0'), c.how].filter(Boolean).join(' · '))}</small></div>
      <a class="btn ghost small" href="${ttUrl('tt' + String(c.tconst).padStart(7, '0'))}" target="_blank">View</a>
      <button class="btn small" data-use="${c.tconst}" data-f="${fid}">Use this</button></div>`).join('') : '<div class="dim">Nothing found. Try another spelling or paste the IMDb link.</div>')
    + `<div style="margin-top:6px"><button class="btn ghost small" data-use="" data-f="${fid}">Mark as not on IMDb</button></div>`;
}

// ---------------- stats ----------------
function openStats() {
  const top = (map, n = 12) => [...map].sort((a, b) => b[1] - a[1]).slice(0, n);
  const bars = (rows, onclick) => {
    const max = Math.max(...rows.map(r => r[1]), 1);
    return `<div class="bars">${rows.map(([l, n, extra]) => {
      const a = onclick(l, extra), tag = a ? 'button' : 'div';
      return `<${tag} ${a ? 'type="button"' : ''} class="barrow" ${a}><span title="${esc(l)}">${esc(l)}</span><span class="tr" aria-hidden="true"><i style="width:${n / max * 100}%"></i></span><span>${n}</span></${tag}>`;
    }).join('')}</div>`;
  };
  const people = (key) => { const c = new Map(), names = {}; ALL.forEach(m => (m[key] || []).forEach(p => { c.set(p[0], (c.get(p[0]) || 0) + 1); names[p[0]] = p[1]; })); return top(c, 15).map(([id, n]) => [names[id], n, id]); };
  const rated = ALL.filter(m => m.rating);
  const mins = ALL.reduce((s, m) => s + (m.runtime || 0), 0);
  const files = ALL.reduce((s, m) => s + m.files.length, 0);
  $('#dlg').innerHTML = `${closeBtn}<div class="pad">
    <h2 id="dlg-title" dir="auto">${tr('Collection statistics')}</h2>
    <div class="statgrid">
      <div class="stat"><b>${ALL.length.toLocaleString()}</b><span>movies</span></div>
      <div class="stat"><b>${files.toLocaleString()}</b><span>files</span></div>
      <div class="stat"><b>${(rated.reduce((s, m) => s + m.rating, 0) / (rated.length || 1)).toFixed(2)}</b><span>average IMDb rating</span></div>
      <div class="stat"><b>${Math.round(mins / 60).toLocaleString()} h</b><span>total runtime (${Math.round(mins / 60 / 24)} days)</span></div>
      <div class="stat"><b>${ALL.filter(m => m.watched).length}</b><span>watched</span></div>
      <div class="stat"><b>${ALL.filter(m => NEEDS_REVIEW.has(m.conf)).length}</b><span>need review</span></div>
    </div>
    <div class="cols">
      <div><h3>By decade</h3>${bars([...count(m => m.decade)].sort((a, b) => a[0] - b[0]).map(([d, n]) => [d + 's', n, d]), (l, d) => `data-sf="decade" data-sv="${d}"`)}</div>
      <div><h3>Genres</h3>${bars(top(count(m => m.genres), 15), l => `data-sf="genre" data-sv="${esc(l)}"`)}</div>
      <div><h3>Top directors</h3>${bars(people('dir'), (l, id) => `data-sp="${id}" data-spn="${esc(l)}"`)}</div>
      <div><h3>Top actors</h3>${bars(people('cast'), (l, id) => `data-sp="${id}" data-spn="${esc(l)}"`)}</div>
      <div><h3>Quality</h3>${bars(RES_ORDER.map(r => [r, ALL.filter(m => m.files.some(f => f.res === r)).length]).filter(r => r[1]), l => `data-sf="res" data-sv="${l}"`)}</div>
      <div><h3>IMDb rating</h3>${bars([9, 8, 7, 6, 5, 4].map(r => [`${r}+`, ALL.filter(m => m.rating >= r && m.rating < r + 1).length]), () => '')}</div>
      ${ALL.some(m => m.countries?.length) ? `<div><h3>Countries</h3>${bars(top(count(m => m.countries), 15), l => `data-sc="${esc(l)}"`)}</div>` : ''}
    </div></div>`;
  $('#dlg').dataset.mode = 'stats';
  showModal('dlg-title');
}

// ---------------- settings ----------------
let STAB = 'general';
// Settings -> AI: key, label, default model, needs a key, default address (the same list as movieshelf/ai.py)
const AI_PROVIDERS = [['anthropic', 'Anthropic (Claude)', 'claude-opus-5-5', true, 'https://api.anthropic.com'], ['openai', 'OpenAI', '', true, 'https://api.openai.com/v1'],
  ['deepseek', 'DeepSeek', 'deepseek-chat', true, 'https://api.deepseek.com'], ['google', 'Google (Gemini)', '', true, 'https://generativelanguage.googleapis.com/v1beta'],
  ['ollama', 'Ollama (on this PC)', '', false, 'http://localhost:11434'],
  ['openai_compat', 'Custom (OpenAI-compatible)', '', false, ''], ['anthropic_compat', 'Custom (Anthropic-compatible)', '', false, '']];
const AI_CUSTOM = new Set(['openai_compat', 'anthropic_compat']);
const AI_BATCH = new Set(['anthropic', 'openai', 'google']);   // providers with a batch API: half the price, answers within 24 hours
// Translations waiting in a provider's batch: one line each, with a Cancel button, and Check now
function batchesHtml(list) {
  if (!list || !list.length) return '';
  return `<div class="hint" style="margin-top:12px"><b>${tr('Waiting in a batch:')}</b></div>` + list.map(b => `<div class="line" style="align-items:center;gap:8px;margin-top:6px">
    <span dir="auto">${esc(b.label)} · ${esc(b.lang)} · ${tr('{0} movies').replace('{0}', b.movies.toLocaleString())} · ${tr('{0} of {1} requests answered').replace('{0}', b.done.toLocaleString()).replace('{1}', b.total.toLocaleString())}${b.state === 'cancelling' ? ' · ' + tr('stopping') : ''}${b.note ? ' · ' + esc(b.note) : ''}</span>
    <button type="button" class="btn outline" data-bid="${esc(b.id)}">${tr('Cancel')}</button></div>`).join('')
    + `<div class="btns" style="margin-top:8px"><button type="button" class="btn outline" id="b-check">${tr('Check now')}</button></div>`;
}
let AI_READY = false, TITLE_LANG = '', CRASH_SEEN = '';
// Movie titles in (title_lang): '' the usual (English) title, 'Original' the title in the film's own language, 'Persian' the Persian title
// (yours or the reviewed one first, then an AI translation), any other language its AI translation. A movie without one keeps its usual title.
// yours or the reviewed one, otherwise the AI translation (an old answer in Latin letters is not one)
function persianTitle(m) {
  const ai = m.trt?.Persian || '';
  return m.fa_t || (/[\u0600-\u06FF]|^[^\p{L}]+$/u.test(ai) ? ai : '');
}
function shownTitle(m) {
  const usual = m.en || m.title, L = TITLE_LANG;
  if (!L) return usual;
  if (L === 'Original') return m.orig || usual;
  return (L === 'Persian' ? persianTitle(m) : m.trt?.[L]) || usual;
}
const titleLangOptions = (langs, cur) => [['', tr('English (the usual title)')], ['Original', tr('Original language')], ['Persian', 'فارسی (Persian)'],
  ...langs.filter(l => l.titles && l.lang !== 'Persian').map(l => [l.lang, l.lang]), ...(cur && !['', 'Original', 'Persian'].includes(cur) && !langs.some(l => l.lang === cur) ? [[cur, cur]] : [])]
  .map(([v, t]) => `<option value="${esc(v)}" ${cur === v ? 'selected' : ''}>${esc(t)}</option>`).join('');
function aiShape(changed) {
  const p = AI_PROVIDERS.find(x => x[0] === $('#s-aip').value);
  const custom = p && AI_CUSTOM.has(p[0]);
  $('#s-aik').disabled = !p || (!p[3] && !custom);   // a custom server may want a key: the box stays open, empty is fine
  ['#s-aim', '#s-aiu', '#s-ail', '#s-ai-list', '#s-ai-save'].forEach(s => { $(s).disabled = !p; });
  $('#s-aiu').placeholder = p ? (custom ? 'https://openrouter.ai/api/v1' : p[4]) : '';
  $('label[for=s-aiu]').textContent = tr(custom ? 'Server address' : 'Server address (optional)');
  $('#s-aiu-hint').textContent = tr(custom
    ? 'For example https://openrouter.ai/api/v1 (OpenAI-compatible) or your proxy’s address. The key is optional for servers that do not need one.'
    : 'Ollama runs models on this PC and needs no key; its address is usually http://localhost:11434. The other providers need an account and an API key from their website, and charge for use.');
  if (p && (changed || !$('#s-aim').value)) $('#s-aim').value = p[2];
}
const aiBody = () => ({ provider: $('#s-aip').value, key: $('#s-aik').value.trim(), model: $('#s-aim').value.trim(), url: $('#s-aiu').value.trim(), lang: $('#s-ail').value.trim() });
async function aiClick(t) {
  const msg = $('#s-ai-msg');
  if (t.id === 's-ai-list') {
    msg.textContent = tr('Asking for the list of models…');
    const r = await api('/api/ai/models', aiBody());
    if (!r.models) return (msg.textContent = r.message || 'Error');
    $('#s-aim-list').innerHTML = r.models.map(n => `<option value="${esc(n)}">`).join('');
    msg.textContent = tr('{0} models. Pick one or type its name.').replace('{0}', r.models.length);
    return true;
  }
  if (t.id === 'b-go') {  // Translate many movies: a job, like an update; it shows on the job strip and can be stopped
    const fields = [['b-title', 'title'], ['b-plot', 'plot']].filter(([id]) => $('#' + id).checked).map(x => x[1]);
    const scope = $('#b-scope').value;
    const r = await api('/api/ai/batch', { fields, scope, lang: $('#b-lang').value.trim(), again: $('#b-again').checked, cheap: $('#b-cheap').checked,
      y1: +$('#b-y1').value || null, y2: +$('#b-y2').value || +$('#b-y1').value || null, keys: scope === 'keys' ? VIEW.filter(m => m.tt).map(m => m.tt) : [] });
    const skip = (r.skipped ? ' ' + tr('{0} already translated are skipped.').replace('{0}', r.skipped.toLocaleString()) : '')
      + (r.waiting ? ' ' + tr('{0} waiting in a batch are skipped.').replace('{0}', r.waiting.toLocaleString()) : '');
    msg.textContent = r.error || (r.nothing
      ? (r.waiting ? tr('Everything you chose is translated into {0} or waiting in a batch.') : tr('Everything you chose is already translated into {0}. Tick “Translate again” to redo it.')).replace('{0}', r.lang)
      : (r.batch ? tr('Sending {0} movies as a batch: half the price. The answers come within 24 hours, usually much sooner, and are saved when they arrive, even after a restart.')
        : r.started ? tr('Started: {0} movies to translate. Follow it on the job strip; you can close Settings.') : tr('Queued: {0} movies to translate. It starts when the current job ends.')).replace('{0}', (r.movies || 0).toLocaleString()) + skip);
    $('#b-msg').textContent = msg.textContent;
    if (!r.error && !r.nothing) { poll(); if (r.batch) setTimeout(async () => { const w = $('#b-wait'); if (w) w.innerHTML = batchesHtml(await api('/api/ai/batches')); }, 4000); }
    return true;
  }
  if (t.id === 'b-check' || t.dataset.bid) {  // ask the provider how the waiting batches are doing (a finished one is saved), or cancel one
    t.disabled = true;
    const r = await api('/api/ai/batches/' + (t.dataset.bid ? 'cancel' : 'check'), t.dataset.bid ? { id: t.dataset.bid } : {});
    if (r.error) { t.disabled = false; toast(r.error, 'err'); return true; }
    $('#b-wait').innerHTML = batchesHtml(r);
    if (!r.length) toast(tr('All batch translations are back and saved.'));
    poll();
    return true;
  }
  if (t.id === 's-ai-save') {
    t.disabled = true; msg.textContent = tr('Testing…');
    const r = await api('/api/ai/test', aiBody());
    t.disabled = false;
    msg.textContent = (r.ok ? tr('It works: ') : tr('Not saved: ')) + (r.message || '');
    if (r.ok) { $('#s-aik').value = ''; $('#s-aik').placeholder = 'Key saved – paste a new one to replace'; toast(tr('AI settings saved')); poll(); }
    return true;
  }
  return false;
}
// ---- AI search: a request in plain words becomes a search the user can read and change
function openAiSearch() {
  // without an AI model only the picture search works (Windows reads the text in it)
  $('#dlg').classList.remove('wide');
  $('#dlg').dataset.mode = 'aisearch';
  $('#dlg').innerHTML = `${closeBtn}<div class="pad">
    <h2 id="dlg-title" dir="auto">${tr('AI search')}</h2>
    <div class="line"><input type="text" id="ai-q" dir="auto" autocomplete="off" placeholder="${esc(tr('For example: funny 90s films with Jim Carrey · films like Inception · unwatched sci-fi in 4K'))}"><button type="button" class="btn" id="ai-go">${tr('Search')}</button></div>
    <div class="hint" id="ai-msg" role="status">${tr('What you type is sent to your AI provider; the answer becomes a normal search you can change.')}</div>
    <div class="btns" style="margin-top:12px"><button type="button" class="btn outline" id="ai-img">${tr('Search by picture…')}</button><input type="file" id="ai-file" accept=".jpg,.jpeg,.png,.webp,.gif,.bmp" hidden></div>
    <div class="hint">${tr('A poster, a scene, a DVD cover or a photo of a list. Windows reads its text; an AI model that understands pictures recognises the film.')}</div>
  </div>`;
  showModal('dlg-title');
  if (!AI_READY) {
    $('#ai-q').disabled = $('#ai-go').disabled = true;
    $('#ai-msg').innerHTML = `${esc(tr('Connect an AI model first: Settings → AI. Then describe what you want in your own words, for example “funny 90s films with Jim Carrey”.'))} <button type="button" class="link" id="ai-set">${tr('Open Settings')}</button>`;
    return $('#ai-img').focus();
  }
  $('#ai-q').focus();
}
async function aiImage(file) {
  if (!file) return;
  $('#ai-msg').textContent = tr('Reading the picture…');
  const data = await new Promise(ok => { const fr = new FileReader(); fr.onload = () => ok(String(fr.result).split(',')[1] || ''); fr.readAsDataURL(file); });
  aiResult(await api('/api/ai/image', { data, name: file.name }));
}
async function aiSearchGo() {
  const text = $('#ai-q').value.trim(); if (!text) return;
  const go = $('#ai-go'); go.disabled = true;
  $('#ai-msg').textContent = tr('Asking the AI…');
  const r = await api('/api/ai/search', { text });
  go.disabled = false;
  aiResult(r);
}
function aiResult(r) {
  if (r.error) return ($('#ai-msg').textContent = r.error);
  const have = (r.imdb || []).filter(id => ALL.some(m => m.tt === id));
  const q = have.length ? 'id:' + have.join(',') : r.query;
  if (!q) return ($('#ai-msg').textContent = tr('None of the films the AI found is in your library.'));
  closeModal();
  resetFilters(); $('#q').value = F.q = q; buildFacets(); apply();
  toast((r.note || tr('AI search')) + (have.length ? ` · ${tr('{0} of the films it found are in your library').replace('{0}', have.length)}` : ''), 'info');
}

const STABS = [['general', 'General'], ['appearance', 'Appearance'], ['online', 'Online data'], ['ai', 'AI'], ['maintenance', 'Maintenance'], ['log', 'Activity log']];
const prefBtn = (pref, val, label, cur) => `<button type="button" data-pref="${pref}" data-val="${val}" class="${cur === val ? 'on' : ''}" aria-pressed="${cur === val}">${label}</button>`;
async function openSettings(tab) {
  if (typeof tab === 'string') STAB = tab;
  const st = await api('/api/status');
  const bks = await api('/api/backups');
  const pr = await api('/api/probe');
  const pe = await api('/api/people/status');
  const langs = await api('/api/ai/langs');
  const waiting = await api('/api/ai/batches');
  const s = st.settings, x = st.stats;
  const pane = (k, html) => `<div class="spane" id="sp-${k}" role="tabpanel" aria-labelledby="st-${k}"${STAB === k ? '' : ' hidden'}>${html}</div>`;
  const theme = themePref(), psize = document.documentElement.dataset.psize || 'm';
  $('#dlg').innerHTML = `${closeBtn}<div class="pad">
    <h2 id="dlg-title" dir="auto">${tr('Settings')}</h2>
    <div class="stabs" role="tablist" aria-label="Settings sections">${STABS.map(([k, l]) => `<button type="button" role="tab" id="st-${k}" aria-selected="${STAB === k}" aria-controls="sp-${k}" tabindex="${STAB === k ? 0 : -1}" data-stab="${k}">${tr(l)}</button>`).join('')}</div>
    ${pane('general', `
      <section class="setsec"><h3>Library</h3>
        <div class="statgrid">
          <div class="stat"><b>${x.files.toLocaleString()}</b><span>list entries</span></div>
          <div class="stat"><b>${x.matched.toLocaleString()}</b><span>matched to IMDb</span></div>
          <div class="stat"><b>${x.titles.toLocaleString()}</b><span>unique titles</span></div>
          <div class="stat"><b>${x.posters.toLocaleString()}</b><span>posters</span></div>
          <div class="stat"><b>${x.enriched.toLocaleString()}</b><span>with cast &amp; crew</span></div>
          <div class="stat"><b>${x.scores.toLocaleString()}</b><span>with RT / Metacritic</span></div>
        </div>
        <div class="setrow"><label for="s-media">Movie folders<small>One folder per line. The app goes through them by itself, finds every movie and lists it; it saves and reads them when you leave the box. To bring in a list of names, use the Load list button at the top.</small></label>
          <textarea id="s-media" rows="3" dir="ltr" placeholder="D:\\Movies">${esc((s.media_dirs || []).join('\n'))}</textarea>
          <div class="btns" style="margin-top:8px"><button type="button" class="btn outline small" id="s-media-add">Add a folder…</button></div></div>
      </section>
      <section class="setsec"><h3>Automatic updates</h3>
        <p class="sub">What the app does on its own in the background.</p>
        <label class="check"><input type="checkbox" id="s-posters" ${s.online_posters ? 'checked' : ''}><span>Download posters from IMDb</span></label>
        <label class="check"><input type="checkbox" id="s-online" ${s.online_fallback ? 'checked' : ''}><span>Search IMDb online for titles not found offline</span></label>
        <label class="check"><input type="checkbox" id="s-auto" ${s.auto_refresh ? 'checked' : ''}><span>Keep IMDb ratings fresh (weekly) and critic scores (monthly)<br><small style="color:var(--muted-foreground)">IMDb ratings are ${x.ratings_age == null ? 'not downloaded yet' : x.ratings_age < 1 ? 'up to date today' : Math.round(x.ratings_age) + ' days old'}.</small></span></label>
        <p class="sub">The IMDb data (about 2 GB) is downloaded to <span dir="ltr">${esc(x.imdb_dir)}</span>; the search index built from it is <span dir="ltr">imdb_index.db</span> in the folder above it.</p>
      </section>
      <section class="setsec"><h3>Updates</h3>
        <p class="sub" id="s-upd-info">${esc(updText(st.update))}</p>
        <label class="check"><input type="checkbox" id="s-updchk" ${s.update_check !== false ? 'checked' : ''}><span>Check for updates automatically</span></label>
        <label class="check"><input type="checkbox" id="s-updauto" ${s.update_auto ? 'checked' : ''} ${st.update?.can_apply ? '' : 'disabled'}><span>Install updates automatically<br><small style="color:var(--muted-foreground)">${st.update?.git ? tr('This copy is a git clone: use git pull to update it.') : tr('A new version is downloaded, checked and put in place quietly; it starts the next time MovieShelf opens. Your library and settings are kept.')}</small></span></label>
        <div class="btns"><button type="button" class="btn outline" id="s-upd-check">Check now</button>${st.update?.newer && st.update?.can_apply ? `<button type="button" class="btn" id="s-upd-apply">${tr('Update now')}</button>` : ''}</div>
      </section>
      <section class="setsec"><h3>Introduction</h3>
        <p class="sub">A short tour of MovieShelf: the navigation, finding movies, fixing problems and the settings worth setting.</p>
        <div class="btns"><button type="button" class="btn outline" id="s-intro">Show the intro again</button></div>
      </section>`)}
    ${pane('appearance', `
      <section class="setsec"><h3>Appearance</h3>
        <p class="sub">Saved on this computer.</p>
        <div class="prefrow"><div><b>Theme</b><span>Light, dark, or follow Windows.</span></div>
          <div class="seg" role="group" aria-label="Theme">${prefBtn('theme', 'light', 'Light', theme)}${prefBtn('theme', 'dark', 'Dark', theme)}${prefBtn('theme', 'system', 'System', theme)}</div></div>
        <div class="prefrow"><div><b>Poster size</b><span>How large movie cards are in the grid.</span></div>
          <div class="seg" role="group" aria-label="Poster size">${prefBtn('psize', 's', 'Small', psize)}${prefBtn('psize', 'm', 'Medium', psize)}${prefBtn('psize', 'l', 'Large', psize)}</div></div>
        <div class="prefrow"><div><b>Language / زبان</b><span>Menus and Help can be shown in English or Persian (فارسی).</span></div>
          <div class="seg" role="group" aria-label="Language">${prefBtn('lang', 'en', 'English', LANG)}${prefBtn('lang', 'fa', 'فارسی', LANG)}</div></div>
        <div class="prefrow"><div><b>Movie titles in</b><span>The language of the titles in the grid, the table and the movie page. A movie without a title in that language shows its usual title. AI translations of titles add more languages (Settings → AI).</span></div>
          <select id="s-tl" aria-label="Movie titles in">${titleLangOptions(langs, s.title_lang || '')}</select></div>
        <div class="prefrow"><div><b>Default layout</b><span>Posters or a table.</span></div>
          <div class="seg" role="group" aria-label="Default layout">${prefBtn('view', 'grid', 'Posters', viewMode)}${prefBtn('view', 'list', 'Table', viewMode)}</div></div>
      </section>`)}
    ${pane('online', `
      <section class="setsec"><h3>Online data</h3>
        <p class="sub">Both keys are optional and free. Without them the app still works from the IMDb data.</p>
        <div class="setrow"><label for="s-tmdb">TMDB API key<small>Adds plot, tagline, countries, languages, Persian titles, cast photos and backdrops.</small></label>
          <div class="line"><input type="password" id="s-tmdb" placeholder="${s.tmdb_key ? 'Key saved – paste a new one to replace' : 'API key (v3) or Read Access Token (v4)'}"><button class="btn outline" id="s-tmdb-save">Test &amp; save</button></div>
          <div class="hint">Get one at themoviedb.org → Settings → API. <span id="s-tmdb-msg" role="status"></span></div></div>
        <div class="setrow"><label for="s-omdb">OMDb API key<small>Fills Rotten Tomatoes and Metacritic scores that Wikidata does not have.</small></label>
          <div class="line"><input type="password" id="s-omdb" placeholder="${s.omdb_key ? 'Key saved – paste a new one to replace' : 'OMDb key'}"><button class="btn outline" id="s-omdb-save">Test &amp; save</button></div>
          <div class="hint">Get one at omdbapi.com/apikey.aspx (free: 1,000 titles a day; the rest continue on the next update). <span id="s-omdb-msg" role="status"></span></div></div>
      </section>`)}
    ${pane('ai', `
      <section class="setsec"><h3>AI (optional)</h3>
        <p class="sub">${esc(tr('Connect an AI model to search in plain words (“funny 90s films with Jim Carrey”, “films like Inception”) and to translate plots. Choose a provider, paste its API key, pick a model and press Test & save.'))}</p>
        <div class="setrow"><label for="s-aip">Provider</label>
          <select id="s-aip"><option value="">Off</option>${AI_PROVIDERS.map(([k, l]) => `<option value="${k}" ${s.ai_provider === k ? 'selected' : ''}>${l}</option>`).join('')}</select></div>
        <div class="setrow"><label for="s-aik">API key</label>
          <input type="password" id="s-aik" placeholder="${s.ai_key ? 'Key saved – paste a new one to replace' : 'API key'}" autocomplete="off"></div>
        <div class="setrow"><label for="s-aim">Model</label>
          <div class="line"><input type="text" id="s-aim" list="s-aim-list" dir="ltr" value="${esc(s.ai_model || '')}" autocomplete="off"><datalist id="s-aim-list"></datalist><button type="button" class="btn outline" id="s-ai-list">List models</button></div></div>
        <div class="setrow"><label for="s-aiu">Server address (optional)</label>
          <input type="text" id="s-aiu" dir="ltr" value="${esc(s.ai_url || '')}" autocomplete="off">
          <div class="hint" id="s-aiu-hint">Ollama runs models on this PC and needs no key; its address is usually http://localhost:11434. The other providers need an account and an API key from their website, and charge for use.</div></div>
        <div class="setrow"><label for="s-ail">Translate into</label>
          <input type="text" id="s-ail" value="${esc(s.ai_lang || 'Persian')}" placeholder="Persian"></div>
        <div class="btns"><button type="button" class="btn" id="s-ai-save">Test &amp; save</button></div>
        <div class="hint" id="s-ai-msg" role="status"></div>
        <p class="sub">Privacy: what you type into AI search, a picture you search with, and the titles and plots you translate are sent to the provider you choose. Your library list, files and notes are not sent.</p>
      </section>
      <section class="setsec"><h3>Translate many movies</h3>
        <p class="sub">The AI translates the titles and summaries of many movies at once. They are kept: each movie shows them under Saved translations, search finds movies by their translated titles, and the titles can replace the original ones. Titles and summaries are sent to your AI provider.</p>
        <label class="check"><input type="checkbox" id="b-title" checked><span>Titles</span></label>
        <label class="check"><input type="checkbox" id="b-plot"><span>Summaries (plot and tagline)</span></label>
        <div class="setrow"><label for="b-scope">Which movies</label>
          <select id="b-scope"><option value="all">All movies</option><option value="years">Movies from these years</option><option value="keys">The movies shown now (search and filters)</option></select>
          <div class="line" id="b-years" style="display:none;margin-top:8px;align-items:center;gap:8px"><input type="number" id="b-y1" min="1880" max="2100" placeholder="2025" aria-label="From year" style="width:110px"> – <input type="number" id="b-y2" min="1880" max="2100" placeholder="2025" aria-label="To year" style="width:110px"></div></div>
        <div class="setrow"><label for="b-lang">Into</label><input type="text" id="b-lang" value="${esc(s.ai_lang || 'Persian')}"></div>
        <label class="check"><input type="checkbox" id="b-again"><span>Translate again what is already translated</span></label>
        <label class="check"><input type="checkbox" id="b-cheap" ${s.ai_batch_api === false ? '' : 'checked'}><span>Half price: send them as one batch</span></label>
        <div class="hint">Anthropic, OpenAI and Google answer a batch within 24 hours (usually much sooner) for half the usual price. MovieShelf saves the answers when they arrive, even after a restart. With other providers, or a model that cannot take a batch, the movies are translated one request at a time.</div>
        <div class="hint">Only movies not yet translated into this language are sent; the ones already translated are skipped, and a stopped run continues where it ended.</div>
        <div class="btns"><button type="button" class="btn" id="b-go">Start translating</button></div>
        <div id="b-wait">${batchesHtml(waiting)}</div>
        <div class="hint" id="b-msg" role="status">${langs.length ? tr('Kept so far:') + ' ' + langs.map(l => `${esc(l.lang)}: ${l.titles.toLocaleString()} ${tr('titles')}, ${l.plots.toLocaleString()} ${tr('summaries')}`).join(' · ') : ''}</div>
        <div class="hint" style="margin-top:12px">Translated titles can be shown instead of the usual ones: Settings → Appearance → Movie titles in.</div>
      </section>`)}
    ${pane('maintenance', `
      <section class="setsec"><h3>Update</h3>
        <p class="sub">“Scan list &amp; update” adds new lines from your list files. Manual matches are never overwritten.</p>
        <div class="btns">
          <button class="btn" data-act="update">Scan list &amp; update</button>
          <button class="btn outline" data-act="ratings">Update IMDb ratings</button>
          <button class="btn outline" data-act="scores">Update RT &amp; Metacritic</button>
          <button class="btn outline" data-act="posters">Retry missing posters</button>
        </div>
        <div class="hint">“Update IMDb ratings” downloads only the ratings file (about 8 MB).</div>
      </section>
      <section class="setsec"><h3>Export</h3>
        <p class="sub">Pick the movies and the columns, then save an Excel or CSV file.</p>
        <div class="btns"><button type="button" class="btn outline" data-act="export">${I('download')}Export to Excel…</button><button type="button" class="btn outline" data-act="renameplan">Rename plan…</button></div>
      </section>
      <section class="setsec"><h3>People</h3>
        <p class="sub">Photos, biographies and full filmographies of directors, writers and actors come from TMDB. Profiles are fetched when you open them; scanning fetches them in advance, so they open at once and work offline. <span id="s-pcount">${peopleCount(pe)}</span></p>
        ${pe.tmdb ? '' : '<div class="err-box" style="background:var(--warn-bg);border-color:var(--warn);color:var(--warn)">Add a free TMDB key in Online data first.</div>'}
        <div class="setrow"><label for="s-pscope">Whom to scan</label>
          <div class="line"><div class="sel" style="flex:1"><select id="s-pscope">${PSCOPES.map(([v, l]) => `<option value="${v}"${(s.people_scope || 'main') === v ? ' selected' : ''}>${l} (${pe.todo[v].toLocaleString()} to fetch)</option>`).join('')}</select></div>
            <button type="button" class="btn outline" data-act="peoplescan"${pe.tmdb ? '' : ' disabled'}>Scan people now</button></div></div>
        <label class="check"><input type="checkbox" id="s-pauto" ${s.people_auto ? 'checked' : ''}><span>Scan people automatically after each update</span></label>
      </section>
      <section class="setsec"><h3>File details (ffprobe)</h3>
        <label class="check"><input type="checkbox" id="s-probe"${s.probe_media ? ' checked' : ''}><span>Read audio languages, subtitles, length and real picture size with ffprobe<br><small style="color:var(--muted-foreground)">${pr.ffprobe ? `ffprobe found. ${pr.read.toLocaleString()} of ${pr.files.toLocaleString()} files read${pr.failed ? `, ${pr.failed} unreadable` : ''}. Only new or changed files are read on later updates.` : 'ffprobe not found. Install ffmpeg (winget install Gyan.FFmpeg), then restart the app.'}</small></span></label>
        <div class="btns"><button type="button" class="btn outline small" id="s-probe-now"${pr.ffprobe && pr.files ? '' : ' disabled'}>Read files now</button></div>
      </section>
      <section class="setsec"><h3>Full backup</h3>
        <p class="sub">Everything in one .zip file: the whole library, all settings and API keys, your list files, the posters and, if you want, the IMDb data. Use it for a complete safety copy or to move to another PC.</p>
        <div class="btns"><button type="button" class="btn" data-act="fullsave">${I('download')}Save full backup…</button><button type="button" class="btn outline" data-act="fullload">Load full backup…</button></div>
      </section>
      <section class="setsec"><h3>Quick backup (your own data only)</h3>
        <p class="sub">Your favorites, watched flags, ratings, notes, manual matches, ignored problems, saved views, wishlist and the names in your movie lists. A copy is also saved automatically once a day in <code>data/backups</code> (the last 14 are kept).</p>
        <div class="btns"><button type="button" class="btn outline" data-act="backup">${I('download')}Export backup…</button><button type="button" class="btn outline" data-act="import">Import backup…</button></div>
        <input type="file" id="s-import" accept=".json,application/json" hidden>
        ${bks.length ? `<div class="setrow" style="margin-top:14px"><label for="s-bk">Restore an automatic backup</label><div class="line"><div class="sel" style="flex:1"><select id="s-bk">${bks.map(b => `<option value="${esc(b.name)}">${esc(b.name.replace('personal-', '').replace('.json', ''))}</option>`).join('')}</select></div><button type="button" class="btn outline" data-act="restorebk">Restore</button></div></div>` : ''}
      </section>
      <section class="setsec"><h3>Rebuild</h3>
        <p class="sub">Only needed if matches look wrong or the IMDb data is damaged.</p>
        <div class="btns">
          <button class="btn outline" data-act="rematch">Re-match everything</button>
          <button class="btn outline" data-act="refresh">Re-download IMDb data</button>
        </div>
        <div class="hint">“Re-download IMDb data” refreshes everything (about 1.9 GB).</div>
      </section>`)}
    ${pane('log', `
      <section class="setsec"><h3>Activity log</h3>
        <p class="sub">What the last updates did.</p>
        <div class="log" id="s-log" tabindex="0" aria-label="Activity log">${esc((st.job.log || []).join('\n')) || 'No activity yet.'}</div>
      </section>`)}
  </div>`;
  $('#dlg').dataset.mode = 'settings';
  aiShape(false);
  showModal('dlg-title');
}

// ---------------- list check ----------------
const CK_STATUS = {
  new: ['New', 'Not in your library yet'], better: ['Better quality', 'You have this movie in lower quality'],
  version: ['Other version', 'You have this movie, but the audio (dubbed / original) differs'],
  worse: ['Lower quality', 'You already have a better copy'], duplicate: ['Already have', 'Same movie, same quality'],
  have: ['Same file', 'This exact name is already in your list'], unmatched: ['Not found', 'Could not be found on IMDb'],
};
const CK_TABS = [['all', 'All'], ['new', 'New'], ['better', 'Better quality'], ['version', 'Other version'], ['worse', 'Lower quality'],
  ['duplicate', 'Already have'], ['have', 'Same file'], ['unmatched', 'Not found'], ['unsure', 'Needs a check'], ['twins', 'Twice in this list'], ['missing', 'Only in library']];
let CK = { res: null, tab: 'all', sel: new Set(), choice: {}, shown: 200 }, ckTimer;
const ckAddable = it => it.status !== 'have';

let foldersBusy = false;
async function saveFolders() {  // the movie folders box saves by itself: save, then read the folders
  const box = $('#s-media'); if (!box || foldersBusy) return;
  foldersBusy = true;
  try {
    const dirs = box.value.split('\n').map(x => x.trim().replace(/^"|"$/g, '')).filter(Boolean);
    const cur = (await api('/api/status')).settings.media_dirs || [];
    if (JSON.stringify(dirs) === JSON.stringify(cur)) return;
    await api('/api/settings', { media_dirs: dirs }); await api('/api/media/scan', {});
    toast(dirs.length ? 'Movie folders saved. Reading them…' : 'Movie folders cleared', 'info'); poll();
  } finally { foldersBusy = false; }
}
async function pickNative(kind) {
  // native Windows dialogs through pywebview; undefined = not available (plain browser)
  const a = window.pywebview?.api;
  if (!a) return undefined;
  try { return (await (kind === 'folder' ? a.pick_folder() : a.pick_file())) || null; } catch { return undefined; }
}
// ---------------- Add movie: one IMDb title by its link or number ----------------
function openAdd() {
  $('#dlg').classList.remove('wide');
  $('#dlg').dataset.mode = 'addmovie';
  $('#dlg').innerHTML = `${closeBtn}<div class="pad">
    <h2 id="dlg-title" dir="auto">${tr('Add movie')}</h2>
    <p style="margin:-6px 0 14px;color:var(--dim)">${tr('Paste the IMDb link or the tt-number of the movie. MovieShelf reads its name and year from IMDb, adds it to your library, and fetches the cast, rating and poster.')}</p>
    <div class="setrow"><label for="am-in">${tr('IMDb link or tt-number')}</label>
      <div class="line"><input type="text" id="am-in" placeholder="https://www.imdb.com/title/tt0111161/   or   tt0111161" dir="ltr" autocomplete="off"><button type="button" class="btn" id="am-go">${tr('Add')}</button></div></div>
    <div id="am-msg" aria-live="polite"></div>
  </div>`;
  showModal('dlg-title');
  $('#am-in').focus();
}
function amMsg(text, err) { const el = $('#am-msg'); if (el) el.innerHTML = text ? `<div class="${err ? 'err-box' : 'hint'}" role="${err ? 'alert' : 'status'}">${esc(text)}</div>` : ''; }
async function addMovie() {
  const v = $('#am-in').value.trim();
  if (!/tt\d+|^\d+$/i.test(v)) return amMsg(tr('That is not an IMDb link or number.'), true);
  const go = $('#am-go'); go.disabled = true;
  amMsg(tr('Looking it up on IMDb…'));
  const r = await api('/api/movies/add', { imdb: v });
  go.disabled = false;
  if (r.error) return amMsg(r.error, true);
  if (r.already) return amMsg(tr('{0} is already in your library.').replace('{0}', r.title));
  closeModal();
  toast(tr('{0} added. Fetching its details…').replace('{0}', r.title), 'info');
  load(true); poll();
}

// ---------------- Load list: the one way to bring movie names in ----------------
// A list file (.txt/.csv), a folder of lists or a folder of movies. The page first asks what loading would do (duplicates
// inside the file, names already in the library, similar movies), then asks: add to the current list or start a new one.
let LL = { src: null, pv: null };
function llMsg(html, err) { const el = $('#ll-msg'); if (el) el.innerHTML = html ? `<div class="${err ? 'err-box' : 'hint'}" role="${err ? 'alert' : 'status'}">${html}</div>` : ''; }
function openLoad() {
  LL = { src: null, pv: null };
  $('#dlg').classList.add('wide');
  $('#dlg').dataset.mode = 'loadlist';
  llPickView();
  showModal('dlg-title');
}
function llPickView() {
  $('#dlg').innerHTML = `${closeBtn}<div class="pad">
    <h2 id="dlg-title" dir="auto">${tr('Load list')}</h2>
    <p style="margin:-6px 0 14px;color:var(--dim)">Bring in a list of movie names. Before anything is added you see which names are repeated or already in your library, and you choose whether they join your current list or start a new one.</p>
    <div class="src-pick">
      <button type="button" class="opt" data-ll="file">${I('file')}<span><b>A list file</b><small>.txt with one name per line, or .csv with a name, title + year, or IMDb id column</small></span></button>
      <button type="button" class="opt" data-ll="folder">${I('folder')}<span><b>A folder</b><small>A folder of list files, or a folder of movies: the names of the video files inside it are loaded. Files are only read, never moved.</small></span></button>
    </div>
    <div class="setrow"><label for="ll-path">Or type the path of a file or folder</label>
      <div class="line"><input type="text" id="ll-path" placeholder="D:\\Movies   or   C:\\lists\\new movies.txt" dir="ltr"><button type="button" class="btn" id="ll-go">Read</button></div></div>
    <input type="file" id="ll-file" accept=".txt,.csv,.tsv" hidden>
    <div id="ll-msg"></div>
  </div>`;
}
async function llPreview(src) {
  llMsg('Reading…');
  const pv = await api('/api/lists/preview', src);
  if (pv.error) return llMsg(esc(pv.error), true);
  LL = { src, pv };
  llChoose();
}
function llWarn(n, what, names) {
  if (!n) return '';
  return `<details class="ll-warn" style="margin:8px 0"><summary><b>${n.toLocaleString()}</b> ${what}</summary>
    <div class="sub" dir="ltr" style="margin-top:6px">${names.map(x => `<code>${esc(x)}</code>`).join('<br>')}${n > names.length ? `<br>… and ${(n - names.length).toLocaleString()} more` : ''}</div></details>`;
}
function llChoose() {
  const pv = LL.pv;
  const warns = llWarn(pv.repeated_n, 'repeated inside this list (each is loaded once)', pv.repeated)
    + llWarn(pv.existing_n, 'already in your library (not added again)', pv.existing)
    + llWarn(pv.similar_n, 'look like a movie you already have (same title and year, other file name): check before you add', pv.similar);
  $('#dlg').innerHTML = `${closeBtn}<div class="pad">
    <h2 id="dlg-title" dir="auto">${tr('Load list')}</h2>
    <p style="margin:-6px 0 12px"><b>${pv.names.toLocaleString()}</b> movie names found${pv.lists > 1 ? ` in ${pv.lists} lists` : ''}, <b>${pv.new_n.toLocaleString()}</b> of them new to your library.</p>
    ${warns ? `<div class="why">${I('alert', 'sm')} Duplicates found. Nothing has been added yet.</div>${warns}` : `<div class="hint">No duplicates: every name is new.</div>`}
    <div class="setrow" style="margin-top:14px"><label>Where should these names go?<small><b>Add to current list</b>: they join the lists you already have. <b>Start a new list</b>: your current list files are moved to a <code>previous lists</code> folder (nothing is deleted) and this list takes their place. Movies found in your movie folders stay either way.</small></label></div>
    <div id="ll-msg"></div>
    <div class="bar-actions"><button type="button" class="btn outline" data-ll="back">Back</button><span class="grow"></span>
      <button type="button" class="btn outline" data-ll="new">Start a new list</button><button type="button" class="btn" data-ll="add">Add to current list</button></div>
  </div>`;
}
async function llLoad(mode) {
  if (mode === 'new' && !await confirmBox({ title: 'Start a new list?', text: 'Your current list files are moved to the “previous lists” folder inside your list folder. Nothing is deleted. The new list takes their place. Movies from your movie folders stay.', ok: 'Start a new list', danger: true })) return;
  llMsg('Loading…');
  const r = await api('/api/lists/load', { ...LL.src, mode });
  if (r.error) return llMsg(esc(r.error), true);
  closeModal();
  toast(`${r.names.toLocaleString()} names loaded${r.moved ? `. ${r.moved} old list ${r.moved === 1 ? 'file' : 'files'} put aside in “previous lists”` : ''}. Updating…`, 'info');
  load(true); poll();
}
async function llClick(t) {
  const k = t.dataset.ll;
  if (k === 'file') {
    const path = await pickNative('file');
    if (path) llPreview({ path }); else if (path === undefined) $('#ll-file').click();
    return;
  }
  if (k === 'folder') {
    const path = await pickNative('folder');
    if (path) llPreview({ path });
    else if (path === undefined) { $('#ll-path').focus(); llMsg('Type the folder path (for example D:\\Movies) and press Read.'); }
    return;
  }
  if (t.id === 'll-go') { const v = $('#ll-path').value.trim().replace(/^"|"$/g, ''); if (v) llPreview({ path: v }); else $('#ll-path').focus(); return; }
  if (k === 'back') return llPickView();
  if (k === 'add' || k === 'new') return llLoad(k);
}
function ckMsg(html, err) { const el = $('#ck-msg'); if (el) el.innerHTML = html ? `<div class="${err ? 'err-box' : 'hint'}" role="${err ? 'alert' : 'status'}">${html}</div>` : ''; }

async function openCheck() {
  $('#dlg').classList.add('wide');
  $('#dlg').dataset.mode = 'check';
  const st = await api('/api/check');
  if (st.running) { ckProgressView(st); showModal('dlg-title'); return ckPoll(); }
  if (st.has_result && !CK.res) await ckLoad();
  CK.res ? ckResults() : ckPickView();
  showModal('dlg-title');
}

function ckPickView() {
  $('#dlg').innerHTML = `${closeBtn}<div class="pad">
    <h2 id="dlg-title" dir="auto">${tr('Check a list against your library')}</h2>
    <p style="margin:-6px 0 14px;color:var(--dim)">See which movies are new, which you already have, and whether a copy is better or worse quality. Nothing changes until you click “Add”.</p>
    <div class="src-pick">
      <button type="button" class="opt" data-ck="file">${I('file')}<span><b>A list file</b><small>.txt with one name per line, or .csv with a name, title + year, or IMDb id column</small></span></button>
      <button type="button" class="opt" data-ck="folder">${I('folder')}<span><b>A folder of movies</b><small>Reads the video file names inside it and its sub-folders. Files are only read, never moved.</small></span></button>
    </div>
    <div class="setrow"><label for="ck-path">Or type the path of a file or folder</label>
      <div class="line"><input type="text" id="ck-path" placeholder="D:\\Movies   or   C:\\lists\\new movies.txt" dir="ltr"><button type="button" class="btn" id="ck-go">Check</button></div></div>
    <div class="setrow"><label for="ck-text">Or paste names, one per line</label>
      <textarea id="ck-text" rows="4" placeholder="Heat.1995.1080p.BluRay&#10;In the Mood for Love 2000" dir="auto"></textarea>
      <div style="margin-top:6px"><button type="button" class="btn ghost" id="ck-paste">Check pasted names</button></div></div>
    <input type="file" id="ck-file" accept=".txt,.csv,.tsv" hidden>
    <div id="ck-msg"></div>
  </div>`;
}

function ckProgressView(st) {
  $('#dlg').innerHTML = `${closeBtn}<div class="pad">
    <h2 id="dlg-title">Checking your list…</h2>
    <div class="progress" aria-hidden="true"><i id="ck-bar"></i></div>
    <div id="ck-stage" role="status" style="color:var(--dim)">${esc(st?.stage || 'Starting')}</div>
    <p style="color:var(--faint);font-size:12.5px">Big folders take a minute. You can close this window; the result waits here.</p>
  </div>`;
}

async function ckStart(body) {
  ckMsg('Starting…');
  const r = await api('/api/check', body);
  if (!r.started) return ckMsg(esc(r.error || 'A check is already running.'), true);
  CK = { res: null, tab: 'all', sel: new Set(), choice: {}, shown: 200 };
  ckProgressView();
  ckPoll();
}

async function ckPoll() {
  clearTimeout(ckTimer);
  const st = await api('/api/check');
  if ($('#dlg').dataset.mode !== 'check') return;
  if (st.running) {
    const bar = $('#ck-bar'); if (bar) bar.style.width = st.total ? `${Math.max(5, st.done / st.total * 100)}%` : '5%';
    const sg = $('#ck-stage'); if (sg) sg.textContent = st.stage + (st.total ? ` — ${st.done} / ${st.total}` : '');
    ckTimer = setTimeout(ckPoll, 600);
    return;
  }
  if (st.error) { ckPickView(); return ckMsg(`<b>Could not check that list.</b><br>${esc(st.error)}<br>Tip: pick a .txt / .csv file, or a folder that contains video files.`, true); }
  await ckLoad();
  ckResults();
  $('#dlg').focus();
}

async function ckLoad() {
  CK.res = await api('/api/check/result');
  CK.sel = new Set(CK.res.items.map((it, i) => ['new', 'better', 'version'].includes(it.status) ? i : -1).filter(i => i >= 0));
}

function ckVisible() {
  const t = CK.tab, items = CK.res.items.map((it, i) => ({ it, i }));
  if (t === 'all') return items;
  if (t === 'unsure') return items.filter(x => x.it.reason);
  if (t === 'twins') return items.filter(x => x.it.twins);
  return items.filter(x => x.it.status === t);
}
function ckCount() { const b = $('#ck-add'); if (b) { b.textContent = `Add ${CK.sel.size} selected to library`; b.disabled = !CK.sel.size; } }

function ckItemHtml({ it, i }) {
  const im = it.imdb;
  const [lbl, tip] = CK_STATUS[it.status] || [it.status, ''];
  const choices = it.reason && (it.cands?.length || it.tconst)
    ? [...(it.tconst ? [{ tconst: it.tconst, title: im?.title, year: im?.year, votes: im?.votes, type: im?.type, cur: 1 }] : []), ...(it.cands || [])] : [];
  const picked = String(CK.choice[i] ?? it.tconst ?? '');
  const opts = choices.length ? `<fieldset class="opts" style="border:0;padding:0;margin:6px 0 0"><legend class="sub" style="padding:0">Which movie is it?</legend>${
    choices.map(c => `<label><input type="radio" name="ckc${i}" value="${c.tconst}" data-ckc="${i}" ${picked === String(c.tconst) ? 'checked' : ''}>
        <span>${esc(c.title)} (${c.year || '?'}) <small style="color:var(--dim)">${[c.type && c.type !== 'movie' ? TYPE_LABEL[c.type] || c.type : '', c.votes ? fmtVotes(c.votes) + ' votes' : '', c.cur ? 'best guess' : ''].filter(Boolean).join(' · ')}</small>
        <a class="iconlink" href="${ttUrl(pad7(c.tconst))}" target="_blank" aria-label="Open ${esc(c.title)} on IMDb">${I('ext', 'sm')}</a></span></label>`).join('')}
      <label><input type="radio" name="ckc${i}" value="" data-ckc="${i}" ${picked === '' ? 'checked' : ''}><span>None of these (add without IMDb data)</span></label></fieldset>` : '';
  return `<div class="ck">
    ${ckAddable(it) ? `<input type="checkbox" data-cksel="${i}" ${CK.sel.has(i) ? 'checked' : ''} aria-label="Select ${esc(it.raw)}">` : '<span></span>'}
    <div style="min-width:0">
      <div class="nm">${esc(it.raw)}</div>
      <div class="im">${im ? `<a href="${ttUrl(pad7(it.tconst))}" target="_blank">${esc(im.title)}</a> ${im.year || ''} <small>${[im.orig, im.rating ? 'IMDb ' + im.rating : '', im.votes ? fmtVotes(im.votes) + ' votes' : '', im.type && im.type !== 'movie' ? TYPE_LABEL[im.type] || im.type : ''].filter(Boolean).map(esc).join(' · ')}</small>` : '<span style="color:var(--bad)">No IMDb match</span>'}</div>
      <div class="sub">${it.quality ? `<span class="q hi">${esc(it.quality)}</span>` : ''}${it.size ? `<span class="q">${(it.size / 1e9).toFixed(1)} GB</span>` : ''}${it.copies > 1 ? `<span class="q warn">${it.copies}× in this list</span>` : ''}${it.path ? `<span class="q" title="${esc(it.path)}" style="max-width:420px;overflow:hidden;text-overflow:ellipsis;vertical-align:bottom">${esc(it.path)}</span>` : ''}</div>
      ${it.reason ? `<div class="why">${I('alert', 'sm')} ${esc(it.reason)}</div>` : ''}
      ${opts}
      ${it.lib?.length ? `<div class="lib">In your library${it.lib_title ? ` as <b>${esc(it.lib_title)}</b>` : ''}:<br>${it.lib.map(f => `<span class="q">${esc(f.quality || '?')}</span> <code>${esc(f.raw)}</code>`).join('<br>')}</div>` : ''}
      ${it.twins ? `<div class="lib">Also in this list: ${it.twins.map(esc).join(', ')}</div>` : ''}
    </div>
    <span class="st ${it.status}" title="${esc(tip)}">${esc(lbl)}</span></div>`;
}

function ckResults() {
  const r = CK.res, c = r.counts;
  const n = k => k === 'all' ? r.items.length : k === 'missing' ? r.missing_count : c[k] || 0;
  const vis = CK.tab === 'missing' ? [] : ckVisible();
  const list = CK.tab === 'missing'
    ? `<p style="color:var(--dim)">Movies in your library that are not in the checked list (useful when you checked a whole drive).</p><div class="ck-list">${r.missing.slice(0, CK.shown).map(m => `<div class="ck" style="grid-template-columns:1fr auto"><div style="min-width:0"><div class="im">${m.title ? `<a href="${ttUrl(pad7(m.tconst))}" target="_blank">${esc(m.title)}</a> ${m.year || ''}` : ''}</div><div class="nm">${m.files.map(esc).join('<br>')}</div></div><span class="st missing">Only in library</span></div>`).join('')}</div>`
    : `<div class="ck-list">${vis.slice(0, CK.shown).map(ckItemHtml).join('') || '<div style="color:var(--dim)">Nothing here.</div>'}</div>`;
  const total = CK.tab === 'missing' ? r.missing.length : vis.length;
  $('#dlg').innerHTML = `${closeBtn}<div class="pad">
    <h2 id="dlg-title">List check: ${r.entries.toLocaleString()} ${r.entries === 1 ? 'entry' : 'entries'}</h2>
    <div style="color:var(--dim);font-size:12.5px;margin:-8px 0 12px;word-break:break-all">${esc(r.source)} · ${esc(r.at)}</div>
    <div class="statgrid">
      <div class="stat"><b>${n('new')}</b><span>new movies</span></div>
      <div class="stat"><b>${n('better')}</b><span>better than your copy</span></div>
      <div class="stat"><b>${n('version')}</b><span>other audio version</span></div>
      <div class="stat"><b>${n('worse') + n('duplicate') + n('have')}</b><span>already have (same or better)</span></div>
      <div class="stat"><b>${n('unmatched')} / ${n('unsure')}</b><span>not found / need a check</span></div>
    </div>
    <div class="tabs" role="group" aria-label="Show">${CK_TABS.filter(([k]) => k === 'all' || n(k)).map(([k, l]) => `<button type="button" class="chip${CK.tab === k ? ' on' : ''}" aria-pressed="${CK.tab === k}" data-cktab="${k}">${l}<small>${n(k)}</small></button>`).join('')}</div>
    ${CK.tab !== 'missing' && vis.some(x => ckAddable(x.it)) ? `<div class="btns" style="margin-bottom:8px"><button type="button" class="btn ghost small" data-ckall="1">Select all shown</button><button type="button" class="btn ghost small" data-ckall="0">Select none shown</button></div>` : ''}
    ${list}
    ${total > CK.shown ? `<div style="margin-top:10px"><button type="button" class="btn ghost" id="ck-more">Show more (${(total - CK.shown).toLocaleString()} left)</button></div>` : ''}
    <div class="bar-actions">
      <span class="grow" id="ck-note" role="status">Selected names are added to <b>added.txt</b> in your list folder, then matched like the rest.</span>
      <a class="btn ghost" href="/api/check.csv" data-csv="MovieShelf list check.csv">Export report (CSV)</a>
      <button type="button" class="btn ghost" id="ck-wish">Add selected to wishlist</button>
      <button type="button" class="btn ghost" id="ck-again">Check another</button>
      <button type="button" class="btn" id="ck-add"></button>
    </div>
  </div>`;
  ckCount();
}

async function ckAdd(btn) {
  // 'choice' only when the user picked a movie (or 'none') for an unsure item
  const items = [...CK.sel].map(i => {
    const it = CK.res.items[i], ch = CK.choice[i];
    return ch === undefined ? { raw: it.raw } : { raw: it.raw, choice: ch === '' ? null : +ch };
  });
  btn.disabled = true; btn.textContent = 'Adding…';
  const r = await api('/api/check/add', { items });
  CK.res.items.forEach((it, i) => { if (CK.sel.has(i)) it.status = 'have'; });
  CK.sel.clear();
  ckResults();
  $('#ck-note').innerHTML = r.added ? `<b style="color:var(--good)">${r.added} added.</b> They are being matched now; progress shows at the top.` : 'Those names were already in your list.';
  toast(r.added ? `${r.added} added to your library` : 'Those names were already in your list', r.added ? 'ok' : 'info');
  poll();
}

// reads the list files and the movie folders again; a long job that is running (a people scan, for example) can be stopped first
async function recheckNow() {
  let now = false;
  if (LAST_JOB?.running) {
    if (!await confirmBox({ title: 'Another job is running', text: `${LAST_JOB.stage || 'An update'} is still running, so the check would wait for it. Stop it and check your lists and movie folders now? What it already finished is kept.`, ok: 'Stop it and check now' })) return false;
    now = true;
  }
  const r = await api('/api/rescan', { now });
  toast(r.started || now ? 'Checking your lists and movie folders…' : 'Queued: runs after the current job', 'info');
  return true;
}

// ---------------- remove from list, poster by hand ----------------
let POSTER_DONE = null;
async function removeFromList(ids, after, now) {
  if (!ids.length) return false;
  const n = ids.length;
  if (!await confirmBox({ title: n === 1 ? 'Remove this title from your list?' : `Remove ${n.toLocaleString()} titles from your list?`,
    text: 'They are hidden from the library and no update brings them back. Your list files and your movie files are not changed.', ok: 'Remove from list', danger: true })) return false;
  now?.();  // the page drops the rows at once; the server confirms below
  const r = await api('/api/remove', { ids });
  toast(`${r.removed.toLocaleString()} removed from your list`);
  await after?.(r);
  load(true).then(poll);  // the movie list refreshes in the background
  return true;
}
// Problems: take removed files out of the lists on the page, so the row goes the moment Remove is confirmed
function prDropFiles(ids) {
  const gone = new Set(ids);
  for (const k of Object.keys(PR.iss || {})) {
    if (!Array.isArray(PR.iss[k])) continue;
    PR.iss[k] = PR.iss[k].filter(r => {
      if (!r.files) return true;
      r.files = r.files.filter(f => !gone.has(f.id));
      if (r.junk_ids) r.junk_ids = r.junk_ids.filter(i => !gone.has(i));
      if (r.junk) r.junk = r.junk.filter(j => !gone.has(j.id));
      return r.files.length > 0 && !(r.junk_ids && r.junk_ids.length === 0);
    });
  }
  PR.rows = (PR.rows || []).filter(r => !gone.has(r.id));
}
const posterBoxHtml = (tc, has) => `<div class="fix postbox">
  <div class="row"><input type="text" aria-label="Poster: image address or file path" placeholder="Image address (https://…) or a file path" data-purl="${tc}" dir="ltr"><button type="button" class="btn small" data-pgo="${tc}">Use</button></div>
  <div class="row"><button type="button" class="btn outline small" data-ppick="${tc}">Choose an image file…</button>${has ? `<button type="button" class="btn ghost small" data-pclear="${tc}">Remove poster</button>` : ''}<button type="button" class="link" data-pcancel="${tc}">Cancel</button></div>
  <input type="file" accept="image/jpeg,image/png,image/webp,image/gif" data-pfile="${tc}" hidden>
  <div class="dim" data-pmsg="${tc}" role="status">JPEG, PNG, WebP or GIF, up to 15 MB. A poster you add is kept: updates never replace it.</div></div>`;
function posterMsg(tc, text, bad) {
  const el = $(`[data-pmsg="${tc}"]`);
  if (el) { el.textContent = text; el.style.color = bad ? 'var(--destructive)' : ''; }
}
async function posterSave(tc, body, done) {
  posterMsg(tc, 'Saving…');
  const r = await api('/api/poster/' + tc, body);
  if (r.error) { posterMsg(tc, r.error, true); return toast(r.error, 'err'); }
  toast(body.clear ? 'Poster removed' : 'Poster saved');
  await done?.();
}
// the poster buttons of a movie window or a problem row; true when the click was one of them
async function posterClick(t, done) {
  const d = t.dataset;
  if (d.padd) {
    POSTER_DONE = done;
    const box = $(`[data-pbox="${d.padd}"]`);
    if (!box) return true;
    if (box.firstElementChild) { box.innerHTML = ''; return true; }
    box.innerHTML = posterBoxHtml(+d.padd, !!ALL.find(m => m.tt === pad7(+d.padd))?.poster);
    $('[data-purl]', box).focus();
    return true;
  }
  if (d.pcancel) { $(`[data-pbox="${d.pcancel}"]`).innerHTML = ''; return true; }
  if (d.ppick) { POSTER_DONE = done; $(`[data-pfile="${d.ppick}"]`).click(); return true; }
  if (d.pgo) {
    const v = $(`[data-purl="${d.pgo}"]`).value.trim();
    if (!v) { posterMsg(d.pgo, 'Paste an image address or a file path first.', true); return true; }
    await posterSave(+d.pgo, { source: v }, done);
    return true;
  }
  if (d.pclear) { await posterSave(+d.pclear, { clear: true }, done); return true; }
  return false;
}

// ---------------- problems ----------------
let PR = { rows: [], tab: 'all', done: {}, iss: null, area: 'match', sub: { dupes: 'all', quality: 'lowq', other: 'namediff' }, showIgnored: false, shown: 100, hasFolders: false };
const PR_TABS = [['all', 'All'], ['none', 'Not found'], ['review', 'Ambiguous'], ['fuzzy', 'Spelling differs'], ['noyear', 'No year'], ['online', 'Online match']];
const PR_AREAS = [['match', 'Matching'], ['dupes', 'Duplicates'], ['quality', 'Quality'], ['other', 'Other']];
const PR_SUBS = {
  dupes: [['all', 'All'], ['same', 'Same quality'], ['lower', 'Lower copy'], ['versions', 'Dubbed + original'], ['mixed', 'Different movies?'], ['copies', 'Same file twice'], ['series', 'Series']],
  quality: [['lowq', 'Low quality'], ['unknownq', 'Unknown quality'], ['realq', 'Name vs picture'], ['dubonly', 'Dubbed only']],
  other: [['mismatch', 'Serious mismatch'], ['novideo', 'No video file'], ['namediff', 'Name differs'], ['origdiff', 'Original name'], ['yeardiff', 'Year differs'], ['runtime', 'Length differs'], ['fatitle', 'Persian title'], ['nonfilm', 'TV, not a film'], ['noposter', 'No poster'], ['nodata', 'Missing data'], ['samename', 'Same name and year']],
};
const PR_HELP = {
  all: 'Movies you have more than once. Each copy is marked Keep, Lower quality or Same quality. The app never deletes files: copy the names of the extra copies and remove them yourself, or ignore the movie if you want to keep both. If the copies are really different movies (Vol. 1 and Vol. 2, for example), use Fix match on the file that is the wrong movie.',
  same: 'Two or more copies of the same quality, so one is redundant. Often the same movie listed under two different names.',
  lower: 'A better copy is already in your library next to a lower-quality one. The lower one can usually go.',
  versions: 'One dubbed and one original-audio copy. Not redundant, so nothing to remove; ignore them once you have seen them.',
  mixed: 'Files matched to one IMDb title whose names differ by a number (Vol. 1 / Vol. 2, Star Wars 4 / 6) or that look like bonus material. These are probably different movies: press Fix match on the file that is the wrong movie.',
  series: 'Episodes of a TV series (file names with S01E02, or IMDb says it is a series). They are not copies and are not counted as problems. If one of them is a movie after all, press Not a series.',
  copies: 'The same file name found in more than one movie folder (needs your movie folders in Settings). Keep one, remove the others.',
  lowq: 'Movies where your best copy is SD, 480p or 576p. The most popular come first: the best candidates for an upgrade.',
  unknownq: 'No resolution appears in the file name, so quality cannot be compared or checked.',
  dubonly: 'Movies where every copy is Farsi-dubbed. Useful if you also want the original audio.',
  yeardiff: 'The year in the file name is two or more years from IMDb’s year. The match may be a different movie.',
  namediff: 'The name of the file is not the real name of the film on IMDb: a typo, a missing word, a word that is not part of the name, or another language. The most different names come first. Fix the file name, or use Fix match if it is the wrong film. Files already in Matching (unsure matches) are not repeated here.',
  origdiff: 'The file is named by the film’s original title, not by the name IMDb uses (usually the English one). Nothing is wrong with the match: rename the file if you want its usual name, or ignore the row. Name differs lists files that match neither name.',
  nonfilm: 'IMDb lists these as TV specials or TV shorts, not films. TV series and mini-series are not problems: they are in the Series section of the main list.',
  realq: 'The file name says one resolution but ffprobe sees a smaller picture: a mislabelled or upscaled file. Needs ffprobe (Settings → General → Movie folders).',
  runtime: 'The length of the file is far from IMDb\u2019s runtime: a cut-short download, a different cut, or the wrong movie. Needs ffprobe.',
  fatitle: 'The Persian title from TMDB is written in Latin letters. Open the movie and use Edit next to Persian to type the right one; your edit is kept.',
  nodata: 'Movies with something unusual missing: no poster, no cast, no IMDb rating, no genres or no length. A new film may simply not have them yet; for an old one the match is often wrong, so open the movie or use Revise to check it is the right IMDb title.',
  mismatch: 'Movies that are probably matched to the wrong IMDb title: another title with the same name and year has far more votes, is a feature film while the match is a short, video or TV title, or has an IMDb rating while the match has none. Press Use the other title to switch, or open the movie to compare first. Ignore the row when the match is right. Matches you set yourself are not listed.',
  samename: 'IMDb has more than one title with the same name and the same year as these movies (a film and its remake or short, two films with one name). The file may belong to the other one: open the movie, compare, and use Fix match or Revise if it is wrong. Ignore the row when the match is right.',
  noposter: 'No poster was found for these. Retry downloads the missing ones from IMDb, or use Add a poster to choose an image file, or paste an image address.',
  novideo: 'The folder of this title (in your movie folders) has no video file: it is empty, or holds only junk such as .nfo, .jpg or .url files, or only a sample. Remove the title from your list. This hides it in the library; your list files and folders are not changed, and it stays out of every update. Needs your movie folders in Settings.',
};
const VERDICT = { keep: ['Keep', 'good'], lower: ['Lower quality', 'warn'], same: ['Same quality', 'bad'], unsure: ['Cannot compare', ''] };
const prSub = () => PR.area === 'match' ? null : PR.sub[PR.area];
const prOpen = kind => (PR.iss?.[kind] || []).filter(r => !r.ignored);
const prDupes = () => prOpen('dupes').filter(r => r.sub !== 'series');  // series are listed in their own tab, not counted
const prCount = a => a === 'match' ? PR.rows.length : a === 'dupes' ? prDupes().length
  : a === 'quality' ? prOpen('lowq').length + prOpen('unknownq').length + prOpen('realq').length
  : prOpen('novideo').length + prOpen('namediff').length + prOpen('origdiff').length + prOpen('yeardiff').length + prOpen('runtime').length + prOpen('fatitle').length + prOpen('nonfilm').length + prOpen('noposter').length + prOpen('nodata').length + prOpen('samename').length + prOpen('mismatch').length;
function prIssueRows() {
  const sub = prSub(), kind = PR.area === 'dupes' ? 'dupes' : sub;
  let rows = PR.iss?.[kind] || [];
  if (PR.area === 'dupes') rows = sub === 'all' ? rows.filter(r => r.sub !== 'series') : rows.filter(r => r.sub === sub);
  return { kind, all: rows, rows: PR.showIgnored ? rows : rows.filter(r => !r.ignored) };
}

async function openProblems() {
  $('#dlg').classList.add('wide');
  $('#dlg').dataset.mode = 'problems';
  $('#dlg').innerHTML = `${closeBtn}<div class="pad"><h2 id="dlg-title" dir="auto">${tr('Problems')}</h2><div class="progress" aria-hidden="true"><i style="width:40%"></i></div><p role="status" style="color:var(--dim)">Looking for problems…</p></div>`;
  showModal('dlg-title');
  const [rows, iss, st] = await Promise.all([api('/api/problems'), api('/api/issues'), api('/api/status')]);
  const keep = { area: PR.area, sub: PR.sub };
  PR = { rows, iss, tab: 'all', done: {}, showIgnored: false, shown: 100, hasFolders: !!(st.settings.media_dirs || []).length, ...keep };
  if (keep.area === 'match' && !rows.length && prOpen('novideo').length) { PR.area = 'other'; PR.sub.other = 'novideo'; }  // nothing to match: show what needs removing
  if ($('#dlg').dataset.mode === 'problems') probList();
}

// Fix match is offered on a row when its match may be wrong. With several files the user picks which file is the wrong one
// (the app cannot know: Keep / Lower quality only compares quality), so each file gets its own button and box.
const issueCanFix = r => (PR.area === 'other' && ['namediff', 'origdiff', 'yeardiff', 'runtime', 'samename', 'mismatch'].includes(PR.sub.other)) || (PR.area === 'dupes' && r.sub !== 'versions' && r.sub !== 'copies');
// The actions of a problem row, in one line under it: the row's fix first as the primary button, then the other actions,
// Ignore (subtle), and Remove from list (destructive) last.
function issueButtons(r) {
  const noposter = r.tt && PR.area === 'other' && PR.sub.other === 'noposter', lowq = PR.area === 'quality' && PR.sub.quality === 'lowq';
  const fix = r.files.length === 1 && issueCanFix(r);
  const main = r.better ? 'switch' : noposter ? 'padd' : lowq ? 'pwish' : fix ? 'fix' : '';
  const cls = k => k === main ? 'btn' : 'btn outline';
  const out = [];
  if (r.better) out.push(`<button type="button" class="${cls('switch')}" data-switch="${esc(r.ikey)}" title="${esc(r.better + ' ' + (r.better_title || ''))}">${tr('Use the other title')}</button>`);
  if (noposter) out.push(`<button type="button" class="${cls('padd')}" data-padd="${+r.tt.slice(2)}">Add a poster…</button>`);
  if (lowq) out.push(`<button type="button" class="${cls('pwish')}" data-pwish="${esc(r.ikey)}">Add to wishlist</button>`);
  if (fix) out.push(`<button type="button" class="${cls('fix')}" data-fix="${r.files[0].id}">${PR.area === 'dupes' ? 'Not the same movie? Fix match' : 'Wrong movie? Fix match'}</button>`);
  if (r.better) out.push(`<a class="btn ghost" href="${ttUrl(r.better)}" target="_blank">${tr('View the other title')}</a>`);
  if (ALL.some(m => m.k === r.k)) out.push(`<button type="button" class="btn outline" data-open="${esc(r.k)}">Open movie</button>`);
  if (r.sub !== 'mixed' && r.sub !== 'copies' && r.files.some(f => f.verdict === 'lower' || f.verdict === 'same'))
    out.push(`<button type="button" class="btn outline" data-copy="${esc(r.ikey)}">${I('copy', 'sm')}Copy ${r.files.some(f => f.paths?.length) ? 'paths' : 'names'} to remove</button>`);
  if (r.sub === 'copies') out.push(`<button type="button" class="btn outline" data-copy="${esc(r.ikey)}">${I('copy', 'sm')}Copy extra paths</button>`);
  if (PR.area === 'dupes') out.push(r.sub === 'series' ? `<button type="button" class="btn outline" data-series="0" data-sk="${esc(r.k)}">Not a series</button>` : `<button type="button" class="btn outline" data-series="1" data-sk="${esc(r.k)}">This is a series</button>`);
  out.push(r.ignored ? `<button type="button" class="btn ghost" data-restore="${esc(r.ikey)}">Restore</button>` : `<button type="button" class="btn ghost" data-ign="${esc(r.ikey)}">Ignore</button>`);
  out.push(`<span class="isbtn-sp"></span><button type="button" class="btn danger-soft" data-rmrow="${esc(r.ikey)}">${r.files.length > 1 ? 'Remove all from list' : 'Remove from list'}</button>`);
  return out.join('');
}
const issueHtml = r => `<div class="ck iss${r.ignored ? ' done' : ''}" data-ik="${esc(r.ikey)}">
  <div style="min-width:0">
    <div class="im">${pickBox(r.ikey, r.title)} <b>${esc(r.title)}</b> ${r.year || ''} <small>${[r.rating ? 'IMDb ' + r.rating : '', r.votes ? fmtVotes(r.votes) + ' votes' : ''].filter(Boolean).join(' · ')}</small>
      ${r.tt ? `<a class="iconlink" href="${ttUrl(r.tt)}" target="_blank" aria-label="Open ${esc(r.title)} on IMDb">${I('ext', 'sm')}</a>` : ''}${googleLink(r.title, r.year)}</div>
    <div class="why${r.sub === 'versions' ? ' calm' : ''}">${r.sub === 'versions' ? '' : I('alert', 'sm') + ' '}${esc(r.note)}</div>
    ${(r.junk || []).map(j => `<div class="ifile" style="margin-top:6px"><span class="q bad">${j.nfiles ? `${j.nfiles} ${j.nfiles === 1 ? 'file' : 'files'}, no video` : 'Empty folder'}</span>${j.size ? `<span class="q">${fmtSize(j.size)}</span>` : ''}<code>${esc(j.path)}</code><button type="button" class="link" data-reveal="${esc(j.path)}">Open folder</button>${j.names.length ? `<span class="dim" dir="auto">${esc(j.names.join(', '))}</span>` : ''}</div>`).join('')}
    <div class="ifiles">${r.files.map(f => `<div class="ifile">${f.verdict ? `<span class="q ${VERDICT[f.verdict][1]}">${VERDICT[f.verdict][0]}</span>` : ''}<span class="q">${esc(f.quality)}</span>${f.size ? `<span class="q">${fmtSize(f.size)}</span>` : ''}<code>${esc(f.raw)}</code>${r.files.length > 1 ? `<button type="button" class="link" data-rmfile="${f.id}">Remove from list</button>` : ''}${r.files.length > 1 && issueCanFix(r) ? `<button type="button" class="link" data-fix="${f.id}">${PR.area === 'dupes' ? 'Not this movie? Fix match' : 'Wrong movie? Fix match'}</button>` : ''}
      ${showInFolder(f.paths)}</div>${r.files.length > 1 ? `<div class="fixbox" data-fixbox="${f.id}"></div>` : ''}`).join('')}</div>
    ${r.files.length > 1 ? '' : `<div class="fixbox" data-fixbox="${r.files[0].id}"></div>`}
    ${r.tt && PR.area === 'other' && PR.sub.other === 'noposter' ? `<div data-pbox="${+r.tt.slice(2)}"></div>` : ''}
  </div>
  <div class="isbtn">${issueButtons(r)}</div>
  </div></div>`;

function probMatching() {
  const n = k => k === 'all' ? PR.rows.length : PR.rows.filter(r => r.conf === k).length;
  const rows = PR.rows.filter(r => PR.tab === 'all' || r.conf === PR.tab);
  const cand = (c, fid) => `<div class="cand"><div><b>${esc(c.title)}</b> ${c.year || ''}<small>${esc([TYPE_LABEL[c.type] || c.type, c.orig, c.rating ? 'IMDb ' + c.rating : '', c.votes ? fmtVotes(c.votes) + ' votes' : '', pad7(c.tconst)].filter(Boolean).join(' · '))}</small></div>
      <a class="btn ghost" href="${ttUrl(pad7(c.tconst))}" target="_blank">View</a><button type="button" class="btn" data-use="${c.tconst}" data-f="${fid}">Use this</button></div>`;
  return `<p class="pr-help">These names could not be matched for sure: a different name on IMDb, a wrong year, or several movies with the same title. Confirm the current match, pick another, or search.</p>
    <div class="tabs" role="group" aria-label="Show">${PR_TABS.filter(([k]) => k === 'all' || n(k)).map(([k, l]) => `<button type="button" class="chip${PR.tab === k ? ' on' : ''}" aria-pressed="${PR.tab === k}" data-ptab="${k}">${l}<small>${n(k)}</small></button>`).join('')}</div>
    ${batchBar()}
    <div class="ck-list">${rows.map(r => `<div class="ck${PR.done[r.id] ? ' done' : ''}" style="grid-template-columns:1fr auto" data-prow="${r.id}">
      <div style="min-width:0">
        <div class="nm">${PR.done[r.id] ? '' : pickBox('m' + r.id, r.raw) + ' '}${esc(r.raw)} ${googleLink(r.title || r.raw, r.year)}</div>
        ${showInFolder(r.paths) ? `<div class="ifile" style="margin-top:4px">${showInFolder(r.paths)}</div>` : ''}
        <div class="why">${I('alert', 'sm')} ${esc(r.reason)}</div>
        ${PR.done[r.id] ? `<div class="im" style="color:var(--good)">${esc(PR.done[r.id])}</div>` : `
        ${r.current ? `<div class="im" style="margin-top:6px">Now matched to: <a href="${ttUrl(pad7(r.current.tconst))}" target="_blank">${esc(r.current.title)}</a> ${r.current.year || ''} <small>${[r.current.rating ? 'IMDb ' + r.current.rating : '', r.current.votes ? fmtVotes(r.current.votes) + ' votes' : ''].filter(Boolean).join(' · ')}</small>
          <button type="button" class="btn small" style="margin-left:6px" data-accept="${r.id}">${I('check', 'sm')}Looks right</button></div>` : ''}
        ${r.cands.length ? `<div class="sub" style="margin-top:6px">${r.current ? 'Or maybe' : 'Possible matches'}:</div>${r.cands.map(c => cand(c, r.id)).join('')}` : ''}
        <div class="isbtn"><button type="button" class="btn outline" data-fix="${r.id}">Search IMDb…</button><span class="isbtn-sp"></span><button type="button" class="btn danger-soft" data-rmmatch="${r.id}">Remove from list</button></div>
        <div class="fixbox" data-fixbox="${r.id}"></div>`}
      </div>
      <span class="st ${r.conf === 'none' ? 'unmatched' : 'better'}">${esc((CONF_LABEL[r.conf] || [r.conf])[0].replace(/ –.*/, ''))}</span></div>`).join('') || '<div style="color:var(--good)">Nothing to check. Every title is matched.</div>'}</div>`;
}

function probIssues() {
  const sub = prSub(), { kind, all, rows } = prIssueRows();
  const subCount = s => (PR.area === 'dupes' ? (s === 'all' ? prDupes() : prOpen('dupes').filter(r => r.sub === s)) : prOpen(s)).length;
  const hidden = all.length - all.filter(r => !r.ignored).length;
  return `<p class="pr-help">${esc(PR_HELP[sub])}</p>
    ${PR.area === 'dupes' && PR.iss.wasted ? `<p class="pr-help"><b>${fmtSize(PR.iss.wasted)}</b> of disk space is taken by redundant copies (from your movie folders).</p>` : ''}
    <div class="tabs" role="group" aria-label="Show">${PR_SUBS[PR.area].map(([k, l]) => `<button type="button" class="chip${sub === k ? ' on' : ''}" aria-pressed="${sub === k}" data-psub="${k}">${l}<small>${subCount(k).toLocaleString()}</small></button>`).join('')}</div>
    ${hidden || PR.showIgnored ? `<label class="check prign"><input type="checkbox" id="pr-ign-toggle"${PR.showIgnored ? ' checked' : ''}><span>Show ignored (${hidden})</span></label>` : ''}
    ${kind === 'novideo' && rows.length ? `<div class="btns" style="margin-bottom:10px"><button type="button" class="btn danger" id="pr-rmall">${prPicked().length ? `Remove selected from list (${prPicked().length.toLocaleString()})` : `Remove all ${rows.length.toLocaleString()} from list`}</button></div>` : ''}
    ${kind === 'noposter' && rows.length ? `<div class="btns" style="margin-bottom:10px"><button type="button" class="btn" id="pr-posters">${I('download', 'sm')}Retry missing posters</button></div>` : ''}
    ${batchBar()}
    <div class="ck-list">${rows.slice(0, PR.shown).map(issueHtml).join('') || `<div style="color:var(--good)">${all.length ? 'Everything here is ignored.' : 'Nothing here. All good.'}</div>`}</div>
    ${rows.length > PR.shown ? `<div style="margin-top:10px"><button type="button" class="btn ghost" id="pr-more">Show more (${(rows.length - PR.shown).toLocaleString()} left)</button></div>` : ''}`;
}

// ---- batch actions: tick rows (or none, for all rows of the tab) and do the same to all of them ----
const prMatchRows = () => PR.rows.filter(r => PR.tab === 'all' || r.conf === PR.tab);
const prShownKeys = () => PR.area === 'match' ? prMatchRows().filter(r => !PR.done[r.id]).map(r => 'm' + r.id) : prIssueRows().rows.map(r => r.ikey);
const prPicked = () => prIssueRows().rows.filter(r => PR.picked.has(r.ikey));
const prTargets = () => { const p = prPicked(); return p.length ? p : prIssueRows().rows; };
const pickBox = (key, label) => `<input type="checkbox" class="pr-pick" data-pick="${esc(key)}" aria-label="Select ${esc(label)}"${PR.picked?.has(key) ? ' checked' : ''}>`;
// duplicates: the entries a batch removal takes out. The copy marked Keep and copies that cannot be compared stay.
const extraIds = (r, alsoSame) => (r.sub === 'same' || r.sub === 'lower') && r.files.some(f => f.verdict === 'keep')
  ? r.files.filter(f => f.verdict === 'lower' || (alsoSame && f.verdict === 'same')).map(f => f.id) : [];
const copyNames = r => r.sub === 'copies' ? r.files.filter(f => f.paths?.length > 1).flatMap(f => f.paths.slice(1))
  : r.sub !== 'mixed' ? r.files.filter(f => f.verdict === 'lower' || f.verdict === 'same').flatMap(f => f.paths?.length ? f.paths : [f.raw]) : [];
function batchData() {
  const area = PR.area, sub = prSub(), out = [];
  const add = (act, label, list, cls = 'btn outline') => { if (list.length) out.push({ act, label: `${label} (${list.length.toLocaleString()})`, list, cls }); };
  if (area === 'match') {
    add('accept', 'Looks right', prMatchRows().filter(r => PR.picked.has('m' + r.id) && !PR.done[r.id] && r.current), 'btn');
    return out;
  }
  const targets = prTargets();
  if (area === 'dupes') {
    const same = sub === 'same';
    add('extra', same ? 'Remove extra copies from list' : 'Remove lower-quality copies from list', targets.flatMap(r => extraIds(r, same)), 'btn danger');
    add('names', 'Copy names to remove', [...new Set(targets.flatMap(copyNames))]);
  }
  if (area === 'quality' && sub === 'lowq') add('wish', 'Add to wishlist', targets, 'btn');
  add('better', 'Use the other title', targets.filter(r => r.better), 'btn');
  add('ignore', 'Ignore', targets.filter(r => !r.ignored), 'btn ghost');
  add('restore', 'Restore', targets.filter(r => r.ignored), 'btn ghost');
  if (sub !== 'novideo') add('remove', 'Remove selected from list', prPicked().flatMap(r => r.junk_ids || r.files.map(f => f.id)), 'btn danger-soft');
  return out;
}
function batchInner() {
  const keys = prShownKeys(), n = keys.filter(k => PR.picked.has(k)).length;
  if (!keys.length) return '';
  return `<label class="check"><input type="checkbox" id="pr-all"${n === keys.length ? ' checked' : ''}><span>${n ? `${n.toLocaleString()} selected` : 'Select all'}</span></label>
    ${batchData().map(b => `<button type="button" class="${b.cls} small" data-batch="${b.act}">${b.label}</button>`).join('')}`;
}
const batchBar = () => `<div class="btns pr-batch" style="margin-bottom:10px;align-items:center;flex-wrap:wrap">${batchInner()}</div>`;
// a tick changes only the bar and the boxes, so the list stays where it is
function batchRefresh() {
  const bar = $('.pr-batch'); if (bar) bar.innerHTML = batchInner();
  $$('[data-pick]').forEach(c => { c.checked = PR.picked.has(c.dataset.pick); });
  const all = $('#pr-rmall'), p = prPicked().length;
  if (all) all.textContent = p ? `Remove selected from list (${p.toLocaleString()})` : `Remove all ${prIssueRows().rows.length.toLocaleString()} from list`;
}
async function reloadProblems() {
  [PR.iss, PR.rows] = await Promise.all([api('/api/issues'), api('/api/problems')]);
  if ($('#dlg').dataset.mode === 'problems') probList();
  poll();
}
async function batchRun(act) {
  const b = batchData().find(x => x.act === act); if (!b) return;
  const n = b.list.length.toLocaleString();
  if (act === 'names') return toast(await copyText(b.list.join('\n')) ? `Copied ${n} file names` : 'Could not copy', 'ok');
  if (act === 'wish') return wishAdd(b.list.map(r => ({ title: r.title, year: r.year, tconst: r.tt ? +r.tt.slice(2) : null, source: 'Upgrade', note: r.note })));
  if (act === 'extra' || act === 'remove') {
    const ids = [...new Set(b.list)];
    await removeFromList(ids, () => { reloadProblems(); }, () => { prDropFiles(ids); probList(); });
    return;
  }
  const ask = {
    accept: [`Confirm the current match of ${n} files?`, 'Their matches are kept as yours and updates do not change them.', 'Looks right'],
    better: [`Change the match of ${n} movies?`, 'Each one gets the other IMDb title shown in its row, and its details are fetched.', 'Use the other title'],
    ignore: [`Ignore ${n} rows?`, 'They leave this list until their files change. Show ignored brings them back.', 'Ignore'],
    restore: [`Restore ${n} rows?`, 'They show in this list again.', 'Restore'],
  }[act];
  if (!await confirmBox({ title: ask[0], text: ask[1], ok: ask[2] })) return;
  $$('.pr-batch button').forEach(x => { x.disabled = true; });
  try {
    for (const r of b.list) {
      if (act === 'accept') { await api('/api/accept/' + r.id, {}); PR.done[r.id] = 'Confirmed'; }
      else if (act === 'better') await api('/api/revise', { ids: r.files.map(f => f.id), imdb: r.better });
      else await api('/api/issue/dismiss', { ikey: r.ikey, undo: act === 'restore' });
    }
    PR.picked.clear();
  } catch (e) { toast(String(e.message || e), 'err'); }
  await reloadProblems();
  if (act === 'better' || act === 'accept') load(true);
}

function probList() {
  const top = $('#dlg').scrollTop;
  const area = PR.area;
  const tab = area + '/' + (area === 'match' ? PR.tab : prSub());
  if (PR.pickedFor !== tab) { PR.picked = new Set(); PR.pickedFor = tab; }  // another tab: nothing stays ticked
  $('#dlg').innerHTML = `${closeBtn}<div class="pad">
    <h2 id="dlg-title" dir="auto">${tr('Problems')}</h2>
    <div class="stabs" role="tablist" aria-label="Kinds of problems">${PR_AREAS.map(([k, l]) => `<button type="button" role="tab" aria-selected="${area === k}" tabindex="${area === k ? 0 : -1}" data-parea="${k}">${tr(l)}<span class="n" aria-label="${prCount(k)} items">${prCount(k).toLocaleString()}</span></button>`).join('')}</div>
    ${area === 'match' ? probMatching() : probIssues()}
    ${PR.hasFolders ? '' : '<p class="pr-help">Your movie folder is not set, so only your list is checked. Set it in Settings → General to also find folders with no movie.</p>'}
    <div class="bar-actions"><button type="button" class="btn outline" id="pr-rescan" title="Read your list files and movie folders again and rebuild this list">Check again</button><span class="grow">${area === 'match' ? 'Fixes are saved right away and never overwritten by updates.'  : area === 'other' && PR.sub.other === 'novideo' ? 'Removing only hides a title in the library. Your list files and folders are not changed.' : 'Nothing here changes your files. Ignored items stay ignored until their files change.'}</span>
      ${area === 'match' ? '<a class="btn ghost" href="/api/problems.csv" data-csv="MovieShelf problems.csv">Export list (CSV)</a>'  : `<a class="btn ghost" href="/api/issues.csv?kind=${prIssueRows().kind}${PR.area === 'dupes' ? '&sub=' + prSub() : ''}" data-csv="MovieShelf problems ${prIssueRows().kind}.csv">Export list (CSV)</a>`}</div>
  </div>`;
  $('#dlg').scrollTop = top;
}

function probDone(fid, msg) {
  PR.done[fid] = msg;
  const row = $(`[data-prow="${fid}"]`);
  if (!row) return;
  row.classList.add('done');
  $('.fixbox', row)?.remove();
  $$('button', row).forEach(b => b.disabled = true);
  row.querySelector('div').insertAdjacentHTML('beforeend', `<div class="im" role="status" style="color:var(--good)">${esc(msg)}</div>`);
}

async function copyText(text) {
  try { await navigator.clipboard.writeText(text); return true; } catch { }
  const ta = Object.assign(document.createElement('textarea'), { value: text });
  document.body.append(ta); ta.select();
  const ok = document.execCommand('copy'); ta.remove();
  return ok;
}

// ---------------- job polling ----------------
let IMDB_WAIT = false, LAST_JOB = null, lastLoad = 0, pollTimer, wasRunning = null, dismissedErr = localStorage.getItem('dismissedErr');
// Settings → Maintenance → People: the counts follow a running scan (at most every 3 seconds, and once when the job ends)
const PSCOPES = [['directors', 'Directors and writers'], ['main', 'Directors, writers and the first five actors'], ['all', 'Everyone with a credit (slow: tens of thousands)']];
const peopleCount = pe => `${pe.fetched.toLocaleString()} profiles fetched so far (${pe.photos.toLocaleString()} with a photo).`;
let PE_AT = 0, PE_BUSY = false;
async function refreshPeople() {
  if (PE_BUSY || !$('#s-pscope')) return;
  PE_BUSY = true; PE_AT = Date.now();
  try {
    const pe = await api('/api/people/status');
    const sel = $('#s-pscope'), cnt = $('#s-pcount');
    if (cnt) cnt.textContent = peopleCount(pe);
    if (sel) [...sel.options].forEach(o => { const l = PSCOPES.find(x => x[0] === o.value); if (l) o.textContent = `${l[1]} (${(pe.todo[o.value] || 0).toLocaleString()} to fetch)`; });
  } catch { } finally { PE_BUSY = false; }
}

// Starts an update. The IMDb data is about 2 GB, so it is downloaded only after a yes: the connection may be metered.
async function startUpdate(force = false) {
  let r = await api('/api/update', { force_download: force });
  if (!r.need_download) return r;
  const yes = await confirmBox({ title: tr(force ? 'Download all IMDb data again?' : 'Download the movie data?'), text: tr('MovieShelf needs IMDb’s data: about 2 GB. If your internet is metered or has a data limit, wait until you are on another connection.'), ok: tr('Download') });
  if (yes) return api('/api/update', { force_download: force, allow_download: true });
  return r.index && !force ? api('/api/update', { offline: true }) : null;   // the local part needs no download
}

async function poll() {
  clearTimeout(pollTimer);  // poll() may be called early after an action: keep a single loop
  try {
    const st = await api('/api/status');
    const j = st.job;
    LAST_JOB = j;
    const wait = !!st.settings?.imdb_later || !!st.needs_download;   // the first-run steps put the IMDb download off: the empty screen offers Update
    if (wait !== IMDB_WAIT) { IMDB_WAIT = wait; if (!ALL.length) render(0); }
    if (j.error && j.error !== CRASH_SEEN) { CRASH_SEEN = j.error; checkCrash(); }   // a job failed unexpectedly: offer to report it
    AI_READY = !!st.ai_ready;
    showUpdate(st.update);
    if (!st.first_run && st.settings && !st.settings.intro_seen && !INTRO_SHOWN && $('#modal').classList.contains('hidden')) openIntro(0);
    if ((st.settings?.title_lang || '') !== TITLE_LANG) {  // Show titles in changed (here or in the other app)
      TITLE_LANG = st.settings?.title_lang || '';
      ALL.forEach(m => { m.dt = shownTitle(m); });
      if (ALL.length) apply(1);
    }
    if (!ALL.length && !j.running && j.error) render(0);  // the empty screen explains what to do
    const el = $('#job');
    const showErr = j.error && !j.running && j.error !== dismissedErr;
    if (j.running || showErr) {
      el.classList.remove('hidden');
      el.classList.toggle('err', !!showErr);
      $('.bar', el).classList.toggle('hidden', !!showErr);
      $('.bar i', el).style.width = j.total ? `${Math.min(100, j.done / j.total * 100)}%` : '5%';
      $('.msg', el).textContent = showErr ? `The last update stopped: ${j.error}` : j.stopping ? 'Stopping…' : `${j.stage}${j.total ? ` — ${j.stage === 'Copying files' ? `${fmtSize(j.done) || '0 MB'} / ${fmtSize(j.total)}` : `${j.done.toLocaleString()} / ${j.total.toLocaleString()}`}` : ''}`;
      $('#jobStop').classList.toggle('hidden', !!showErr || !j.stoppable || j.stopping);
      $('#jobX').classList.toggle('hidden', !showErr);
      $('#jobLog').classList.toggle('hidden', !showErr);
    } else el.classList.add('hidden');
    if (wasRunning && !j.running && !QUIET) j.error ? toast('Update stopped with an error. See the log in Settings.', 'err') : toast(j.stopped ? 'Update stopped' : 'Update finished');
    if (wasRunning && !j.running && PR.recheck && $('#dlg').dataset.mode === 'problems') { PR.recheck = false; await load(true); openProblems(); }
    if ($('#s-pscope') && ((j.running && /people/i.test(j.stage || '') && Date.now() - PE_AT > 3000) || (wasRunning && !j.running))) refreshPeople();
    wasRunning = j.running;
    const log = $('#s-log'); if (log && j.log?.length) log.textContent = j.log.join('\n');
    const pc = st.stats.problems + (st.stats.duplicates || 0) + (st.stats.novideo || 0);
    $('#probCount').textContent = pc > 999 ? '999+' : pc;
    $('#probCount').classList.toggle('hidden', !pc);
    $('#wishCount').textContent = st.stats.wishlist > 99 ? '99+' : st.stats.wishlist;
    $('#wishCount').classList.toggle('hidden', !st.stats.wishlist);
    $('#probBtn').setAttribute('aria-label', `Problems: ${pc} to look at`);
    if (st.version !== version) {
      // during long jobs reload at most every 20s so scrolling isn't disturbed
      if (!j.running || Date.now() - lastLoad > 20000) { lastLoad = Date.now(); await load(true); }
    }
    pollTimer = setTimeout(poll, j.running ? 1500 : 4000);
  } catch { pollTimer = setTimeout(poll, 5000); }
}
$('#jobX').addEventListener('click', () => {
  dismissedErr = $('#job .msg').textContent.replace('The last update stopped: ', '');
  try { localStorage.setItem('dismissedErr', dismissedErr); } catch { }
  $('#job').classList.add('hidden');
});
$('#jobLog').addEventListener('click', () => openSettings('log'));
$('#jobStop').addEventListener('click', async () => {
  $('#jobStop').classList.add('hidden');
  await api('/api/job/stop', {});
  poll();
});

// ---------------- events ----------------
let qTimer;
$('#q').addEventListener('input', e => { clearTimeout(qTimer); qTimer = setTimeout(() => { F.q = e.target.value; apply(); }, 120); });
function setView(v) { viewMode = v; $$('#view button').forEach(b => { b.classList.toggle('on', b.dataset.v === v); b.setAttribute('aria-pressed', b.dataset.v === v); }); }
$('#view').addEventListener('click', e => { const b = e.target.closest('[data-v]'); if (!b) return; setView(b.dataset.v); localStorage.setItem('view', viewMode); render(); });
$('#side').addEventListener('click', e => {
  const c = e.target.closest('.chip'); if (!c) return;
  const set = F[c.dataset.k], v = c.dataset.v;
  set.has(v) ? set.delete(v) : set.add(v);
  c.classList.toggle('on', set.has(v));
  c.setAttribute('aria-pressed', set.has(v));
  apply();
});
function toggleSide(open) {
  $('#side').classList.toggle('open', open);
  $('#scrim').classList.toggle('hidden', !open);
  if (open) $('#side button, #side input')?.focus();
}
$('#sideBtn').addEventListener('click', () => {
  if (matchMedia('(max-width: 900px)').matches) return toggleSide(!$('#side').classList.contains('open'));
  const hide = !$('.layout').classList.toggle('side-off');
  $('#sideBtn').setAttribute('aria-pressed', hide);
  try { localStorage.setItem('sideOff', hide ? '' : '1'); } catch (e) { }
});
try { if (localStorage.getItem('sideOff')) { $('.layout').classList.add('side-off'); $('#sideBtn').setAttribute('aria-pressed', false); } } catch (e) { }
$('#scrim').addEventListener('click', () => toggleSide(false));
$('#yMin').addEventListener('change', e => { F.yMin = +e.target.value || null; apply(); });
$('#yMax').addEventListener('change', e => { F.yMax = +e.target.value || null; apply(); });
// the label and the filled part of a track with two thumbs
function rangeLbl([k, lo, hi, top, show]) {
  const a = F[lo], z = F[hi];
  $('#' + k + 'Lbl').textContent = a && z ? `${show(a)} – ${show(z)}` : a ? `≥ ${show(a)}` : z ? `≤ ${show(z)}` : tr('any');
  const rr = $('#rr-' + k);
  rr.style.setProperty('--lo', (+$('#' + lo).value / top * 100) + '%'); rr.style.setProperty('--hi', (+$('#' + hi).value / top * 100) + '%');
}
// the thumbs and labels show F (a restored view, a reset, a removed tag)
function rangesSync() {
  for (const r of RANGES) { $('#' + r[1]).value = F[r[1]]; $('#' + r[2]).value = F[r[2]] || r[3]; rangeLbl(r); }
}
// the highest cannot be below the lowest: the thumb that was not moved follows
function rangeMoved(r, moved) {
  const [, lo, hi, top] = r;
  let a = +$('#' + lo).value, z = +$('#' + hi).value;
  if (z < a) { if (moved === hi) { a = z; $('#' + lo).value = a; } else { z = a; $('#' + hi).value = z; } }
  F[lo] = a; F[hi] = z >= top ? 0 : z;
  rangeLbl(r);
  apply();
}
for (const r of RANGES) for (const id of [r[1], r[2]]) $('#' + id).addEventListener('input', () => rangeMoved(r, id));
$('#f-country').addEventListener('change', e => { F.country = e.target.value; apply(); });
$('#f-lang').addEventListener('change', e => { F.lang = e.target.value; apply(); });
function resetFilters() {
  for (const k of ['status', 'genre', 'decade', 'runtime', 'res', 'src', 'tech', 'type']) F[k].clear();
  Object.assign(F, { q: '', yMin: null, yMax: null, rMin: 0, rMax: 0, vMin: 0, vMax: 0, rtMin: 0, rtMax: 0, mcMin: 0, mcMax: 0, country: '', lang: '', person: null });
  $('#q').value = ''; $('#yMin').value = ''; $('#yMax').value = ''; rangesSync();
  buildFacets(); apply();
}
$('#reset').addEventListener('click', resetFilters);
$('#kind').addEventListener('click', e => {
  const b = e.target.closest('[data-kind]');
  if (!b || b.dataset.kind === KIND) return;
  KIND = b.dataset.kind;
  try { localStorage.setItem('kind', KIND); } catch { }
  buildFacets(); apply();
});
$('#empty').addEventListener('click', e => {
  if (e.target.id === 'emptyReset') resetFilters();
  if (e.target.id === 'emptySettings') openSettings('general');
  if (e.target.id === 'emptyLoad') openLoad();
  if (e.target.id === 'emptyUpdate') startUpdate().then(r => { if (!r) return; IMDB_WAIT = false; render(0); poll(); });
  if (e.target.closest('[data-emptyhelp]')) openHelp('welcome');
});
$('#active').addEventListener('click', e => {
  const k = e.target.closest('[data-rm]')?.dataset.rm; if (!k) return;
  if (k.startsWith('q:')) { F.q = F.q.replace(k.slice(2), '').replace(/\s+/g, ' ').trim(); $('#q').value = F.q; return apply(); }
  if (k === 'person') F.person = null;
  else if (k === 'year') { F.yMin = F.yMax = null; $('#yMin').value = $('#yMax').value = ''; }
  else if (RANGES.some(r => r[1] === k || r[2] === k)) { F[k] = 0; rangesSync(); }
  else if (k === 'country' || k === 'lang') F[k] = '';
  else { const [kk, ...v] = k.split(':'); F[kk].delete(v.join(':')); }
  buildFacets(); apply();
});
const openFromList = el => {
  if (SELMODE) return selClick(el); if (window.innerWidth <= 900) toggleSide(false); openMovie(ALL[+el.dataset.i]); };
document.addEventListener('click', e => {
  const gh = e.target.closest('.grp button, .grp-row button');
  if (gh) return toggleGroup(gh.closest('[data-g]').dataset.g);
  const card = e.target.closest('.card, tr[data-i]');
  if (card && !e.target.closest('.modal')) return SELMODE ? selClick(card, e) : openFromList(card);
});
document.addEventListener('keydown', e => {
  if ((e.key === 'Enter' || e.key === ' ') && e.target.matches?.('.card, tr[data-i]')) { e.preventDefault(); SELMODE ? selClick(e.target, e) : openFromList(e.target); }
});
$('#table thead').addEventListener('click', e => {
  const th = e.target.closest('th[data-sort]'); if (!th) return;
  const v = th.dataset.sort;
  if (v === $('#sort').value) REV = !REV;  // second click on the same column: other direction
  else { $('#sort').value = v; REV = false; }
  saveSort(); apply();
});
$('#scroll').addEventListener('scroll', () => $('#toTop').classList.toggle('hidden', $('#scroll').scrollTop < 1500), { passive: true });
$('#toTop').addEventListener('click', () => {
  $('#scroll').scrollTo({ top: 0, behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' });
  $('#q').focus({ preventScroll: true });
});
$('#random').addEventListener('click', openWatchNext);
$('#statsBtn').addEventListener('click', openStats);
$('#wishBtn').addEventListener('click', openWishlist);
$('#collBtn').addEventListener('click', openCollections);
$('#exportBtn').addEventListener('click', openExport);
$('#checkBtn').addEventListener('click', openCheck);
$('#loadBtn').addEventListener('click', openLoad);
$('#addBtn').addEventListener('click', openAdd);
$('#aiBtn').addEventListener('click', openAiSearch);
$('#probBtn').addEventListener('click', openProblems);
$('#settingsBtn').addEventListener('click', () => openSettings());

// ---------------- dialog clicks: one handler per dialog (#dlg.dataset.mode) ----------------
// "Fix match" boxes appear in the movie details and in the problem list
async function fixClick(t, onSaved) {
  if (t.dataset.fix) { openFix(+t.dataset.fix); return true; }
  if (t.dataset.fgo) { openFix(+t.dataset.fgo, $(`[data-fq="${t.dataset.fgo}"]`).value); return true; }
  if (t.dataset.use !== undefined && t.dataset.f) {
    if (!t.dataset.use && !await confirmBox({ title: 'Mark as not on IMDb?', text: 'This file keeps no IMDb data (no poster, cast or ratings). You can fix it again later.', ok: 'Mark as not on IMDb' })) return true;
    t.disabled = true; t.textContent = 'Saving…';
    const imdb = t.dataset.use ? 'tt' + String(t.dataset.use).replace(/^tt/, '') : '';
    const revise = t.dataset.use ? t.closest('[data-fixbox]')?.dataset.revise : '';
    if (revise) await api('/api/revise', { ids: revise.split(',').map(Number), imdb });
    else await api('/api/match/' + t.dataset.f, { imdb });
    onSaved(t);
    return true;
  }
  return false;
}

async function testKey(kind, okMsg) {
  const key = $(`#s-${kind}`).value.trim(); if (!key) return;
  const msg = $(`#s-${kind}-msg`);
  msg.textContent = 'Testing…';
  const r = await api(`/api/${kind}/test`, { key });
  if (r.ok) { await api('/api/settings', { [`${kind}_key`]: key }); msg.textContent = okMsg; toast('Key saved'); $(`#s-${kind}`).value = ''; }
  else msg.textContent = 'Key rejected' + (r.error ? ': ' + r.error : '');
}

const DIALOG_CLICKS = {
  async help(t) {
    if (t.dataset.hlang !== undefined) return setLang(isFa() ? 'en' : 'fa');
  },

  async wn(t) {
    if (t.id === 'wn-shuffle') return wnView(true);
    if (t.dataset.wopen) { const m = ALL.find(x => x.k === t.dataset.wopen); if (m) { closeModal(); openMovie(m); } return; }
    if (t.dataset.wseen) {
      const m = ALL.find(x => x.k === t.dataset.wseen);
      await setUser(m, { watched: 1 });
      WN.picks = WN.picks.filter(x => x !== m); toast(`Marked watched: ${m.en || m.title}`);
      if (WN.unwatched && wnPool().length > WN.picks.length) { const more = wnPool().filter(x => !WN.picks.includes(x)); if (more.length) WN.picks.push(more[Math.floor(Math.random() * more.length)]); }
      wnView(false); buildFacets();
    }
  },

  async movie(t, e) {
    const faRowEl = t.closest?.('.farow');
    if (faRowEl) {
      const m = ALL.find(x => x.k === $('#dlg').dataset.k), tc = +faRowEl.dataset.tc;
      if (t.dataset.faEdit !== undefined) return faEdit(faRowEl, m);
      if (t.dataset.faCancel !== undefined) { faRowEl.outerHTML = faRow(m); return; }
      const send = async title => { await api('/api/fatitle', { tconst: tc, title }); toast('Persian title saved'); await load(true); const m2 = ALL.find(x => x.k === m.k); if (m2) openMovie(m2); };
      if (t.dataset.faSave !== undefined) return send($('.fa-in', faRowEl).value);
      if (t.dataset.faReset !== undefined) return send(null);
    }
    if (t.dataset.reveal) return reveal(t.dataset.reveal);
    if (t.dataset.rm) return removeFromList([+t.dataset.rm], () => closeModal());
    if (t.dataset.rmall) { const mv = ALL.find(x => x.k === $('#dlg').dataset.k); return mv && removeFromList(mv.files.map(f => f.id), () => closeModal()); }
    if (await posterClick(t, async () => { const k = $('#dlg').dataset.k; await load(true); const m2 = ALL.find(x => x.k === k); if (m2) openMovie(m2); })) return;
    const m = ALL.find(x => x.k === $('#dlg').dataset.k);
    const p = t.closest('[data-pid]');
    if (p) { PERSON_FROM = $('#dlg').dataset.k; return openPerson(+p.dataset.pid, p.dataset.pname); }
    if (t.dataset.genre) { F.genre.clear(); F.genre.add(t.dataset.genre); closeModal(); buildFacets(); apply(); return; }
    if (t.dataset.search) { e.preventDefault(); $('#q').value = F.q = t.dataset.search; closeModal(); apply(); return; }
    if (t.dataset.u && m) { const v = m[t.dataset.u] ? 0 : 1; t.classList.toggle('on', !!v); t.setAttribute('aria-pressed', !!v); await setUser(m, { [t.dataset.u]: v }); buildFacets(); return; }
    if (t.dataset.r && m) {
      const v = m.myrating === +t.dataset.r ? null : +t.dataset.r;
      $$('.myr button').forEach((s, i) => { s.classList.toggle('on', v > i); s.setAttribute('aria-pressed', v === i + 1); });
      $('.myr .lbl').textContent = v ? v + '/10' : 'My rating';
      await setUser(m, { myrating: v }); return;
    }
    if (t.dataset.trl) return showTr(t.dataset.trl);
    if (t.dataset.tr) {  // Translate: plot and tagline in the language set in Settings -> AI (kept, so a second look is instant)
      const out = $('#tr-out'), again = !out.hidden;
      t.disabled = true; $('#tr-msg').textContent = tr('Translating…');
      const r = await api('/api/ai/translate/' + t.dataset.tr, { again });
      t.disabled = false;
      if (r.error) { $('#tr-msg').textContent = r.error; return; }
      $('#tr-msg').textContent = '';
      out.textContent = [r.tagline, r.plot].filter(Boolean).join('\n\n');
      out.style.whiteSpace = 'pre-line';
      out.hidden = false;
      t.textContent = tr('Translate again');
      if (m) savedTr(m);
      return;
    }
    if (t.dataset.revise !== undefined && m) {  // Revise: the Fix match box of the first file; its choice goes to every file of the movie
      const first = m.files[0].id;
      await openFix(first);
      const bx = $(`[data-fixbox="${first}"]`);
      bx.dataset.revise = m.files.map(f => f.id).join(',');
      bx.scrollIntoView({ block: 'center' });
      return;
    }
    await fixClick(t, b => { closeModal(); toast(b.dataset.use ? 'Match saved' : 'Marked as not on IMDb'); setTimeout(() => load(true), 1200); });
  },

  async addmovie(t) { if (t.id === 'am-go') await addMovie(); },

  async intro(t) {
    const step = +$('#dlg').dataset.step, a = t.dataset.intro;
    if (a === 'next') return openIntro(step + 1);
    if (a === 'back') return openIntro(step - 1);
    if (a === 'skip' || a === 'done') return introDone();
  },

  async aisearch(t) {
    if (t.id === 'ai-go') await aiSearchGo();
    if (t.id === 'ai-img') $('#ai-file').click();
    if (t.id === 'ai-set') openSettings('ai');
  },

  stats(t) {
    const sf = t.closest('[data-sf]'); if (sf) { resetFilters(); F[sf.dataset.sf].add(sf.dataset.sv); closeModal(); buildFacets(); apply(); return; }
    const sp = t.closest('[data-sp]'); if (sp) { PERSON_FROM = null; return openPerson(+sp.dataset.sp, sp.dataset.spn); }
    const sc = t.closest('[data-sc]'); if (sc) { F.country = sc.dataset.sc; closeModal(); buildFacets(); apply(); }
  },

  async wish(t) {
    if (t.dataset.wtab) { WTAB = t.dataset.wtab; return wishView(); }
    if (t.id === 'w-add') return wishAddFromInput();
    if (t.dataset.wset) { await api('/api/wishlist/set', { id: +t.dataset.wset, status: t.dataset.st }); WISH = await api('/api/wishlist'); wishView(); return poll(); }
    if (t.dataset.wdel) { await api('/api/wishlist/set', { id: +t.dataset.wdel, delete: true }); WISH = await api('/api/wishlist'); wishView(); return poll(); }
    if (t.dataset.wcopy !== undefined) { const w = WISH.filter(x => x.status === 'wanted'); return toast(w.length && await copyText(wishText(w)) ? `Copied ${w.length} titles` : 'Nothing to copy', w.length ? 'ok' : 'info'); }
    if (t.dataset.wsave) {
      const w = WISH.filter(x => x.status === 'wanted');
      if (t.dataset.wsave === 'txt') return stash('MovieShelf wishlist.txt', wishText(w) + '\n');
      const q = v => '"' + String(v ?? '').replace(/"/g, '""') + '"';
      return stash('MovieShelf wishlist.csv', 'Title,Year,Status,Source,Note,Added\r\n' + WISH.map(x => [x.title, x.year, x.status, x.source, x.note, x.added].map(q).join(',')).join('\r\n') + '\r\n');
    }
  },

  async coll(t) {
    if (t.dataset.ctab) { CTAB = t.dataset.ctab; return collView(); }
    if (t.id === 'c-fetch') { await api('/api/collections/fetch', {}); toast('Checking collections on TMDB…', 'info'); closeModal(); return poll(); }
    if (t.dataset.copen) { const m = ALL.find(x => x.k === t.dataset.copen); if (m) { closeModal(); openMovie(m); } return; }
    if (t.dataset.csearch) { closeModal(); resetFilters(); $('#q').value = F.q = `collection:"${t.dataset.csearch}"`; return apply(); }
    if (t.dataset.cwish) {
      const c = COLL.collections[+t.dataset.cwish];
      return wishAdd(c.missing.map(m => ({ title: m.title, year: m.year, source: 'Collection', note: c.name })));
    }
  },

  async rename(t) {
    if (t.dataset.rnadd) { const i = $('#rn-pattern'); i.value = i.value + t.dataset.rnadd; return i.focus(); }
    const pattern = $('#rn-pattern')?.value.trim(), box = $('#rn-folder');
    if (t.dataset.rnall !== undefined) { RN.folder = ''; RN.keys = null; return openRename(pattern); }
    if (box) RN.folder = box.value.trim();
    if (t.dataset.rnpreview !== undefined) return openRename(pattern);
    const report = (r, what) => r.error ? r.error : `${r.done.toLocaleString()} ${what}${r.failed.length ? `. ${r.failed.length} could not be renamed:\n${r.failed.slice(0, 5).join('\n')}` : ''}`;
    if (t.dataset.rnapply !== undefined) {
      if (!await confirmBox({ title: `Rename ${RN.todo.toLocaleString()} items on your disk?`, text: 'The files and folders get the new names shown in the list. A name that is already taken is skipped. You can undo it afterwards.', ok: 'Rename' })) return;
      const r = await api('/api/rename-plan/apply', rnBody({ pattern, expect: RN.todo }));
      await load(true);
      return openRename(pattern, report(r, 'renamed'));
    }
    if (t.dataset.rnundo !== undefined) {
      if (!await confirmBox({ title: 'Undo the last rename?', text: 'The files and folders get their old names back.', ok: 'Undo rename' })) return;
      const r = await api('/api/rename-plan/undo', {});
      await load(true);
      return openRename(pattern, report(r, 'got their old names back'));
    }
    if (t.dataset.rnreset !== undefined) return openRename('{title} ({year}) [{res} {src}]');
    if (t.dataset.rplan) { const r = await api('/api/rename-plan/file', rnBody({ kind: t.dataset.rplan, pattern })); return deliver(r); }
  },

  async export(t) {
    if (t.id === 'ex-go') return exGo(t);
    const info = key => EXCOLS.find(x => x.key === key);
    if (t.dataset.expreset) { const k = t.dataset.expreset; $$('#ex [data-excol]').forEach(c => { c.checked = k === 'all' || (k === 'essential' && info(c.dataset.excol).default); }); return exUpdate(); }
    if (t.dataset.exgrp) { const boxes = $$('#ex [data-excol]').filter(c => info(c.dataset.excol).group === t.dataset.exgrp); const all = boxes.every(c => c.checked); boxes.forEach(c => { c.checked = !all; }); return exUpdate(); }
  },

  async settings(t) {
    if (t.dataset.act === 'export') return openExport();
    if (t.id === 's-media-add') { const p = await pickNative('folder'); if (p) { const a = $('#s-media'); a.value = (a.value.trim() ? a.value.trim() + '\n' : '') + p; return saveFolders(); } else if (p === undefined) $('#s-media').focus(); return; }
    if (t.id === 's-probe-now') { await api('/api/probe/start', {}); toast('Reading the files with ffprobe…', 'info'); return poll(); }
    if (t.dataset.act === 'peoplescan') { const r = await api('/api/people/scan', { scope: $('#s-pscope').value }); toast(r.started ? 'Scanning people… progress shows at the top.' : 'Queued: it runs after the current job.', 'info'); return poll(); }
    if (t.dataset.act === 'renameplan') { RN.keys = null; return openRename(); }
    if (t.dataset.act === 'fullsave') return openFullSave();
    if (t.dataset.act === 'fullload') return openFullLoad();
    if (t.dataset.act === 'backup') return deliver(await api('/api/backup/make', {}));
    if (t.dataset.act === 'import') return $('#s-import').click();
    if (t.dataset.act === 'restorebk') {
      if (!await confirmBox({ title: 'Restore this backup?', text: 'Favorites, ratings, notes, views and list names from the backup are merged into your library. Nothing is deleted. Names missing from your lists are written back to a list file.', ok: 'Restore' })) return;
      const r = await api('/api/backup/import', { name: $('#s-bk').value });
      if (r.error) return toast(r.error, 'err');
      toast(r.restored?.lists ? `Backup restored. ${r.restored.lists} list names came back.` : 'Backup restored'); await loadViews(); poll(); return setTimeout(() => load(true), 800);
    }
    if (t.dataset.stab) {
      STAB = t.dataset.stab;
      $$('[data-stab]').forEach(b => { const on = b.dataset.stab === STAB; b.setAttribute('aria-selected', on); b.tabIndex = on ? 0 : -1; });
      $$('.spane').forEach(p => { p.hidden = p.id !== 'sp-' + STAB; });
      return;
    }
    if (t.dataset.pref) return setPref(t.dataset.pref, t.dataset.val);
    if (await aiClick(t)) return;
    if (t.id === 's-upd-check') {
      t.disabled = true; $('#s-upd-info').textContent = tr('Asking GitHub…');
      const u = await api('/api/update?force=1');
      t.disabled = false;
      $('#s-upd-info').textContent = u.error || updText(u);
      showUpdate(u, true);
      return;
    }
    if (t.id === 's-upd-apply') return updApply(t);
    if (t.id === 's-intro') return openIntro(0);
    if (t.id === 's-tmdb-save') return testKey('tmdb', 'Key works and is saved. Click “Scan list & update” to fetch details.');
    if (t.id === 's-omdb-save') return testKey('omdb', 'Key works and is saved. Click “Update RT & Metacritic now”.');
    if (t.dataset.act) {
      const url = { update: '/api/update', posters: '/api/posters', rematch: '/api/rematch', refresh: '/api/update', ratings: '/api/ratings', scores: '/api/scores' }[t.dataset.act];
      if (t.dataset.act === 'rematch' && !await confirmBox({ title: 'Re-match everything?', text: 'Every automatically matched file is matched again. Matches you set yourself are kept. This takes a few minutes.', ok: 'Re-match' })) return;
      const r = url === '/api/update' ? await startUpdate(t.dataset.act === 'refresh') : await api(url, {});
      if (!r) return;
      toast(r.started ? `${t.textContent.trim()}: started` : `${t.textContent.trim()}: queued, runs after the current job`, 'info');
      poll();
    }
  },

  loadlist: t => llClick(t),

  async check(t) {
    if (t.dataset.ck === 'file') {
      const path = await pickNative('file');
      if (path) ckStart({ path }); else if (path === undefined) $('#ck-file').click();
      return;
    }
    if (t.dataset.ck === 'folder') {
      const path = await pickNative('folder');
      if (path) ckStart({ path });
      else if (path === undefined) { $('#ck-path').focus(); ckMsg('Type the folder path (for example D:\\Movies) and press Check.'); }
      return;
    }
    if (t.id === 'ck-go') { const v = $('#ck-path').value.trim(); if (v) ckStart({ path: v }); else $('#ck-path').focus(); return; }
    if (t.id === 'ck-paste') { const v = $('#ck-text').value.trim(); if (v) ckStart({ text: v, name: 'pasted list' }); else $('#ck-text').focus(); return; }
    if (t.id === 'ck-wish') {
      const items = [...CK.sel].map(i => CK.res.items[i]).filter(it => ['new', 'better', 'version'].includes(it.status))
        .map(it => ({ title: it.imdb?.title || it.raw, year: it.imdb?.year || null, tconst: it.tconst || null, source: 'List check', note: CK_STATUS[it.status][0] }));
      return items.length ? wishAdd(items) : toast('Select movies that are new or better quality first', 'info');
    }
    if (t.id === 'ck-again') { CK.res = null; return ckPickView(); }
    if (t.dataset.cktab) { CK.tab = t.dataset.cktab; CK.shown = 200; return ckResults(); }
    if (t.id === 'ck-more') { CK.shown += 300; return ckResults(); }
    if (t.dataset.ckall !== undefined) { ckVisible().forEach(({ it, i }) => t.dataset.ckall === '1' && ckAddable(it) ? CK.sel.add(i) : CK.sel.delete(i)); return ckResults(); }
    if (t.id === 'ck-add') return ckAdd(t);
  },

  async problems(t) {
    if (t.dataset.batch) return batchRun(t.dataset.batch);
    if (t.dataset.parea) { PR.area = t.dataset.parea; PR.shown = 100; return probList(); }
    if (t.dataset.psub) { PR.sub[PR.area] = t.dataset.psub; PR.shown = 100; return probList(); }
    if (t.dataset.ptab) { PR.tab = t.dataset.ptab; return probList(); }
    if (t.id === 'pr-more') { PR.shown += 200; return probList(); }
    if (t.id === 'pr-posters') { await api('/api/posters', {}); toast('Looking for the missing posters…', 'info'); poll(); return; }
    if (t.dataset.reveal) return reveal(t.dataset.reveal);
    if (t.dataset.pwish) {
      const r = prIssueRows().rows.find(x => x.ikey === t.dataset.pwish);
      return wishAdd([{ title: r.title, year: r.year, tconst: r.tt ? +r.tt.slice(2) : null, source: 'Upgrade', note: r.note }]);
    }
    if (t.id === 'pr-rescan') {
      if (!await recheckNow()) return;
      PR.recheck = true; wasRunning = true; t.disabled = true; t.textContent = 'Checking…';
      return poll();
    }
    if (t.dataset.series) {
      const mark = t.dataset.series === '1', k = t.dataset.sk;
      await api('/api/issue/dismiss', { ikey: `${mark ? 'series' : 'noseries'}:${k}` });
      await api('/api/issue/dismiss', { ikey: `${mark ? 'noseries' : 'series'}:${k}`, undo: true });
      PR.iss = await api('/api/issues'); probList(); poll();
      return toast(mark ? 'Marked as a series: it is not a duplicate any more' : 'Not a series: it is checked for duplicates again', 'info');
    }
    if (t.dataset.rmrow || t.dataset.rmfile || t.dataset.rmmatch || t.id === 'pr-rmall') {
      const ids = t.dataset.rmfile ? [+t.dataset.rmfile] : t.dataset.rmmatch ? [+t.dataset.rmmatch]
        : (t.id === 'pr-rmall' ? prTargets().filter(r => r.junk_ids) : prIssueRows().rows.filter(r => r.ikey === t.dataset.rmrow)).flatMap(r => r.junk_ids || r.files.map(f => f.id));
      await removeFromList(ids, () => {
        // the server's lists follow in the background; the page already shows the result
        Promise.all([api('/api/issues'), api('/api/problems')]).then(([iss, rows]) => {
          PR.iss = iss; PR.rows = rows;
          if ($('#dlg').dataset.mode === 'problems') probList();
        });
      }, () => { prDropFiles(ids); probList(); });
      return;
    }
    if (await posterClick(t, async () => { PR.iss = await api('/api/issues'); probList(); poll(); })) return;
    if (t.dataset.open) { const m = ALL.find(x => x.k === t.dataset.open); if (m) { closeModal(); openMovie(m); } return; }
    if (t.dataset.switch) {  // Serious mismatch: every file of the movie gets the other IMDb title
      const r = prIssueRows().rows.find(x => x.ikey === t.dataset.switch); if (!r) return;
      t.disabled = true; t.textContent = tr('Saving…');
      await api('/api/revise', { ids: r.files.map(f => f.id), imdb: r.better });
      toast(tr('Match changed. The details of the new title are being fetched.'), 'info');
      for (const k of Object.keys(PR.iss)) if (Array.isArray(PR.iss[k])) PR.iss[k] = PR.iss[k].filter(x => x.k !== r.k);
      probList(); poll();
      setTimeout(async () => { PR.iss = await api('/api/issues'); if ($('#dlg').dataset.mode === 'problems') probList(); load(true); }, 2500);
      return;
    }
    if (t.dataset.ign !== undefined || t.dataset.restore !== undefined) {
      const ikey = t.dataset.ign ?? t.dataset.restore, undo = t.dataset.restore !== undefined;
      await api('/api/issue/dismiss', { ikey, undo });
      for (const k of Object.keys(PR.iss)) if (Array.isArray(PR.iss[k])) PR.iss[k].forEach(r => { if (r.ikey === ikey) r.ignored = !undo; });
      probList(); poll();
      return toast(undo ? 'Restored' : 'Ignored. Show it again with "Show ignored".', 'info');
    }
    if (t.dataset.copy) {
      const r = PR.iss.dupes.find(x => x.ikey === t.dataset.copy);
      const pick = r?.sub === 'copies' ? (r.files || []).filter(f => f.paths?.length > 1).flatMap(f => f.paths.slice(1))
        : (r?.files || []).filter(f => f.verdict === 'lower' || f.verdict === 'same').flatMap(f => f.paths?.length ? f.paths : [f.raw]);
      const names = pick;
      return toast(names.length && await copyText(names.join('\n')) ? `Copied ${names.length} file ${names.length === 1 ? 'name' : 'names'}` : 'Could not copy', names.length ? 'ok' : 'err');
    }
    if (t.dataset.accept) {
      t.disabled = true;
      await api('/api/accept/' + t.dataset.accept, {});
      return probDone(+t.dataset.accept, 'Confirmed');
    }
    await fixClick(t, b => {
      if (PR.area !== 'match') { b.textContent = 'Used'; b.closest('[data-ik]')?.classList.add('done'); toast('Match updated'); setTimeout(() => load(true), 1500); return; }
      b.textContent = b.dataset.use ? 'Used' : 'Done';
      probDone(+b.dataset.f, b.dataset.use ? 'Fixed' : 'Marked as not on IMDb');
      setTimeout(() => load(true), 1500);
    });
  },
};

$('#modal').addEventListener('click', async e => {
  const t0 = e.target;
  if (t0 === $('#modal') || t0.closest('[data-close]')) return closeModal();
  // act on the control that was clicked, not an icon inside it
  const t = t0.closest('button, a, input, [data-pid]') || t0;
  await DIALOG_CLICKS[$('#dlg').dataset.mode]?.(t, e);
});
$('#modal').addEventListener('input', e => { if (e.target.closest?.('#ex')) exUpdate(); });
$('#modal').addEventListener('change', async e => {
  if (e.target.id === 'ai-file') return aiImage(e.target.files[0]);
  if (e.target.id === 'b-scope') { $('#b-years').style.display = e.target.value === 'years' ? 'flex' : 'none'; return; }
  if (e.target.id === 's-tl') { await api('/api/settings', { title_lang: e.target.value }); poll(); return toast(tr('Saved'), 'info'); }
  if (e.target.id === 's-aip') {  // Settings -> AI: the provider decides which boxes apply; Off is saved at once
    aiShape(true);
    $('#s-aim-list').innerHTML = '';
    if (!e.target.value) { await api('/api/settings', { ai_provider: '' }); $('#s-ai-msg').textContent = tr('AI is off'); poll(); }
    return;
  }
  if (e.target.closest?.('#ex')) exUpdate();
  if (e.target.id === 'notes') { const m = ALL.find(x => x.k === $('#dlg').dataset.k); if (m) await setUser(m, { notes: e.target.value }); }
  const opt = { 's-updchk': 'update_check', 's-updauto': 'update_auto', 's-posters': 'online_posters', 's-online': 'online_fallback', 's-auto': 'auto_refresh', 's-probe': 'probe_media', 's-pauto': 'people_auto' }[e.target.id];
  if (opt) { await api('/api/settings', { [opt]: e.target.checked }); toast('Setting saved'); }
  if (e.target.id === 's-pscope') await api('/api/settings', { people_scope: e.target.value });
  if (e.target.id === 's-media') saveFolders();
  if (e.target.dataset.pfile) {
    const f = e.target.files[0], tc = +e.target.dataset.pfile; e.target.value = '';
    if (!f) return;
    if (f.size > 15e6) return posterMsg(tc, 'The image is larger than 15 MB.', true);
    posterMsg(tc, 'Reading the image…');
    const data = await new Promise((ok, no) => { const rd = new FileReader(); rd.onload = () => ok(rd.result); rd.onerror = no; rd.readAsDataURL(f); }).catch(() => null);
    return data ? posterSave(tc, { data }, POSTER_DONE) : posterMsg(tc, 'The image could not be read.', true);
  }
  if (e.target.id === 's-import' && e.target.files[0]) { importBackup(e.target.files[0]); e.target.value = ''; }
  if (e.target.dataset.pick !== undefined) { e.target.checked ? PR.picked.add(e.target.dataset.pick) : PR.picked.delete(e.target.dataset.pick); return batchRefresh(); }
  if (e.target.id === 'pr-all') { for (const k of prShownKeys()) e.target.checked ? PR.picked.add(k) : PR.picked.delete(k); return batchRefresh(); }
  if (e.target.id === 'pr-ign-toggle') { PR.showIgnored = e.target.checked; PR.shown = 100; probList(); }
  if (e.target.dataset.cksel !== undefined) { const i = +e.target.dataset.cksel; e.target.checked ? CK.sel.add(i) : CK.sel.delete(i); ckCount(); }
  if (e.target.dataset.ckc !== undefined) CK.choice[+e.target.dataset.ckc] = e.target.value;
  if (e.target.id === 'll-file') {
    const f = e.target.files[0]; if (!f) return;
    llPreview({ text: await f.text(), name: f.name });
  }
  if (e.target.id === 'ck-file') {
    const f = e.target.files[0]; if (!f) return;
    ckStart({ text: await f.text(), name: f.name });
  }
});
$('#modal').addEventListener('keydown', e => {
  if (e.key === 'Enter' && e.target.dataset.fq) openFix(+e.target.dataset.fq, e.target.value);
  if (e.key === 'Enter' && e.target.id === 'ck-path') $('#ck-go').click();
  if (e.key === 'Enter' && e.target.id === 'll-path') $('#ll-go').click();
  if (e.key === 'Enter' && e.target.id === 'am-in') $('#am-go').click();
  if (e.key === 'Enter' && e.target.id === 'ai-q') $('#ai-go').click();
  if (e.target.dataset.stab && (e.key === 'ArrowRight' || e.key === 'ArrowLeft')) {
    const tabs = $$('[data-stab]'), i = tabs.indexOf(e.target);
    const next = tabs[(i + (e.key === 'ArrowRight' ? 1 : -1) + tabs.length) % tabs.length];
    next.click(); next.focus();
  }
});
document.addEventListener('keydown', e => {
  if (cfmResolve) {  // the confirmation sits above everything and keeps focus
    if (e.key === 'Escape') { e.preventDefault(); return closeConfirm(false); }
    if (e.key === 'Tab') { e.preventDefault(); (document.activeElement === $('#cfm-no') ? $('#cfm-yes') : $('#cfm-no')).focus(); }
    return;
  }
  if (e.key === 'Escape') {
    if (!$('#themeMenu').classList.contains('hidden')) { themeMenu(false); $('#themeBtn').focus(); }
    else if (!$('#qpanel').classList.contains('hidden')) qPanel(false);
    else if (!$('#modal').classList.contains('hidden')) closeModal();
    else if (SELMODE) setSelMode(false);
    else if ($('#side').classList.contains('open')) toggleSide(false);
    else if (F.q) { $('#q').value = F.q = ''; apply(); }
  }
  // keep keyboard focus inside the open dialog
  if (e.key === 'Tab' && !$('#modal').classList.contains('hidden')) {
    const f = $$('button, a[href], input, textarea, select', $('#dlg')).filter(x => !x.disabled && x.offsetParent);
    if (!f.length) return;
    if (e.shiftKey && document.activeElement === f[0]) { e.preventDefault(); f.at(-1).focus(); }
    else if (!e.shiftKey && document.activeElement === f.at(-1)) { e.preventDefault(); f[0].focus(); }
  }
  if (e.key === '/' && !/INPUT|TEXTAREA|SELECT/.test(document.activeElement.tagName)) { e.preventDefault(); $('#q').focus(); }
});

let QOPS = [], ACTIVE_LABELS = [];

const Q_EXAMPLES = [
  ['year:1990-1999', 'Released in the 90s'], ['rating:>8', 'IMDb rating above 8'], ['genre:horror', 'One genre'],
  ['dir:nolan', 'A director'], ['actor:"tom hanks"', 'A cast member'], ['res:1080p', 'A quality'],
  ['rt:>=90 mc:>=75', 'Critics agree'], ['is:unwatched', 'Not watched yet'], ['-zombie', 'Leave a word out'], ['"love story"', 'Exact phrase'],
];
const recentQ = () => { try { return JSON.parse(localStorage.getItem('recentQ') || '[]'); } catch { return []; } };
function rememberQ(q) {
  q = q.trim(); if (q.length < 2) return;
  try { localStorage.setItem('recentQ', JSON.stringify([q, ...recentQ().filter(x => x !== q)].slice(0, 6))); } catch { }
}
function qPanel(open) {
  const p = $('#qpanel');
  if (open) {
    const rec = recentQ();
    p.innerHTML = `${rec.length ? `<div class="qsec"><h3>${tr('Recent searches')}</h3><div class="qrecent">${rec.map(r => `<button type="button" data-qr="${esc(r)}">${I('clock', 'sm')}<span>${esc(r)}</span></button>`).join('')}</div></div>` : ''}
      <div class="qsec"><h3>${tr('Narrow a search (click to add)')}</h3><div class="qex">${Q_EXAMPLES.map(([e, d]) => `<button type="button" data-qx="${esc(e)}"><code>${esc(e)}</code><small>${tr(d)}</small></button>`).join('')}</div></div>
      <p class="qnote">All words must match. Numbers take <code>&gt;8</code>, <code>&lt;=1980</code> or <code>1990-1999</code>. More fields: <code>writer:</code> <code>country:</code> <code>lang:</code> <code>type:</code> <code>src:</code> <code>codec:</code> <code>file:</code> <code>votes:</code> <code>runtime:</code> <code>has:poster</code> <code>is:fav</code></p>`;
  }
  p.classList.toggle('hidden', !open);
  $('#q').setAttribute('aria-expanded', open);
  $('#qhelp').setAttribute('aria-expanded', open);
}
$('#qpanel').addEventListener('mousedown', e => e.preventDefault());  // keep focus in the search box
$('#qpanel').addEventListener('click', e => {
  const r = e.target.closest('[data-qr]'), x = e.target.closest('[data-qx]');
  if (!r && !x) return;
  const q = r ? r.dataset.qr : (F.q.trim() ? F.q.trim() + ' ' : '') + x.dataset.qx;
  $('#q').value = F.q = q; apply(); qPanel(false); $('#q').focus();
});
$('#qhelp').addEventListener('click', () => { $('#qpanel').classList.contains('hidden') ? (qPanel(true), $('#q').focus()) : qPanel(false); });
$('#q').addEventListener('focus', () => { if (!$('#q').value) qPanel(true); });
$('#q').addEventListener('input', () => { if ($('#q').value) qPanel(false); else qPanel(true); });
$('#q').addEventListener('change', () => rememberQ($('#q').value));
$('#q').addEventListener('keydown', e => { if (e.key === 'Enter') { rememberQ($('#q').value); qPanel(false); } });
document.addEventListener('click', e => { if (!e.target.closest('.search')) qPanel(false); });

// ---------------- grouping ----------------
// each grouper returns [label, order key]; the order key decides where the group sits
const GROUPS = {
  decade: m => m.decade ? [m.decade + 's', -m.decade] : ['Unknown year', 1e9],
  year: m => m.year ? [String(m.year), -m.year] : ['Unknown year', 1e9],
  genre: m => m.genres?.[0] ? [m.genres[0], m.genres[0]] : ['No genre', 'zzzzzz'],
  rating: m => { const r = m.rating; if (!r) return ['Unrated', 99]; const b = Math.min(Math.max(Math.floor(r), 5), 9); return b >= 9 ? ['9.0 and up', -9] : b <= 5 ? ['Below 6.0', -5] : [`${b}.0 – ${b}.9`, -b]; },
  res: m => m.res ? [m.res === '2160p' ? '4K (2160p)' : m.res, RES_ORDER.indexOf(m.res)] : ['Unknown quality', 99],
  type: m => [TYPE_LABEL[m.type] || 'Unmatched', TYPE_LABEL[m.type] || 'zzzzzz'],
  letter: m => { const c = (m.tkey[0] || '#').toUpperCase(); return /[A-Z]/.test(c) ? [c, c] : ['#', '0']; },
  seen: m => m.watched ? ['Watched', 1] : ['Not watched yet', 0],
};
// the groups of a list, in display order (collapsed state is not applied here)
function groupList(list) {
  const g = GROUPS[GROUP];
  if (!g) return [{ label: 'Movies', items: list }];
  const map = new Map();
  for (const m of list) { const [label, ord] = g(m); let e = map.get(label); if (!e) map.set(label, e = { label, ord, items: [] }); e.items.push(m); }
  const sort = $('#sort').value;
  const flip = REV && ((sort === 'year-desc' && (GROUP === 'decade' || GROUP === 'year')) || (sort === 'title' && GROUP === 'letter'));
  const gs = [...map.values()].sort((a, b) => typeof a.ord === 'number' ? a.ord - b.ord : String(a.ord).localeCompare(String(b.ord)));
  if (flip) gs.reverse();
  const tail = e => e.ord === 1e9 || e.ord === 99 || e.ord === 'zzzzzz';  // unknown / unrated groups stay at the end
  return [...gs.filter(e => !tail(e)), ...gs.filter(tail)];
}
function buildRows() {
  if (!GROUPS[GROUP]) { ROWS = VIEW; return; }
  ROWS = [];
  for (const e of groupList(VIEW)) {
    const closed = COLLAPSED.has(GROUP + ':' + e.label);
    ROWS.push({ h: e.label, n: e.items.length, closed });
    if (!closed) for (const m of e.items) ROWS.push(m);
  }
}
const grpInner = r => `<h2><button type="button" aria-expanded="${!r.closed}">${I('chev', 'sm chev')}<span>${esc(r.h)}</span> <span class="cnt">${r.n.toLocaleString()}</span></button></h2>`;
const grpHtml = r => `<div class="grp${r.closed ? ' closed' : ''}" data-g="${esc(r.h)}">${grpInner(r)}<span class="rule"></span></div>`;
const grpRowHtml = r => `<tr class="grp-row${r.closed ? ' closed' : ''}" data-g="${esc(r.h)}"><td colspan="12">${grpInner(r)}</td></tr>`;
function toggleGroup(label) {
  const k = GROUP + ':' + label, top = $('#scroll').scrollTop;
  COLLAPSED.has(k) ? COLLAPSED.delete(k) : COLLAPSED.add(k);
  buildRows(); render(Math.max(rendered, 1));
  $('#scroll').scrollTop = top;
  $(`[data-g="${CSS.escape(label)}"] button`)?.focus();
}

// ---------------- theme ----------------
const THEME_OPTS = [['light', 'Light', 'sun'], ['dark', 'Dark', 'moon'], ['system', 'System', 'monitor']];
const themePref = () => { try { return localStorage.getItem('theme') || 'system'; } catch { return 'system'; } };
function applyTheme(p) {
  try { localStorage.setItem('theme', p); } catch { }
  const dark = p === 'dark' || (p === 'system' && matchMedia('(prefers-color-scheme: dark)').matches);
  document.documentElement.dataset.theme = dark ? 'dark' : 'light';
  $('#themeBtn').innerHTML = I(dark ? 'moon' : 'sun');
  $('#themeBtn').setAttribute('aria-label', `Theme: ${p}`);
  $('#themeMenu').innerHTML = THEME_OPTS.map(([v, l, ic]) => `<button type="button" role="menuitemradio" aria-checked="${p === v}" data-theme="${v}">${I(ic)}${tr(l)}${I('check', 'sm chk')}</button>`).join('');
  $$('[data-pref="theme"]').forEach(b => { const on = b.dataset.val === p; b.classList.toggle('on', on); b.setAttribute('aria-pressed', on); });
}
function themeMenu(open) {
  $('#themeMenu').classList.toggle('hidden', !open);
  $('#themeBtn').setAttribute('aria-expanded', open);
  if (open) ($('[aria-checked="true"]', $('#themeMenu')) || $('#themeMenu button')).focus();
}
$('#themeBtn').addEventListener('click', () => themeMenu($('#themeMenu').classList.contains('hidden')));
$('#themeMenu').addEventListener('click', e => { const b = e.target.closest('[data-theme]'); if (!b) return; applyTheme(b.dataset.theme); themeMenu(false); $('#themeBtn').focus(); });
$('#themeMenu').addEventListener('keydown', e => {
  const items = $$('button', $('#themeMenu')), i = items.indexOf(document.activeElement);
  if (e.key === 'ArrowDown') { e.preventDefault(); items[(i + 1) % items.length].focus(); }
  if (e.key === 'ArrowUp') { e.preventDefault(); items[(i - 1 + items.length) % items.length].focus(); }
});
document.addEventListener('click', e => { if (!e.target.closest('.menu-wrap')) themeMenu(false); });
matchMedia('(prefers-color-scheme: dark)').addEventListener('change', () => { if (themePref() === 'system') applyTheme('system'); });

function setPref(pref, val) {
  if (pref === 'lang') return setLang(val);
  if (pref === 'theme') applyTheme(val);
  if (pref === 'psize') { document.documentElement.dataset.psize = val; try { localStorage.setItem('psize', val); } catch { } }
  if (pref === 'view') { setView(val); try { localStorage.setItem('view', val); } catch { } render(); }
  $$(`[data-pref="${pref}"]`).forEach(b => { const on = b.dataset.val === val; b.classList.toggle('on', on); b.setAttribute('aria-pressed', on); });
}

// ---------------- sort / group controls ----------------
function saveSort() { try { localStorage.setItem('sort', $('#sort').value); localStorage.setItem('rev', REV ? '1' : ''); } catch { } }
$('#sort').addEventListener('change', () => { REV = false; saveSort(); apply(); });
$('#sortDir').addEventListener('click', () => { REV = !REV; saveSort(); apply(); });
$('#group').addEventListener('change', () => { GROUP = $('#group').value; try { localStorage.setItem('group', GROUP); } catch { } apply(); });

// ---------------- filter sections remember if they are open ----------------
(function () {
  let saved = {}; try { saved = JSON.parse(localStorage.getItem('secs') || '{}'); } catch { }
  $$('details.sec').forEach(d => {
    if (d.dataset.sec in saved) d.open = saved[d.dataset.sec];
    d.addEventListener('toggle', () => { saved[d.dataset.sec] = d.open; try { localStorage.setItem('secs', JSON.stringify(saved)); } catch { } });
  });
})();

// ---------------- export to Excel / CSV ----------------
let EXCOLS = null;
const EX_OPTS = { scope: 'view', rows: 'movie', fmt: 'xlsx', split: false };
const exPrefs = () => { try { return JSON.parse(localStorage.getItem('exportPrefs') || 'null') || {}; } catch { return {}; } };

async function openExport() {
  if (!EXCOLS) EXCOLS = await api('/api/export/columns');
  const p = exPrefs(), o = { ...EX_OPTS, ...p.opts };
  if (SEL.size) o.scope = 'sel'; else if (o.scope === 'sel') o.scope = 'view';
  const cols = new Set(p.cols || EXCOLS.filter(c => c.default).map(c => c.key));
  const groups = [...new Set(EXCOLS.map(c => c.group))];
  const filtered = VIEW.length !== ALL.length;
  const radio = (name, val, label, sub, on) => `<label class="opt"><input type="radio" name="${name}" value="${val}"${on ? ' checked' : ''}><span><b>${label}</b><small>${sub}</small></span></label>`;
  const genres = [...count(m => m.genres)].sort((a, b) => a[0].localeCompare(b[0]));
  $('#dlg').classList.add('wide');
  $('#dlg').innerHTML = `${closeBtn}<div class="pad" id="ex">
    <h2 id="dlg-title" dir="auto">${tr('Export movies')}</h2>
    <div class="exgrid">
      <div>
        <fieldset class="exset"><legend>Which movies</legend>
          ${SEL.size ? radio('exscope', 'sel', 'Selected movies', `${SEL.size.toLocaleString()} movies you selected`, o.scope === 'sel') : ''}
          ${radio('exscope', 'view', 'Current results', `${VIEW.length.toLocaleString()} movies${filtered ? ', with your filters and search, in the order shown' : ', no filters applied'}`, o.scope === 'view')}
          ${filtered && ACTIVE_LABELS.length ? `<div class="exfilters" aria-label="Active filters">${ACTIVE_LABELS.map(l => `<span class="tag static">${esc(l)}</span>`).join('')}</div>` : ''}
          ${radio('exscope', 'all', 'Whole library', `${ALL.length.toLocaleString()} movies`, o.scope === 'all')}
          <div class="exnarrow"><b>Narrow down further</b>
            <div class="setrow"><label for="ex-q">Search<small>Same as the search box: <code>genre:horror year:&gt;2000 -zombie</code></small></label><input type="text" id="ex-q" autocomplete="off" dir="auto"></div>
            <div class="exrow">
              <div><label for="ex-ymin">Year from</label><input type="number" id="ex-ymin" inputmode="numeric" placeholder="Any"></div>
              <div><label for="ex-ymax">Year to</label><input type="number" id="ex-ymax" inputmode="numeric" placeholder="Any"></div>
              <div><label for="ex-rmin">IMDb rating at least</label><input type="number" id="ex-rmin" inputmode="decimal" step="0.1" min="0" max="10" placeholder="Any"></div>
            </div>
            <div class="exrow">
              <div><label for="ex-genre">Genre</label><div class="sel"><select id="ex-genre"><option value="">Any</option>${genres.map(([g, n]) => `<option value="${esc(g)}">${esc(g)} (${n})</option>`).join('')}</select></div></div>
              <div><label for="ex-res">Quality</label><div class="sel"><select id="ex-res"><option value="">Any</option>${RES_ORDER.filter(r => ALL.some(m => m.files.some(f => f.res === r))).map(r => `<option>${r}</option>`).join('')}</select></div></div>
              <div><label for="ex-status">Show</label><div class="sel"><select id="ex-status"><option value="">All</option><option value="fav">Favorites</option><option value="watched">Watched</option><option value="unwatched">Not watched</option><option value="review">Needs review</option></select></div></div>
            </div>
          </div>
        </fieldset>
        <fieldset class="exset"><legend>Layout</legend>
          ${radio('exrows', 'movie', 'One row per movie', 'Files of the same movie are joined in one cell', o.rows === 'movie')}
          ${radio('exrows', 'file', 'One row per file', 'Movies with several files get several rows', o.rows === 'file')}
          <label class="check ex-split${GROUP === 'none' ? ' hidden' : ''}"><input type="checkbox" id="ex-split"${o.split ? ' checked' : ''}><span>One Excel sheet per group<br><small>Using your current grouping (${esc($('#group').selectedOptions[0].textContent.replace('Group: ', ''))})</small></span></label>
        </fieldset>
        <fieldset class="exset"><legend>File type</legend>
          <div class="seg" role="group" aria-label="File type"><label class="segopt"><input type="radio" name="exfmt" value="xlsx"${o.fmt === 'xlsx' ? ' checked' : ''}><span>Excel (.xlsx)</span></label><label class="segopt"><input type="radio" name="exfmt" value="csv"${o.fmt === 'csv' ? ' checked' : ''}><span>CSV</span></label></div>
        </fieldset>
      </div>
      <div>
        <fieldset class="exset"><legend>Columns <span class="exn" id="ex-ncols"></span></legend>
          <div class="btns exbtns"><button type="button" class="btn outline small" data-expreset="essential">Essentials</button><button type="button" class="btn outline small" data-expreset="all">Everything</button><button type="button" class="btn outline small" data-expreset="none">Clear</button></div>
          ${groups.map(g => `<div class="exgroup"><div class="exgh"><b>${esc(g)}</b><button type="button" class="link" data-exgrp="${esc(g)}">All / none</button></div>
            <div class="excols">${EXCOLS.filter(c => c.group === g).map(c => `<label class="check"><input type="checkbox" data-excol="${c.key}"${cols.has(c.key) ? ' checked' : ''}><span>${esc(c.label)}</span></label>`).join('')}</div></div>`).join('')}
        </fieldset>
      </div>
    </div>
    <div class="bar-actions"><span class="grow" id="ex-sum" role="status"></span><button type="button" class="btn outline" data-close>Cancel</button><button type="button" class="btn" id="ex-go">${I('download')}Export</button></div>
  </div>`;
  $('#dlg').dataset.mode = 'export';
  showModal('dlg-title');
  exUpdate();
}

function exState() {
  const v = n => $(`#ex [name="${n}"]:checked`)?.value;
  return {
    scope: v('exscope'), rows: v('exrows'), fmt: v('exfmt'), split: $('#ex-split').checked && !$('.ex-split').classList.contains('hidden'),
    cols: $$('#ex [data-excol]:checked').map(c => c.dataset.excol),
    q: $('#ex-q').value.trim(), yMin: +$('#ex-ymin').value || 0, yMax: +$('#ex-ymax').value || 0, rMin: +$('#ex-rmin').value || 0,
    genre: $('#ex-genre').value, res: $('#ex-res').value, status: $('#ex-status').value,
  };
}
function exExtra(st) {  // the extra filters as readable lines (they go on the "Export info" sheet)
  const L = [];
  if (st.q) L.push(`search: ${st.q}`);
  if (st.yMin || st.yMax) L.push(`year ${st.yMin || '…'}–${st.yMax || '…'}`);
  if (st.rMin) L.push(`IMDb rating ≥ ${st.rMin}`);
  if (st.genre) L.push(`genre: ${st.genre}`);
  if (st.res) L.push(`quality: ${st.res}`);
  if (st.status) L.push({ fav: 'favorites', watched: 'watched', unwatched: 'not watched', review: 'needs review' }[st.status]);
  return L;
}
function exList(st) {
  const Q = st.q ? parseQuery(st.q) : null;
  const sf = { fav: m => m.fav, watched: m => m.watched, unwatched: m => !m.watched, review: m => NEEDS_REVIEW.has(m.conf) }[st.status];
  return (st.scope === 'sel' ? ALL.filter(m => SEL.has(m.k)) : st.scope === 'all' ? ALL : VIEW).filter(m => (!Q || Q.test(m)) && (!st.yMin || m.year >= st.yMin) && (!st.yMax || m.year <= st.yMax)
    && (!st.rMin || m.rating >= st.rMin) && (!st.genre || m.genres.includes(st.genre)) && (!st.res || m.files.some(f => f.res === st.res)) && (!sf || sf(m)));
}
function exUpdate() {
  if (!$('#ex')) return;
  const st = exState(), list = exList(st);
  const rows = st.rows === 'file' ? list.reduce((n, m) => n + m.files.length, 0) : list.length;
  $('#ex-ncols').textContent = `${st.cols.length} selected`;
  $('#ex-sum').textContent = `${list.length.toLocaleString()} movies · ${rows.toLocaleString()} rows × ${st.cols.length} columns`;
  $('#ex-go').disabled = !rows || !st.cols.length;
  $('.ex-split input').disabled = st.fmt === 'csv';
}
async function exGo(btn) {
  const st = exState(), list = exList(st);
  try { localStorage.setItem('exportPrefs', JSON.stringify({ cols: st.cols, opts: { scope: st.scope, rows: st.rows, fmt: st.fmt, split: $('#ex-split').checked } })); } catch { }
  const req = {
    keys: list.map(m => m.k), columns: st.cols, rows: st.rows, format: st.fmt,
    info: { scope: st.scope === 'all' ? 'Whole library' : st.scope === 'sel' ? 'Selected movies' : 'Current results', filters: [...(st.scope === 'view' ? ACTIVE_LABELS : []), ...exExtra(st)] },
  };
  if (st.split && st.fmt === 'xlsx') req.sheets = groupList(list).map(g => ({ name: g.label, keys: g.items.map(m => m.k) }));
  btn.disabled = true; btn.textContent = 'Preparing…';
  const r = await api('/api/export', req);
  const reset = () => { btn.disabled = false; btn.innerHTML = `${I('download')}Export`; };
  if (r.error) { reset(); return toast(r.error, 'err'); }
  if (await deliver(r)) closeModal(); else reset();
}

// ---------------- helpers shared by the newer dialogs ----------------
const fmtSize = n => !n ? '' : n >= 1e9 ? (n / 1e9).toFixed(n >= 1e10 ? 1 : 2) + ' GB' : Math.max(1, Math.round(n / 1e6)) + ' MB';

// hands a file the server prepared ({token, name, rows}) to the user: a native "Save as" in the app window, a download in a browser
async function deliver(r) {
  const a = window.pywebview?.api;
  if (a?.save_export) {
    try {
      const path = await a.save_export(r.token, r.name);
      if (!path) { toast('Cancelled', 'info'); return false; }
      toast(`Saved to ${path}`);
      return true;
    } catch (e) { toast(`Could not save: ${e?.message || e}`, 'err'); return false; }
  }
  const link = Object.assign(document.createElement('a'), { href: '/api/export/file/' + r.token, download: r.name });
  document.body.append(link); link.click(); link.remove();
  toast(`Saved ${r.name}`);
  return true;
}
async function stash(name, text, bom = true) {
  const r = await api('/api/stash', { name, text, bom });
  return deliver(r);
}
// CSV links: the app window cannot download a link, so the page reads the file and offers it through "Save as"
document.addEventListener('click', async e => {
  const a = e.target.closest?.('a[data-csv]');
  if (!a) return;
  e.preventDefault();
  try {
    const res = await fetch(a.getAttribute('href'));
    if (!res.ok) throw new Error(`HTTP ${res.status}`);
    await stash(a.dataset.csv, await res.text());
  } catch (err) { toast(`Could not export: ${err.message || err}`, 'err'); }
});
// ---------------- right-click menu on a movie (also the Menu key or Shift+F10 on a focused card or row) ----------------
// In select mode, on one of several selected movies, the choices act on all the selected ones.
let CTX_BACK = null;
function closeCtx() { const c = $('#ctx'); if (c) { c.parentNode.removeChild(c); CTX_BACK?.focus?.(); CTX_BACK = null; } }
function openCtx(el, x, y) {
  closeCtx();
  const m = ALL[+el.dataset.i]; if (!m) return;
  const many = SELMODE && SEL.has(m.k) && SEL.size > 1;
  const ms = many ? ALL.filter(o => SEL.has(o.k)) : [m];
  const allFav = ms.every(o => o.fav), allSeen = ms.every(o => o.watched);
  const path = !many && (m.files || []).flatMap(f => f.paths || [])[0];
  const item = (act, label, icon = '') => `<button type="button" role="menuitem" data-ctx="${act}">${icon ? I(icon, 'sm') : '<span class="ctx-i"></span>'}<span>${tr(label)}</span></button>`;
  const sep = '<div class="ctx-sep" role="separator"></div>';
  const c = document.createElement('div');
  c.id = 'ctx'; c.className = 'pop ctx'; c.setAttribute('role', 'menu');
  c.setAttribute('aria-label', many ? `${ms.length} ${tr('selected')}` : (m.dt || m.title));
  c.innerHTML = (many ? `<div class="ctx-head">${ms.length.toLocaleString()} ${tr('selected')}</div>` : item('open', 'Open'))
    + item('fav', allFav ? 'Remove from favorites' : 'Add to favorites', 'heart')
    + item('watched', allSeen ? 'Mark as not watched' : 'Mark as watched', 'check')
    + `<div class="ctx-rate" role="group" aria-label="${esc(tr('My rating'))}"><span>${tr('My rating')}</span>${[...Array(10)].map((_, i) => `<button type="button" role="menuitem" data-ctx="rate" data-v="${i + 1}" aria-label="${i + 1}/10"${!many && m.myrating === i + 1 ? ' class="on"' : ''}>${i + 1}</button>`).join('')}<button type="button" role="menuitem" data-ctx="rate" data-v="0" aria-label="${esc(tr('Clear rating'))}">×</button></div>`
    + sep
    + (path ? item('reveal', 'Show in folder') : '')
    + (!many && m.files?.length ? item('fix', m.tt ? 'Wrong movie? Fix match' : 'Find on IMDb') : '')
    + (!many && m.tt ? item('imdb', 'Open on IMDb', 'ext') : '')
    + item('copy', many ? 'Copy the titles' : 'Copy the title')
    + (!many && m.tt ? item('copylink', 'Copy the IMDb link') : '')
    + (ms.some(o => (o.files || []).some(f => (f.paths || []).length)) ? sep + item('copyfiles', many ? 'Copy their files to…' : 'Copy its files to…', 'download') : '')
    + (!many ? sep + item('select', SELMODE ? (SEL.has(m.k) ? 'Unselect' : 'Select') : 'Select this movie') : '');
  document.body.append(c);
  const r = c.getBoundingClientRect();
  c.style.left = Math.max(4, Math.min(x, innerWidth - r.width - 4)) + 'px';
  c.style.top = Math.max(4, Math.min(y, innerHeight - r.height - 4)) + 'px';
  CTX_BACK = el;
  c.addEventListener('click', async e => {
    const b = e.target.closest('[data-ctx]'); if (!b) return;
    const act = b.dataset.ctx;
    closeCtx();
    if (act === 'open') return openMovie(m);
    if (act === 'fav' || act === 'watched' || act === 'rate') {
      const data = act === 'rate' ? { myrating: +b.dataset.v || null } : { [act]: (act === 'fav' ? allFav : allSeen) ? 0 : 1 };
      if (many) return bulkSet(data, tr(act === 'rate' ? 'Rated' : act === 'fav' ? (allFav ? 'Removed from favorites' : 'Added to favorites') : (allSeen ? 'Marked as not watched' : 'Marked as watched')));
      await setUser(m, data); buildFacets(); return apply(Math.max(rendered, 150));
    }
    if (act === 'reveal') return reveal(path);
    if (act === 'fix') { openMovie(m); return setTimeout(() => $(`[data-fix="${m.files[0].id}"]`)?.click(), 50); }
    if (act === 'imdb') return window.open(ttUrl(m.tt), '_blank', 'noopener');
    if (act === 'copy') return toast(await copyText(ms.map(o => (o.dt || o.title) + (o.year ? ` (${o.year})` : '')).join('\n')) ? tr('Copied') : tr('Could not copy'));
    if (act === 'copylink') return toast(await copyText(ttUrl(m.tt)) ? tr('Copied') : tr('Could not copy'));
    if (act === 'copyfiles') return openCopy(ms.map(o => o.k));
    if (act === 'select') { if (!SELMODE) setSelMode(true); SEL.has(m.k) ? SEL.delete(m.k) : SEL.add(m.k); return paintSel(); }
  });
  c.addEventListener('keydown', e => {
    const items = $$('[data-ctx]', c), i = items.indexOf(document.activeElement);
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') { e.preventDefault(); items[(i + (e.key === 'ArrowDown' ? 1 : items.length - 1)) % items.length].focus(); }
    else if (e.key === 'Escape' || e.key === 'Tab') { e.preventDefault(); closeCtx(); }
  });
  $('[data-ctx]', c).focus();
}
document.addEventListener('contextmenu', e => {
  const el = e.target.closest('.card[data-i], tr[data-i]');
  if (!el || e.target.closest('.modal')) return;
  e.preventDefault();
  openCtx(el, e.clientX, e.clientY);
});
document.addEventListener('keydown', e => {
  if ((e.key === 'ContextMenu' || (e.shiftKey && e.key === 'F10')) && e.target.matches?.('.card[data-i], tr[data-i]')) {
    e.preventDefault();
    const r = e.target.getBoundingClientRect();
    openCtx(e.target, r.left + 24, r.top + 24);
  }
});
document.addEventListener('mousedown', e => { if (!e.target.closest('#ctx')) closeCtx(); });
window.addEventListener('blur', () => closeCtx());
document.addEventListener('scroll', () => closeCtx(), true);
async function reveal(path) {
  const r = await api('/api/reveal', { path });
  if (r.error) toast(r.error, 'err');
}

// ---------------- saved views ----------------
let VIEWS = [];
const filterObject = () => { const o = {}; for (const [k, v] of Object.entries(F)) o[k] = v instanceof Set ? [...v] : v; return o; };
async function loadViews() { VIEWS = await api('/api/views'); renderViews(); }
function renderViews() {
  $('#views-list').innerHTML = VIEWS.map(v => `<div class="vrow"><button type="button" class="vbtn" data-view="${v.id}" title="Apply this view">${esc(v.name)}</button><button type="button" class="vdel" data-vdel="${v.id}" aria-label="Delete the view ${esc(v.name)}">${I('x', 'sm')}</button></div>`).join('')
    || `<p class="hint">${tr('Search and filter, then save the combination here.')}</p>`;
}
function applyView(v) {
  const s = v.state;
  for (const k of SET_KEYS) F[k].clear();
  Object.assign(F, { q: '', yMin: null, yMax: null, rMin: 0, rMax: 0, vMin: 0, vMax: 0, rtMin: 0, rtMax: 0, mcMin: 0, mcMax: 0, country: '', lang: '', person: null });
  applyFilterObject({ ...s.F, q: s.F?.q || '' });
  F.q = s.F?.q || ''; $('#q').value = F.q;
  if (s.sort && [...$('#sort').options].some(o => o.value === s.sort)) $('#sort').value = s.sort;
  REV = !!s.rev; GROUP = GROUPS[s.group] ? s.group : 'none'; $('#group').value = GROUP;
  saveSort(); try { localStorage.setItem('group', GROUP); } catch { }
  buildFacets(); apply();
  toast(`View: ${v.name}`, 'info');
}
$('#views-list').addEventListener('click', async e => {
  const b = e.target.closest('[data-view]'), d = e.target.closest('[data-vdel]');
  if (b) return applyView(VIEWS.find(v => v.id === +b.dataset.view));
  if (d) {
    const v = VIEWS.find(x => x.id === +d.dataset.vdel);
    if (!await confirmBox({ title: `Delete the view “${v.name}”?`, text: 'Only the saved view goes; your movies are not touched.', ok: 'Delete', danger: true })) return;
    await api('/api/views/delete', { id: v.id }); await loadViews();
  }
});
$('#viewSave').addEventListener('click', () => { $('#vsave').classList.toggle('hidden'); $('#vname').focus(); });
async function saveCurrentView() {
  const name = $('#vname').value.trim(); if (!name) return $('#vname').focus();
  const r = await api('/api/views', { name, state: { F: { ...filterObject(), q: F.q }, sort: $('#sort').value, rev: REV, group: GROUP } });
  if (r.error) return toast(r.error, 'err');
  $('#vname').value = ''; $('#vsave').classList.add('hidden');
  toast(`Saved view “${name}”`); await loadViews();
}
$('#vok').addEventListener('click', saveCurrentView);
$('#vname').addEventListener('keydown', e => { if (e.key === 'Enter') saveCurrentView(); if (e.key === 'Escape') { $('#vsave').classList.add('hidden'); e.stopPropagation(); } });

// ---------------- wishlist ----------------
let WISH = [], WTAB = 'wanted';
async function wishAdd(items) {
  const r = await api('/api/wishlist/add', { items });
  const dup = items.length - r.added;
  toast(r.added ? `${r.added} added to the wishlist${dup ? ` (${dup} already there)` : ''}` : 'Already on the wishlist', r.added ? 'ok' : 'info');
  poll();
}
const wishText = list => list.map(w => w.title + (w.year ? ` (${w.year})` : '')).join('\n');
async function openWishlist() {
  WISH = await api('/api/wishlist');
  wishView();
  $('#dlg').dataset.mode = 'wish';
  showModal('dlg-title');
}
function wishView() {
  const n = s => WISH.filter(w => w.status === s).length;
  const rows = WISH.filter(w => WTAB === 'all' || w.status === WTAB);
  $('#dlg').innerHTML = `${closeBtn}<div class="pad">
    <h2 id="dlg-title" dir="auto">${tr('Wishlist')}</h2>
    <p class="pr-help">Movies you want to get or replace with a better copy. Add them from the list check, from Problems → Quality, from Collections, or here.</p>
    <div class="line wline"><input type="text" id="w-new" placeholder="Title (Year), for example Heat (1995)" aria-label="Add a movie to the wishlist" dir="auto"><button type="button" class="btn" id="w-add">Add</button></div>
    <div class="tabs" role="group" aria-label="Show">${[['wanted', 'Wanted'], ['found', 'Found'], ['all', 'All']].map(([k, l]) => `<button type="button" class="chip${WTAB === k ? ' on' : ''}" aria-pressed="${WTAB === k}" data-wtab="${k}">${l}<small>${k === 'all' ? WISH.length : n(k)}</small></button>`).join('')}</div>
    <div class="ck-list">${rows.map(w => `<div class="ck iss${w.status === 'found' ? ' done' : ''}">
      <div style="min-width:0"><div class="im"><b>${esc(w.title)}</b> ${w.year || ''}</div><div class="sub">${esc([w.source, w.note].filter(Boolean).join(' · '))}</div></div>
      <div class="isbtn" style="min-width:140px"><button type="button" class="btn outline small" data-wset="${w.id}" data-st="${w.status === 'found' ? 'wanted' : 'found'}">${w.status === 'found' ? 'Wanted again' : 'Mark found'}</button><button type="button" class="btn ghost small" data-wdel="${w.id}">Remove</button></div></div>`).join('')
      || `<div class="hint">${WISH.length ? 'Nothing here.' : 'The wishlist is empty.'}</div>`}</div>
    <div class="bar-actions"><span class="grow">${n('wanted')} wanted, ${n('found')} found</span>
      <button type="button" class="btn ghost" data-wcopy>${I('copy', 'sm')}Copy wanted</button>
      <button type="button" class="btn ghost" data-wsave="txt">Save as text</button>
      <button type="button" class="btn ghost" data-wsave="csv">Save as CSV</button></div></div>`;
}
async function wishAddFromInput() {
  const m = /^(.*?)(?:\s*\((\d{4})\))?\s*$/.exec($('#w-new').value.trim());
  if (!m || !m[1]) return $('#w-new').focus();
  await wishAdd([{ title: m[1], year: m[2] ? +m[2] : null, source: 'Added by hand' }]);
  WISH = await api('/api/wishlist'); WTAB = 'wanted'; wishView(); $('#w-new').focus();
}

// ---------------- collections ----------------
let COLL = { collections: [], tmdb: false }, CTAB = 'incomplete';
async function openCollections() {
  COLL = await api('/api/collections');
  collView();
  $('#dlg').classList.add('wide');
  $('#dlg').dataset.mode = 'coll';
  showModal('dlg-title');
}
function collView() {
  const cs = COLL.collections, inc = cs.filter(c => c.missing.length), fetched = cs.filter(c => c.fetched).length;
  const list = CTAB === 'incomplete' ? inc : CTAB === 'complete' ? cs.filter(c => c.fetched && !c.missing.length) : cs;
  $('#dlg').innerHTML = `${closeBtn}<div class="pad">
    <h2 id="dlg-title" dir="auto">${tr('Collections')}</h2>
    <p class="pr-help">Franchises in your library, and the movies of each that you do not have yet. The list of parts comes from TMDB.</p>
    ${!COLL.tmdb ? `<div class="err-box" style="background:var(--warn-bg);border-color:var(--warn);color:var(--warn)">Collections need a free TMDB key. Add one in Settings → Online data, then run <b>Scan list &amp; update</b>.</div>` : ''}
    ${COLL.tmdb && cs.length && fetched < cs.length ? `<div class="btns" style="margin-bottom:12px"><button type="button" class="btn" id="c-fetch">${I('download', 'sm')}Check for missing movies (${cs.length - fetched} not checked yet)</button></div>` : ''}
    <div class="tabs" role="group" aria-label="Show">${[['incomplete', `Missing movies`, inc.length], ['complete', 'Complete', cs.filter(c => c.fetched && !c.missing.length).length], ['all', 'All', cs.length]].map(([k, l, n]) => `<button type="button" class="chip${CTAB === k ? ' on' : ''}" aria-pressed="${CTAB === k}" data-ctab="${k}">${l}<small>${n}</small></button>`).join('')}</div>
    <div class="ck-list">${list.slice(0, 120).map((c, i) => `<div class="ck iss"><div style="min-width:0">
        <div class="im"><b>${esc(c.name)}</b> <small>${c.fetched ? `you have ${c.have.length} of ${c.total}` : `${c.have.length} in your library, parts not checked`}</small></div>
        <div class="ifiles">${c.have.map(m => `<div class="ifile"><span class="q good">Have</span><button type="button" class="link" data-copen="${m.k}">${esc(m.title)}${m.year ? ` (${m.year})` : ''}</button></div>`).join('')}
        ${c.missing.map(m => `<div class="ifile"><span class="q warn">Missing</span><span>${esc(m.title)}${m.year ? ` (${m.year})` : ''}</span></div>`).join('')}</div></div>
        <div class="isbtn">${c.missing.length ? `<button type="button" class="btn outline small" data-cwish="${cs.indexOf(c)}">Add ${c.missing.length} missing to wishlist</button>` : ''}
        <button type="button" class="btn ghost small" data-csearch="${esc(c.name)}">Show in library</button></div></div>`).join('')
      || `<div class="hint">${cs.length ? 'Nothing in this list.' : 'No collections known yet.'}</div>`}</div>
    ${list.length > 120 ? `<p class="hint">Showing the first 120 of ${list.length}.</p>` : ''}</div>`;
}

// ---------------- rename plan ----------------
// what the rename window works on: all movies, one folder, or the chosen movies (keys)
const RN = { folder: '', keys: null, todo: 0 };
const rnBody = extra => ({ folder: RN.folder, keys: RN.keys, ...extra });
async function openRename(pattern, note) {
  const r = await api('/api/rename-plan', rnBody({ pattern }));
  RN.todo = r.todo || 0;
  $('#dlg').classList.add('wide');
  $('#dlg').dataset.mode = 'rename';
  const none = !r.error && !r.total;
  const chips = Object.entries(r.fields || {}).map(([k, d]) => `<button type="button" class="btn ghost small" data-rnadd="{${k}}" title="${esc(d)}">{${k}}</button>`).join(' ');
  const kind = x => x.kind === 'folder' ? 'Folder' : x.kind === 'side' ? 'Subtitle' : 'File';
  $('#dlg').innerHTML = `${closeBtn}<div class="pad">
    <h2 id="dlg-title" dir="auto">${tr('Rename plan')}</h2>
    <p class="pr-help">A tidy name for every movie file, its subtitles, and the folder of the movie. You choose the pattern and what to rename. Nothing is renamed until you press Rename; a name that is already taken is never renamed over, and the last rename can be undone.</p>
    <div class="setrow"><label for="rn-folder">What to rename<small>All movies, or only the ones in one folder.</small></label>
      <div>${RN.keys ? `<b>${RN.keys.length.toLocaleString()} selected movies</b>` : `<input type="text" id="rn-folder" dir="ltr" value="${esc(RN.folder)}" placeholder="Folder path (empty = all movies)" spellcheck="false">`}
      <div class="btns" style="margin-top:6px">${RN.keys ? '' : '<button type="button" class="btn small" data-rnpreview>Show this folder</button>'}${RN.keys || RN.folder ? '<button type="button" class="btn ghost small" data-rnall>All movies</button>' : ''}${r.canUndo ? '<button type="button" class="btn ghost small" data-rnundo>Undo last rename</button>' : ''}</div></div></div>
    ${note ? `<div class="err-box" role="status" style="background:var(--warn-bg);border-color:var(--warn);color:var(--warn);white-space:pre-line">${esc(note)}</div>` : ''}
    <div class="setrow"><label for="rn-pattern">Name pattern<small>Type your own pattern, or press a field to add it. Empty fields vanish with their brackets. The pattern is kept.</small></label>
      <div><input type="text" id="rn-pattern" dir="ltr" value="${esc(r.pattern)}" spellcheck="false">
      <div class="btns" style="margin-top:6px">${chips}</div>
      <div class="btns" style="margin-top:6px"><button type="button" class="btn small" data-rnpreview>Preview</button><button type="button" class="btn ghost small" data-rnreset>Default pattern</button></div></div></div>
    ${r.error ? `<div class="err-box" role="alert">${esc(r.error)}</div>` : ''}
    ${none ? `<div class="err-box" style="background:var(--warn-bg);border-color:var(--warn);color:var(--warn)">${RN.folder ? (r.unknown ? `${r.unknown.toLocaleString()} videos here could not be identified` : 'No video files in this folder.') : RN.keys ? 'No file locations for these movies. Type the folder with their files under What to rename.' : 'The app does not know where your movies are. Type a folder under What to rename, or add your movie folders in Settings → General.'}</div>` : r.error ? '' : `
    <div class="statgrid"><div class="stat"><b>${r.todo.toLocaleString()}</b><span>to rename${r.folders ? ` (${r.folders.toLocaleString()} folders)` : ''}</span></div><div class="stat"><b>${r.same.toLocaleString()}</b><span>already named like this</span></div><div class="stat"><b>${r.conflicts.toLocaleString()}</b><span>skipped: name taken</span></div>${r.unknown ? `<div class="stat"><b>${r.unknown.toLocaleString()}</b><span>not identified, left as they are</span></div>` : ''}</div>
    <div class="ck-list">${r.sample.slice(0, 40).map(x => `<div class="ck iss"><div style="min-width:0"><div class="nm"><small class="dim">${kind(x)}</small> ${esc(x.old)}</div><div class="im">${I('chev', 'sm')} <b>${esc(x.new)}</b></div></div></div>`).join('')}</div>
    ${r.todo > 40 ? `<p class="hint">Showing 40 of ${r.todo.toLocaleString()}. The files contain all of them.</p>` : ''}
    <div class="bar-actions"><span class="grow"></span><button type="button" class="btn ghost" data-rplan="list">New names (.txt)</button><button type="button" class="btn ghost" data-rplan="csv">Plan (.csv)</button><button type="button" class="btn ghost" data-rplan="bat">${I('download', 'sm')}Rename script (.bat)</button><button type="button" class="btn" data-rnapply${r.todo ? '' : ' disabled'}>Rename ${r.todo.toLocaleString()}</button></div>`}
  </div>`;
  showModal('dlg-title');
}

// ---------------- backup ----------------
async function importBackup(file) {
  let data; try { data = JSON.parse(await file.text()); } catch { return toast('That file is not a MovieShelf backup.', 'err'); }
  const r = await api('/api/backup/import', { data });
  if (r.error) return toast(r.error, 'err');
  const n = r.restored;
  toast(`Restored ${n.user} movie notes and flags, ${n.manual} manual matches, ${n.views} views, ${n.wishlist} wishlist items` + (n.lists ? `, ${n.lists} list names` : ''));
  await loadViews(); poll(); setTimeout(() => load(true), 800);
}

// ---------------- select mode and bulk actions ----------------
let SELMODE = false, SELLAST = -1;
const SEL = new Set();
function setSelMode(on) {
  SELMODE = on;
  document.body.classList.toggle('selecting', on);
  $('#selBtn').setAttribute('aria-pressed', on);
  $('#selBtn').classList.toggle('on', on);
  if (!on) SEL.clear();
  paintSel();
}
function paintSel() {
  $$('.card[data-k], tr[data-k]').forEach(el => { const on = SEL.has(el.dataset.k); el.classList.toggle('selected', on); el.setAttribute('aria-selected', on); });
  const n = SEL.size;
  $('#bulk').classList.toggle('hidden', !SELMODE);
  $('#bulk-n').textContent = n ? `${n.toLocaleString()} ${tr('selected')}` : tr('Click movies to select them');
  $$('#bulk [data-bulk], #bulk-rate').forEach(b => { b.disabled = !n; });
}
function selClick(el, e) {
  const m = ALL[+el.dataset.i];
  const at = VIEW.indexOf(m);
  if (e?.shiftKey && SELLAST >= 0 && at >= 0) {  // shift-click: everything between the last click and this one
    const [a, b] = [Math.min(SELLAST, at), Math.max(SELLAST, at)];
    for (let i = a; i <= b; i++) SEL.add(VIEW[i].k);
  } else SEL.has(m.k) ? SEL.delete(m.k) : SEL.add(m.k);
  SELLAST = at;
  paintSel();
}
async function bulkSet(data, msg) {
  const keys = [...SEL]; if (!keys.length) return;
  await api('/api/user/bulk', { keys, data });
  const when = new Date().toISOString().slice(0, 19).replace('T', ' ');
  for (const m of ALL) if (SEL.has(m.k)) { Object.assign(m, data); if ('watched' in data) m.watched_at = data.watched ? (m.watched_at || when) : null; }
  buildFacets(); apply(Math.max(rendered, 150));
  toast(`${msg}: ${keys.length.toLocaleString()} ${keys.length === 1 ? 'movie' : 'movies'}`);
}
$('#selBtn').addEventListener('click', () => setSelMode(!SELMODE));
$('#bulk').addEventListener('click', async e => {
  const b = e.target.closest('[data-bulk]'); if (!b) return;
  const a = b.dataset.bulk;
  if (a === 'all') { VIEW.forEach(m => SEL.add(m.k)); return paintSel(); }
  if (a === 'none') { SEL.clear(); return paintSel(); }
  if (a === 'done') return setSelMode(false);
  if (a === 'fav') return bulkSet({ fav: 1 }, 'Added to favorites');
  if (a === 'unfav') return bulkSet({ fav: 0 }, 'Removed from favorites');
  if (a === 'seen') return bulkSet({ watched: 1 }, 'Marked watched');
  if (a === 'unseen') return bulkSet({ watched: 0 }, 'Marked not watched');
  if (a === 'wish') return wishAdd(ALL.filter(m => SEL.has(m.k)).map(m => ({ title: m.en || m.title, year: m.year, tconst: m.tt ? +m.tt.slice(2) : null, source: 'Selection' })));
  if (a === 'export') return openExport();
  if (a === 'copy') return openCopy([...SEL]);
  if (a === 'rename') { RN.folder = ''; RN.keys = [...SEL]; return openRename(); }
  if (a === 'remove') {
    const ok = await removeFromList(ALL.filter(m => SEL.has(m.k)).flatMap(m => m.files.map(f => f.id)));
    if (ok) { SEL.clear(); paintSel(); }
  }
});
$('#bulk-rate').addEventListener('change', async e => {
  const v = +e.target.value; e.target.value = '';
  if (v) await bulkSet({ myrating: v }, `Rated ${v}/10`);
});

// ---------------- watch next ----------------
const WN = { pool: 'view', unwatched: true, maxrt: 0, minr: 0, mode: 'rated', picks: [] };
function wnPool() {
  return (WN.pool === 'all' ? ALL : VIEW).filter(m => (!WN.unwatched || !m.watched) && (!WN.maxrt || (m.runtime && m.runtime <= WN.maxrt)) && (!WN.minr || m.rating >= WN.minr));
}
function wnShuffle(list) { for (let i = list.length - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)); [list[i], list[j]] = [list[j], list[i]]; } return list; }
function wnPick(n = 6) {
  let pool = wnPool();
  if (WN.mode === 'rated') pool = [...pool].sort((a, b) => (b.rating || 0) - (a.rating || 0) || (b.votes || 0) - (a.votes || 0)).slice(0, 40);
  if (WN.mode === 'gems') pool = pool.filter(m => m.rating >= 7.2 && (m.votes || 0) < 60000);
  WN.picks = wnShuffle([...pool]).slice(0, n);
}
function wnCard(m) {
  return `<article class="wn-card"><button type="button" class="wn-open" data-wopen="${esc(m.k)}" aria-label="Open ${esc(m.en || m.title)}"><div class="pw">${posterHtml(m)}</div></button>
    <div class="t" dir="auto">${esc(m.dt || m.en || m.title)}</div><div class="m">${[m.year, fmtRun(m.runtime), m.rating ? 'IMDb ' + m.rating.toFixed(1) : ''].filter(Boolean).join(' · ')}</div>
    <div class="m">${esc((m.genres || []).slice(0, 3).join(', '))}</div>
    <button type="button" class="btn outline small" data-wseen="${esc(m.k)}">${I('check', 'sm')}Watched</button></article>`;
}
function wnView(repick = true) {
  if (repick) wnPick();
  const hist = ALL.filter(m => m.watched && m.watched_at).sort((a, b) => b.watched_at.localeCompare(a.watched_at)).slice(0, 8);
  const poolN = wnPool().length;
  const sel = (id, label, opts, cur) => `<div><label for="${id}">${label}</label><div class="sel"><select id="${id}">${opts.map(([v, l]) => `<option value="${v}"${String(cur) === String(v) ? ' selected' : ''}>${l}</option>`).join('')}</select></div></div>`;
  $('#dlg').innerHTML = `${closeBtn}<div class="pad" id="wn">
    <h2 id="dlg-title" dir="auto">${tr('Watch next')}</h2>
    <div class="wn-controls">
      ${sel('wn-pool', 'Choose from', [['view', `Current results (${VIEW.length.toLocaleString()})`], ['all', `Whole library (${ALL.length.toLocaleString()})`]], WN.pool)}
      ${sel('wn-mode', 'Kind of pick', [['rated', 'Best rated'], ['random', 'Surprise me'], ['gems', 'Hidden gems']], WN.mode)}
      ${sel('wn-rt', 'Length', [[0, 'Any'], [100, 'Up to 100 min'], [120, 'Up to 2 h'], [150, 'Up to 2.5 h']], WN.maxrt)}
      ${sel('wn-r', 'IMDb rating', [[0, 'Any'], [6, '6 and up'], [7, '7 and up'], [8, '8 and up']], WN.minr)}
      <label class="check"><input type="checkbox" id="wn-unseen"${WN.unwatched ? ' checked' : ''}><span>Only movies I have not watched</span></label>
    </div>
    <p class="hint">${poolN.toLocaleString()} movies match.${WN.mode === 'gems' ? ' Hidden gems: rated 7.2 or more with fewer than 60,000 votes.' : ''}</p>
    ${WN.picks.length ? `<div class="wn-grid">${WN.picks.map(wnCard).join('')}</div>` : '<div class="hint">Nothing matches. Loosen a setting above.</div>'}
    <div class="btns" style="margin:14px 0 4px"><button type="button" class="btn" id="wn-shuffle">${I('copy', 'sm')}Pick again</button></div>
    ${hist.length ? `<h3 class="wn-h">Recently watched</h3><div class="wn-hist">${hist.map(m => `<button type="button" class="link" data-wopen="${esc(m.k)}">${esc(m.en || m.title)}${m.year ? ` (${m.year})` : ''}</button><small>${m.watched_at.slice(0, 10)}</small>`).join('')}</div>` : ''}
  </div>`;
}
function openWatchNext() {
  wnView(true);
  $('#dlg').dataset.mode = 'wn';
  showModal('dlg-title');
}
$('#modal').addEventListener('change', e => {
  if (!e.target.closest?.('#wn')) return;
  const id = e.target.id;
  if (id === 'wn-pool') WN.pool = e.target.value;
  if (id === 'wn-mode') WN.mode = e.target.value;
  if (id === 'wn-rt') WN.maxrt = +e.target.value;
  if (id === 'wn-r') WN.minr = +e.target.value;
  if (id === 'wn-unseen') WN.unwatched = e.target.checked;
  wnView(true);
});

// ---------------- help and language ----------------
let HELP_SECTION = null;
async function openHelp(id) {
  HELP_SECTION = id || null;
  const d = $('#dlg');
  d.classList.add('wide', 'help');
  d.dataset.mode = 'help';
  d.innerHTML = `${closeBtn}<div class="pad helppad"><div class="helphead"><h2 id="dlg-title" dir="auto">${tr('Help')}</h2>
    <div class="btns"><button type="button" class="btn outline small" data-hlang>${isFa() ? 'English' : 'فارسی'}</button>
    <a class="btn outline small" href="/static/help.html${id ? '#' + id : ''}" target="_blank">${tr('Open as a page')}</a></div></div><div id="helpbox"></div></div>`;
  showModal('dlg-title');
  await helpMount($('#helpbox'), LANG, id);
}
function langBtn() {
  $('#langBtn .lang-t').textContent = isFa() ? 'EN' : 'FA';
  $('#langBtn').setAttribute('aria-label', isFa() ? 'زبان' : 'Language');
}
function setLang(l) {
  LANG = l === 'fa' ? 'fa' : 'en';
  try { localStorage.setItem('lang', LANG); } catch { }
  applyI18n(); langBtn();
  buildFacets(); renderViews(); applyTheme(themePref()); render(Math.max(rendered, 150)); renderActive(); paintSel();
  if ($('#modal').classList.contains('hidden')) return;
  const mode = $('#dlg').dataset.mode;  // reopen the window that is showing so its menu text follows
  if (mode === 'help') openHelp(HELP_SECTION);
  else if (mode === 'settings') openSettings(STAB);
  else if (mode === 'problems') probList();
  else if (mode === 'wish') wishView();
  else if (mode === 'coll') collView();
  else if (mode === 'wn') wnView(false);
  else if (mode === 'stats') openStats();
}
// a "?" in the corner of the windows that have a Help topic; the window text is rebuilt often, so it is re-added when needed
const HELP_FOR = { loadlist: 'check', settings: 'settings', problems: 'problems', export: 'export', check: 'check', wn: 'collection', wish: 'collection', coll: 'collection', rename: 'files', stats: 'collection' };
new MutationObserver(() => {
  const d = $('#dlg'), id = HELP_FOR[d.dataset.mode];
  if (id && !d.querySelector(':scope > .helplink')) d.insertAdjacentHTML('afterbegin', `<button type="button" class="helplink" data-help="${id}" aria-label="${tr('Help')}" title="${tr('Help')}">?</button>`);
}).observe($('#dlg'), { childList: true });
$('#helpBtn').addEventListener('click', () => openHelp());
$('#langBtn').addEventListener('click', () => setLang(isFa() ? 'en' : 'fa'));
$('#modal').addEventListener('click', e => { const h = e.target.closest('[data-help]'); if (h) { e.stopPropagation(); openHelp(h.dataset.help); } }, true);

// ---------------- full backup ----------------
let QUIET = false;  // while a backup job is watched here, poll() does not add its generic "Update finished" toast
async function watchJob(okMsg) {
  QUIET = true;
  try {
    for (; ;) {
      await new Promise(r => setTimeout(r, 1500));
      const st = await api('/api/status');
      if (!st.job.running) { st.job.error ? toast(st.job.error, 'err') : toast(okMsg); return !st.job.error; }
    }
  } finally { QUIET = false; poll(); }
}
const mb = n => fmtSize(n) || '0 MB';

async function openFullSave() {
  const i = await api('/api/backup/full/info');
  const d = $('#dlg');
  d.dataset.mode = 'fullbackup';
  d.innerHTML = `${closeBtn}<div class="pad" id="fb">
    <h2 id="dlg-title">Save a full backup</h2>
    <p class="pr-help">One .zip file with what you tick below. Restoring it on this or another PC brings everything back.</p>
    <label class="check"><input type="checkbox" checked disabled><span>The library: every movie, match, detail, score, your favorites, watched flags, ratings, notes, saved views, wishlist <small>(${mb(i.db)})</small></span></label>
    <label class="check"><input type="checkbox" checked disabled><span>All settings (list folder, movie folders, update options, theme choices of the app)</span></label>
    <label class="check"><input type="checkbox" id="fb-keys" ${i.keys ? 'checked' : 'disabled'}><span>API keys (TMDB, OMDb)${i.keys ? '' : ' <small>(none set)</small>'}<br><small style="color:var(--muted-foreground)">Stored in the file as plain text. Keep the backup private.</small></span></label>
    <label class="check"><input type="checkbox" id="fb-lists" ${i.lists.n ? 'checked' : 'disabled'}><span>Your list files <small>(${i.lists.n} files, ${mb(i.lists.bytes)})</small></span></label>
    <label class="check"><input type="checkbox" id="fb-posters" ${i.posters.n ? 'checked' : 'disabled'}><span>Posters <small>(${i.posters.n.toLocaleString()} files, ${mb(i.posters.bytes)})</small></span></label>
    <label class="check"><input type="checkbox" id="fb-imdb"><span>IMDb data <small>(${mb(i.imdb.bytes)})</small><br><small style="color:var(--muted-foreground)">Can be downloaded again, so it is off by default. Tick it to restore without downloading 1.9 GB.</small></span></label>
    <div class="bar-actions"><span class="grow" id="fb-sum" role="status"></span><button type="button" class="btn outline" data-close>Cancel</button><button type="button" class="btn" id="fb-go">${I('download')}Save backup…</button></div>
  </div>`;
  d._fb = i;
  showModal('dlg-title');
  fbSum();
}
function fbSum() {
  const i = $('#dlg')._fb; if (!i || !$('#fb')) return;
  const on = id => $(id)?.checked && !$(id).disabled;
  const total = i.db + (on('#fb-lists') ? i.lists.bytes : 0) + (on('#fb-posters') ? i.posters.bytes : 0) + (on('#fb-imdb') ? i.imdb.bytes : 0);
  $('#fb-sum').textContent = `About ${mb(total)} before compression`;
}
async function fbSave() {
  const opts = { keys: $('#fb-keys').checked, lists: $('#fb-lists').checked, posters: $('#fb-posters').checked, imdb: $('#fb-imdb').checked };
  const a = window.pywebview?.api;
  let path = null;
  if (a?.save_backup) {
    try { path = await a.save_backup(`MovieShelf full backup ${new Date().toISOString().slice(0, 10)}.zip`); } catch { }
    if (!path) return toast('Cancelled', 'info');
  }
  const r = await api('/api/backup/full/save', { path, options: opts });
  if (r.error) return toast(r.error, 'err');
  if (!r.started) return toast('Another update is running. Try again when it has finished.', 'err');
  closeModal(); poll();
  toast('Saving the backup. Progress shows at the top.', 'info');
  if (await watchJob(`Full backup saved: ${r.path}`)) { /* the path is also in the activity log */ }
}

async function openFullLoad(first) {
  const d = $('#dlg');
  d.dataset.mode = 'fullbackup';
  d._first = !!first;  // first run: nothing to replace, so no safety question, and the missing parts are fetched afterwards
  d.innerHTML = `${first ? '' : closeBtn}<div class="pad" id="fb">
    <h2 id="dlg-title">Load a full backup</h2>
    <p class="pr-help">${first ? 'Pick a backup .zip made by Save a full backup. It brings back your library, settings, API keys, list files and posters. Anything the backup does not hold (such as the IMDb data) is downloaded afterwards.'
      : 'Pick a backup .zip made by Save a full backup. What you choose below replaces what you have now. A copy of your current library, settings and list files is saved first in <code>data\\backups\\before-restore-…</code>.'}</p>
    <div class="setrow"><label for="fb-path">Backup file</label>
      <div class="line"><input type="text" id="fb-path" dir="ltr" placeholder="C:\\Backups\\MovieShelf full backup.zip"><button type="button" class="btn outline" id="fb-browse">Browse…</button><button type="button" class="btn outline" id="fb-check">Check</button></div></div>
    <div id="fb-info"></div>
    <div class="bar-actions"><span class="grow" id="fb-sum" role="status"></span>${first ? '<button type="button" class="btn outline" id="fb-back">Back</button>' : '<button type="button" class="btn outline" data-close>Cancel</button>'}<button type="button" class="btn${first ? '' : ' danger'}" id="fb-restore" disabled>${first ? 'Restore' : 'Restore…'}</button></div>
  </div>`;
  showModal('dlg-title');
}
async function fbCheck() {
  const path = $('#fb-path').value.trim().replace(/^"|"$/g, ''); if (!path) return $('#fb-path').focus();
  const m = await api('/api/backup/full/inspect', { path });
  const box = $('#fb-info');
  if (m.error) { $('#fb-restore').disabled = true; box.innerHTML = `<div class="err-box" role="alert">${esc(m.error)}</div>`; return; }
  const has = m.has || {};
  box.innerHTML = `<div class="stat" style="margin-bottom:12px"><b style="font-size:16px">Made ${esc(m.created)}</b><span>${mb(m.size)} · ${has.lists || 0} list files · ${(has.posters || 0).toLocaleString()} posters · ${has.imdb ? 'IMDb data included' : 'no IMDb data'} · API keys ${m.has_keys ? 'included' : 'not included'}</span></div>
    <label class="check"><input type="checkbox" checked disabled><span>The library (replaces your current one)</span></label>
    <label class="check"><input type="checkbox" id="fr-settings" ${m.has_settings ? 'checked' : 'disabled'}><span>Settings</span></label>
    <label class="check"><input type="checkbox" id="fr-keys" ${m.has_keys ? 'checked' : 'disabled'}><span>API keys</span></label>
    <label class="check"><input type="checkbox" id="fr-lists" ${has.lists ? 'checked' : 'disabled'}><span>List files</span></label>
    <label class="check"><input type="checkbox" id="fr-posters" ${has.posters ? 'checked' : 'disabled'}><span>Posters</span></label>
    <label class="check"><input type="checkbox" id="fr-imdb" ${has.imdb ? 'checked' : 'disabled'}><span>IMDb data (large; replaces the downloaded data)</span></label>`;
  $('#fb-restore').disabled = false;
}
async function fbRestore() {
  const path = $('#fb-path').value.trim().replace(/^"|"$/g, '');
  const on = id => !!$(id) && $(id).checked && !$(id).disabled;
  const options = { settings: on('#fr-settings'), keys: on('#fr-keys'), lists: on('#fr-lists'), posters: on('#fr-posters'), imdb: on('#fr-imdb') };
  const first = $('#dlg')._first;
  if (!first && !await confirmBox({ title: 'Replace your library with this backup?', text: 'Your current library and the parts you ticked are replaced. A safety copy is saved first, so this can be undone.', ok: 'Restore', danger: true })) return;
  const r = await api('/api/backup/full/restore', { path, options, update: first });
  if (r.error) return toast(r.error, 'err');
  if (!r.started) return toast('Another update is running. Try again when it has finished.', 'err');
  closeModal(); poll();
  toast('Restoring. Progress shows at the top.', 'info');
  if (!await watchJob('Backup restored')) return;
  const res = await api('/api/backup/full/result');
  if (res.warnings?.length) await confirmBox({ title: 'Restored, with notes', text: res.warnings.join('\n'), ok: 'OK' });
  location.reload();
}
$('#modal').addEventListener('click', async e => {
  if ($('#dlg').dataset.mode !== 'fullbackup') return;
  const t = e.target.closest('button'); if (!t) return;
  if (t.id === 'fb-go') return fbSave();
  if (t.id === 'fb-check') return fbCheck();
  if (t.id === 'fb-restore') return fbRestore();
  if (t.id === 'fb-back') return openWelcome();
  if (t.id === 'fb-browse') {
    const a = window.pywebview?.api;
    if (!a?.pick_backup) return $('#fb-path').focus();
    let p = null; try { p = await a.pick_backup(); } catch { }
    if (p) { $('#fb-path').value = p; fbCheck(); }
  }
});
$('#modal').addEventListener('change', e => { if (e.target.closest?.('#fb')) fbSum(); });
$('#modal').addEventListener('keydown', e => { if (e.key === 'Enter' && e.target.id === 'fb-path') fbCheck(); if (e.key === 'Enter' && (e.target.id === 'rn-pattern' || e.target.id === 'rn-folder')) { RN.folder = $('#rn-folder')?.value.trim() ?? RN.folder; openRename($('#rn-pattern').value.trim()); } });

// ---------------- first run ----------------
// Setup only installs the program. The first start asks how to begin: load a backup, or start fresh (downloads IMDb data
// and builds the library from the list).
// ---------------- first-run steps: a fresh install (or a new list) shows nothing else until the library is set up ----------------
// 1 name the list, 2 its movie folder or list file, 3 the IMDb data, 4 optional keys, 5 an internet check, 6 start.
let FIRST_RUN = false;
const WZ = { step: 0, name: '', media: '', list: '', download: true, tmdb: '', omdb: '', imdb: false, net: null, others: [] };
const WZ_STEPS = ['Name', 'Movies', 'IMDb data', 'Keys', 'Internet', 'Start'];
async function openWelcome() {
  FIRST_RUN = true;
  document.body.classList.add('firstrun');
  try {
    const info = await api('/api/firstrun/info');
    WZ.imdb = !!info.imdb;
    WZ.others = info.others || [];   // a new list: the lists already set up can still be opened instead
    WZ.name = WZ.name || (info.name && info.name !== 'My movies' ? info.name : tr('My movies'));
  } catch { }
  wzShow();
}
function wzShow() {
  const d = $('#dlg');
  d.dataset.mode = 'welcome';
  d.classList.remove('wide');
  const s = WZ.step;
  const dots = `<ol class="wz-dots" aria-label="${esc(tr('Steps'))}">${WZ_STEPS.map((t, i) => `<li class="${i < s ? 'done' : i === s ? 'on' : ''}"${i === s ? ' aria-current="step"' : ''}><span>${i + 1}</span>${tr(t)}</li>`).join('')}</ol>`;
  const body = [
    () => `<h2 id="dlg-title">${tr('Welcome to MovieShelf')}</h2>
      <p class="pr-help">${tr('A few steps set up your library. First, give this list a name: you can keep several lists later (a home collection, a children’s one, a friend’s disk), each with its own movies and settings.')}</p>
      <label class="lbl" for="wz-name">${tr('List name')}</label>
      <input type="text" id="wz-name" maxlength="60" dir="auto" value="${esc(WZ.name)}" autocomplete="off">
      <p class="hint" style="margin-top:14px">${tr('Have a full backup from this or another PC?')} <button type="button" class="link" id="wl-backup">${tr('Load a backup instead')}</button></p>
      ${WZ.others.length ? `<p class="hint">${tr('Or open a list you already have:')} ${WZ.others.map(x => `<button type="button" class="link" data-wzlist="${esc(x.id)}" dir="auto">${esc(x.name)}</button>`).join(', ')}</p>` : ''}`,
    () => `<h2 id="dlg-title">${tr('Where are your movies?')}</h2>
      <p class="pr-help">${tr('Give a movie folder, a list of movie names, or both. One is enough.')}</p>
      <div class="setrow"><label for="wl-media">${tr('Movie folder')}<small>${tr('The app goes through it by itself and lists every movie it finds. More folders can be added later in Settings.')}</small></label>
        <div class="line"><input type="text" id="wl-media" dir="ltr" placeholder="D:\\Movies" value="${esc(WZ.media)}"><button type="button" class="btn outline" id="wl-browse-media">${tr('Browse…')}</button></div></div>
      <div class="setrow"><label for="wl-list">${tr('Movie list')}<small>${tr('A .txt or .csv file with movie names, or a folder of them. More can be loaded later with the Load list button.')}</small></label>
        <div class="line"><input type="text" id="wl-list" dir="ltr" placeholder="D:\\Lists\\movies.txt" value="${esc(WZ.list)}"><button type="button" class="btn outline" id="wl-browse-list">${tr('Choose a file…')}</button></div></div>`,
    () => `<h2 id="dlg-title">${tr('The IMDb data')}</h2>
      ${WZ.imdb ? `<p class="pr-help">${tr('The IMDb data is already on this PC (another list downloaded it). Lists share it, so nothing more is downloaded.')}</p>`
        : `<p class="pr-help">${tr('MovieShelf finds your movies in IMDb’s free data: titles, years, ratings, people. It is about 2 GB and takes 10 to 20 minutes to download and prepare, once; every list shares it.')}</p>
      <fieldset class="opts"><legend class="sr-only">${tr('The IMDb data')}</legend>
        <label class="opt"><input type="radio" name="wz-dl" value="1"${WZ.download ? ' checked' : ''}><span><b>${tr('Download it now (recommended)')}</b><small>${tr('The library is built as soon as the download ends.')}</small></span></label>
        <label class="opt"><input type="radio" name="wz-dl" value="0"${WZ.download ? '' : ' checked'}><span><b>${tr('Later')}</b><small>${tr('Nothing is downloaded now. Press Update when you are ready; until then the library stays empty.')}</small></span></label>
      </fieldset>`}`,
    () => `<h2 id="dlg-title">${tr('Online extras (optional)')}</h2>
      <p class="pr-help">${tr('Free keys add posters, plot summaries and critic scores. Skip this if you like: they can be added later in Settings.')}</p>
      <div class="setrow"><label for="wz-tmdb">${tr('TMDB key')}<small>${tr('Posters in better quality, plot summaries, cast photos. Free at themoviedb.org.')}</small></label>
        <input type="text" id="wz-tmdb" dir="ltr" autocomplete="off" spellcheck="false" value="${esc(WZ.tmdb)}"></div>
      <div class="setrow"><label for="wz-omdb">${tr('OMDb key')}<small>${tr('Rotten Tomatoes and Metacritic scores. Free at omdbapi.com.')}</small></label>
        <input type="text" id="wz-omdb" dir="ltr" autocomplete="off" spellcheck="false" value="${esc(WZ.omdb)}"></div>`,
    () => {
      const n = WZ.net;
      const row = (label, ok, err) => `<li class="${ok === true ? 'good' : ok === false ? 'bad' : ''}">${I(ok === true ? 'check' : ok === false ? 'alert' : 'clock', 'sm')}<span><b>${tr(label)}</b>${ok === false && err ? ` <small dir="ltr">${esc(err)}</small>` : ''}</span></li>`;
      return `<h2 id="dlg-title">${tr('Internet check')}</h2>
      <p class="pr-help">${tr('MovieShelf checks that it can reach the movie data and that your keys work.')}</p>
      ${!n ? `<p role="status" class="hint">${tr('Checking…')}</p>` : `<ul class="wz-net" role="status">
        ${row('IMDb data', n.imdb, n.imdb_error)}
        ${n.tmdb !== null ? row('TMDB key', n.tmdb, n.tmdb_error) : ''}
        ${n.omdb !== null ? row('OMDb key', n.omdb, n.omdb_error) : ''}</ul>
        ${!n.imdb ? `<p class="err-box" role="alert">${tr(WZ.download && !WZ.imdb ? 'The IMDb data cannot be reached, so the download would fail. Check the connection and try again, or go back and choose Later.' : 'No connection right now. MovieShelf works offline with what it has; online extras wait for a connection.')}</p>` : ''}
        ${n.tmdb === false || n.omdb === false ? `<p class="hint">${tr('A key that does not work is not saved. Go back to fix it, or go on without it.')}</p>` : ''}
        <button type="button" class="btn outline small" id="wz-recheck">${tr('Check again')}</button>`}`;
    },
    () => `<h2 id="dlg-title">${tr('Ready')}</h2>
      <ul class="wz-sum">
        <li><b>${tr('List name')}:</b> <span dir="auto">${esc(WZ.name)}</span></li>
        ${WZ.media ? `<li><b>${tr('Movie folder')}:</b> <span dir="ltr">${esc(WZ.media)}</span></li>` : ''}
        ${WZ.list ? `<li><b>${tr('Movie list')}:</b> <span dir="ltr">${esc(WZ.list)}</span></li>` : ''}
        <li><b>${tr('The IMDb data')}:</b> ${tr(WZ.imdb ? 'already here' : WZ.download ? 'downloaded now' : 'later, with the Update button')}</li>
        <li><b>${tr('Keys')}:</b> ${[WZ.tmdb && WZ.net?.tmdb !== false ? 'TMDB' : '', WZ.omdb && WZ.net?.omdb !== false ? 'OMDb' : ''].filter(Boolean).join(', ') || tr('none')}</li>
      </ul>
      <p class="pr-help">${tr(WZ.imdb || WZ.download ? 'Start reads your movies and builds the library. Progress shows at the top, and you can use the app meanwhile.' : 'Start saves these choices. Press Update when you want to download the IMDb data and build the library.')}</p>`,
  ][s]();
  const last = s === WZ_STEPS.length - 1, blocked = s === 4 && (!WZ.net || (!WZ.net.imdb && WZ.download && !WZ.imdb));
  d.innerHTML = `<div class="pad wz" id="wl">${dots}${body}
    <div id="wl-err"></div>
    <div class="bar-actions">${s ? `<button type="button" class="btn outline" id="wz-back">${tr('Back')}</button>` : ''}<span class="grow"></span>
      <button type="button" class="btn" id="${last ? 'wl-go' : 'wz-next'}"${blocked ? ' disabled' : ''}>${tr(last ? 'Start' : 'Next')}</button></div></div>`;
  showModal('dlg-title');
  const f = $('#wl input:not([type=radio])') || $('#wl input:checked') || $('#wz-next') || $('#wl-go');
  f?.focus();
  if (f?.id === 'wz-name') f.select();   // the suggested name is replaced by typing
  if (s === 4 && !WZ.net && !WZ.checking) wzCheck();
}
async function wzCheck() {
  if (WZ.checking) return;
  WZ.checking = true;   // the step is drawn again while it checks: it must not start a second check
  WZ.net = null;
  if (WZ.step === 4) wzShow();
  const r = await api('/api/firstrun/check', { tmdb_key: WZ.tmdb, omdb_key: WZ.omdb }).catch(() => ({ imdb: false, imdb_error: 'MovieShelf did not answer', tmdb: null, omdb: null }));
  WZ.checking = false;
  WZ.net = r;
  if (WZ.step === 4 && $('#dlg').dataset.mode === 'welcome') wzShow();
}
function wzErr(msg) { $('#wl-err').innerHTML = `<div class="err-box" role="alert">${esc(msg)}</div>`; }
function wzRead() {  // keeps what was typed when going back and forth
  const v = id => $(id) ? $(id).value.trim().replace(/^"|"$/g, '') : null;
  if (v('#wz-name') != null) WZ.name = v('#wz-name');
  if (v('#wl-media') != null) WZ.media = v('#wl-media');
  if (v('#wl-list') != null) WZ.list = v('#wl-list');
  if ($('[name=wz-dl]:checked')) WZ.download = $('[name=wz-dl]:checked').value === '1';
  if (v('#wz-tmdb') != null) { if (v('#wz-tmdb') !== WZ.tmdb) WZ.net = null; WZ.tmdb = v('#wz-tmdb'); }
  if (v('#wz-omdb') != null) { if (v('#wz-omdb') !== WZ.omdb) WZ.net = null; WZ.omdb = v('#wz-omdb'); }
}
$('#modal').addEventListener('click', async e => {
  if ($('#dlg').dataset.mode !== 'welcome') return;
  const t = e.target.closest('button'); if (!t) return;
  if (t.id === 'wl-backup') return openFullLoad(true);
  if (t.dataset.wzlist) return switchList(t.dataset.wzlist);
  if (t.id === 'wl-browse-list') {
    const p = await pickNative('file');
    if (p) $('#wl-list').value = p; else if (p === undefined) $('#wl-list').focus();
    return;
  }
  if (t.id === 'wl-browse-media') {
    const a = window.pywebview?.api; if (!a?.pick_folder) return $('#wl-media').focus();
    let p = null; try { p = await a.pick_folder(); } catch { }
    if (p) $('#wl-media').value = p;
    return;
  }
  if (t.id === 'wz-recheck') return wzCheck();
  if (t.id === 'wz-back') { wzRead(); WZ.step--; return wzShow(); }
  if (t.id === 'wz-next') {
    wzRead();
    if (WZ.step === 0 && !WZ.name) return wzErr(tr('Give the list a name.'));
    if (WZ.step === 1 && !WZ.media && !WZ.list) return wzErr(tr('Give a movie folder, a list (.txt or .csv), or both: the library is built from them.'));
    WZ.step++;
    return wzShow();
  }
  if (t.id === 'wl-go') {
    t.disabled = true;
    const r = await api('/api/firstrun/fresh', { name: WZ.name, list_path: WZ.list, media_dir: WZ.media, download: WZ.download,
      tmdb_key: WZ.net?.tmdb === false ? '' : WZ.tmdb, omdb_key: WZ.net?.omdb === false ? '' : WZ.omdb });
    if (r.error) {   // a folder or list that cannot be read: back to that step
      t.disabled = false;
      if (/folder|list|\.txt|was not found/i.test(r.error)) { WZ.step = 1; wzShow(); }
      return wzErr(r.error);
    }
    FIRST_RUN = false;
    document.body.classList.remove('firstrun');
    closeModal(); poll(); loadLists();
    toast(tr(r.started ? 'Building your library. Progress shows at the top.' : 'Saved. Press Update when you want to download the IMDb data.'), 'info');
  }
});

// ---------------- person profile ----------------
// photo, facts and biography come from IMDb's offline data and (with a TMDB key) TMDB; the works are grouped by job,
// those in your library first, then the other movies of the person (which can go on the wishlist)
let PERSON = null, PERSON_FROM = null;
const ROLE_ORDER = ['Actor', 'Director', 'Writer', 'Producer', 'Composer', 'Cinematographer', 'Editor'];
const cap = s => (s || '').replace(/_/g, ' ').replace(/^./, c => c.toUpperCase());
function roleOfJob(job) {
  const j = (job || '').toLowerCase().replace(/_/g, ' ');
  if (j.includes('producer')) return 'Producer';
  if (j.includes('composer')) return 'Composer';
  if (j.includes('photography') || j.includes('cinematograph')) return 'Cinematographer';
  if (j.includes('editor')) return 'Editor';
  if (j.startsWith('casting')) return 'Casting director';
  if (j.startsWith('archive')) return 'Archive footage';
  return cap(j) || 'Other';
}
const pad7n = n => 'nm' + String(n).padStart(7, '0');

// the person's movies in the library, by job: Map(job -> [{m, note}])
function libraryRoles(pid) {
  const roles = new Map();
  const add = (role, m, note) => {
    const list = roles.get(role) || roles.set(role, []).get(role);
    if (!list.some(x => x.m === m)) list.push({ m, note });
  };
  for (const m of ALL) {
    if (!m.pids.has(pid)) continue;
    if ((m.dir || []).some(p => p[0] === pid)) add('Director', m);
    if ((m.wri || []).some(p => p[0] === pid)) add('Writer', m);
    for (const c of m.cast || []) if (c[0] === pid) add('Actor', m, c[2]);
    for (const c of m.crew || []) if (c[0] === pid) add(roleOfJob(c[2]), m, c[2] && roleOfJob(c[2]) !== cap(c[2]) ? cap(c[2]) : '');
  }
  return roles;
}
function libraryIndex() {  // folded title -> movies, to recognise TMDB credits that are in the library
  const idx = new Map();
  for (const m of ALL) for (const t of new Set([m.en, m.title, m.orig].filter(Boolean).map(fold))) (idx.get(t) || idx.set(t, []).get(t)).push(m);
  return idx;
}
const inLibrary = (idx, c) => (idx.get(fold(c.title)) || []).find(m => !c.year || !m.year || Math.abs(m.year - c.year) <= 1);

async function openPerson(pid, name) {
  const d = $('#dlg');
  d.classList.add('wide');
  d.dataset.mode = 'person';
  d.innerHTML = `${closeBtn}<div class="pad"><h2 id="dlg-title" dir="auto">${esc(name || '')}</h2><div class="progress" aria-hidden="true"><i style="width:40%"></i></div><p role="status" class="hint">Loading the profile…</p></div>`;
  showModal('dlg-title');
  const r = await api(`/api/person/${pid}`);
  if ($('#dlg').dataset.mode !== 'person') return;
  const roles = libraryRoles(pid), idx = libraryIndex();
  const others = new Map();  // job -> credits that are not in the library
  for (const c of r.profile?.credits || []) {
    const role = ROLE_ORDER.includes(c.role) ? c.role : roleOfJob(c.role);
    const m = inLibrary(idx, c);
    if (m) { const list = roles.get(role) || roles.set(role, []).get(role); if (!list.some(x => x.m === m)) list.push({ m, note: c.detail }); }
    else (others.get(role) || others.set(role, []).get(role)).push(c);
  }
  const order = [...new Set([...roles.keys(), ...others.keys()])].sort((a, b) => {
    const ia = ROLE_ORDER.indexOf(a), ib = ROLE_ORDER.indexOf(b);
    return (ia < 0 ? 99 : ia) - (ib < 0 ? 99 : ib) || a.localeCompare(b);
  });
  for (const list of roles.values()) list.sort((a, b) => (b.m.year || 0) - (a.m.year || 0));
  PERSON = { pid, name: r.name || name, r, roles, others, order, tab: 'all', more: new Set(), bio: false };
  personView();
}

function personFacts(P) {
  const r = P.r, pr = r.profile || {}, f = [];
  const born = pr.birthday || (r.birth ? String(r.birth) : '');
  const died = pr.deathday || (r.death ? String(r.death) : '');
  if (born) {
    let age = '';
    const by = +born.slice(0, 4), dy = died ? +died.slice(0, 4) : new Date().getFullYear();
    if (by) age = died ? ` (died at ${dy - by})` : ` (${dy - by} years old)`;
    f.push(['Born', `${esc(born)}${pr.place ? ' in ' + esc(pr.place) : ''}${died ? '' : age}`]);
  } else if (pr.place) f.push(['Born in', esc(pr.place)]);
  if (died) f.push(['Died', esc(died) + (born ? age_(born, died) : '')]);
  if (pr.aka?.length) f.push(['Also known as', pr.aka.map(esc).join(' · ')]);
  return f;
}
const age_ = (b, d) => (+b.slice(0, 4) && +d.slice(0, 4)) ? ` (aged ${+d.slice(0, 4) - +b.slice(0, 4)})` : '';

function personView() {
  const P = PERSON, r = P.r, pr = r.profile || {};
  const count = role => (P.roles.get(role)?.length || 0) + (P.others.get(role)?.length || 0);
  const lib = new Set(); P.roles.forEach(l => l.forEach(x => lib.add(x.m)));
  const profs = r.prof.length ? r.prof.map(cap) : (pr.department ? [pr.department] : []);
  const bio = pr.biography;
  const link = (href, label) => `<a class="btn outline small" href="${href}" target="_blank" rel="noopener">${I('ext', 'sm')}${label}</a>`;
  const tabs = P.order.length > 1 ? `<div class="tabs" role="group" aria-label="Show">${[['all', 'All jobs', P.order.reduce((n, k) => n + count(k), 0)], ...P.order.map(k => [k, k, count(k)])]
    .map(([k, l, n]) => `<button type="button" class="chip${P.tab === k ? ' on' : ''}" aria-pressed="${P.tab === k}" data-ptab="${esc(k)}">${esc(l)}<small>${n}</small></button>`).join('')}</div>` : '';
  const sections = P.order.filter(k => P.tab === 'all' || P.tab === k).map(role => {
    const mine = P.roles.get(role) || [], other = P.others.get(role) || [];
    const shown = P.more.has(role) ? other : other.slice(0, 8);
    return `<section class="psec"><h3>${esc(role)} <small>${mine.length ? `${mine.length} in your library` : 'none in your library'}${other.length ? ` · ${other.length} not in it` : ''}</small></h3>
      ${mine.length ? `<div class="pgrid">${mine.map(({ m, note }) => `<button type="button" class="pcard" data-pmovie="${esc(m.k)}" title="${esc(m.en || m.title)}">
        <span class="pw">${posterHtml(m)}</span><b>${esc(m.en || m.title)}</b><small>${[m.year, note].filter(Boolean).map(esc).join(' · ')}</small></button>`).join('')}</div>` : ''}
      ${other.length ? `<div class="porows">${shown.map(c => `<div class="porow"><span class="y">${c.year || ''}</span><span class="t">${esc(c.title)}${c.detail ? `<small> · ${esc(c.detail)}</small>` : ''}</span>
        <button type="button" class="btn ghost small" data-pwish="${esc(JSON.stringify([c.title, c.year, role]))}">${I('check', 'sm')}Wishlist</button></div>`).join('')}</div>
        ${other.length > shown.length ? `<button type="button" class="link" data-pmore="${esc(role)}">Show all ${other.length}</button>` : ''}` : ''}</section>`;
  }).join('');
  $('#dlg').innerHTML = `${closeBtn}<div class="pad person">
    <div class="phead">
      <div class="pphoto">${r.photo ? `<img src="/person/${pad7n(P.pid)}.jpg" alt="Photo of ${esc(P.name)}">` : `<span class="pinit" aria-hidden="true">${esc((P.name || '?').split(' ').map(w => w[0]).slice(0, 2).join(''))}</span>`}</div>
      <div class="pinfo">
        <h2 id="dlg-title" dir="auto">${esc(P.name)}</h2>
        ${profs.length ? `<div class="chips">${profs.map(p => `<span class="chip">${esc(p)}</span>`).join('')}</div>` : ''}
        <dl class="kv pfacts">${personFacts(P).map(([k, v]) => `<dt>${k}</dt><dd>${v}</dd>`).join('')}<dt>In your library</dt><dd>${lib.size.toLocaleString()} ${lib.size === 1 ? 'movie' : 'movies'}</dd></dl>
        <div class="btns">
          ${lib.size ? `<button type="button" class="btn small" data-pfilter>Show ${lib.size === 1 ? 'it' : 'all ' + lib.size} in the library</button>` : ''}
          ${link(`https://www.imdb.com/name/${pad7n(P.pid)}/`, 'IMDb')}
          ${pr.tmdb_id ? link(`https://www.themoviedb.org/person/${pr.tmdb_id}`, 'TMDB') : ''}
          ${pr.homepage ? link(esc(pr.homepage), 'Website') : ''}
          ${r.tmdb ? `<button type="button" class="btn outline small" data-prefresh>Refresh</button>` : ''}
          ${PERSON_FROM ? `<button type="button" class="btn ghost small" data-pback>Back to the movie</button>` : ''}
        </div>
      </div>
    </div>
    ${r.error ? `<div class="err-box" role="alert">Could not reach TMDB: ${esc(r.error)}</div>` : ''}
    ${!r.tmdb ? `<div class="err-box" style="background:var(--warn-bg);border-color:var(--warn);color:var(--warn)">Photo, biography and the full filmography come from TMDB. Add a free key in Settings → Online data. <button type="button" class="link" data-psettings>Open settings</button></div>` : ''}
    ${r.tmdb && !pr.name && !r.error ? `<p class="hint">TMDB has no profile for this person.</p>` : ''}
    ${bio ? `<div class="pbio${P.bio ? '' : ' clamp'}" dir="auto">${esc(bio)}</div>${bio.length > 420 ? `<button type="button" class="link" data-pbio>${P.bio ? 'Show less' : 'Read more'}</button>` : ''}` : ''}
    ${tabs}
    ${sections || '<p class="hint">No movies found for this person.</p>'}
  </div>`;
}

DIALOG_CLICKS.person = async function (t) {
  const P = PERSON; if (!P) return;
  if (t.dataset.ptab) { P.tab = t.dataset.ptab; return personView(); }
  if (t.dataset.pmore) { P.more.add(t.dataset.pmore); return personView(); }
  if (t.dataset.pbio !== undefined) { P.bio = !P.bio; return personView(); }
  if (t.dataset.pmovie) { const m = ALL.find(x => x.k === t.dataset.pmovie); if (m) { PERSON_FROM = null; closeModal(); openMovie(m); } return; }
  if (t.dataset.pfilter !== undefined) { resetFilters(); F.person = { id: P.pid, name: P.name }; PERSON_FROM = null; closeModal(); buildFacets(); return apply(); }
  if (t.dataset.prefresh !== undefined) { t.disabled = true; t.textContent = 'Refreshing…'; await api(`/api/person/${P.pid}?refresh=1`); return openPerson(P.pid, P.name); }
  if (t.dataset.pback !== undefined) { const m = ALL.find(x => x.k === PERSON_FROM); PERSON_FROM = null; if (m) openMovie(m); return; }
  if (t.dataset.psettings !== undefined) return openSettings('online');
  if (t.dataset.pwish) { const [title, year, role] = JSON.parse(t.dataset.pwish); return wishAdd([{ title, year, source: 'Person', note: `${P.name}: ${role}` }]); }
};

// ---------------- init ----------------
{
  let sv = localStorage.getItem('sort') || 'rating';
  if (sv === 'year') { sv = 'year-desc'; REV = true; }  // older saved choice: oldest first
  $('#sort').value = [...$('#sort').options].some(o => o.value === sv) ? sv : 'rating';
}
$('#group').value = GROUPS[GROUP] ? GROUP : (GROUP = 'none');
applyTheme(themePref());
$$('[data-ico]').forEach(e => { e.innerHTML = { rt: RT_FRESH, mc: MC_ICON }[e.dataset.ico]; });
applyI18n(); langBtn();
watchGuides();
loadViews();
restoreFilters();
setView(viewMode);
$('#grid').innerHTML = '<article class="card skel" aria-hidden="true"><div class="pw"></div><div class="t"></div><div class="m"></div></article>'.repeat(18);
load().then(poll);
api('/api/status').then(st => { if (st.first_run) openWelcome(); else checkCrash(); });
// An unexpected error (now or in an earlier session) is kept; offer to report it as a GitHub issue that opens filled in, in the browser
// ---------------- copy movie files to another folder or drive ----------------
// Pick the movies with the filters (year, director, actor, writer, rating, …) or select them, then copy their files.
// A movie with its own folder is copied as the whole folder; the originals are not changed and files already there are skipped.
let COPY_DEST = localStorage.getItem('copyDest') || '';
function openCopy(keys) {
  const fixed = Array.isArray(keys) && keys.length;
  const filtered = VIEW.length !== ALL.length;
  const scopes = fixed ? [] : [
    ...(SEL.size ? [['sel', `${tr('The selected movies')} (${SEL.size.toLocaleString()})`]] : []),
    ['view', `${tr(filtered ? 'The movies shown by the filters' : 'All movies')} (${VIEW.length.toLocaleString()})`],
  ];
  let scope = scopes[0]?.[0];
  const chosen = () => fixed ? keys : scope === 'sel' ? [...SEL] : VIEW.map(m => m.k);
  const d = $('#dlg');
  d.classList.remove('wide');
  d.dataset.mode = 'copy';
  d.innerHTML = `${closeBtn}<div class="pad">
    <h2 id="dlg-title">${tr('Copy movie files')}</h2>
    <p class="pr-help">${tr('Copies the files of the movies to another folder or drive. A movie with a folder of its own is copied as the whole folder, with its subtitles. The originals are not changed, and files already in the destination are skipped.')}</p>
    ${fixed ? `<p><b>${keys.length.toLocaleString()} ${tr(keys.length === 1 ? 'movie' : 'movies')}</b></p>`
      : `<fieldset class="opts"><legend>${tr('Which movies')}</legend>${scopes.map(([v, l], i) => `<label class="opt"><input type="radio" name="cp-scope" value="${v}"${i ? '' : ' checked'}><span><b>${esc(l)}</b></span></label>`).join('')}
        <small class="hint">${tr('To copy only some movies, filter by year, director, actor, writer, rating and more first, or select them.')}</small></fieldset>`}
    <label class="lbl" for="cp-dest">${tr('Copy to this folder')}</label>
    <input type="text" id="cp-dest" dir="ltr" placeholder="E:\\Movies" value="${esc(COPY_DEST)}" autocomplete="off">
    <div id="cp-plan" class="pr-help" aria-live="polite"></div>
    <div class="bar-actions"><span class="grow"></span>
      <button type="button" class="btn outline" id="cp-no">${tr('Cancel')}</button>
      <button type="button" class="btn" id="cp-go" disabled>${tr('Copy')}</button></div>
  </div>`;
  let seq = 0, timer, last = null;
  const plan = async () => {
    const dest = $('#cp-dest').value.trim(), my = ++seq;
    $('#cp-go').disabled = true; last = null;
    if (!dest) { $('#cp-plan').textContent = ''; return; }
    if (!chosen().length) { $('#cp-plan').textContent = tr('No movies to copy.'); return; }
    $('#cp-plan').textContent = tr('Checking…');
    const r = await api('/api/copy/plan', { keys: chosen(), dest });
    if (my !== seq) return;
    if (r.error) { $('#cp-plan').textContent = tr(r.error); return; }
    const need = r.bytes, fits = r.free == null || r.free > need;
    $('#cp-plan').innerHTML = [
      `${tr('To copy')}: <b>${(r.files - r.skip).toLocaleString()} ${tr('files')}, ${fmtSize(need) || '0 MB'}</b>`,
      r.skip ? `${tr('Already there, skipped')}: ${r.skip.toLocaleString()} ${tr('files')} (${fmtSize(r.skip_bytes) || '0 MB'})` : '',
      r.missing.length ? `${tr('No file found on this computer for')} ${r.missing.length.toLocaleString()} ${tr(r.missing.length === 1 ? 'movie' : 'movies')}: <span dir="auto">${esc(r.missing.slice(0, 5).join(', '))}${r.missing.length > 5 ? '…' : ''}</span>` : '',
      r.free != null ? `${tr('Free space there')}: ${fmtSize(r.free)}${fits ? '' : ` <b class="bad">${tr('Not enough space')}</b>`}` : '',
    ].filter(Boolean).join('<br>');
    last = r;
    $('#cp-go').disabled = !fits || r.files - r.skip === 0;
  };
  const later = () => { clearTimeout(timer); timer = setTimeout(plan, 400); };
  $('#cp-dest').addEventListener('input', later);
  $$('[name=cp-scope]', d).forEach(x => x.addEventListener('change', () => { scope = x.value; plan(); }));
  $('#cp-no').onclick = closeModal;
  $('#cp-go').onclick = async () => {
    if (!last) return;
    const dest = $('#cp-dest').value.trim();
    COPY_DEST = dest; localStorage.setItem('copyDest', dest);
    const r = await api('/api/copy', { keys: chosen(), dest });
    if (r.error) { $('#cp-plan').textContent = tr(r.error); return; }
    closeModal();
    if (r.started) { toast(tr('Copying started. Its progress shows at the top; Stop ends it, and what was copied is kept.'), 'info'); poll(); }
    else toast(tr('Another job is running. Try again when it has finished.'), 'err');
  };
  showModal('dlg-title');
  if (COPY_DEST) plan();
}
$('#copyBtn')?.addEventListener('click', () => openCopy());

// ---------------- separate lists: libraries of their own, switched from the top bar (also Alt+1 … Alt+9) ----------------
// Each list keeps its own movies, settings, list files, movie folders and keys; the IMDb data and posters are shared.
let LISTS = { current: 'main', lists: [] };
async function loadLists() {
  try { LISTS = await api('/api/lists'); } catch { return; }
  const cur = LISTS.lists.find(x => x.id === LISTS.current);
  $('#listName').textContent = cur?.name || tr('My movies');
  $('#listBtn').title = `${tr('List')}: ${cur?.name || ''}`;
  $('#listMenu').innerHTML = LISTS.lists.map((x, i) => `<button type="button" role="menuitemradio" aria-checked="${x.id === LISTS.current}" data-list="${esc(x.id)}"><span dir="auto" class="grow">${esc(x.name)}</span>${i < 9 ? `<kbd class="kbd">Alt+${i + 1}</kbd>` : ''}${I('check', 'sm chk')}</button>`).join('')
    + `<div class="ctx-sep" role="separator"></div><button type="button" role="menuitem" data-list-act="new">${I('plus', 'sm')}${tr('New list…')}</button>`
    + `<button type="button" role="menuitem" data-list-act="manage">${I('edit', 'sm')}${tr('Rename or remove lists…')}</button>`;
}
function listMenu(open) {
  $('#listMenu').classList.toggle('hidden', !open);
  $('#listBtn').setAttribute('aria-expanded', open);
  if (open) ($('[aria-checked="true"]', $('#listMenu')) || $('#listMenu button')).focus();
}
// a running job belongs to the open list: it is stopped (what it finished is kept) before another list opens
async function listCall(path, body) {
  let r = await api(path, body);
  if (r.busy) {
    if (!await confirmBox({ title: tr('A job is running'), text: tr('The open list is still busy with a job. Stop it and open the other list? What it already finished is kept.'), ok: tr('Stop it and switch') })) return null;
    await api('/api/job/stop', {});
    for (let i = 0; i < 60 && (await api('/api/status')).job.running; i++) await new Promise(ok => setTimeout(ok, 250));
    r = await api(path, body);
  }
  if (r.error) { toast(tr(r.error), 'err'); return null; }
  return r;
}
async function switchList(id) {
  listMenu(false);
  if (id === LISTS.current) return;
  if (await listCall('/api/lists/switch', { id })) location.reload();
}
function nameBox({ title, text = '', value = '', ok }) {
  return new Promise(done => {
    const d = $('#dlg');
    d.classList.remove('wide');
    d.dataset.mode = 'name';
    d.innerHTML = `${closeBtn}<form class="pad" id="nm-f">
      <h2 id="dlg-title">${esc(title)}</h2>${text ? `<p class="pr-help">${esc(text)}</p>` : ''}
      <label class="lbl" for="nm-v">${tr('Name')}</label>
      <input type="text" id="nm-v" maxlength="60" dir="auto" autocomplete="off" value="${esc(value)}" required>
      <div class="bar-actions"><span class="grow"></span>
        <button type="button" class="btn outline" data-close>${tr('Cancel')}</button>
        <button type="submit" class="btn">${esc(ok)}</button></div></form>`;
    let answered = false;
    $('#nm-f').addEventListener('submit', e => {
      e.preventDefault();
      const v = $('#nm-v').value.trim(); if (!v) return;
      answered = true; closeModal(); done(v);
    });
    const obs = new MutationObserver(() => { if ($('#modal').classList.contains('hidden')) { obs.disconnect(); if (!answered) done(null); } });
    obs.observe($('#modal'), { attributes: true, attributeFilter: ['class'] });
    showModal('dlg-title');
    $('#nm-v').select();
  });
}
async function newList() {
  listMenu(false);
  const name = await nameBox({ title: tr('New list'), ok: tr('Create and open'),
    text: tr('A new list is a library of its own: its own movies, settings, list files, movie folders and keys. The IMDb data, posters and everything fetched online are shared, so nothing is downloaded twice.') });
  if (name && await listCall('/api/lists/create', { name, open: true })) location.reload();
}
async function manageLists() {
  listMenu(false);
  const d = $('#dlg');
  d.classList.remove('wide');
  d.dataset.mode = 'lists';
  d.innerHTML = `${closeBtn}<div class="pad">
    <h2 id="dlg-title">${tr('Your lists')}</h2>
    <p class="pr-help">${tr('A removed list is not deleted: its folder is moved to the removed folder inside the lists folder of the MovieShelf data folder.')}</p>
    <div class="lists-rows">${LISTS.lists.map(x => `<div class="lists-row"><span dir="auto" class="grow"><b>${esc(x.name)}</b>${x.id === LISTS.current ? ` <small>(${tr('open')})</small>` : ''}</span>
      <button type="button" class="btn outline small" data-lren="${esc(x.id)}">${tr('Rename')}</button>
      <button type="button" class="btn outline small danger" data-lrm="${esc(x.id)}"${x.id === 'main' || x.id === LISTS.current ? ' disabled' : ''}>${tr('Remove')}</button></div>`).join('')}</div>
    <div class="bar-actions"><span class="grow"></span><button type="button" class="btn" data-close>${tr('Close')}</button></div></div>`;
  d.onclick = async e => {
    const ren = e.target.closest('[data-lren]'), rm = e.target.closest('[data-lrm]');
    if (!ren && !rm) return;
    const x = LISTS.lists.find(l => l.id === (ren || rm).dataset[ren ? 'lren' : 'lrm']);
    if (ren) {
      const name = await nameBox({ title: tr('Rename list'), value: x.name, ok: tr('Rename') });
      if (name && name !== x.name && await listCall('/api/lists/rename', { id: x.id, name })) toast(tr('Renamed'));
    } else if (await confirmBox({ title: tr('Remove this list?'), text: `${x.name}: ${tr('It disappears from MovieShelf. Its folder is moved aside, so nothing is deleted.')}`, ok: tr('Remove'), danger: true })) {
      if (await listCall('/api/lists/remove', { id: x.id })) toast(tr('Removed'));
    }
    d.onclick = null;
    await loadLists();
    manageLists();
  };
  showModal('dlg-title');
}
$('#listBtn').addEventListener('click', () => listMenu($('#listMenu').classList.contains('hidden')));
$('#listMenu').addEventListener('click', e => {
  const b = e.target.closest('[data-list]');
  if (b) return switchList(b.dataset.list);
  const a = e.target.closest('[data-list-act]');
  if (a?.dataset.listAct === 'new') return newList();
  if (a?.dataset.listAct === 'manage') return manageLists();
});
$('#listMenu').addEventListener('keydown', e => {
  const items = $$('button', $('#listMenu')), i = items.indexOf(document.activeElement);
  if (e.key === 'ArrowDown') { e.preventDefault(); items[(i + 1) % items.length].focus(); }
  if (e.key === 'ArrowUp') { e.preventDefault(); items[(i - 1 + items.length) % items.length].focus(); }
  if (e.key === 'Escape') { e.preventDefault(); listMenu(false); $('#listBtn').focus(); }
});
document.addEventListener('click', e => { if (!e.target.closest('#listWrap')) listMenu(false); });
document.addEventListener('keydown', e => {
  if (!e.altKey || e.ctrlKey || e.metaKey || !/^Digit[1-9]$/.test(e.code)) return;
  const x = LISTS.lists[+e.code.slice(5) - 1];
  if (x) { e.preventDefault(); switchList(x.id); }
});
loadLists();

async function checkCrash() {
  const r = await api('/api/crash');
  if (!r.crash || !$('#modal').classList.contains('hidden')) return;
  const d = $('#dlg');
  d.classList.remove('wide');
  d.dataset.mode = 'crash';
  d.innerHTML = `${closeBtn}<div class="pad">
    <h2 id="dlg-title">${tr('MovieShelf ran into an error')}</h2>
    <p class="pr-help">${tr('On {0} something went wrong that MovieShelf did not expect. Reporting it helps fix it: GitHub opens with the details filled in, you add a sentence about what you were doing and press Submit (a free GitHub account is needed). Your name is removed from the paths; nothing is sent until you submit.').replace('{0}', esc(r.crash.time))}</p>
    <details><summary>${tr('Details')}</summary><pre dir="ltr" style="white-space:pre-wrap;max-height:240px;overflow:auto;font-size:12px">${esc(r.crash.error)}</pre></details>
    <div class="bar-actions"><span class="grow"></span>
      <button type="button" class="btn outline" id="cr-no">${tr('Not now')}</button>
      <a class="btn" id="cr-go" href="${esc(r.url)}" target="_blank" rel="noopener">${tr('Report on GitHub')}</a></div>
  </div>`;
  const done = () => { api('/api/crash/dismiss', {}); closeModal(); };
  $('#cr-no').onclick = done;
  $('#cr-go').onclick = () => setTimeout(done, 300);
  showModal('dlg-title');
}
