"""Découpe une version du jeu pour GitHub. python preparer.py <dossier du jeu> <version> <sortie> [ancien kokonoe.json] [notes.txt]
Ne publie rien. Un morceau déjà publié dans une version d'avant n'est pas refait : il garde son étiquette."""
import os, sys, json, zlib, hashlib, datetime
from concurrent.futures import ThreadPoolExecutor
src, ver, out = sys.argv[1:4]; anc = json.load(open(sys.argv[4], encoding='utf8')) if len(sys.argv) > 4 and sys.argv[4] != '-' else None; notes = [l.strip() for l in open(sys.argv[5], encoding='utf8') if l.strip()] if len(sys.argv) > 5 else []
T = 48 * 1024 * 1024; TAG = 'v' + ver; os.makedirs(out, exist_ok=True); vieux = {m['h']: m for f in (anc or {'fichiers': []})['fichiers'] for m in f['m']}
def garder(p):
    b = p.lower(); return not (b.endswith('.pdb') or b.startswith('manifest_') or '/saved/' in b or 'gpudumpviewer' in b or 'vc_redist.arm64' in b or '/vulkan/' in b or b in ('kokonoe.exe', 'neufenceintes.exe') or b.startswith('unreal_depart/') or b.endswith(('.log', '.sav')))
def gz(b): c = zlib.compressobj(6, zlib.DEFLATED, -15); return c.compress(b) + c.flush()
L = []
for r, _, fs in os.walk(src):
    for f in fs:
        p = os.path.relpath(os.path.join(r, f), src).replace('\\', '/')
        if garder(p): L.append(p)
faits = {}; F = []; neuf = 0
def bout(b):
    h = hashlib.sha256(b).hexdigest()
    if h in vieux: return dict(vieux[h])
    n = h[:40] + '.bin'; c = os.path.join(out, n)
    if h in faits: return dict(faits[h])
    z = gz(b); open(c, 'wb').write(z); m = dict(n=n, t=TAG, s=len(b), z=len(z), h=h); faits[h] = m; return dict(m)
with ThreadPoolExecutor(6) as X:
    for p in sorted(L):
        H = hashlib.sha256(); s = 0; at = []
        with open(os.path.join(src, p), 'rb') as f:
            while True:
                lot = [b for b in (f.read(T) for _ in range(6)) if b]
                if not lot: break
                for b in lot: H.update(b); s += len(b)
                at += list(X.map(bout, lot))
        F.append(dict(p=p, s=s, h=H.hexdigest(), m=at))
V = dict(version=ver, date=datetime.date.today().isoformat(), lanceur='1.0.2', programme='NeufEnceintes/Binaries/Win64/NeufEnceintes.exe', notes=notes, fichiers=F)
json.dump(V, open(os.path.join(out, 'kokonoe.json'), 'w', encoding='utf8'), ensure_ascii=False, separators=(',', ':'))
print(len(F), 'fichiers', round(sum(f['s'] for f in F) / 1e9, 2), 'Go ; à envoyer :', len(faits), 'morceaux', round(sum(m['z'] for m in faits.values()) / 1e9, 2), 'Go')
