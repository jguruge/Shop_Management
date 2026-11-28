"""Parse the Sakura (Serendib International) filter price list text into JSON."""
import json, re, sys

src, out = sys.argv[1], sys.argv[2]
lines = open(src, encoding='utf-8').read().split('\n')

TYPES = [
    ('POWER STEERING', 'Other'), ('AIRCON FILTERS', 'Cabin'), ('FUEL WATER SEPARATOR', 'FuelWater'),
    ('HYDRAULIC FILTERS', 'Hydraulic'), ('OIL FILTERS', 'Oil'), ('FUEL FILTERS', 'Fuel'), ('AIR FILTERS', 'Air'),
    ('SAKURA RADIATOR COOLANT', None),
]
CODE = r'[A-Z]{1,5}-[0-9][0-9A-Z]*(?:[-/][0-9A-Z]+)*(?: [GR])?'
ROW = re.compile(rf'^\s*(?P<part>{CODE})\s+(?:(?P<sakura>{CODE}|SFA-\d+SET|SFR-\d+[A-Z]+|SFO-\d+PS)\s+)?(?P<rest>.*)$')
PRICE = re.compile(r'^(\d{1,3}(?:,\d{3})*|-)$')
XREF = re.compile(r'^\(?[A-Z]{1,3}-?[0-9][0-9A-Z-]*\)?$|^\([A-Z]\)$')
skip = re.compile(r'SERENDIB|KOLONNAWA|Part No|SAKURA\s+SURE NO|Tel: 011|^\s*\d+ / 18\s*$')

items, ftype, make, machinery = [], None, None, False
for raw in lines:
    if not raw.strip() or skip.search(raw):
        if 'SURE NO' in raw: machinery = True
        continue
    s = raw.strip()
    # Filter type headings (may share a line with the make, e.g. "FUEL FILTERS   TOYOTA")
    hit = next(((k, t) for k, t in TYPES if s.startswith(k) or (s == k)), None)
    if hit and not ROW.match(raw):
        ftype = hit[1]
        rest = '' if ftype == 'Other' else s[len(hit[0]):].strip()
        make = rest if rest else ('MACHINERY / INDUSTRIAL' if machinery else 'VARIOUS MAKES' if ftype == 'Cabin' else make)
        continue
    m = ROW.match(raw)
    if m and ftype is not None:
        parts = [p for p in re.split(r'\s{2,}', m.group('rest').strip()) if p]
        price = None
        if parts and PRICE.match(parts[-1]): price = parts.pop()
        elif parts and (g := re.search(r'\s(\d{1,3},\d{3})$', parts[-1])):  # price glued on with one space
            price = g.group(1); parts[-1] = parts[-1][:g.start()].strip()
        xref = None
        if len(parts) > 1 and XREF.match(parts[-1]): xref = parts.pop().strip('()')
        items.append({'type': ftype, 'make': make, 'partNo': m.group('part').strip(), 'sakuraNo': m.group('sakura'),
                      'applications': ' '.join(parts).strip(), 'crossRef': xref, 'price': price, 'line': s})
        continue
    if m and ftype is None:
        continue  # coolant rows
    # Make headings: indented, no digits, upper case or "A / B" lists
    if not re.search(r'\d', s) and (s.isupper() or ' / ' in s) and len(s) < 90:
        make = s
        continue
    if items and ftype is not None:
        last = items[-1]
        bits = [p for p in re.split(r'\s{2,}', s) if p]
        if len(bits) == 1 and PRICE.match(bits[0]) and last['price'] is None:
            last['price'] = bits[0]
        else:
            last['applications'] = (last['applications'] + ' ' + s).strip()
        last['line'] += ' | ' + s

# Hand fixes where the PDF text layer interleaves two lines
for it in items:
    if it['partNo'] == 'SC-809':
        it['applications'] = 'Civic EK3, EV1, 2 FDI, Stream, Fit, Jazz 1.5, Fit Aria, CRV, CRX, HRV, Insight, ZE2, Civic FD3'
        it['price'] = '1,240'
    if it['partNo'] == 'SA-898V':
        it['applications'] = 'FIT GK3, 4, 1500 GK 5, 6, GP-5, 1500cc, Vezel RU 1, 2, Vezel Hybrid RU 3, 4'

for it in items:
    p = it['price']
    it['price'] = None if p in (None, '-') else int(p.replace(',', ''))
    it['applications'] = re.sub(r'\s+', ' ', it['applications']).strip(' ,')
    make = re.sub(r'\s+', ' ', (it['make'] or 'OTHER').title())
    for a, b in [('Qq', 'QQ'), ('Mg', 'MG'), ('Ssangyong', 'SsangYong'), ('Massyfurgusion', 'Massey Ferguson'), ('Dong Feng', 'Dongfeng')]:
        make = make.replace(a, b)
    it['make'] = make

json.dump([{k: v for k, v in it.items() if k != 'line'} for it in items], open(out, 'w'), indent=1, ensure_ascii=False)
json.dump(items, open(out + '.debug.json', 'w'), indent=1, ensure_ascii=False)
from collections import Counter
print('rows', len(items), Counter(i['type'] for i in items))
print('no price', [i['partNo'] for i in items if i['price'] is None])
print('no apps', [i['partNo'] for i in items if not i['applications']])
print('dupe partNo', [k for k, v in Counter((i['type'], i['partNo']) for i in items).items() if v > 1])
print('makes', sorted(Counter(i['make'] for i in items).items()))
