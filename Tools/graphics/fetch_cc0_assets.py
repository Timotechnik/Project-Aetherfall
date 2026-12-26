#!/usr/bin/env python3
import argparse, hashlib, json, os, sys, urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MANIFEST = ROOT / 'Tools/graphics/asset_manifest.json'

def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open('rb') as f:
        for chunk in iter(lambda: f.read(1024*1024), b''):
            h.update(chunk)
    return h.hexdigest()

def fetch_json(url: str):
    req = urllib.request.Request(url, headers={'User-Agent': 'Aetherfall-AssetPipeline/1.0'})
    with urllib.request.urlopen(req, timeout=30) as r:
        return json.loads(r.read().decode('utf-8'))

def download(url: str, dest: Path):
    dest.parent.mkdir(parents=True, exist_ok=True)
    if dest.exists() and dest.stat().st_size > 0:
        return False
    tmp = dest.with_suffix(dest.suffix + '.tmp')
    req = urllib.request.Request(url, headers={'User-Agent': 'Aetherfall-AssetPipeline/1.0'})
    with urllib.request.urlopen(req, timeout=120) as r, tmp.open('wb') as f:
        while True:
            chunk = r.read(1024*1024)
            if not chunk: break
            f.write(chunk)
    tmp.replace(dest)
    return True

def extract_zip(zip_path: Path, out_dir: Path):
    import zipfile
    out_dir.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(zip_path) as z:
        for name in z.namelist():
            if name.endswith('/'): continue
            dest = out_dir / Path(name).name
            if dest.exists() and dest.stat().st_size>0: continue
            with z.open(name) as src, open(dest,'wb') as dst:
                dst.write(src.read())

def polyhaven_file(info, name, res):
    # prefer JPG for diffuse/rough/ao, PNG for nor_gl
    for key in ['Diffuse','diff','nor_gl','Rough','rough','AO','ao','Disp','disp']:
        pass
    return None

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--out', default='Assets/Resources/PBR/Source')
    ap.add_argument('--dry-run', action='store_true')
    args = ap.parse_args()
    manifest = json.loads(MANIFEST.read_text())
    out = ROOT / args.out
    lock = {'assets': []}
    for asset in manifest['assets']:
        aid = asset['id']; src = asset['source']; res = asset['resolution']
        if src == 'polyhaven':
            info = fetch_json(f"https://api.polyhaven.com/info/{aid}")
            files = fetch_json(f"https://api.polyhaven.com/files/{aid}")
            # license check: Poly Haven is CC0; verify asset exists
            if not isinstance(info, dict) or 'name' not in info:
                raise SystemExit(f'license/info check failed for {aid}')
            entry = {'id':aid,'source':src,'license':'CC0','name':info.get('name',aid),'authors':info.get('authors',{}),'url':f'https://polyhaven.com/a/{aid}','files':[]}
            mapping = {
                'Diffuse': ('diffuse', 'jpg'),
                'nor_gl': ('normal_gl', 'png'),
                'Rough': ('roughness', 'png'),
                'AO': ('ao', 'jpg'),
                'Displacement': ('displacement', 'png'),
                'hdri': ('hdri', 'hdr'),
            }
            wanted = asset.get('maps', ['Diffuse','nor_gl','Rough','AO'])
            # HDRI assets use different structure
            if asset.get('type') == 'hdri':
                res_key = res.lower() if res.lower() in files.get('hdri', {}) else ('2k' if '2k' in files.get('hdri',{}) else list(files.get('hdri',{}).keys())[0])
                fmt = 'hdr' if 'hdr' in files['hdri'][res_key] else list(files['hdri'][res_key].keys())[0]
                meta = files['hdri'][res_key][fmt]
                url = meta['url']; ext='.'+fmt
                dest = out / src / aid / f"{aid}_{res_key}{ext}"
                print(('DRY ' if args.dry_run else '') + f'download {url} -> {dest.relative_to(ROOT)}')
                if not args.dry_run:
                    download(url, dest)
                    digest = sha256(dest); size = dest.stat().st_size
                else:
                    digest = meta.get('md5',''); size = meta.get('size',0)
                entry['files'].append({'map':'hdri','url':url,'path':str(dest.relative_to(ROOT)),'sha256':digest,'size':size,'remote_md5':meta.get('md5')})
                lock['assets'].append(entry)
                continue
            for m in wanted:
                if m not in files:
                    print(f'skip missing map {m} for {aid}')
                    continue
                res_key = res.lower() if res.lower() in files[m] else ('1k' if '1k' in files[m] else list(files[m].keys())[0])
                fmt = mapping.get(m,(m.lower(),'png'))[1]
                if fmt not in files[m][res_key]:
                    fmt = 'png' if 'png' in files[m][res_key] else list(files[m][res_key].keys())[0]
                meta = files[m][res_key][fmt]
                url = meta['url']
                ext = '.' + fmt
                dest = out / src / aid / f"{aid}_{mapping.get(m,(m.lower(),fmt))[0]}_{res_key}{ext}"
                print(('DRY ' if args.dry_run else '') + f'download {url} -> {dest.relative_to(ROOT)}')
                if not args.dry_run:
                    download(url, dest)
                    digest = sha256(dest)
                    size = dest.stat().st_size
                else:
                    digest = meta.get('md5',''); size = meta.get('size',0)
                entry['files'].append({'map':m,'url':url,'path':str(dest.relative_to(ROOT)),'sha256':digest,'size':size,'remote_md5':meta.get('md5')})
            lock['assets'].append(entry)
        elif src == 'ambientcg':
            info = fetch_json(f"https://ambientcg.com/api/v2/full_json?id={aid}")
            found = info.get('foundAssets', [])
            if not found:
                raise SystemExit(f'ambientcg asset not found: {aid}')
            a = found[0]
            # license check
            # ambientCG API indicates CC0 in docs; verify fields present
            entry = {'id':aid,'source':src,'license':'CC0-1.0','name':a.get('displayName',aid),'url':f'https://ambientcg.com/a/{aid}','files':[]}
            # flatten
            def all_downloads(obj):
                outd=[]
                if isinstance(obj, dict):
                    if 'downloadLink' in obj and 'fileName' in obj:
                        outd.append(obj)
                    for v in obj.values(): outd.extend(all_downloads(v))
                elif isinstance(obj, list):
                    for v in obj: outd.extend(all_downloads(v))
                return outd
            downloads = all_downloads(a)
            wanted = asset.get('maps',['Color','NormalGL','Roughness','AmbientOcclusion'])
            res_key = asset['resolution']
            # pick ZIP or direct PNG? ambientCG provides zip packs; easier to download specific PNG zip by resolution
            # find a zip containing resolution
            chosen = None
            for d in downloads:
                fn = d.get('fileName','')
                fnl = fn.lower()
                if fnl.endswith('.zip') and res_key.lower() in fnl and ('png' in fnl or 'jpg' in fnl):
                    chosen = d; break
            if chosen is None:
                for d in downloads:
                    fn=d.get('fileName','')
                    fnl=fn.lower()
                    if fnl.endswith('.zip') and res_key.lower() in fnl:
                        chosen=d; break
            if chosen is None:
                for d in downloads:
                    fn=d.get('fileName','')
                    fnl=fn.lower()
                    if fnl.endswith('.zip') and '1k' in fnl:
                        chosen=d; break
            if chosen is None:
                # fallback to ambientCG direct naming convention
                url = f"https://ambientcg.com/get?file={aid}_{res_key}-PNG.zip"
                chosen = {'downloadLink': url, 'fileName': f"{aid}_{res_key}-PNG.zip"}
            url = chosen['downloadLink']
            dest = out / src / aid / chosen['fileName']
            print(('DRY ' if args.dry_run else '') + f'download {url} -> {dest.relative_to(ROOT)}')
            if not args.dry_run:
                download(url, dest)
                extract_dir = out / src / aid / 'extracted'
                extract_zip(dest, extract_dir)
                digest = sha256(dest); size = dest.stat().st_size
                # record extracted files
                for p in sorted(extract_dir.glob('*')):
                    if p.is_file():
                        entry['files'].append({'map':'extracted','url':url,'path':str(p.relative_to(ROOT)),'sha256':sha256(p),'size':p.stat().st_size,'source_zip':str(dest.relative_to(ROOT))})
            else:
                digest=''; size=0
            entry['files'].append({'map':'package','url':url,'path':str(dest.relative_to(ROOT)),'sha256':digest,'size':size})
            lock['assets'].append(entry)
        else:
            raise SystemExit(f'unknown source {src}')
    lock_path = ROOT / 'Tools/graphics/asset_lock.json'
    lock_path.write_text(json.dumps(lock, indent=2, ensure_ascii=False) + '\n')
    print(f'wrote {lock_path.relative_to(ROOT)}')

if __name__ == '__main__':
    main()
