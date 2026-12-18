"""Offline PBR master bake. Requires numpy and Pillow; no Unity dependency.
Outputs original procedural assets, not photographic scans.
"""
import argparse
from pathlib import Path
import numpy as np
from PIL import Image

def bake(name, size, seed, output, soil_moisture=0.0):
    rng = np.random.default_rng(seed)
    def noise(cells):
        a = rng.random((cells,cells),dtype=np.float32)
        t = np.arange(size,dtype=np.float32)*cells/size
        i = t.astype(np.int32)
        f = t-i
        f = f*f*(3-2*f)
        j = (i+1)%cells
        rows = a[:,i]*(1-f)+a[:,j]*f
        return rows[i,:]*(1-f[:,None])+rows[j,:]*f[:,None]
    broad, medium, fine = noise(16),noise(128),noise(min(size,1024))
    grain = rng.random((size,size),dtype=np.float32)
    palette = {
        "soil": ((.23,.14,.08),(.48,.34,.21),.88,.006),
        "sand": ((.48,.35,.21),(.79,.67,.47),.79,.002),
        "grass": ((.12,.19,.055),(.40,.43,.20),.91,.004),
        "rock": ((.23,.22,.20),(.58,.55,.49),.72,.012),
    }
    low, high, rough, amplitude = palette[name]
    height = .40*broad+.30*medium+.20*fine+.10*grain
    if name == "soil":
        # Separate compacted soil, rounded aggregates and fine organic deposits.
        compact = noise(32)
        aggregate = noise(256)
        clumps = np.maximum(0,(aggregate-.48)/.52)**1.5
        exposed = np.clip((compact-.35)*2.5,0,1)
        # Periodic cellular fracture network: distances to the two closest
        # irregular cell centers approximate polygon boundaries.
        cells=24
        centers=rng.random((cells,cells,2),dtype=np.float32)*.7+.15
        t=np.arange(size,dtype=np.float32)*cells/size
        ix=t.astype(np.int32)[None,:]
        iz=t.astype(np.int32)[:,None]
        fx=t[None,:]-ix
        fz=t[:,None]-iz
        nearest=np.full((size,size),np.inf,dtype=np.float32)
        second=nearest.copy()
        for oz in (-1,0,1):
            for ox in (-1,0,1):
                center=centers[(iz+oz)%cells,(ix+ox)%cells]
                d=(fx-ox-center[:,:,0])**2+(fz-oz-center[:,:,1])**2
                second=np.minimum(second,np.maximum(nearest,d))
                nearest=np.minimum(nearest,d)
        edge=np.sqrt(second)-np.sqrt(nearest)
        cracks=np.exp(-(edge/(.025+.025*fine))**2)*np.clip((compact-.55)*4,0,1)
        del nearest,second,edge,center,d

        # Embedded gravel: irregular rounded inclusions with a buried base.
        gravelField=noise(96)
        gravel=np.clip((gravelField-.78)/.19,0,1)
        gravel=gravel*gravel*(3-2*gravel)
        gravel*=np.clip((compact-.25)*2,0,1)
        # Fine organic fragments, elongated along locally varying directions.
        # Integer frequencies keep the two-metre master periodic.
        axis=np.arange(size,dtype=np.float32)*2*np.pi/size
        fiberPhase=axis[None,:]*83+axis[:,None]*47+medium*3
        fibers=np.maximum(0,np.cos(fiberPhase))**24
        litter=fibers*np.clip((noise(192)-.73)*5,0,1)*np.clip((.65-compact)*3,0,1)
        height = np.clip(.035*litter+.28*broad+.20*medium+.12*fine+.06*grain+.20*gravel+
                         .34*clumps*exposed-.13*cracks,0,1)
    if name == "sand":
        phase = np.arange(size,dtype=np.float32)[:,None]*2*np.pi*12/size
        height = .65*height+.35*(.5+.5*np.sin(phase+broad*4))
    if name == "rock":
        joints = np.exp(-((medium-.5)/.045)**2)
        height = np.clip(height-joints*.24,0,1)
    tone = np.clip(.55*height+.45*broad,0,1)
    rgb = np.stack([a+(b-a)*tone for a,b in zip(low,high)],axis=-1)
    roughness = np.clip(rough+(fine-.5)*.16,.05,1)
    if name == "soil":
        organic = np.clip((noise(64)-.65)*3,0,1)
        mineral = np.maximum(np.clip((aggregate-.78)*5,0,1)*exposed,gravel)
        rgb = rgb*(1-organic[:,:,None]*.32)
        rgb = rgb*(1-mineral[:,:,None]*.42)+np.array([.48,.44,.37],dtype=np.float32)*mineral[:,:,None]*.42
        rgb *= 1-cracks[:,:,None]*.28
        rgb=rgb*(1-.65*litter[:,:,None])+np.array([.38,.29,.16],dtype=np.float32)*.65*litter[:,:,None]
        roughness = np.clip(.77+.17*exposed+.06*fine-.08*organic-.12*gravel+.05*litter,.05,1)
        # Water retention depends on microtopography and organic content.
        # Keep dry master unchanged at zero moisture; no baked specular highlights.
        retention=np.clip(.65*(1-height)+.25*organic+.10*(1-exposed),0,1)
        wet=np.clip(soil_moisture*retention*1.6,0,1)
        rgb *= 1-.40*wet[:,:,None]
        roughness=roughness*(1-wet)+.24*wet
    # Metric central differences on a seamless 2m material tile.
    dx=(np.roll(height,-1,1)-np.roll(height,1,1))*amplitude*size/4
    dy=(np.roll(height,-1,0)-np.roll(height,1,0))*amplitude*size/4
    length=np.sqrt(1+dx*dx+dy*dy)
    normal=np.stack([-.5*dx/length+.5,.5*dy/length+.5,.5/length+.5],axis=-1)
    output.mkdir(parents=True,exist_ok=True)
    for suffix,data in (("albedo",rgb),("height",height),("roughness",roughness),("normal",normal)):
        if not np.isfinite(data).all():
            raise ValueError(f"{name}: non-finite {suffix}")
        if suffix=="height" and np.ptp(data)<.05:
            raise ValueError(f"{name}: insufficient height variation")
        Image.fromarray(np.rint(np.clip(data,0,1)*255).astype(np.uint8)).save(output/f"{name}_{suffix}.png")

if __name__ == "__main__":
    p=argparse.ArgumentParser()
    p.add_argument("--size",type=int,default=4096,choices=(512,1024,2048,4096))
    p.add_argument("--output",type=Path,required=True)
    p.add_argument("--atlas-size",type=int,default=1024,choices=(512,1024,2048,4096))
    p.add_argument("--unity-resources",type=Path)
    p.add_argument("--material",choices=("soil","sand","grass","rock"),
                   help="Bake one material independently; do not rebuild shared atlas")
    p.add_argument("--soil-moisture",type=float,default=0.0)
    args=p.parse_args()
    if not 0 <= args.soil_moisture <= 1:
        p.error("Soil moisture must be in [0,1]")
    if args.soil_moisture and args.material!="soil":
        p.error("Wet soil variants require independent soil export")
    names=("soil","sand","grass","rock")
    if args.material:
        if args.unity_resources:
            p.error("Single-material masters must be approved before shared atlas export")
        bake(args.material,args.size,19021+names.index(args.material),args.output, args.soil_moisture)
        raise SystemExit(0)
    for i,name in enumerate(names):
        bake(name,args.size,19021+i,args.output)

    # Atlas strips include periodic horizontal padding matching the shader.
    n=min(args.size,args.atlas_size)
    pad=round(n*.015)
    width=n-2*pad
    albedo=Image.new("RGB",(4*n,n))
    surface=Image.new("RGBA",(4*n,n))
    for i,name in enumerate(("soil","sand","grass","rock")):
        def load(suffix):
            with Image.open(args.output/f"{name}_{suffix}.png") as im:
                return np.asarray(im.resize((width,n),Image.Resampling.LANCZOS))
        rgb=load("albedo")
        normal=load("normal")
        data=np.stack((normal[:,:,0],normal[:,:,1],load("roughness"),load("height")),axis=-1)
        for atlas,arr in ((albedo,rgb),(surface,data)):
            padded=np.pad(arr,((0,0),(pad,pad),(0,0)),mode="wrap")
            atlas.paste(Image.fromarray(padded),(i*n,0))
    albedo.save(args.output/"GroundBakedAlbedo.png")
    surface.save(args.output/"GroundBakedSurface.png")
    if args.unity_resources:
        import shutil
        args.unity_resources.mkdir(parents=True,exist_ok=True)
        for filename in ("GroundBakedAlbedo.png","GroundBakedSurface.png"):
            shutil.copyfile(args.output/filename,args.unity_resources/filename)
    import hashlib,json
    files=sorted(args.output.glob("*.png"))
    manifest={f.name:{"sha256":hashlib.sha256(f.read_bytes()).hexdigest(),
                      "dimensions":list(Image.open(f).size)} for f in files}
    (args.output/"ground-bake-manifest.json").write_text(json.dumps(manifest,indent=2))

