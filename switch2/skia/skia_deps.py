# Fetches only the Skia third-party sources a Switch libSkiaSharp needs, at the revisions DEPS pins.
#   python3 skia_deps.py /deps/skia
import os, re, subprocess, sys

skia = sys.argv[1]
wanted = ['freetype', 'libpng', 'zlib', 'expat', 'wuffs', 'libwebp', 'brotli', 'libjpeg-turbo']
deps = open(os.path.join(skia, 'DEPS')).read()
for name in wanted:
    m = re.search(r'^\s*"third_party/externals/%s"\s*:\s*"([^@"]+)@([0-9a-f]+)"' % re.escape(name), deps, re.M)
    assert m, name
    url, rev = m.group(1), m.group(2)
    dest = os.path.join(skia, 'third_party', 'externals', name)
    if not os.path.isdir(os.path.join(dest, '.git')):
        subprocess.run(['git', 'init', '-q', dest], check=True)
        subprocess.run(['git', '-C', dest, 'remote', 'add', 'origin', url], check=True)
    subprocess.run(['git', '-C', dest, 'fetch', '-q', '--depth', '1', 'origin', rev], check=True)
    subprocess.run(['git', '-C', dest, 'checkout', '-q', 'FETCH_HEAD'], check=True)
    # Our patches on a source (zlib's, switch2/skia/patches/zlib-*) live on its local branch ounce, on top of the pin.
    patched = subprocess.run(['git', '-C', dest, 'rev-parse', '-q', '--verify', 'ounce'], capture_output=True).returncode == 0
    if patched:
        subprocess.run(['git', '-C', dest, 'checkout', '-q', '-f', 'ounce'], check=True)
    base = subprocess.run(['git', '-C', dest, 'rev-parse', 'HEAD~1' if patched else 'HEAD'], capture_output=True, text=True).stdout.strip()
    print('%-8s %s %s' % (name, base[:12], ('ok' if base == rev else 'MISMATCH (pinned %s)' % rev[:12]) + (', on ounce' if patched else '')))
