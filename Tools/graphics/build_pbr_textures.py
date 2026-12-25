#!/usr/bin/env python3
import json, os, shutil
from pathlib import Path
from PIL import Image, ImageOps, ImageEnhance, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT/'Assets/Resources/PBR/Source'
OUT = ROOT/'Assets/Resources/PBR'

# mapping: output name -> (source id, source file pattern/type)
# We'll pick extracted ambientcg PNGs and polyhaven files.

def find_one(patterns, base):
    for pat in patterns:
        hits = list(base.rglob(pat))
        if hits: return hits[0]
    return None

def load_rgb(path): return Image.open(path).convert('RGB')
def load_l(path): return Image.open(path).convert('L')

def save(img, path, size=None):
    path.parent.mkdir(parents=True, exist_ok=True)
    if size: img = img.resize((size,size), Image.LANCZOS)
    img.save(path)

def make_normal_from_height(gray):
    # simple sobel-ish normal map; output DXT5nm-friendly RGB (X in R for preview? but Unity UnpackNormal expects alpha=x green=y) - we'll save as RGBA with A=x G=y
    import numpy as np
    g=np.asarray(gray.resize(gray.size, Image.LANCZOS)).astype('float32')/255.0
    dx=np.zeros_like(g); dy=np.zeros_like(g)
    dx[:,1:-1]=g[:,2:]-g[:,:-2]
    dy[1:-1,:]=g[2:,:]-g[:-2,:]
    strength=2.0
    nx=-dx*strength; ny=-dy*strength; nz=np.ones_like(g)
    l=np.sqrt(nx*nx+ny*ny+nz*nz)
    nx/=l; ny/=l; nz/=l
    r=np.zeros_like(g) # unused
    gch=(ny*0.5+0.5)*255
    b=(nz*0.5+0.5)*255
    a=(nx*0.5+0.5)*255
    arr=np.stack([r,gch,b,a],axis=2).astype('uint8')
    return Image.fromarray(arr,'RGBA')

def process_polyhaven(aid, out_name, size=1024, tint=None, sat=1.0, contrast=1.0, brightness=1.0):
    base = SRC/'polyhaven'/aid
    diff = find_one([f'*diff*{size//1024}k*'.replace('0k','1k'), '*diff*1k*', '*diffuse*1k*'], base)
    nor = find_one(['*nor_gl*1k*','*normal*1k*'], base)
    rough = find_one(['*rough*1k*'], base)
    ao = find_one(['*ao*1k*'], base)
    if not diff:
        raise SystemExit('missing diff for '+aid)
    albedo = load_rgb(diff)
    if tint:
        overlay = Image.new('RGB', albedo.size, tint)
        albedo = Image.blend(albedo, overlay, 0.18)
    if sat!=1.0: albedo = ImageEnhance.Color(albedo).enhance(sat)
    if contrast!=1.0: albedo = ImageEnhance.Contrast(albedo).enhance(contrast)
    if brightness!=1.0: albedo = ImageEnhance.Brightness(albedo).enhance(brightness)
    save(albedo, OUT/f'{out_name}_albedo.png', size)
    if nor:
        n = Image.open(nor).convert('RGBA')
        # PolyHaven nor_gl is OpenGL normal RGB; convert to DXT5nm-like RGBA (A=x,G=y)
        import numpy as np
        arr=np.asarray(n).astype('float32')/255.0
        nx=arr[:,:,0]*2-1; ny=arr[:,:,1]*2-1; nz=arr[:,:,2]*2-1
        l=np.sqrt(nx*nx+ny*ny+nz*nz); l[l==0]=1
        nx/=l; ny/=l; nz/=l
        out=np.zeros_like(arr)
        out[:,:,1]=ny*0.5+0.5
        out[:,:,2]=nz*0.5+0.5
        out[:,:,3]=nx*0.5+0.5
        out[:,:,0]=0
        save(Image.fromarray((out*255).astype('uint8'),'RGBA'), OUT/f'{out_name}_normal.png', size)
    if rough:
        save(load_l(rough), OUT/f'{out_name}_roughness.png', size)
    if ao:
        save(load_l(ao), OUT/f'{out_name}_ao.png', size)
    return True

def process_ambientcg(aid, out_name, size=1024, tint=None, sat=1.0, contrast=1.0, brightness=1.0):
    base = SRC/'ambientcg'/aid/'extracted'
    color = find_one(['*Color*.png','*Color*.jpg','*color*.png'], base)
    nor = find_one(['*NormalGL*.png','*Normal*.png'], base)
    rough = find_one(['*Roughness*.png','*Roughness*.jpg'], base)
    ao = find_one(['*AmbientOcclusion*.png','*AO*.png'], base)
    if not color:
        raise SystemExit('missing color for '+aid)
    albedo=load_rgb(color)
    if tint:
        overlay = Image.new('RGB', albedo.size, tint)
        albedo = Image.blend(albedo, overlay, 0.18)
    if sat!=1.0: albedo = ImageEnhance.Color(albedo).enhance(sat)
    if contrast!=1.0: albedo = ImageEnhance.Contrast(albedo).enhance(contrast)
    if brightness!=1.0: albedo = ImageEnhance.Brightness(albedo).enhance(brightness)
    save(albedo, OUT/f'{out_name}_albedo.png', size)
    if nor:
        n=Image.open(nor).convert('RGBA')
        import numpy as np
        arr=np.asarray(n).astype('float32')/255.0
        nx=arr[:,:,0]*2-1; ny=arr[:,:,1]*2-1; nz=arr[:,:,2]*2-1
        l=np.sqrt(nx*nx+ny*ny+nz*nz); l[l==0]=1
        nx/=l; ny/=l; nz/=l
        out=np.zeros_like(arr); out[:,:,1]=ny*0.5+0.5; out[:,:,2]=nz*0.5+0.5; out[:,:,3]=nx*0.5+0.5
        save(Image.fromarray((out*255).astype('uint8'),'RGBA'), OUT/f'{out_name}_normal.png', size)
    if rough: save(load_l(rough), OUT/f'{out_name}_roughness.png', size)
    if ao: save(load_l(ao), OUT/f'{out_name}_ao.png', size)
    return True

def main():
    OUT.mkdir(parents=True, exist_ok=True)
    # Aetherfall-adapted (tinted/mixed) - NOT 1:1 originals
    process_polyhaven('leafy_grass','grass_temperate',1024,tint=(90,120,55),sat=0.92,contrast=1.02,brightness=0.96)
    process_polyhaven('forrest_ground_01','forest_floor',1024,tint=(70,62,45),sat=0.85,contrast=1.05,brightness=0.92)
    process_polyhaven('brown_mud_leaves_01','soil_meadow',1024,tint=(95,78,55),sat=0.82,contrast=1.05,brightness=0.95)
    process_polyhaven('coast_sand_rocks_02','shore_bank',1024,tint=(110,98,78),sat=0.78,contrast=1.06,brightness=0.96)
    process_polyhaven('aerial_rocks_02','rock_cliff',1024,tint=(120,118,112),sat=0.55,contrast=1.1,brightness=0.98)
    process_polyhaven('bark_willow','bark_european',1024,tint=(88,74,58),sat=0.7,contrast=1.1,brightness=0.95)
    process_polyhaven('sandy_gravel_02','gravel_path',1024,tint=(120,112,96),sat=0.65,contrast=1.05,brightness=0.96)
    process_ambientcg('Ground037','meadow_ground',1024,tint=(88,105,58),sat=0.88,contrast=1.03,brightness=0.95)
    process_ambientcg('Ground003','grass_dense',1024,tint=(80,115,55),sat=0.9,contrast=1.02,brightness=0.94)
    process_ambientcg('Rock035','rock_mossy',1024,tint=(105,108,96),sat=0.6,contrast=1.08,brightness=0.96)
    # HDRI copy
    hdr = SRC/'polyhaven'/'kloppenheim_06_puresky'/'kloppenheim_06_puresky_2k.hdr'
    if hdr.exists():
        shutil.copy2(hdr, OUT/'kloppenheim_06_puresky_2k.hdr')
    print('built pbr textures')

if __name__=='__main__':
    main()
