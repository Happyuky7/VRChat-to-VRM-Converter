const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const root = path.resolve(__dirname, '..');
const assets = path.join(root, 'Assets');
const output = path.join(root, 'dist', 'Happyuky7-VRChat-to-VRM-Converter-1.0.0.unitypackage');

function files(dir) {
  return fs.readdirSync(dir, { withFileTypes: true }).flatMap(entry => {
    const full = path.join(dir, entry.name);
    return entry.isDirectory() ? files(full) : [full];
  });
}

function tarEntry(name, bytes) {
  if (Buffer.byteLength(name) > 100) throw new Error(`Tar path too long: ${name}`);
  const header = Buffer.alloc(512);
  header.write(name, 0, 'utf8');
  const octal = (value, offset, width) => header.write(value.toString(8).padStart(width - 1, '0') + '\0', offset, 'ascii');
  octal(0o644, 100, 8);
  octal(0, 108, 8);
  octal(0, 116, 8);
  octal(bytes.length, 124, 12);
  octal(0, 136, 12);
  header.fill(0x20, 148, 156);
  header.write('0', 156, 'ascii');
  header.write('ustar\0', 257, 'ascii');
  header.write('00', 263, 'ascii');
  octal(header.reduce((sum, byte) => sum + byte, 0), 148, 8);
  return Buffer.concat([header, bytes, Buffer.alloc((512 - bytes.length % 512) % 512)]);
}

const source = files(assets).filter(file => !file.endsWith('.meta'));
const folders = files(assets).filter(file => file.endsWith('.meta') &&
  fs.existsSync(file.slice(0, -5)) && fs.statSync(file.slice(0, -5)).isDirectory());
const chunks = [];
const guids = new Set();
for (const file of [...folders.map(meta => meta.slice(0, -5)), ...source]) {
  const meta = file + '.meta';
  if (!fs.existsSync(meta)) throw new Error(`Missing Unity meta: ${meta}`);
  const match = fs.readFileSync(meta, 'utf8').match(/^guid:\s*([0-9a-f]{32})/m);
  if (!match) throw new Error(`Missing GUID: ${meta}`);
  const guid = match[1];
  if (guids.has(guid)) throw new Error(`Duplicate GUID: ${guid}`);
  guids.add(guid);
  const pathname = path.relative(root, file).replaceAll('\\', '/');
  chunks.push(tarEntry(`${guid}/pathname`, Buffer.from(pathname)));
  chunks.push(tarEntry(`${guid}/asset`, fs.statSync(file).isDirectory() ? Buffer.alloc(0) : fs.readFileSync(file)));
  chunks.push(tarEntry(`${guid}/asset.meta`, fs.readFileSync(meta)));
}
fs.mkdirSync(path.dirname(output), { recursive: true });
fs.writeFileSync(output, zlib.gzipSync(Buffer.concat([...chunks, Buffer.alloc(1024)]), { level: 9 }));
console.log(JSON.stringify({ output, assets: source.length, folders: folders.length, bytes: fs.statSync(output).size }));
