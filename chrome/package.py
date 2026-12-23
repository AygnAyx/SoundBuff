"""Build the public, unpacked Chrome extension archive from the in-tree source."""
from pathlib import Path
import hashlib, json, zipfile
root = Path(__file__).resolve().parent
ext = root / 'extension'
version = json.loads((ext/'manifest.json').read_text('utf-8'))['version']
assert version == json.loads((root/'package.json').read_text('utf-8'))['version']
out = root/'artifacts'
out.mkdir(exist_ok=True)
target = out / f'SoundBuff-Chrome-{version}.zip'
with zipfile.ZipFile(target, 'w') as archive:
    for path in sorted(ext.iterdir()):
        if not path.is_file() or path.suffix not in ('.js','.html','.css','.png','.json'):
            raise ValueError(path.name)
        raw = path.read_bytes()
        if path.suffix != '.png':
            raw = raw.replace(b'\r\n', b'\n')
        entry = zipfile.ZipInfo(path.name)
        entry.create_system = 0
        archive.writestr(entry, raw)
with zipfile.ZipFile(target) as archive:
    assert archive.testzip() is None and 'manifest.json' in archive.namelist()
print(target.name, hashlib.sha256(target.read_bytes()).hexdigest().upper())
