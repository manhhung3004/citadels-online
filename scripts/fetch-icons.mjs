// Tải icon game-icons.net (CC BY 3.0, qua Iconify) → PNG trắng nền trong 128px cho client Unity
// (unity/Assets/Resources/Icons/<key>.png). Unity không đọc SVG nên nhờ Edge headless vẽ SVG ra canvas.
// Chạy trên Windows (cần Edge + Node ≥ 22): node scripts/fetch-icons.mjs
import { spawn } from 'node:child_process';
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const ICONS = {
  // nhân vật
  assassin: 'hooded-assassin', thief: 'robber', magician: 'wizard-face', king: 'crown',
  bishop: 'pope-crown', merchant: 'money-stack', architect: 'hammer-nails', warlord: 'warlord-helmet',
  witch: 'witch-face', magistrate: 'gavel', spy: 'spy', blackmailer: 'envelope', wizard: 'wizard-staff',
  seer: 'crystal-ball', emperor: 'imperial-crown', patrician: 'roman-toga', abbot: 'monk-face', cardinal: 'holy-symbol',
  alchemist: 'fizzing-flask', trader: 'cash', navigator: 'ship-wheel', scholar: 'open-book', diplomat: 'shaking-hands',
  marshal: 'knight-banner', queen: 'queen-crown', artist: 'palette', taxcollector: 'receive-money',
  // công trình
  manor: 'house', castle: 'castle', palace: 'indian-palace',
  temple: 'greek-temple', church: 'church', monastery: 'byzantin-temple', cathedral: 'saint-basil-cathedral',
  tavern: 'tavern-sign', market: 'shop', tradingpost: 'trade', docks: 'anchor', harbor: 'lighthouse', townhall: 'clock-tower',
  watchtower: 'watchtower', prison: 'prisoner', battlefield: 'crossed-swords', fortress: 'locked-fortress',
  haunted: 'spooky-house', keep: 'stone-tower', laboratory: 'bubbling-flask', smithy: 'anvil',
  observatory: 'observatory', graveyard: 'graveyard', library: 'bookshelf', magicschool: 'spell-book',
  university: 'graduate-cap', dragongate: 'dragon-head', greatwall: 'defensive-wall',
  stables: 'stable', statue: 'stone-bust', basilica: 'ionic-column', monument: 'obelisk', poorhouse: 'hut',
  imperialtreasury: 'open-treasure-chest', maproom: 'treasure-map', wishingwell: 'well', ivorytower: 'white-tower',
  capitol: 'ancient-columns', quarry: 'stone-pile', factory: 'factory', goldmine: 'gold-mine', park: 'fruit-tree',
  secretvault: 'locked-chest',
  armory: 'sword-array', framework: 'wood-frame', museum: 'amphora', necropolis: 'tombstone', theater: 'drama-masks', thievesden: 'cave-entrance',
  // giao diện (ô thông tin người chơi)
  'ui-gold': 'two-coins', 'ui-cards': 'card-pickup', 'ui-city': 'village',
};

const out = join(dirname(fileURLToPath(import.meta.url)), '..', 'unity', 'Assets', 'Resources', 'Icons');
const edge = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
const port = 9334;
const proc = spawn(edge, ['--headless=new', `--remote-debugging-port=${port}`, '--user-data-dir=' + join(process.env.TEMP, 'claude-edge-icons'), 'about:blank'], { stdio: 'ignore' });
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
// SVG trắng từ Iconify (bộ game-icons: viewBox 512, path dùng currentColor)
const names = [...new Set(Object.values(ICONS))];
const data = await (await fetch(`https://api.iconify.design/game-icons.json?icons=${names.join(',')}`)).json();
const svgs = {};
for (const [key, name] of Object.entries(ICONS)) {
  const icon = data.icons[name];
  if (!icon) { console.error('Thiếu icon:', name); process.exitCode = 1; continue; }
  const size = icon.width || data.width || 512;
  svgs[key] = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${size} ${icon.height || data.height || size}">${icon.body.replaceAll('currentColor', '#ffffff')}</svg>`;
}
try {
  let target;
  for (let i = 0; i < 40 && !target; i++) {
    try { target = (await (await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find((t) => t.type === 'page'); } catch {}
    if (!target) await sleep(250);
  }
  const ws = new WebSocket(target.webSocketDebuggerUrl);
  await new Promise((r) => ws.addEventListener('open', r));
  const result = await new Promise((res) => {
    ws.addEventListener('message', (e) => { const m = JSON.parse(e.data); if (m.id === 1) res(m.result); });
    // Trong trang: vẽ từng SVG lên canvas 128px (chừa lề 6px), trả về PNG base64 cho từng key
    const expression = `(async () => {
      const svgs = ${JSON.stringify(svgs)}, out = {};
      for (const [key, svg] of Object.entries(svgs)) {
        const img = new Image();
        img.src = 'data:image/svg+xml;base64,' + btoa(unescape(encodeURIComponent(svg)));
        await img.decode();
        const c = document.createElement('canvas'); c.width = c.height = 128;
        c.getContext('2d').drawImage(img, 6, 6, 116, 116);
        out[key] = c.toDataURL('image/png').split(',')[1];
      }
      return out;
    })()`;
    ws.send(JSON.stringify({ id: 1, method: 'Runtime.evaluate', params: { expression, awaitPromise: true, returnByValue: true } }));
  });
  if (result.exceptionDetails) throw new Error(JSON.stringify(result.exceptionDetails).slice(0, 400));
  mkdirSync(out, { recursive: true });
  for (const [key, b64] of Object.entries(result.result.value)) writeFileSync(join(out, key + '.png'), Buffer.from(b64, 'base64'));
  console.log(`Đã ghi ${Object.keys(result.result.value).length} icon vào ${out}`);
  ws.close();
} finally {
  proc.kill();
}
