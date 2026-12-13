// Chụp trang đầu: mỗi cỡ màn tải lại trang từ đầu với DPR 2 (như máy thật) — đổi cỡ giữa chừng làm Compact sai
// Dùng: node scripts/e2e/sizes.mjs <url> <thư mục ảnh> — ảnh fresh-<w>x<h>.png cho 844×390, 390×844, 768×1024, 1024×768, 667×375
import { spawn } from 'node:child_process';
import { writeFileSync } from 'node:fs';
const [, , url, outDir] = process.argv;
const edge = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
const port = 9334;
const proc = spawn(edge, ['--headless=new', '--hide-scrollbars', `--remote-debugging-port=${port}`,
  `--user-data-dir=${process.env.TEMP}/claude-edge-unity`, '--window-size=1280,720', 'about:blank'], { stdio: 'ignore' });
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
let ws, seq = 0;
const pending = new Map();
const send = (method, params = {}) => new Promise((res) => { const i = ++seq; pending.set(i, res); ws.send(JSON.stringify({ id: i, method, params })); });
const hard = setTimeout(() => { console.log('HARD TIMEOUT'); proc.kill(); process.exit(2); }, 170000);
try {
  let target;
  for (let i = 0; i < 40 && !target; i++) {
    try { target = (await (await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find((t) => t.type === 'page'); } catch {}
    if (!target) await sleep(250);
  }
  ws = new WebSocket(target.webSocketDebuggerUrl);
  await new Promise((r) => ws.addEventListener('open', r));
  ws.addEventListener('message', (e) => {
    const m = JSON.parse(e.data);
    if (m.id && pending.has(m.id)) { pending.get(m.id)(m.result || m.error); pending.delete(m.id); return; }
    if (m.method === 'Runtime.exceptionThrown') console.log('exception:', (m.params.exceptionDetails.exception?.description || m.params.exceptionDetails.text).slice(0, 300));
  });
  await send('Runtime.enable');
  for (const [w, h] of [[844, 390], [390, 844], [768, 1024], [1024, 768], [667, 375]]) {
    await send('Emulation.setDeviceMetricsOverride', { width: w, height: h, deviceScaleFactor: 2, mobile: true });
    await send('Page.navigate', { url });
    let loaded = false;
    for (let i = 0; i < 60 && !loaded; i++) {
      await sleep(500);
      const r = await send('Runtime.evaluate', { expression: '!document.querySelector("#loading")', returnByValue: true });
      loaded = r.result && r.result.value;
    }
    await sleep(5000);
    const r = await send('Page.captureScreenshot', { format: 'png' });
    writeFileSync(`${outDir}/fresh-${w}x${h}.png`, Buffer.from(r.data, 'base64'));
    console.log('shot', w, h, loaded);
  }
} catch (e) { console.log('script error', e); } finally { clearTimeout(hard); ws?.close(); proc.kill(); }
