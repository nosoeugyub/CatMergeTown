# 번역표 양식 만들기: 코드·데이터 표의 화면용 한국어를 모아 ko,en,source CSV 로 적는다. 이미 있는 en 은 지키고 새 원문만 더한다.
# 실행: python Tools/Localization/extract_strings.py [출력 csv]
import csv, glob, os, re, sys
ROOT = os.path.abspath(sys.argv[2]) if len(sys.argv) > 2 else os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
A = ROOT.replace('\\', '/') + '/Assets/CatMergeTown/'
OUT = sys.argv[1] if len(sys.argv) > 1 else A + 'Resources/CatMergeTown/Localization/en.csv'
HAN = re.compile('[가-힣]')
SKIP = re.compile(r'/(Playtest|Debugging|Telemetry)/|GameDatabase\.cs|BoardSetup\.cs|DialogueDatabase\.cs|FeatureTable\.cs|HomeTable\.cs|QaPlaythrough')
SKIPLINE = re.compile(r'\[(Tooltip|Header|MenuItem|ContextMenu|CreateAssetMenu)|Debug\.|Err\(|Exception\(|Issues\.Add|Assert')
COLS = {'features.csv': ['name', 'notice'], 'generators.csv': ['name'], 'homes.csv': ['name'], 'items.csv': ['name'], 'missions.csv': ['name'],
        'npcs.csv': ['name'], 'npc_lines.csv': ['request', 'thanks'], 'order_dialogues.csv': ['request', 'thanks'], 'recipes.csv': ['name'],
        'temp_generators.csv': ['name'], 'villages.csv': ['name']}
def template(s):
    out, i, n = '', 0, 0
    while i < len(s):
        if s[i:i+2] in ('{{', '}}'): out += s[i]; i += 2; continue
        if s[i] == '{':
            d, k = 1, i + 1
            while k < len(s) and d: d += (s[k] == '{') - (s[k] == '}'); k += 1
            if 'KoreanJosa' in s[i:k]: out += '{j}'
            else: out += '{%d}' % n; n += 1
            i = k; continue
        out += s[i]; i += 1
    return out
found = {}
def add(ko, src):
    ko = ko.replace('\r', '').replace('\n', '\\n').strip()
    if HAN.search(ko): found.setdefault(ko, src)
for f in sorted(glob.glob(A + 'Data/Tables/*.csv')):
    b = os.path.basename(f)
    for r in csv.DictReader(open(f, encoding='utf-8-sig')):
        for c in COLS.get(b, []): add(r.get(c) or '', b + ':' + c)
for f in sorted(glob.glob(A + 'Scripts/Runtime/**/*.cs', recursive=True) + glob.glob(A + 'Scripts/Services/**/*.cs', recursive=True)):
    f = f.replace('\\', '/')
    if SKIP.search(f): continue
    for l in open(f, encoding='utf-8-sig'):
        if l.lstrip().startswith(('//', '*')) or SKIPLINE.search(l): continue
        for m in re.finditer(r'//.*$|(\$?)"((?:[^"\\]|\\.)*)"', l):
            if m.group(2) is None: break
            s = m.group(2).replace('\\"', '"')
            add(template(s) if m.group(1) else s, os.path.basename(f))
for f in sorted(glob.glob(A + 'Data/*.asset') + glob.glob(A + 'Scenes/*.unity')):
    for m in re.finditer(r'^\s*-?\s*(?:m_text|text|line|title|name|speaker|guideName|request|thanks|desc|description|story|body|label|message)\s*:\s*"((?:[^"\\]|\\.|\n)*)"', open(f, encoding='utf-8', errors='ignore').read(), re.M):
        s = re.sub(r'\\?\n\s*', ' ', m.group(1)); s = re.sub(r'\\u([0-9A-Fa-f]{4})', lambda x: chr(int(x.group(1), 16)), s).replace('\\"', '"')
        add(s, os.path.basename(f))
old, src = {}, {}
if os.path.exists(OUT):
    for r in csv.DictReader(open(OUT, encoding='utf-8-sig')): old[r['ko']] = r['en']; src[r['ko']] = r['source']
os.makedirs(os.path.dirname(OUT) or '.', exist_ok=True)
with open(OUT, 'w', encoding='utf-8', newline='') as o:
    w = csv.writer(o, lineterminator='\n'); w.writerow(['ko', 'en', 'source'])
    for k, s in found.items(): w.writerow([k, old.get(k, ''), s])
    for k, e in old.items():
        if e and k not in found: w.writerow([k, e, 'manual' if src[k] == 'manual' else 'not-in-source'])
done = sum(1 for k in found if old.get(k))
print(f'원문 {len(found)}개, 번역됨 {done}개, 남음 {len(found)-done}개 -> {OUT}')
