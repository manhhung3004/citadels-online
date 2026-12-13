// Kiểm thử thoại: 2 Edge headless (micro giả phát tiếng bíp), cùng 1 phòng trên server đang chạy, cùng vào thoại.
// Chạy bằng Node Windows: node voice-test.mjs [http://localhost:3000]
// Trang harness + jslib được "phục vụ" từ chính origin của server qua CDP Fetch (không sửa public/).
import { spawn, execSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const SERVER = process.argv[2] || 'http://localhost:3000';
const EDGE = 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const HERE = path.dirname(fileURLToPath(import.meta.url));
const HARNESS = path.join(HERE, 'harness.html');
const JSLIB = path.join(HERE, '../../unity/Assets/Plugins/WebGL/CitadelsVoice.jslib'); // jslib thật trong repo
const procs = [];
const results = [];
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

function killAll() {
  for (const p of procs) { try { execSync(`taskkill /PID ${p.pid} /T /F`, { stdio: 'ignore' }); } catch { /* đã tắt */ } }
  procs.length = 0;
}
process.on('exit', killAll);
process.on('SIGINT', () => { killAll(); process.exit(1); });
setTimeout(() => { console.log('TIMEOUT toàn bộ (240s)'); killAll(); process.exit(2); }, 240000).unref();

const timeout = (p, ms, label) => Promise.race([p, sleep(ms).then(() => { throw new Error(`TIMEOUT ${label} (${ms}ms)`); })]);

function check(name, ok, detail) {
  results.push({ name, ok: !!ok, detail });
  console.log(`${ok ? 'PASS' : 'FAIL'}  ${name}${detail !== undefined ? '  ' + JSON.stringify(detail) : ''}`);
}

async function cdp(url) {
  const ws = new WebSocket(url);
  await timeout(new Promise((res, rej) => { ws.onopen = res; ws.onerror = rej; }), 15000, 'cdp connect');
  let n = 0;
  const pending = new Map();
  const handlers = [];
  ws.onmessage = (e) => {
    const m = JSON.parse(e.data);
    if (m.id && pending.has(m.id)) {
      const { res, rej } = pending.get(m.id);
      pending.delete(m.id);
      m.error ? rej(new Error(m.error.message)) : res(m.result);
    } else if (m.method) handlers.forEach((h) => h(m));
  };
  const send = (method, params = {}) => new Promise((res, rej) => {
    const id = ++n;
    pending.set(id, { res, rej });
    ws.send(JSON.stringify({ id, method, params }));
  });
  return { send, on: (h) => handlers.push(h), close: () => ws.close() };
}

async function openBrowser(name, port) {
  const dir = path.join(os.tmpdir(), `citadels-voice-${name}`); // hồ sơ Edge tạm — để ngoài repo (trước đây nằm cạnh script, bị commit nhầm)
  fs.rmSync(dir, { recursive: true, force: true });
  const p = spawn(EDGE, ['--headless=new', `--remote-debugging-port=${port}`, `--user-data-dir=${dir}`, '--no-first-run',
    '--no-default-browser-check', '--disable-extensions', '--use-fake-device-for-media-stream', '--use-fake-ui-for-media-stream',
    '--autoplay-policy=no-user-gesture-required',
    // trang do CDP Fetch trả về bị coi là mạng công khai → Edge chặn ws://localhost (Local Network Access)
    '--disable-features=LocalNetworkAccessChecks', 'about:blank'], { stdio: 'ignore' });
  procs.push(p);
  let target = null;
  const until = Date.now() + 15000;
  while (!target && Date.now() < until) {
    try { target = (await (await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find((t) => t.type === 'page'); } catch { /* chưa lên */ }
    if (!target) await sleep(300);
  }
  if (!target) throw new Error(`TIMEOUT mở Edge ${name}`);
  const c = await cdp(target.webSocketDebuggerUrl);
  c.logs = [];
  c.on((m) => {
    if (m.method === 'Fetch.requestPaused') {
      const js = m.params.request.url.endsWith('.jslib');
      c.send('Fetch.fulfillRequest', { requestId: m.params.requestId, responseCode: 200,
        responseHeaders: [{ name: 'Content-Type', value: js ? 'text/javascript' : 'text/html; charset=utf-8' }],
        body: fs.readFileSync(js ? JSLIB : HARNESS).toString('base64') });
    }
    if (m.method === 'Runtime.consoleAPICalled' && /warn|error/.test(m.params.type)) c.logs.push(`${name} console.${m.params.type}: ${m.params.args.map((a) => a.value ?? a.description).join(' ')}`);
    if (m.method === 'Runtime.exceptionThrown') c.logs.push(`${name} exception: ${m.params.exceptionDetails.exception?.description || m.params.exceptionDetails.text}`);
  });
  await c.send('Runtime.enable');
  await c.send('Fetch.enable', { patterns: [{ urlPattern: '*/__voicetest/*', requestStage: 'Request' }] });
  await c.send('Page.navigate', { url: `${SERVER}/__voicetest/harness.html` });
  c.ev = async (expr, ms = 20000) => {
    const r = await timeout(c.send('Runtime.evaluate', { expression: expr, awaitPromise: true, returnByValue: true }), ms, expr.slice(0, 60));
    if (r.exceptionDetails) throw new Error(`${name}: ${r.exceptionDetails.exception?.description || r.exceptionDetails.text}`);
    return r.result.value;
  };
  // Chờ biểu thức đúng; hết giờ → null (ghi TIMEOUT), không ném
  c.wait = async (expr, ms = 20000) => {
    const t0 = Date.now();
    while (Date.now() - t0 < ms) {
      try { const v = await c.ev(expr, 5000); if (v) return { v, ms: Date.now() - t0 }; } catch { /* trang chưa sẵn */ }
      await sleep(200);
    }
    console.log(`TIMEOUT ${name}: ${expr} (${ms}ms)`);
    return null;
  };
  if (!(await c.wait('typeof T === "object" && typeof CV === "object"', 15000))) throw new Error(`TIMEOUT tải harness ${name}`);
  return c;
}

const rid = () => Math.random().toString(16).slice(2, 12);
const ROOM = Array.from({ length: 4 }, () => 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789'[Math.floor(Math.random() * 32)]).join('');
const idA = 'tA' + rid(), idB = 'tB' + rid();
const step = async (label, fn) => { try { await fn(); } catch (e) { check(label, false, String(e.message || e)); } };

let A, B;
try {
  [A, B] = await Promise.all([openBrowser('A', 9341), openBrowser('B', 9342)]);
  console.log(`room ${ROOM}  A=${idA}  B=${idB}`);

  await step('vào phòng', async () => {
    await A.ev(`T.connect('${ROOM}', '${idA}', 'create', 'Alice')`, 15000);
    const n = await B.ev(`T.connect('${ROOM}', '${idB}', 'join', 'Bob')`, 15000);
    check('vào phòng (2 người)', n === 2, { members: n, supported: await A.ev('L.CitadelsVoiceSupported()') });
  });

  await step('vào thoại', async () => {
    await A.ev('L.CitadelsVoiceJoin()');
    const a = await A.wait('T.voice && T.voice.on', 15000);
    await B.ev('L.CitadelsVoiceJoin()');
    const b = await B.wait('T.voice && T.voice.on', 15000);
    check('vào thoại cả 2 (getUserMedia + /ice.json)', a && b, { aMs: a?.ms, bMs: b?.ms });
  });

  await step('kết nối', async () => {
    const [a, b] = await Promise.all([
      A.wait(`T.info().peers.some(p => p.id === '${idB}' && p.conn === 'connected')`, 20000),
      B.wait(`T.info().peers.some(p => p.id === '${idA}' && p.conn === 'connected')`, 20000)]);
    check('RTCPeerConnection connected 2 phía', a && b, { aMs: a?.ms, bMs: b?.ms });
  });

  await step('nhận track', async () => {
    const [a, b] = await Promise.all([
      A.wait(`T.info().peers.some(p => p.id === '${idB}' && p.track && p.playing)`, 15000),
      B.wait(`T.info().peers.some(p => p.id === '${idA}' && p.track && p.playing)`, 15000)]);
    check('mỗi bên nhận audio track từ xa (live, đang phát)', a && b, { A: await A.ev('T.info().peers'), B: await B.ev('T.info().peers') });
  });

  await step('đang nói', async () => {
    const [a, b, self] = await Promise.all([A.ev(`T.sample('${idB}', 8000)`, 15000), B.ev(`T.sample('${idA}', 8000)`, 15000), A.ev(`T.sample('${idA}', 8000)`, 15000)]);
    check('A thấy B đang nói', a.hits > 0, a);
    check('B thấy A đang nói', b.hits > 0, b);
    check('A thấy chính mình đang nói', self.hits > 0, self);
  });

  await step('tắt mic', async () => {
    await B.ev('L.CitadelsVoiceMute(1)');
    const m = await A.wait(`(T.info().members.find(m => m.id === '${idB}') || {}).voice === 'muted'`, 10000);
    await sleep(800);
    const [a, self] = await Promise.all([A.ev(`T.sample('${idB}', 4000)`, 10000), B.ev(`T.sample('${idB}', 4000)`, 10000)]);
    check('tắt mic B: server báo muted', !!m);
    check('tắt mic B: A không còn thấy B nói', a.hits === 0, a);
    check('tắt mic B: B không thấy mình nói', self.hits === 0, self);
    await B.ev('L.CitadelsVoiceMute(0)');
    const back = await A.ev(`T.sample('${idB}', 8000)`, 15000);
    check('bật lại mic B: A lại thấy B nói', back.hits > 0, back);
  });

  await step('nối lại', async () => {
    await A.ev(`window.oldPc = CV.peers.get('${idB}').pc`);
    await A.ev(`T.reconnect('${ROOM}', '${idA}')`, 15000);
    const a = await A.wait(`CV.peers.get('${idB}') && CV.peers.get('${idB}').pc !== oldPc && CV.peers.get('${idB}').pc.connectionState === 'connected'`, 20000);
    const srv = await B.wait(`(T.info().members.find(m => m.id === '${idA}') || {}).voice === 'on'`, 10000);
    const b = await B.wait(`T.info().peers.some(p => p.id === '${idA}' && p.conn === 'connected' && p.track)`, 15000);
    check('A mất kết nối game rồi nối lại: tự vào lại thoại, kết nối mới', a && srv && b, { aMs: a?.ms, B: await B.ev('T.info().peers') });
  });

  await step('rời thoại', async () => {
    await B.ev('L.CitadelsVoiceLeave()');
    const b = await B.wait('(() => { const i = T.info(); return !i.voice.on && !i.peers.length && !i.audios && i.mic === "ended" && i.ctx === null; })()', 10000);
    check('B rời thoại: tắt mic, đóng kết nối, xoá thẻ audio', b, await B.ev('T.info()'));
    const a = await A.wait(`(() => { const i = T.info(); return !i.peers.length && !i.audios && (i.members.find(m => m.id === '${idB}') || {}).voice === null; })()`, 10000);
    check('A dọn kết nối tới B sau khi B rời', a, await A.ev('T.info()'));
  });

  await step('đóng socket', async () => {
    await A.ev('Module.citadelsWs.onclose = null; Module.citadelsWs.close(); Module.citadelsWs = null; true');
    const a = await A.wait('(() => { const i = T.info(); return !i.voice.on && i.mic === "ended" && !i.audios; })()', 10000);
    check('A đóng kết nối game (rời phòng): thoại tự tắt', a, await A.ev('T.info()'));
  });

  // Dọn phòng trên server
  await B.ev('T.bye(); true').catch(() => {});
  await A.ev(`T.connect('${ROOM}', '${idA}', 'hello').then(() => T.bye())`, 10000).catch(() => {});
  await sleep(300);
} catch (e) {
  check('chạy kiểm thử', false, String(e.message || e));
} finally {
  for (const c of [A, B]) if (c) { c.logs.forEach((l) => console.log('  ' + l)); c.close(); }
  killAll();
  const fail = results.filter((r) => !r.ok).length;
  console.log(`\n${results.length - fail}/${results.length} PASS`);
  process.exitCode = fail ? 1 : 0;
}
