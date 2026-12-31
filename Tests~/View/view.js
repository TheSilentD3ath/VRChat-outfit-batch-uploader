// Draws the view in Chromium and passes on what a person does.
//
// The view's own C# code runs in a program (Driver.cs), which says what is in the window whenever Unity
// would draw it. The browser works out the layout and tells the program where everything is.
// tools/view-check.py builds the program and starts the scripts that use this one.
const { chromium } = require('playwright');
const { spawn } = require('child_process');
const path = require('path'),
  readline = require('readline');
const BUILT = process.env.OUTFIT_VIEW,
  DOTNET = process.env.OUTFIT_DOTNET;

// Milliseconds. Whoever waits at all waits until nothing is left that the view wanted to do at once.
const SETTLED = 1;

class Program {
  constructor() {
    this.p = spawn(DOTNET, [path.join(BUILT, 'view.dll')], { stdio: ['pipe', 'pipe', 'inherit'] });
    this.lines = readline.createInterface({ input: this.p.stdout });
    this.waiting = [];
    this.lines.on('line', l => this.waiting.shift()(JSON.parse(l)));
  }
  ask(json) {
    return new Promise((ok, no) => {
      this.waiting.push(a => (a.error ? no(new Error(a.error)) : ok(a)));
      this.p.stdin.write(json + '\n');
    });
  }
  end() {
    this.p.stdin.end();
  }
}

/** One window. A scene is a set of sample outfits, see SampleHost.cs. */
class View {
  static async open(options = {}) {
    const v = new View();
    v.browser = options.browser || (await chromium.launch());
    v.own = !options.browser;
    v.program = new Program();
    v.log = [];
    return v;
  }
  async start(scene, o = {}) {
    const viewport = { width: o.width || 1180, height: o.height || 768 },
      scale = o.scale || 1;
    if (this.page && this.scale === scale) await this.page.setViewportSize(viewport);
    else {
      if (this.page) await this.page.context().close();
      this.scale = scale;
      this.page = await (await this.browser.newContext({ viewport, deviceScaleFactor: scale })).newPage();
      await this.page.goto('file://' + path.join(BUILT, 'view.html'));
    }
    this.log = [];
    await this.do({ do: 'start', scene, ms: SETTLED, ...o });
  }
  async do(command) {
    let answer = await this.program.ask(JSON.stringify(command));
    while (answer.draw !== undefined) answer = await this.program.ask(await this.draw(answer.draw));
    this.log.push(...answer.log);
    this.passes = Math.max(this.passes || 0, answer.passes);
    this.focus = answer.focus;
    this.planned = answer.planned;
    return answer;
  }
  /** Shows the view and says where everything is. As text, because Playwright takes long to pass on many numbers. */
  draw(html) {
    this.drawn = (this.drawn || 0) + 1;
    return this.page.evaluate(html => {
      const w = document.getElementById('window');
      w.innerHTML = html;
      const boxes = {};
      for (const e of w.querySelectorAll('[data-id]')) {
        const r = e.getBoundingClientRect();
        const b = [r.x, r.y, r.width, r.height];
        if (getComputedStyle(e).display === 'none') {
          boxes[e.dataset.id] = [];
          continue;
        }
        if (e.hasAttribute('data-draw')) {
          const s = getComputedStyle(e);
          for (const side of ['Left', 'Top', 'Right', 'Bottom']) b.push(parseFloat(s['padding' + side]) + parseFloat(s['border' + side + 'Width']));
        }
        boxes[e.dataset.id] = b;
      }
      return JSON.stringify(boxes);
    }, html);
  }
  /** Clicks where the element with this name is seen, like a mouse would. */
  async click(name, ms = SETTLED) {
    const id = await this.page.evaluate(name => {
      const selector = /^[.[]/.test(name);
      const e = [...document.querySelectorAll(selector ? name : '[data-name]')].find(e => selector || e.dataset.name === name);
      if (!e) return { error: 'There is no ' + name };
      const r = e.getBoundingClientRect(),
        at = document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2);
      if (!at || !e.contains(at))
        return { error: name + ' cannot be clicked: ' + (at ? at.className : 'outside of the window') + ' ' + JSON.stringify(r) };
      return { id: +at.closest('[data-id]').dataset.id };
    }, name);
    if (id.error) throw new Error(id.error);
    return this.do({ do: 'click', id: id.id, ms });
  }
  async tile(key, ms = SETTLED) {
    const id = await this.page.evaluate(key => {
      const e = [...document.querySelectorAll('.tile')].find(t => t.querySelector('.tile__name').textContent === key);
      return e ? +e.querySelector('.tile__name').dataset.id : 0;
    }, key);
    if (!id) throw new Error('There is no tile ' + key);
    return this.do({ do: 'click', id, ms });
  }
  async resize(width, height) {
    await this.page.setViewportSize({ width, height });
    return this.do({ do: 'resized', ms: SETTLED });
  }
  key(key, shift = false, ms = SETTLED) {
    return this.do({ do: 'key', key, shift, ms });
  }
  async type(text) {
    for (const c of text) await this.key(c, false, 0);
  }
  wait(ms) {
    return this.do({ do: 'wait', ms });
  }
  /** Waits until there is such an element. How long a run takes depends on the computer. */
  async until(selector) {
    for (let i = 0; i < 400; i++) {
      if (await this.page.evaluate(s => [...document.querySelectorAll(s)].some(e => e.getClientRects().length), selector)) return;
      await this.wait(50);
    }
    throw new Error('There never is ' + selector);
  }
  async wheel(selector, lines) {
    const id = await this.page.evaluate(s => +document.querySelector(s).closest('[data-id]').dataset.id, selector);
    return this.do({ do: 'wheel', id, lines, ms: SETTLED });
  }
  /** Turns the wheel over the panel until the element with this name can be seen. */
  async into(name, over = '.side__content') {
    for (let i = 0; i < 40; i++) {
      const where = await this.page.evaluate(
        ([name, over]) => {
          const e = document.querySelector(`[data-name="${CSS.escape(name)}"]`),
            r = e.getBoundingClientRect(),
            o = document.querySelector(over).closest('.unity-scroll-view').getBoundingClientRect();
          return r.bottom > o.bottom ? 1 : r.top < o.top ? -1 : 0;
        },
        [name, over],
      );
      if (where === 0) return;
      await this.wheel(over, where);
    }
    throw new Error('Scrolling never shows ' + name);
  }
  text(selector) {
    return this.page.evaluate(
      s => [...document.querySelectorAll(s)].filter(e => e.getClientRects().length).map(e => e.innerText.replace(/\s+/g, ' ').trim()),
      selector,
    );
  }
  /** Texts that cannot be read in full: cut at their own edge, by something around them or by the window. What a
   *  person types can be scrolled, what is below can be scrolled to, and a long name may stand in its tooltip. */
  cutOff() {
    return this.page.evaluate(() => {
      const found = [],
        root = document.getElementById('window'),
        all = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
      for (let node = all.nextNode(); node; node = all.nextNode()) {
        const text = node.textContent.trim(),
          of = node.parentElement;
        if (!text || !of.getClientRects().length || of.closest('[data-type=TextField]')) continue;
        const range = document.createRange();
        range.selectNodeContents(node);
        const t = range.getBoundingClientRect();
        for (let x = of; x; x = x === root ? null : x.parentElement) {
          if (x !== root && getComputedStyle(x).overflowX === 'visible') continue;
          const b = x.getBoundingClientRect(),
            scrolls = x !== root && x.closest('.unity-scroll-view');
          const cut = t.right > b.right + 1 || t.left < b.left - 1 || (!scrolls && (t.bottom > b.bottom + 2 || t.top < b.top - 2));
          if (cut && !(of.closest('[title]') || of).title.includes(text)) found.push(text);
          if (cut || scrolls) break;
        }
      }
      return [...new Set(found)];
    });
  }
  /** Texts on one line that run into each other. */
  touching() {
    return this.page.evaluate(() => {
      const GAP = 6,
        lines = [],
        found = [],
        all = document.createTreeWalker(document.getElementById('window'), NodeFilter.SHOW_TEXT);
      for (let node = all.nextNode(); node; node = all.nextNode()) {
        const of = node.parentElement;
        if (!node.textContent.trim() || !of.getClientRects().length) continue;
        const range = document.createRange();
        range.selectNodeContents(node);
        // Only the part of it that is seen.
        const port = of.closest('.unity-scroll-view__content-viewport'),
          sight = [of, port].filter(e => e && getComputedStyle(e).overflowX !== 'visible').map(e => e.getBoundingClientRect());
        for (const r of range.getClientRects()) {
          const t = { text: node.textContent.trim(), left: r.left, right: r.right, top: r.top, bottom: r.bottom };
          for (const s of sight) {
            t.left = Math.max(t.left, s.left);
            t.right = Math.min(t.right, s.right);
            t.top = Math.max(t.top, s.top);
            t.bottom = Math.min(t.bottom, s.bottom);
          }
          if (t.right - t.left > 1 && t.bottom - t.top > 4) lines.push({ ...t, of });
        }
      }
      for (const a of lines)
        for (const b of lines) {
          if (a.of === b.of || a.left > b.left) continue;
          const beside = Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top) > Math.min(a.bottom - a.top, b.bottom - b.top) / 2;
          if (beside && b.left - a.right < GAP) found.push(`${a.text}|${b.text}, ${(b.left - a.right).toFixed(1)} px apart`);
        }
      return [...new Set(found)];
    });
  }
  /** Scroll views whose content is larger than its own page. Unity then offers to scroll to where nothing is.
   *  It counts everything that stands out, also to the left and also when it is only an empty margin. */
  standsOut() {
    return this.page.evaluate(() => {
      const bounds = e => {
        const r = e.getBoundingClientRect(),
          b = { left: r.left, top: r.top, right: r.right, bottom: r.bottom };
        if (getComputedStyle(e).overflowX === 'visible')
          for (const kid of e.children) {
            if (kid.tagName !== 'V-' || getComputedStyle(kid).display === 'none') continue;
            const k = bounds(kid);
            b.left = Math.min(b.left, k.left);
            b.top = Math.min(b.top, k.top);
            b.right = Math.max(b.right, k.right);
            b.bottom = Math.max(b.bottom, k.bottom);
          }
        return b;
      };
      const found = [];
      for (const content of document.querySelectorAll('.unity-scroll-view__content-container')) {
        if (!content.getClientRects().length) continue;
        const page = content.getBoundingClientRect(),
          all = bounds(content),
          by = { left: page.left - all.left, top: page.top - all.top, right: all.right - page.right, bottom: all.bottom - page.bottom };
        for (const side in by)
          if (by[side] > 0.1) found.push(`${content.closest('.unity-scroll-view').parentElement.className}: ${by[side].toFixed(1)} px, ${side}`);
      }
      return found;
    });
  }
  async shot(file) {
    await this.page.screenshot({ path: file });
  }
  async close() {
    this.program.end();
    if (this.page) await this.page.context().close();
    if (this.own) await this.browser.close();
  }
}
module.exports = { View };
