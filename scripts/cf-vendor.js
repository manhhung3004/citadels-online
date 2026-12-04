// Bản Cloudflare chỉ phục vụ file trong public/ → chép 3 file three.js mà city3d.js dùng vào public/vendor/three (không commit)
const fs = require('fs');
const path = require('path');

const root = path.join(__dirname, '..');
for (const f of ['build/three.module.js', 'examples/jsm/controls/OrbitControls.js', 'examples/jsm/renderers/CSS2DRenderer.js']) {
  const dst = path.join(root, 'public', 'vendor', 'three', f);
  fs.mkdirSync(path.dirname(dst), { recursive: true });
  fs.copyFileSync(path.join(root, 'node_modules', 'three', f), dst);
}
