"""Generate runtime ground textures without Unity. Requires numpy and Pillow."""
from pathlib import Path
import argparse
import numpy as np
from PIL import Image

PROFILES = [
 ((24,11,.48),(128,12,.32),(1024,13,.20)),
 ((16,21,.25),(256,22,.35),(2048,23,.40)),
 ((32,31,.45),(192,32,.35),(1024,33,.20)),
 ((12,41,.55),(96,42,.30),(768,43,.15)),
 ((12,51,.75),(96,52,.20),(1024,53,.05)),
 ((24,61,.80),(128,62,.15),(512,63,.05)),
 ((24,71,.20),(160,72,.65),(1024,73,.15)),
 ((32,81,.35),(256,82,.45),(1024,83,.20)),
 ((24,91,.40),(128,92,.40),(768,93,.20)),
 ((32,101,.15),(512,102,.55),(2048,103,.30)),
]
PACKS = {"GroundDetail":(0,1,2,3),"GroundSecondary":(4,5,6,7),"GroundRoadForest":(8,9,8,9)}

def noise(x,y,period,seed):
    def h(a,b):
        q=(a.astype(np.uint32)*np.uint32(374761393)+b.astype(np.uint32)*np.uint32(668265263)+np.uint32((seed*2246822519)&0xffffffff))
        q=(q^(q>>13))*np.uint32(1274126177)
        return ((q^(q>>16))&0xffffff).astype(np.float32)/16777215
    x=x*period; y=y*period
    ix=np.floor(x).astype(np.int32); iy=np.floor(y).astype(np.int32)
    a=x-ix; b=y-iy
    a=a*a*(3-2*a); b=b*b*(3-2*b)
    i=ix%period; j=iy%period
    k=(i+1)%period; l=(j+1)%period
    return (h(i,j)*(1-a)+h(k,j)*a)*(1-b)+(h(i,l)*(1-a)+h(k,l)*a)*b

def height(x,y,c):
    return sum(w*noise(x,y,p,s) for p,s,w in PROFILES[c])

def bake(root,size=4096):
    root.mkdir(parents=True,exist_ok=True)
    x=np.arange(size,dtype=np.float64)[None,:]/size
    for name,channels in PACKS.items():
        out=np.empty((size,size,4),dtype=np.uint8)
        for start in range(0,size,64):
            end=min(start+64,size)
            y=np.arange(start,end,dtype=np.float64)[:,None]/size
            for i,c in enumerate(channels):
                # Snow is reserved, not part of the current world.
                out[start:end,:,i]=0 if c==4 else np.rint(np.clip(height(x,y,c),0,1)*255).astype(np.uint8)
        target=root/(name+".png")
        tmp=root/(name+".tmp.png")
        Image.fromarray(out[::-1],"RGBA").save(tmp)
        with Image.open(tmp) as im:
            assert im.size==(size,size) and im.mode=="RGBA"
            assert np.array_equal(np.asarray(im),out[::-1])
        tmp.replace(target)

def verify_outputs(root, size=4096):
    for name, channels in PACKS.items():
        with Image.open(root / (name + ".png")) as im:
            if im.size != (size, size) or im.mode != "RGBA":
                raise ValueError(f"Invalid texture: {name}")
            pixels = np.asarray(im)
            for i, c in enumerate(channels):
                channel = pixels[:, :, i]
                if c == 4:
                    if np.any(channel):
                        raise ValueError("Reserved snow channel must be empty")
                elif channel.std() < 2:
                    raise ValueError(f"Missing material detail: {name}/{i}")
                for j in range(i):
                    if channels[j] == c and not np.array_equal(channel, pixels[:, :, j]):
                        raise ValueError(f"Inconsistent duplicate channel: {name}/{i}")

def validate():
    x=np.arange(128)[None,:]/128
    y=np.arange(128)[:,None]/128
    for c in range(len(PROFILES)):
        a=height(x,y,c)
        assert np.isfinite(a).all() and a.min()>=0 and a.max()<=1
        assert np.allclose(a,height(x+1,y-1,c),atol=1e-8)
        assert a.std()>.01

if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--output",type=Path,default=Path(__file__).resolve().parents[1]/"Assets/Resources")
    parser.add_argument("--size",type=int,default=4096)
    parser.add_argument("--validate-only",action="store_true")
    parser.add_argument("--verify-only",action="store_true")
    args=parser.parse_args()
    validate()
    if args.verify_only:
        verify_outputs(args.output,args.size)
    elif not args.validate_only:
        if args.size<16: parser.error("size must be at least 16")
        bake(args.output,args.size)
        verify_outputs(args.output,args.size)
