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
    await v.wait(100);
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
    await v.click('start', 0);
    await v.wait(1500);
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
    await v.key('Space', false, 100);
    is('corrected', await one(v, '.issue'), '');
    is('focus stays close', v.focus, 'check');
    await v.start('blocked', { speed: 20 });
    await tab('fix-');
    await v.key('Return');
    await tab('fix-now', true);
    await v.key('Return', false, 100);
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
    await v.key('Return', false, 1500);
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
    await v.click('check', 100);
    is('fresh again', await one(v, '.who__status'), 'Review warnings');
    is('the others stay old', await one(v, '.chip'), 'Original | Winter | Beach');
    is(
      'chip signs',
      await v.page.evaluate(() => [...document.querySelectorAll('.chip')].map(c => c.title).join(' | ')),
      'Check again | 1 warning | Check again',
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
  async 'cancel, partial failure, unclear, declined'(v) {
    await v.start('ready', { speed: 4 });
    const go = async () => {
      await v.click('review');
      await v.wait(620);
      await v.click('start', 0);
    };
    await go();
    await v.wait(700);
    await v.click('cancel', 0);
    await v.wait(900);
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
      await v.wait(1200);
      is(ending + ', Sharky', await one(v, '.who__status'), header);
      is(ending + ', counts', await one(v, '.batch__text'), text);
      is(ending + ', the other one arrived', await one(v, '.batch__title'), '1 of 2 uploaded');
      is(ending + ', repeats without asking', await v.count('[data-name=retry]'), retry);
      say(`    ${ending}: ${await one(v, '.batch__text')} · ${await one(v, '.line__why')} · buttons: ${await one(v, '.drawer .btn')}`);
    }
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
    await v.do({ do: 'question', on: true });
    await v.click('sharky');
    is('a real question in the panel', v.log.join(), 'sdk panel');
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
