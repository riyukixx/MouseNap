// usage: node unasar.js <app.asar> <empty out dir>   (skips node_modules; never executes content)
const fs = require('fs'), path = require('path');
const [, , src, out] = process.argv;
const root = path.resolve(out);
const fd = fs.openSync(src, 'r');
const h = Buffer.alloc(16);
fs.readSync(fd, h, 0, 16, 0);
const headerSize = h.readUInt32LE(4), jsonLen = h.readUInt32LE(12);
const j = Buffer.alloc(jsonLen);
fs.readSync(fd, j, 0, jsonLen, 16);
const base = 8 + headerSize;
const list = [];
(function walk(node, rel) {
  for (const [name, e] of Object.entries(node.files || {})) {
    const r = path.join(rel, name);
    if (e.files) { if (name !== 'node_modules') walk(e, r); continue; }
    if (e.unpacked || e.link) continue;
    const dest = path.resolve(root, r);
    if (!dest.startsWith(root + path.sep)) throw new Error('unsafe path ' + r);
    list.push([e.size, r]);
    if (!/\.(js|json|html|css|ts|mjs|cjs)$/i.test(name)) continue;
    const b = Buffer.alloc(e.size);
    fs.readSync(fd, b, 0, e.size, base + Number(e.offset));
    fs.mkdirSync(path.dirname(dest), { recursive: true });
    fs.writeFileSync(dest, b);
  }
})(JSON.parse(j.toString('utf8')), '');
list.sort((a, b) => b[0] - a[0]);
for (const [s, r] of list.slice(0, 60)) console.log(s, r);
