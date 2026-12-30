// Draws the view in its many states, several to a sheet: node shots.js <folder> [name part]
const { View } = require('./view.js');
const { chromium } = require('playwright');
const fs = require('fs'),
  path = require('path');
const LONG = '[SHOP NAME] Ultra Oversized Winter Hoodie with Fluffy Collar & Belt (Kipfel ver.) v1.2.4';
const start = ms => async v => {
  await v.click('review');
  await v.wait(620);
  await v.click('start');
  await v.wait(ms);
};

// The concept pictures are half the size, so these two can be laid next to them.
const singles = {
  'prototype-outfits': { scene: 'concept', scale: 2 },
  'prototype-performance': { scene: 'concept', light: true, tab: 'Performance', scale: 2 },
};
const sheets = {
  states: [
    2,
    [
      { scene: 'blocked', title: 'Problems', lang: 'de' },
      { scene: 'unknown', title: 'Cannot be checked', lang: 'de', light: true },
      { scene: 'stale', title: 'Checked before the last change', lang: 'de' },
      { scene: 'heavy', title: 'Very poor performance', lang: 'de', light: true },
      { scene: 'concept', title: 'Details of a variant', lang: 'de', tab: 'Details' },
      { scene: 'concept', title: 'Details of an outfit', tab: 'Details', selected: 'Coastal hoodie', light: true },
    ],
  ],
  batch: [
    2,
    [
      { scene: 'concept', title: 'Queue', queue: true, light: true },
      { scene: 'blocked', title: 'Review, blocked', review: true, lang: 'de' },
      { scene: 'ready', title: 'Running', speed: 1, light: true, then: start(5600) },
      { scene: 'ready', title: 'One failed', ending: 'OneFails', speed: 40, lang: 'de', then: start(1500) },
      { scene: 'ready', title: 'One unclear', ending: 'OneUnclear', speed: 40, light: true, then: start(1500) },
      { scene: 'ready', title: 'One declined', ending: 'OneDeclined', speed: 40, lang: 'de', then: start(1500) },
    ],
  ],
  sizes: [
    4,
    [
      { scene: 'concept', title: '870 x 700', width: 870, height: 700, lang: 'de' },
      { scene: 'concept', title: '1000 x 700', width: 1000, height: 700, light: true },
      { scene: 'concept', title: '700 x 700', width: 700, height: 700, lang: 'de' },
      { scene: 'concept', title: '700 x 700, details', width: 700, height: 700, detail: true, light: true },
      { scene: 'concept', title: '440 x 760', width: 440, height: 760, lang: 'de' },
      { scene: 'blocked', title: '440 x 760, details', width: 440, height: 760, lang: 'de', detail: true },
      { scene: 'concept', title: '440 x 760, review', width: 440, height: 760, lang: 'de', review: true, light: true },
      { scene: 'concept', title: '440 x 760, queue', width: 440, height: 760, queue: true },
      { scene: 'concept', title: '1000 x 420', width: 1000, height: 420, lang: 'de' },
      { scene: 'concept', title: '440 x 420', width: 440, height: 420, lang: 'de' },
      { scene: 'concept', title: 'smallest, 440 x 340', width: 440, height: 340, lang: 'de', light: true },
      { scene: 'no-avatar', title: '440 x 420, empty', width: 440, height: 420, lang: 'de' },
      { scene: 'concept', title: '1000 x 420, queue', width: 1000, height: 420, queue: true },
      { scene: 'blocked', title: '440 x 340, details', width: 440, height: 340, detail: true, light: true },
      { scene: 'concept', title: '700 x 500, help', width: 700, height: 500, adding: true, lang: 'de' },
    ],
  ],
  wide: [
    1,
    [
      { scene: 'many', title: '1900 x 1000', width: 1900, height: 1000, queue: true },
      { scene: 'many', title: '1900 x 1000, list', width: 1900, height: 1000, list: true, lang: 'de', light: true },
    ],
  ],
  variants: [
    3,
    [
      { scene: 'variants', title: '16 variants', lang: 'de' },
      { scene: 'variants', title: '16 variants, list', list: true, light: true, tab: 'Details' },
      { scene: 'variants', title: '16 variants, 440 x 760', width: 440, height: 760, detail: true, lang: 'de' },
      { scene: 'variants', title: '16 variants, 1000 x 420', width: 1000, height: 420 },
      {
        scene: 'variants',
        title: '16 variants, 700 x 420, further down',
        width: 700,
        height: 420,
        detail: true,
        light: true,
        then: v => v.into('check'),
      },
      { scene: 'variants', title: '16 variants, 440 x 340', width: 440, height: 340, detail: true, lang: 'de' },
    ],
  ],
  names: [
    2,
    [
      {
        scene: 'long',
        title: 'Long names, a variant',
        lang: 'de',
        tab: 'Details',
        light: true,
        selected: LONG + ' (Evening with the very long glittering scarf)',
      },
      { scene: 'long', title: 'Long names, queue', lang: 'de', queue: true },
      { scene: 'long', title: 'Long names, list, narrow', list: true, width: 700 },
      { scene: 'long', title: 'Long names, review, narrow', review: true, light: true, width: 700 },
      { scene: 'many', title: '40 outfits' },
      { scene: 'many', title: '40 outfits as a list', list: true, lang: 'de', light: true },
      { scene: 'same-name', title: 'Two with the same name', list: true },
      { scene: 'no-pictures', title: 'No pictures', light: true },
    ],
  ],
  starts: [
    3,
    [
      { scene: 'no-avatar', title: 'No avatar', lang: 'de' },
      { scene: 'pick-avatar', title: 'Several avatars', light: true },
      { scene: 'no-folder', title: 'No outfit folder', lang: 'de' },
      { scene: 'no-outfits', title: 'No outfits', lang: 'de', light: true },
      { scene: 'ready', title: 'New outfits', page: 'New' },
      { scene: 'one', title: 'Nothing new', lang: 'de', page: 'New', light: true },
      { scene: 'concept', title: 'How to add an outfit', lang: 'de', adding: true },
      { scene: 'concept', title: 'Nothing found', search: 'xyz', light: true },
      {
        scene: 'concept',
        title: 'Typing',
        tab: 'Details',
        then: async v => {
          await v.into('variant|Coastal hoodie');
          await v.click('variant|Coastal hoodie');
          await v.type('Rain');
        },
      },
    ],
  ],
};

(async () => {
  const [folder, only] = process.argv.slice(2);
  fs.mkdirSync(folder, { recursive: true });
  const browser = await chromium.launch();
  const wanted = Object.entries({ ...singles, ...sheets }).filter(([name]) => !only || name.includes(only));
  if (!wanted.length) throw new Error('No picture has a name with "' + only + '".');
  await Promise.all(
    wanted.map(async ([name, what]) => {
      const v = await View.open({ browser }),
        file = path.join(folder, name + '.png');
      const [columns, shots] = Array.isArray(what) ? what : [0, [what]];
      const made = [];
      for (const s of shots) {
        await v.start(s.scene, s);
        if (s.then) await s.then(v);
        made.push({ ...s, width: s.width || 1180, png: await v.page.screenshot() });
      }
      if (!columns) fs.writeFileSync(file, made[0].png);
      else {
        const wide = Math.max(...made.map(m => m.width));
        const page = await browser.newPage({ viewport: { width: columns * (wide + 12) + 12, height: 100 } });
        await page.setContent(
          '<body style="margin:12px;background:#777;font:bold 15px sans-serif;color:#fff;display:flex;flex-wrap:wrap;gap:12px;align-items:flex-start">' +
            made.map(m => `<div>${m.title}<br><img src="data:image/png;base64,${m.png.toString('base64')}" style="display:block"></div>`).join(''),
        );
        await page.screenshot({ path: file, fullPage: true });
        await page.close();
      }
      await v.close();
      console.log(file);
    }),
  );
  await browser.close();
})();
