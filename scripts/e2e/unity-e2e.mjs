// Chạy bản Unity WebGL trong Edge headless qua CDP: chờ tải, bấm Tạo phòng → +Bot ×3 → Bắt đầu, chụp ảnh, in lỗi console.
// Toạ độ tính cho cửa sổ 1280×720 (= độ phân giải tham chiếu của CanvasScaler → tỉ lệ 1).
// Dùng (Node ≥ 22 trên Windows, có Edge): node scripts/e2e/unity-e2e.mjs <url> <thư mục ảnh> [phone]
// Trước mỗi lần chạy xoá %TEMP%/claude-edge-unity (client nhớ bàn cũ trong PlayerPrefs → F5 sẽ vào lại bàn cũ). Chạy xong kiểm không còn Edge headless.
import { spawn } from 'node:child_process';
import { writeFileSync } from 'node:fs';

const [, , url, outDir] = process.argv;
const edge = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
const port = 9333;
const proc = spawn(edge, ['--headless=new', '--hide-scrollbars', `--remote-debugging-port=${port}`,
  `--user-data-dir=${process.env.TEMP}/claude-edge-unity`, '--window-size=1280,720', 'about:blank'], { stdio: 'ignore' });
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
let ws, seq = 0;
const pending = new Map();
const send = (method, params = {}) => new Promise((res) => { const i = ++seq; pending.set(i, res); ws.send(JSON.stringify({ id: i, method, params })); });
const hard = setTimeout(() => { console.log('HARD TIMEOUT'); proc.kill(); process.exit(2); }, 120000);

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
    if (m.method === 'Runtime.consoleAPICalled' && ['error', 'warning'].includes(m.params.type))
      console.log(`console.${m.params.type}:`, m.params.args.map((a) => a.value ?? a.description).join(' ').slice(0, 400));
    if (m.method === 'Runtime.exceptionThrown') console.log('exception:', (m.params.exceptionDetails.exception?.description || m.params.exceptionDetails.text).slice(0, 400));
  });
  await send('Runtime.enable');
  await send('Emulation.setDeviceMetricsOverride', { width: 1280, height: 720, deviceScaleFactor: 1, mobile: false });
  await send('Page.navigate', { url });
  const shot = async (name) => {
    const r = await send('Page.captureScreenshot', { format: 'png' });
    writeFileSync(`${outDir}/${name}.png`, Buffer.from(r.data, 'base64'));
    console.log('shot', name);
  };
  const click = async (x, y, wait = 1500) => {
    await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x, y });
    for (const type of ['mousePressed', 'mouseReleased']) await send('Input.dispatchMouseEvent', { type, x, y, button: 'left', clickCount: 1 });
    await sleep(wait);
  };
  let loaded = false;
  for (let i = 0; i < 120 && !loaded; i++) {
    const r = await send('Runtime.evaluate', { expression: '!document.querySelector("#loading")', returnByValue: true });
    loaded = r.result && r.result.value;
    if (!loaded) await sleep(500);
  }
  console.log('loaded', loaded);
  await sleep(9000);
  await shot('1-home');
  await click(375, 500, 2500); // Tạo phòng (khung trang đầu cao thêm hàng avatar)
  await shot('2-lobby');
  for (const y of [344, 386, 428]) await click(380, y); // ô "+ Thêm bot" dưới hàng ghế cuối, mỗi bot dời xuống 42px
  await shot('3-lobby-bots');
  await click(930, 555, 4000); // Bắt đầu (góc dưới phải khung phòng chờ)
  await shot('4-game');
  await sleep(6000);
  await shot('5-game-later');
  if (process.argv[4] === 'phone') { // đổi sang màn dọc điện thoại giữa ván: camera lùi xa, nhãn ghế không bị cắt
    await send('Emulation.setDeviceMetricsOverride', { width: 390, height: 844, deviceScaleFactor: 2, mobile: true });
    await sleep(3000);
    await shot('6-phone');
    await sleep(6000);
    await shot('7-phone-later');
    await send('Emulation.setDeviceMetricsOverride', { width: 844, height: 390, deviceScaleFactor: 2, mobile: true });
    await sleep(3000);
    await shot('8-phone-land');
  }
} catch (e) {
  console.log('script error', e);
} finally {
  clearTimeout(hard);
  ws?.close();
  proc.kill();
}
