// Measures the contrast of everything that is drawn: text, signs, borders of fields, focus rings; at rest, hovered, pressed.
const { View } = require('./view.js');
const { chromium } = require('playwright');
const LOOK = () => {
  const num = c => {
    const m = c.match(/rgba?\(([^)]+)\)/);
    if (!m) return [0, 0, 0, 0];
    const p = m[1].split(/[ ,/]+/).map(Number);
    return [p[0], p[1], p[2], p[3] === undefined ? 1 : p[3]];
  };
  const over = (a, b) => [0, 1, 2].map(i => a[i] * a[3] + b[i] * (1 - a[3])).concat(1);
  const lum = c => {
    const f = c.slice(0, 3).map(v => {
      v /= 255;
      return v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4;
    });
    return 0.2126 * f[0] + 0.7152 * f[1] + 0.0722 * f[2];
  };
  const ratio = (a, b) => {
    const x = lum(a),
      y = lum(b);
    return (Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05);
  };
  const hex = c =>
    '#' +
    c
      .slice(0, 3)
      .map(v => Math.round(v).toString(16).padStart(2, '0'))
      .join('')
      .toUpperCase();
  // what is painted behind the content of an element, seen from the window
  const behind = e => {
    const chain = [];
    for (let x = e; x && x.id !== 'window'; x = x.parentElement) chain.unshift(x);
    let bg = [0, 0, 0, 1],
      picture = false;
    for (const x of chain) {
      const s = getComputedStyle(x),
        c = num(s.backgroundColor);
      if (c[3] > 0) {
        const o = +s.opacity;
        bg = over([c[0], c[1], c[2], c[3] * o], bg);
        picture = false;
      }
      if (s.backgroundImage !== 'none') picture = true;
    }
    return { bg, picture };
  };
  const faint = e => {
    let o = 1;
    for (let x = e; x && x.id !== 'window'; x = x.parentElement) o *= +getComputedStyle(x).opacity;
    return o;
  };
  const label = e => {
    for (let x = e; x && x.id !== 'window'; x = x.parentElement) {
      const c = [...x.classList].filter(c => !/^(_|unity-|tone--|pose)/.test(c));
      if (c.length) return '.' + c.join('.');
    }
    return '?';
  };
  const seen = e => {
    const r = e.getBoundingClientRect();
    if (r.width < 1 || r.height < 1) return false;
    const s = getComputedStyle(e);
    return s.visibility !== 'hidden' && s.display !== 'none' && +s.opacity > 0;
  };
  window.measure = (root, state) => {
    const out = [];
    const add = (kind, e, fg, bg, need, extra = '') =>
      out.push({ kind, state, what: label(e) + extra, fg: hex(fg), bg: hex(bg), ratio: ratio(fg, bg), need, off: !!e.closest('._disabled') });
    for (const e of [root, ...root.querySelectorAll('v-')]) {
      if (!seen(e)) continue;
      const s = getComputedStyle(e);
      const text = [...e.childNodes].some(n => n.nodeType === 3 && n.textContent.trim());
      if (text) {
        const { bg, picture } = behind(e),
          c = num(s.color),
          size = parseFloat(s.fontSize),
          large = size >= 24 || (size >= 18.66 && +s.fontWeight >= 600);
        c[3] *= faint(e);
        add('text', e, over(c, bg), bg, large ? 3 : 4.5, picture ? ' ON PICTURE' : '');
      }
      const svg = e.querySelector(':scope > svg');
      if (svg && (e.classList.contains('icon') || /tick|dot|bar|check/.test(e.className))) {
        const { bg } = behind(e);
        let best = null;
        for (const p of svg.querySelectorAll('*'))
          for (const a of ['fill', 'stroke']) {
            const v = getComputedStyle(p)[a];
            if (!v || v === 'none') continue;
            const c = num(v);
            if (!c[3]) continue;
            c[3] *= faint(e);
            const full = over(c, bg),
              r = ratio(full, bg);
            if (!best || r > best.r) best = { r, full };
          }
        if (best) add('sign', e, best.full, bg, 3);
      }
      if (/(^| )(search|field__row|tick__box)( |$)/.test(e.className)) {
        const box = e,
          b = getComputedStyle(box);
        if (parseFloat(b.borderTopWidth) > 0) {
          const outside = behind(box.parentElement).bg,
            inside = behind(box).bg,
            c = num(b.borderTopColor);
          if (c[3]) {
            add('border outside', box, over(c, outside), outside, 3);
            if (hex(over(c, inside)) !== hex(inside)) add('border inside', box, over(c, inside), inside, 3);
          }
        }
      }
      if (e.classList.contains('_focus')) {
        if (e.dataset.type !== 'TextField' && e.closest('[data-type=TextField]')) continue; // the text inside of a field
        let c = num(s.borderTopColor),
          at = e;
        if (e.dataset.type === 'TextField') {
          at = e.closest('.has-focus');
          if (at) c = num(getComputedStyle(at).borderTopColor);
        } else if (!(parseFloat(s.borderTopWidth) > 0 && c[3])) {
          at = [...e.querySelectorAll('v-')].find(x => {
            const y = getComputedStyle(x);
            return parseFloat(y.borderTopWidth) >= 2 && num(y.borderTopColor)[3] > 0;
          });
          if (at) c = num(getComputedStyle(at).borderTopColor);
        }
        if (!at) out.push({ kind: 'focus ring', state, what: label(e) + ' HAS NO RING', fg: '-', bg: '-', ratio: 0, need: 3 });
        else {
          const o = behind(at.parentElement).bg,
            i = behind(at).bg;
          add('focus ring', at, over(c, o), ratio(over(c, o), o) >= ratio(over(c, i), i) ? o : i, 3);
        }
      }
    }
    return out;
  };
};
const cases = [];
for (const light of [false, true])
  for (const [scene, o] of [
    ['concept', { queue: true }],
    ['concept', { tab: 'Performance', light }],
    ['heavy', { tab: 'Performance' }],
    ['concept', { tab: 'Details' }],
    ['blocked', { review: true, queue: true }],
    ['unknown', {}],
    ['stale', { tab: 'Performance' }],
    ['ready', { review: true }],
    ['ready', { speed: 1, running: true }],
    ['no-avatar', {}],
    ['pick-avatar', {}],
    ['no-outfits', { adding: true }],
    ['long', { width: 700 }],
    ['ready', { ending: 'OneFails', run: true }],
    ['ready', { ending: 'OneUnclear', run: true, still: 1 }],
    ['concept', { page: 'New' }],
    ['concept', { search: 'zzz' }],
  ])
    cases.push([scene, { ...o, light }]);
(async () => {
  const browser = await chromium.launch(),
    all = [];
  let stopped = 0;
  const work = async () => {
    for (let c; (c = cases.shift());) {
      const [scene, o] = c,
        v = await View.open({ browser });
      try {
        await v.start(scene, { speed: 30, ...o });
        if (o.running) {
          await v.click('review');
          await v.wait(620);
          await v.click('start', 0);
          await v.wait(700);
        }
        if (o.run) {
          await v.click('review');
          await v.wait(620);
          await v.click('start', 0);
          await v.wait(1500);
        }
        await v.page.evaluate(LOOK);
        const take = async (state, id) => {
          for (const m of await v.page.evaluate(
            ([state, id]) => measure(id ? document.querySelector(`[data-id="${id}"]`) : document.querySelector('#window > v-'), state),
            [state, id],
          ))
            all.push({ skin: o.light ? 'light' : 'dark', scene, ...m });
        };
        await take('rest');
        const ids = await v.page.evaluate(() =>
          [...document.querySelectorAll('._focusable, [data-type=Button], .tile, [data-type=TextField]')]
            .filter(e => !e.closest('._disabled'))
            .map(e => {
              const r = e.getBoundingClientRect(),
                x = r.x + r.width / 2,
                y = r.y + r.height / 2,
                at = document.elementFromPoint(x, y);
              return at && e.contains(at) ? [e.dataset.id, x, y] : null;
            })
            .filter(Boolean),
        );
        for (const [id, x, y] of ids) {
          await v.page.mouse.move(x, y);
          await take('hover', id);
          await v.page.mouse.down();
          await take('pressed', id);
          await v.page.mouse.up();
        }
        await v.page.mouse.move(0, 0);
        const first = [];
        for (let i = 0; i < 40; i++) {
          await v.key('Tab', false, 0);
          if (first.includes(v.focus)) break;
          first.push(v.focus);
          const id = await v.page.evaluate(() => {
            const f = document.querySelector('._focus');
            return f && f.dataset.id;
          });
          if (id) await take('focus', id);
          else all.push({ skin: '-', scene, kind: 'focus ring', state: 'focus', what: v.focus + ' not found', ratio: 0, need: 3 });
        }
      } catch (e) {
        stopped++;
        console.log('stopped:', scene, JSON.stringify(o), e.message.slice(0, 300));
      }
      await v.close();
    }
  };
  await Promise.all([1, 2, 3, 4].map(work));
  await browser.close();
  const unique = new Map();
  for (const m of all) {
    const key = [m.skin, m.kind, m.state, m.what, m.fg, m.bg, m.off].join();
    if (!unique.has(key)) unique.set(key, m);
  }
  const list = [...unique.values()];
  const weak = list.filter(m => m.ratio < (m.off ? 3 : m.need)).sort((a, b) => a.ratio - b.ratio);
  for (const m of weak)
    console.log(`  ✗ ${m.ratio.toFixed(2)}, needs ${m.off ? 3 : m.need}: ${m.skin} ${m.kind} ${m.state} ${m.fg} on ${m.bg}  ${m.what}  [${m.scene}]`);
  for (const skin of ['dark', 'light'])
    for (const kind of ['text', 'sign', 'border outside', 'border inside', 'focus ring']) {
      const l = list.filter(m => m.skin === skin && m.kind === kind && !m.off);
      if (!l.length) continue;
      const w = l.reduce((a, b) => (a.ratio < b.ratio ? a : b));
      console.log(`${skin} ${kind}: ${l.length} pairs, lowest ${w.ratio.toFixed(2)} (${w.fg} on ${w.bg}, ${w.what}, ${w.state})`);
    }
  console.log(`${all.length} places measured, ${list.length} different pairs of colours, ${weak.length} too weak`);
  process.exit(weak.length || stopped ? 1 : 0);
})();
