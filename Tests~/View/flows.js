// Whole workflows, once with the mouse and once with the keyboard. Says what was expected and what came.
const { View } = require('./view.js');
let passed = 0,
  failed = 0;
const { AsyncLocalStorage } = require('async_hooks'),
  flow = new AsyncLocalStorage();
const say = text => flow.getStore().lines.push(text);
const is = (what, got, want) => {
  const ok = want instanceof RegExp ? want.test(String(got)) : JSON.stringify(got) === JSON.stringify(want);
  ok ? passed++ : (failed++, flow.getStore().failed++);
  if (!ok) say(`  ✗ ${what}\n      got  ${JSON.stringify(got)}\n      want ${want instanceof RegExp ? want : JSON.stringify(want)}`);
};
const one = async (v, s) => (await v.text(s)).join(' | ');
/** Waits for the end of a check. How long that takes depends on the computer, but then its button works again. */
const checked = async v => {
  await v.until('[data-name=check]:not(._disabled)');
  await v.wait(0);
};
const flows = {
  async 'select a variant, find the problem, correct it, check again, simulate — mouse'(v) {
    await v.start('concept', { speed: 20 });
    await v.tile('Midnight zip');
    is('selected', await one(v, '.side__title'), 'Midnight zip');
    await v.tile('Coastal hoodie');
    is('an outfit is selected, not the variant looked at before', await one(v, '.side__crumbs'), 'Aoi');
    await v.click('member-Coastal hoodie (Winter)');
    is('variant', await one(v, '.side__variant'), 'Winter');
    is('Sharky', await one(v, '.who__status'), 'Review warnings');
    await v.click(v.named('select-'));
    is('object shown', v.log.join(), /^select size$/);
    await v.click(v.named('fix-'));
    is('asked before', await one(v, '.confirm__title'), 'What this changes');
    is('focus on the harmless answer', v.focus, 'fix-cancel');
    await v.click('fix-cancel');
    is('nothing changed', await one(v, '.confirm'), '');
    await v.click(v.named('fix-'));
    await v.click('fix-now', 0);
    await checked(v);
    is('corrected', await one(v, '.notice__text'), 'Corrected. The checks below are new.');
    is('problem gone', await one(v, '.issue'), '');
    is('Sharky', await one(v, '.who__status'), 'Ready');
    await v.click('notice-close');
    is('notice gone', await one(v, '.notice__text'), '');
    await v.click('queued');
    is('queued', await one(v, '.batch__title'), '3 outfits queued');
    await v.click('review');
    is('review', await one(v, '.review .title'), 'Review batch');
    is('start is held back for a moment', await v.disabled('start'), true);
    await v.wait(620);
    is('start', await v.disabled('start'), false);
    await v.click('start');
    await v.until(v.named('done'));
    is('result', await one(v, '.batch__title'), '3 of 3 uploaded');
    is('says it was no upload', await one(v, '.batch__text'), 'Played through. Nothing was built or sent.');
    is('per upload', await one(v, '.drawer .line__status'), 'Simulated | Simulated | Simulated');
    is('Sharky', await one(v, '.who__status'), 'Simulation: Upload complete');
    await v.click('done');
    is('back to the queue', await one(v, '.batch__title'), '3 outfits queued');
  },
  async 'the same with the keyboard only'(v) {
    await v.start('concept', { speed: 20 });
    const tab = async (name, shift) => {
      for (let i = 0; i < 45; i++) {
        await v.key('Tab', shift, 0);
        if (v.focus.startsWith(name)) return;
      }
      throw new Error('Tab never reaches ' + name + ', last ' + v.focus);
    };
    await tab('tile');
    await v.key('RightArrow');
    await v.key('LeftArrow');
    await v.key('Return');
    is('Enter opens the details', v.focus, 'tab-Checks');
    await tab('member-Coastal hoodie (Winter)', true);
    await v.key('Space');
    is('variant', await one(v, '.side__variant'), 'Winter');
    is('focus stays', v.focus, 'member-Coastal hoodie (Winter)');
    await tab('fix-');
    await v.key('Return');
    is('asked before', v.focus, 'fix-cancel');
    await v.key('Escape');
    is('Escape closes the question', [await one(v, '.confirm'), v.focus.slice(0, 4)], ['', 'fix-']);
    await v.key('Return');
    await tab('fix-now', true);
    await v.key('Space', false, 0);
    await checked(v);
    is('corrected', await one(v, '.issue'), '');
    is('focus stays close', v.focus, 'check');
    await v.start('blocked', { speed: 20 });
    await tab('fix-');
    await v.key('Return');
    await tab('fix-now', true);
    await v.key('Return', false, 0);
    await checked(v);
    is(
      'corrected, on to the next problem',
      [await one(v, '.issue .block__title'), v.focus.split('|')[2]],
      ['Too many parameters | Problem | Texture streaming is off', 'VRCExpressionParameters has too many parameters defined. Memory used: 272/256'],
    );
    await v.start('concept', { speed: 20 });
    await tab('queued');
    await v.key('Space');
    is('queued', await one(v, '.batch__title'), '3 outfits queued');
    await tab('review');
    await v.key('Return', false, 620);
    is('review page', await one(v, '.review .title'), 'Review batch');
    await tab('start');
    await v.key('Return');
    await v.until(v.named('done'));
    is('result', await one(v, '.batch__title'), '3 of 3 uploaded');
    await tab('done');
    await v.key('Return');
    is('done', await one(v, '.batch__title'), '3 outfits queued');
  },
  async 'one variant never shows the ID, input or results of another'(v) {
    await v.start('concept', { tab: 'Details', speed: 20 });
    const id = () => one(v, '[data-name^="id|"] ._text');
    is('Winter', await id(), /avtr_00000002/);
    await v.click('member-Coastal hoodie (Beach)');
    is('Beach', await id(), /avtr_00000003/);
    await v.click('member-Coastal hoodie');
    is('original', await id(), /avtr_00000001/);
    await v.tile('Cherry jacket');
    is('without an ID', [await id(), await one(v, '.side .field__hint')], ['', 'avtr_… | Name of the new variant']);
    await v.click('tab-Checks');
    is('its own results', await one(v, '.issue'), '');
    await v.click('page-Outfits');
    await v.tile('Coastal hoodie');
    await v.click('member-Coastal hoodie (Winter)');
    is('Winter keeps its warning', await one(v, '.issue .block__title'), 'Texture size');
    await v.do({ do: 'edit' });
    is(
      'an edit makes every result old',
      [await one(v, '.who__status'), await one(v, '.tile__status')],
      ['Check required', Array(6).fill('Check again').join(' | ')],
    );
    is('no correction on an old report', await v.count(v.named('fix-')), 0);
    await v.click('check', 0);
    await checked(v);
    is('fresh again', await one(v, '.who__status'), 'Review warnings');
    is('the others stay old', await one(v, '.chip'), 'Original | Winter | Beach');
    is(
      'chip signs',
      await v.page.evaluate(() => [...document.querySelectorAll('.chip')].map(c => c.title).join(' | ')),
      'Original\nCheck again | Winter\n1 warning | Beach\nCheck again',
    );
  },
  async 'unfinished input survives, Escape takes it back'(v) {
    await v.start('concept', { tab: 'Details' });
    await v.into('variant|Coastal hoodie');
    await v.click('variant|Coastal hoodie');
    await v.type('Rai');
    await v.do({ do: 'rebuild' });
    is('after a script reload', await one(v, '[data-name^="variant|"] ._text'), 'Rai');
    await v.tile('Midnight zip');
    is('not in another outfit', await one(v, '[data-name^="variant|"] ._text'), '');
    await v.tile('Coastal hoodie');
    is('still there', await one(v, '[data-name^="variant|"] ._text'), 'Rai');
    await v.into('variant|Coastal hoodie');
    await v.click('variant|Coastal hoodie');
    await v.key('Escape');
    is('Escape empties it', await one(v, '[data-name^="variant|"] ._text'), '');
    await v.type('Winter');
    await v.key('Return');
    is('a name twice', await one(v, '.field__problem'), /already exists/);
    await v.key('Escape');
    await v.type('Rain');
    await v.key('Return');
    is('variant added and selected', await one(v, '.side__variant'), 'Rain');
    is('chips', await one(v, '.chip'), 'Original | Winter | Beach | Rain');
  },
  async search(v) {
    await v.start('concept');
    await v.click('search');
    await v.type('win');
    is('a variant finds its outfit', [await one(v, '.tile__name'), await one(v, '.title__count')], ['Coastal hoodie', '1 / 6']);
    await v.key('DownArrow');
    is('into the result', v.focus, 'tile Coastal hoodie');
    await v.key('Escape');
    is('Escape clears it', [await one(v, '.title__count'), v.focus], ['6', 'search']);
    await v.type('zzz');
    is('nothing', await one(v, '.welcome__title'), 'No outfit matches "zzz".');
    await v.click('empty-1');
    is('all again', await one(v, '.title__count'), '6');
  },
  async 'cancel, partial failure, unclear, declined, outage'(v) {
    await v.start('ready', { speed: 4 });
    const go = async () => {
      await v.click('review');
      await v.wait(620);
      await v.click('start', 0);
    };
    await go();
    await v.wait(700);
    await v.click('cancel');
    await v.until(v.named('done'));
    is('cancelled', await one(v, '.batch__title'), /^[01] of 2 uploaded$/);
    is('says so', await one(v, '.batch__text'), /Cancelled: [12]/);
    await v.click('done');
    for (const [ending, header, text, retry] of [
      ['OneFails', /1 of 2 not uploaded/, /Blocked by checks: 1/, 1],
      ['OneUnclear', /1 of 2 not confirmed/, /: 1/, 0],
      ['OneDeclined', /1 of 2 not uploaded/, /Rights not confirmed: 1/, 1],
    ]) {
      await v.start('ready', { speed: 40, ending });
      await go();
      await v.until(v.named('done'));
      is(ending + ', Sharky', await one(v, '.who__status'), header);
      is(ending + ', counts', await one(v, '.batch__text'), text);
      is(ending + ', the other one arrived', await one(v, '.batch__title'), '1 of 2 uploaded');
      is(ending + ', repeats without asking', await v.count('[data-name=retry]'), retry);
      say(`    ${ending}: ${await one(v, '.batch__text')} · ${await one(v, '.line__why')} · buttons: ${await one(v, '.drawer .btn')}`);
    }
    await v.start('ready', { speed: 10, ending: 'Outage' });
    await go();
    const AWAY = 'Simulation: VRChat does not answer';
    for (let i = 0; i < 200 && (await one(v, '.who__status')) !== AWAY; i++) await v.wait(20);
    is('VRChat is away, Sharky', await one(v, '.who__status'), AWAY);
    is('can be cancelled meanwhile', await v.disabled('cancel'), false);
    await v.until(v.named('done'));
    is('nothing is lost', [await one(v, '.batch__title'), await one(v, '.who__status')], ['2 of 2 uploaded', 'Simulation: Upload complete']);
  },
  async 'every rating has its figure, and a limit for the whole avatar says so'(v) {
    await v.start('heavy', { tab: 'Performance' });
    const names = await v.text('.figure__name'),
      values = await v.text('.figure__value');
    const figure = name => values[names.indexOf(name)];
    is('number, switch and size', ['Particles (Max Particles)', 'Particle collision', 'Size of the bounds'].map(figure), ['1,200', 'On', '5.4 m']);
    is('without a figure', names.filter(n => !figure(n)), []);
    await v.start('colliders');
    is('why it blocks', await one(v, '.issue .block__text'), /including outfits and items that are switched off/);
  },
  async 'a double click on "Review batch" starts nothing'(v) {
    await v.start('ready');
    await v.click('review', 0);
    await v.click('start', 0);
    is('no run', await v.count('[data-name=cancel]:not([style*=none])'), 0);
  },
  async 'blocked outfits hold back the start'(v) {
    await v.start('blocked', { speed: 20 });
    await v.click('review');
    await v.wait(620);
    is('start', await v.disabled('start'), true);
    is('why', await one(v, '.batch__why'), 'Fix 4 problems first');
    await v.click('open-Coastal hoodie');
    is('leads to the problems', await one(v, '.issue__weight'), /^Blocks the upload/);
    await v.click('review-back');
    await v.tile('Coastal hoodie');
    await v.click('queued');
    await v.click('review');
    await v.wait(620);
    is('without it', await v.disabled('start'), false);
  },
  async 'narrow window: details are a page with a way back'(v) {
    await v.start('concept', { width: 700, height: 700 });
    is('only the list', [await v.count('.side:not([style*=none])'), await v.count('.main:not([style*=none])')], [0, 1]);
    await v.tile('Sandstone');
    is('only the details', [await one(v, '.side__title'), await v.count('.main:not([style*=none])')], ['Sandstone', 0]);
    await v.key('Escape');
    is('back at the same outfit', v.focus, 'tile Sandstone');
    await v.click('sharky');
    is('Sharky leads to the checks', await one(v, '.side__title'), 'Sandstone');
    await v.click('back');
    is('back', v.focus, 'tile Sandstone');
  },
  async 'Escape closes one thing at a time'(v) {
    await v.start('concept', { review: true, queue: true, adding: true });
    await v.key('Tab');
    await v.key('Escape');
    is('queue', [await v.count('.drawer:not([style*=none])'), await one(v, '.review .title')], [0, 'Review batch']);
    await v.key('Escape');
    is('review', await one(v, '.review .title'), '');
    is('help is still there', await one(v, '.help .block__title'), 'Add outfit');
    await v.key('Escape');
    is('help', await one(v, '.help .block__title'), '');
  },
  async 'the rights question'(v) {
    await v.start('ready', { speed: 1 });
    await v.click('review');
    await v.wait(620);
    await v.click('start', 200);
    is('Sharky waits', await one(v, '.who__status'), 'Simulation: Confirmation required');
    is('explained', await one(v, '.drawer .block__text'), /asks whether you own the rights/);
    is('no value: dashes, not a full bar', await v.count('.tile__bar.bar--unknown .bar__fill > svg'), 1);
    await v.do({ do: 'question', on: true });
    await v.click('sharky');
    is('a real question in the panel', v.log.join(), 'sdk panel');
  },
  ...Object.fromEntries(
    [
      [1180, 768],
      [1000, 420],
      [960, 480],
      [870, 700],
      [700, 500],
      [600, 620],
      [560, 420],
      [440, 760],
      [440, 340],
    ].map(([width, height]) => [
      `every text can be read, ${width} x ${height}`,
      async v => {
        const cut = [],
          touching = [],
          standsOut = [];
        for (const [scene, o] of [
          ['concept', { adding: true, tab: 'Details' }],
          ['concept', { list: true, queue: true, tab: 'Performance' }],
          ['concept', { list: true, queue: true, tab: 'Performance', lang: 'en' }],
          ['unknown', { review: true }],
          ['unknown', { lang: 'en' }],
          ['blocked', { detail: true, lang: 'en' }],
          ['concept', { detail: true, tab: 'Details' }],
          ['heavy', { detail: true, tab: 'Performance' }],
          ['variants', { detail: true, tab: 'Details', lang: 'en' }],
          ['many', { review: true }],
          ['long', {}],
          ['long', { detail: true, tab: 'Details' }],
          ['long', { list: true, queue: true }],
          ['long', { review: true }],
          ['no-avatar', {}],
          ['no-folder', {}],
          ['no-outfits', {}],
        ]) {
          await v.start(scene, { width, height, lang: 'de', ...o });
          const where = text => `${scene} ${Object.values(o).join('+')}: ${text}`;
          cut.push(...(await v.cutOff()).map(where));
          touching.push(...(await v.touching()).map(where));
          standsOut.push(...(await v.standsOut()).map(where));
        }
        is('cut off', cut.slice(0, 8), []);
        is('texts run into each other', touching.slice(0, 8), []);
        is('scrolls to where nothing is', standsOut.slice(0, 8), []);
      },
    ]),
  ),
  ...Object.fromEntries(
    [
      ['variants', 'en'],
      ['variants', 'de'],
      ['stale', 'de'],
      ['unchecked', 'en'],
    ].map(([scene, lang]) => [
      `the texts on a card never touch, however wide it is, ${scene} ${lang}`,
      async v => {
        const found = [];
        await v.start(scene, { lang, width: 440, height: 760 });
        for (let width = 440; width < 860; width += 12) {
          await v.resize(width, 760);
          found.push(...(await v.touching()).map(text => `${width}: ${text}`));
        }
        is('touching', found.slice(0, 8), []);
      },
    ]),
  ),
  ...Object.fromEntries(
    [
      [1180, 768],
      [1000, 420],
      [870, 560],
      [700, 500],
      [440, 760],
      [440, 340],
    ].map(([width, height]) => [
      `the focus is always in sight, ${width} x ${height}`,
      async v => {
        const detail = width < 860;
        const hidden = [];
        // Where the focus is, and whether any of it can be seen.
        const focused = () =>
          v.page.evaluate(() => {
            const f = document.querySelector('._focus');
            const e = f && (f.closest('[data-type=TextField]') || f);
            if (!e) return ['', false];
            const r = e.getBoundingClientRect();
            const shares = [0.05, 0.3, 0.5, 0.7, 0.95];
            return [e.dataset.id, shares.some(x => shares.some(y => e.contains(document.elementFromPoint(r.x + r.width * x, r.y + r.height * y))))];
          });
        for (const [scene, o] of [
          ['variants', { detail, tab: 'Details' }],
          ['blocked', { detail }],
          ['heavy', { detail, tab: 'Performance' }],
          ['many', { list: true }],
          ['concept', { adding: true, queue: true }],
          ['blocked', { review: true }],
          ['no-folder', {}],
        ]) {
          await v.start(scene, { width, height, lang: 'de', ...o });
          const stops = [];
          for (let i = 0; i < 80; i++) {
            await v.key('Tab', false, 0);
            const [id, inSight] = await focused();
            if (stops.includes(id)) break;
            stops.push(id);
            if (!inSight) hidden.push(`${scene} ${Object.keys(o).join('+')}: ${v.focus}`);
          }
          if (stops.length < 6) hidden.push(`${scene}: only ${stops.length} stops`);
        }
        is('out of sight', hidden.slice(0, 8), []);

        await v.start('blocked', { width, height, lang: 'de', detail, speed: 20 });
        const step = async (what, focus) => {
          is(what, v.focus.slice(0, focus.length), focus);
          is(what + ', in sight', (await focused())[1], true);
        };
        for (let i = 0; i < 60 && !v.focus.startsWith('fix-'); i++) await v.key('Tab');
        await step('a correction', 'fix-');
        await v.key('Return');
        await step('asked before', 'fix-cancel');
        await v.key('Escape');
        await step('taken back', 'fix-');
        await v.key('Return');
        await v.key('Tab', true);
        await step('the other answer', 'fix-now');
        await v.key('Return', false, 150);
        await step('corrected, on to the next one', 'select-');
      },
    ]),
  ),
  async 'another window size keeps the focus, the selection and the input'(v) {
    const ring = () => v.page.evaluate(() => (document.querySelector('._focus') || { dataset: {} }).dataset.name);
    const tab = async name => {
      for (let i = 0; i < 60 && v.focus !== name; i++) await v.key('Tab', false, 0);
    };
    await v.start('variants', { width: 1180, height: 1000 });
    await tab('member-Coastal hoodie (Sport)');
    is('ring on a variant', await ring(), 'member-Coastal hoodie (Sport)');
    await v.resize(1180, 600);
    is('the upper part scrolls along', await v.count('.unity-scroll-view .side__top'), 1);
    is('ring, low window', await ring(), 'member-Coastal hoodie (Sport)');
    await v.resize(1180, 1000);
    is('the upper part stands still again', await v.count('.unity-scroll-view .side__top'), 0);
    is('ring, high window', await ring(), 'member-Coastal hoodie (Sport)');
    await v.start('concept', {});
    await tab('page-Outfits');
    await v.resize(900, 700);
    is('ring on a page, two lines', await ring(), 'page-Outfits');

    await v.start('concept', { tab: 'Details' });
    await v.tile('Mint cardigan');
    await v.click('search');
    await v.type('c');
    await v.click(v.named('id|'));
    await v.type('x');
    const state = async () => [
      await one(v, '[data-name=search]'),
      await one(v, '.tile__name'),
      await one(v, '.side__title'),
      await one(v, '[data-name^="id|"]'),
      v.focus,
    ];
    const before = await state();
    const listed = 'Coastal hoodie | Cherry jacket | Mint cardigan | Lavender club';
    is('filtered, selected and typed', before, ['c', listed, 'Mint cardigan', 'avtr_00000006-0000-4000-8000-000000000006x', 'id|Mint cardigan']);
    for (const [w, h] of [
      [700, 500],
      [440, 340],
      [960, 480],
      [1180, 768],
    ])
      await v.resize(w, h);
    is('the same at the end', await state(), before);
  },
  async 'every page is where it was scrolled to'(v) {
    // How far the content of the scroll view around this is moved up.
    const at = over =>
      v.page.evaluate(over => {
        const content = document.querySelector(over).closest('.unity-scroll-view__content-container');
        return Math.round(content.parentElement.getBoundingClientRect().top - content.getBoundingClientRect().top);
      }, over);
    await v.start('many', { width: 700, height: 700 });
    await v.wheel('.grid', 22);
    is('scrolled', await at('.grid'), 1056);
    await v.tile('Coastal dress');
    await v.wheel('.side__content', 1);
    is('details scrolled', await at('.side__content'), 48);
    await v.click('back');
    is('after the details', await at('.grid'), 1056);
    await v.tile('Coastal dress');
    is('the same details again', await at('.side__content'), 48);
    await v.click('tab-Details');
    is('another tab starts at its top', await at('.side__content'), 0);
    await v.click('back');
    await v.click('page-Defaults');
    await v.click('page-Outfits');
    is('after another page', await at('.grid'), 1056);
    await v.click('page-New');
    is('new outfits start at their top', await at('.grid'), 0);
    await v.click('page-Outfits');
    is('and leave the others where they were', await at('.grid'), 1056);
    await v.click('review');
    await v.wheel('.review .page', 6);
    is('review scrolled', await at('.review .page'), 288);
    await v.click('review-back');
    is('after the review', await at('.grid'), 1056);
    await v.do({ do: 'rebuild', ms: 1 });
    is('after a script reload', await at('.grid'), 1056);
  },
  async 'what was in view stays in view'(v) {
    const inView = (over, what) =>
      v.page.evaluate(
        ([over, what]) => {
          const port = document.querySelector(over).closest('.unity-scroll-view__content-viewport').getBoundingClientRect();
          return [...document.querySelectorAll(what)]
            .filter(e => e.getBoundingClientRect().top >= port.top - 1 && e.getBoundingClientRect().bottom <= port.bottom + 1)
            .map(e => (e.querySelector('.tile__name') || e).textContent);
        },
        [over, what],
      );
    const outfits = () => inView('.grid', '.tile');
    await v.start('many', { width: 1180, height: 700 });
    await v.wheel('.grid', 22);
    const first = (await outfits())[0];
    is('scrolled', first, 'Frost jacket');
    for (const [w, h] of [
      [440, 700],
      [1600, 700],
      [700, 500],
    ]) {
      await v.resize(w, h);
      is(`the first one, ${w} x ${h}`, (await outfits()).includes(first), true);
    }
    await v.resize(1180, 700);
    await v.tile('Cherry dress');
    for (const [w, h] of [
      [1600, 700],
      [860, 500],
    ]) {
      await v.resize(w, h);
      is(`the selected one, ${w} x ${h}`, (await outfits()).includes('Cherry dress'), true);
    }
    await v.resize(700, 500);
    is('only the details', await v.count('.main:not([style*=none])'), 0);
    await v.resize(1180, 700);
    is('the selected one, beside the details again', (await outfits()).includes('Cherry dress'), true);
    await v.click('layout');
    is('as a list', (await outfits()).includes('Cherry dress'), true);
    await v.click('layout');
    is('as a gallery', (await outfits()).includes('Cherry dress'), true);

    await v.start('blocked', { width: 1180, height: 420 });
    await v.wheel('.side__content', 20);
    is('scrolled past the problems', (await inView('.side__content', '.issue .block__title')).length, 0);
    await v.click('sharky');
    is('Sharky leads back to the first one', (await inView('.side__content', '.issue .block__title'))[0], 'Duplicate playable layers');
  },
  async 'at rest nothing moves or is planned'(v) {
    const moved = () => v.page.evaluate(() => getComputedStyle(document.querySelector('.who .sharky')).translate);
    for (const still of [false, true]) {
      await v.start('concept', { still });
      await v.wait(400);
      const before = v.drawn;
      await v.wait(400);
      is('nothing planned', v.planned, 0);
      is('nothing drawn again', v.drawn - before, 0);
      await v.tile('Midnight zip', 0);
      is(still ? 'reduced motion: no hop' : 'a new pose hops once', await moved(), still ? '0px' : '0px -3px');
      await v.wait(250);
      is('and rests again', [v.planned, await moved()], [0, 'none']);
    }
  },
  async 'language and menus'(v) {
    await v.start('concept');
    await v.click('more');
    is('menu', v.log.pop(), /✓English \/ Deutsch/);
    await v.do({ do: 'menu', choose: 'Deutsch' });
    is('German', [await one(v, '.nav__tab'), await one(v, '.side__title')], ['Outfits | Neues Outfit | Vorgaben', 'Coastal hoodie']);
    await v.click('avatar');
    is('avatars', v.log.pop(), 'menu ✓Aoi / —(off) / Szene neu durchsuchen'.replace('—(off)', '—'));
    await v.click('page-Defaults');
    is('defaults page', await v.count('.side:not([style*=none])'), 0);
    await v.click('page-New');
    is('new outfits', await one(v, '.tile__name'), 'Cherry jacket');
  },
};
(async () => {
  const browser = await require('playwright').chromium.launch(),
    only = process.argv[2];
  const todo = Object.entries(flows).filter(([name]) => !only || name.includes(only));
  if (!todo.length) throw new Error('No workflow has a name with "' + only + '".');
  const work = async () => {
    for (let next; (next = todo.shift());) {
      const [name, run] = next,
        v = await View.open({ browser }),
        store = { lines: [], failed: 0 };
      v.named = prefix => `[data-name^="${prefix}"]`;
      v.count = s => v.page.evaluate(s => [...document.querySelectorAll(s)].filter(e => e.getClientRects().length).length, s);
      v.disabled = name => v.page.evaluate(n => document.querySelector(`[data-name="${n}"]`).classList.contains('_disabled'), name);
      await flow.run(store, async () => {
        try {
          await run(v);
        } catch (e) {
          failed++;
          store.failed++;
          say('  ✗ stopped: ' + e.message.slice(0, 700));
        }
      });
      await v.close();
      console.log([(store.failed ? 'FAILED ' : 'ok     ') + name, ...store.lines].join('\n'));
    }
  };
  await Promise.all([1, 2, 3, 4].map(work));
  await browser.close();
  console.log(`${passed} as expected, ${failed} not`);
  process.exit(failed ? 1 : 0);
})();
