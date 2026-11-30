# uispec_renumber.py [--write]: brings the line numbers in docs/ui-languagespec.md up to date. A row whose kinds and
# counts match uispec_scan.py's is shifted to the scan's first line (its own wording and notes are kept). Rows that
# differ are left as they are and listed, for a look by hand. Without --write it only lists what it would change.
import os, re, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
ROOTS = [('com.riry.rirytools/Editor', ''), ('com.riry.ftemulator/Editor', 'com.riry.ftemulator/Editor/')]


def scan():
    found = {}
    for root, prefix in ROOTS:
        out = subprocess.run([sys.executable, os.path.join(HERE, 'uispec_scan.py'), os.path.join(REPO, root)],
                             capture_output=True, text=True).stdout
        current = None
        for line in out.split('\n'):
            if line.startswith('FILE '):
                current = prefix + line[5:].strip()
                found[current] = {}
            elif current and ' | ' in line:
                method, text = line.strip().split(' | ', 1)
                found[current][method] = text
    return found


def norm(text):
    text = re.sub(r':[^)]*\)', ')', text)
    return re.sub(r', (lines?) [\d-]+', '', text).strip()


def first(text):
    m = re.search(r'lines? (\d+)', text)
    return int(m.group(1)) if m else None


def shift(text, d):
    return re.sub(r'(lines? )(\d+)(-(\d+))?',
                  lambda m: m.group(1) + str(int(m.group(2)) + d) + ('-' + str(int(m.group(4)) + d) if m.group(4) else ''), text)


found = scan()
path = os.path.join(REPO, 'docs', 'ui-languagespec.md')
lines = open(path, encoding='utf-8').read().split('\n')
current = None
for i, line in enumerate(lines):
    h = re.match(r'^### `([^`]+)`', line)
    if h:
        current = h.group(1)
        if current not in found:
            print('no UI text found now:', current)
        continue
    if line.startswith('## '):
        current = None
    m = re.match(r'\| `([^`]+)` \| (.*) \|$', line)
    if not m or current not in found or m.group(1) not in found[current]:
        continue
    method, text = m.group(1), m.group(2)
    now = found[current][method]
    if norm(text) != norm(now):
        print('check by hand:', current, method, '|', text, '| scan:', now)
        continue
    if first(text) is not None and first(now) is not None and first(text) != first(now):
        lines[i] = '| `%s` | %s |' % (method, shift(text, first(now) - first(text)))
        print('shifted:', current, method, first(now) - first(text))
if '--write' in sys.argv:
    open(path, 'w', encoding='utf-8').write('\n'.join(lines))
