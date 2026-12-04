# Copies web/guide.md into web/index.html as the SAMPLE text the page shows as its guide.
import json, re, sys, pathlib
root = pathlib.Path(sys.argv[1])
guide = (root / 'web/guide.md').read_text(encoding='utf-8')
page_path = root / 'web/index.html'
page = page_path.read_text(encoding='utf-8')
lit = json.dumps(guide, ensure_ascii=False).replace('</', '<\\/')
new, n = re.subn(r'const SAMPLE = [\s\S]*?;\n\nconst NATIVE', lambda m: 'const SAMPLE = ' + lit + ';\n\nconst NATIVE', page, count=1)
assert n == 1, 'SAMPLE not found in index.html'
page_path.write_text(new, encoding='utf-8')
