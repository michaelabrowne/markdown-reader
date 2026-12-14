# Writes the page and everything it needs into one folder, for the Mac and Windows apps.
# Usage: python3 tools/bundle-web.py <project folder> <output folder>
# The CDN libraries and Google Fonts become the copies in node_modules, so the apps work offline.
import pathlib, re, shutil, subprocess, sys

root, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
nm = root / 'node_modules'
subprocess.run([sys.executable, '-I', str(root / 'tools/embed-guide.py'), str(root)], check=True)

(out / 'lib').mkdir(parents=True, exist_ok=True)
(out / 'fonts').mkdir(exist_ok=True)
for f in ['marked/marked.min.js', 'dompurify/dist/purify.min.js',
          '@highlightjs/cdn-assets/highlight.min.js', 'mermaid/dist/mermaid.min.js']:
    shutil.copy(nm / f, out / 'lib')
for f in ['spectral/files/spectral-latin-' + w for w in ['400-normal', '400-italic', '500-normal', '700-normal']] + \
         ['inter/files/inter-latin-' + w for w in ['400-normal', '500-normal', '600-normal']]:
    shutil.copy(nm / '@fontsource' / (f + '.woff2'), out / 'fonts')
shutil.copy(root / 'web/fonts.css', out / 'fonts.css')
# KaTeX (maths): its stylesheet looks for its fonts in fonts/ beside it
for f in ['katex.min.js', 'katex.min.css']:
    shutil.copy(nm / 'katex/dist' / f, out / 'lib')
(out / 'lib/fonts').mkdir(exist_ok=True)
for f in (nm / 'katex/dist/fonts').glob('*.woff2'):
    shutil.copy(f, out / 'lib/fonts')

s = (root / 'web/index.html').read_text(encoding='utf-8')
s = re.sub(r'<link rel="preconnect"[^>]*>\n?', '', s)
s = re.sub(r'<link href="https://fonts\.googleapis\.com[^>]*>', '<link rel="stylesheet" href="fonts.css">', s)
s = re.sub(r'https://cdnjs\.cloudflare\.com/ajax/libs/[^/]+/[^/]+/([\w.-]+\.(?:js|css))', r'lib/\1', s)
assert 'cdnjs' not in s and 'googleapis' not in s, 'a remote URL is left in the page'
(out / 'index.html').write_text(s, encoding='utf-8')
print('Bundled the page into', out)
