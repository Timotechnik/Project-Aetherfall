"""Original, deterministic, periodic soil PBR masters and actual runtime derivatives.
Requires numpy/Pillow only for rebaking, never in the game or on the preview machine.
Nine 3.5 m square materials; RGB albedo is sRGB, A roughness linear.
Relief RG = tangent normal XY, B = normalized height, A = ambient occlusion.
"""
from pathlib import Path
import argparse, hashlib, json
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

NAMES = ("Earth","Sand","Grass","Rock","Mud","Gravel","Moss","Asphalt","ForestFloor")
# sRGB pigment ranges (not baked light), physical peak-to-peak relief in meters, dry roughness.
PROFILES = (
 ((83,58,39),(145,111,76),.030,.86),
 ((155,128,87),(215,189,139),.009,.83),
 ((73,86,40),(126,140,69),.020,.91),
 ((95,94,88),(156,151,140),.045,.79),
 ((67,45,33),(104,76,51),.019,.69),
 ((101,96,87),(168,164,151),.038,.84),
 ((52,78,30),(109,131,57),.023,.94),
 ((49,49,48),(92,91,88),.0035,.88),
 ((68,43,26),(133,91,49),.028,.90))
TILE=3.5

def sha(path):
    with path.open("rb") as f: return hashlib.file_digest(f,"sha256").hexdigest()

def noise(n,period,seed):
    """Samples periodic value noise at pixel centers, including real sub-mm variation."""
    rng=np.random.default_rng(seed)
    field=rng.random((period,period),dtype=np.float32)
    coords=(np.arange(n,dtype=np.float32)+.5)*period/n
    i=coords.astype(np.int32); f=coords-i
    f=(f*f*(3-2*f)).astype(np.float32)
    j=(i+1)%period
    horizontal=field[:,i]*(1-f)+field[:,j]*f
    return horizontal[i,:]*(1-f[:,None])+horizontal[j,:]*f[:,None]

def stamps(n,seed,count,radius,elongation=1.,leaf=False):
    """Periodic irregular stones, soil clods or leaves with rounded relief, no grid placement."""
    rng=np.random.default_rng(seed); mask=Image.new("L",(n,n)); tone=Image.new("L",(n,n))
    dm,dt=ImageDraw.Draw(mask),ImageDraw.Draw(tone)
    for k in range(count):
        x,y=rng.uniform(0,n,2); r=rng.uniform(*radius)*n/TILE
        ratio=rng.uniform(.55,1.)*elongation
        a=rng.uniform(0,2*np.pi); ca,sa=np.cos(a),np.sin(a)
        angles=np.arange(8)*np.pi/4
        rr=rng.uniform(.8,1.15,8)
        if leaf: rr[0]=rr[4]=1.25
        px=np.cos(angles)*r*rr; py=np.sin(angles)*r*rr*ratio
        dx=px*ca-py*sa; dy=px*sa+py*ca
        pigment=int(rng.integers(80,255)); top=int(rng.integers(150,255))
        reach=max(abs(dx).max(),abs(dy).max())+2
        shiftsx=[0]+([n] if x<reach else [])+([-n] if x>n-reach else [])
        shiftsy=[0]+([n] if y<reach else [])+([-n] if y>n-reach else [])
        for sx in shiftsx:
            for sy in shiftsy:
                cx,cy=x+sx,y+sy
                polygon=lambda scale:[(float(cx+q*scale),float(cy+w*scale)) for q,w in zip(dx,dy)]
                dt.polygon(polygon(1),fill=pigment)
                for scale,value in ((1,top//3),(.80,top*2//3),(.55,top)):
                    dm.polygon(polygon(scale),fill=value)
                if leaf:
                    dm.line([(cx+dx[0]*.85,cy+dy[0]*.85),(cx+dx[4]*.85,cy+dy[4]*.85)],fill=top//2,width=max(1,int(n*.0004)))
    # wrap blur by extending margins before filtering
    a=np.asarray(mask); pad=max(2,int(n*.0015))
    padded=Image.fromarray(np.pad(a,pad,mode="wrap"))
    m=np.asarray(padded.filter(ImageFilter.GaussianBlur(max(.5,n*.00045))),dtype=np.float32)[pad:-pad,pad:-pad]/255.
    return m,np.asarray(tone,dtype=np.float32)/255.

def cracks(n,seed,period,width):
    rng=np.random.default_rng(seed)
    jitter=rng.uniform(-.28,.28,(period,period,2)).astype(np.float32)
    im=Image.new("L",(n,n)); d=ImageDraw.Draw(im); step=n/period
    def p(i,j): return tuple((np.array([i,j])+jitter[j%period,i%period])*step)
    for j in range(-1,period+1):
        for i in range(-1,period+1):
            # irregular interconnected fractures with staggered branches
            a=p(i,j); b=p(i+1,j); c=p(i,j+1)
            w=max(1,int(n*width/TILE))
            d.line([a,b],fill=200,width=w)
            if (i+j)%3!=0: d.line([a,c],fill=255,width=w)
    return np.asarray(im,dtype=np.float32)/255.

def material(n,k):
    lo,hi,amplitude,rough=PROFILES[k]; seed=20261222+k*101
    broad=noise(n,12,seed); fine=noise(n,160,seed+1)
    micro=noise(n,min(n,2048),seed+2); mid=noise(n,48,seed+3)
    pigment=.22+.40*broad+.23*mid+.15*fine
    h=.40+.24*broad+.13*mid+.10*fine+.06*micro
    # shape masks have different physical dimensions, packing and pigment.
    count,radius,aspect,leaf={
        0:(1850,(.010,.041),.84,False),1:(2000,(.003,.009),.7,False),
        2:(1250,(.010,.040),.24,True),3:(240,(.036,.13),.50,False),
        4:(350,(.014,.055),.73,False),5:(2800,(.014,.059),.85,False),
        6:(1600,(.014,.055),.87,False),7:(8500,(.002,.013),.72,False),
        8:(1150,(.025,.075),.42,True)}[k]
    shape,tint=stamps(n,seed+9,count,radius,aspect,leaf)
    if k==0:
        fissure=cracks(n,seed+13,11,.003)*np.clip((broad-.29)*2.8,0,1)
        h+=.24*shape-.18*fissure; pigment+=.23*tint-.17*fissure
    elif k==1:
        y=(np.arange(n,dtype=np.float32)+.5)[:,None]/n
        x=(np.arange(n,dtype=np.float32)+.5)[None,:]/n
        wave=(.5+.5*np.sin(2*np.pi*(21*y+2*x+.52*broad+.21*mid))).astype(np.float32)
        h=.36+.33*wave+.15*fine+.09*micro+.08*shape; pigment+=.07*wave
    elif k==2:
        gaps=np.clip((.47-broad)*5,0,1)
        h+=.23*shape-.15*gaps; pigment+=.12*tint
    elif k==3:
        y=(np.arange(n,dtype=np.float32)+.5)[:,None]/n
        strata=(.5+.5*np.sin(2*np.pi*(7*y+broad*.65+mid*.28))).astype(np.float32)
        seam=np.power(1-strata,10); fissure=cracks(n,seed+13,5,.004)
        h+=.16*strata+.13*shape-.20*seam-.20*fissure
        pigment+=.13*strata-.14*seam+.10*tint
    elif k==4:
        basins=np.clip((.43-broad)*4,0,1)
        h=.43+.19*broad+.10*mid+.04*fine+.04*micro+.10*shape-.13*basins
        pigment-=.17*basins
    elif k==5:
        h=.28+.13*broad+.13*fine+.06*micro+.49*shape
        pigment=.23+.15*broad+.16*fine+.40*tint
    elif k==6:
        h+=.28*shape; pigment+=.22*tint
    elif k==7:
        fissure=cracks(n,seed+13,5,.0025)*np.clip((mid-.44)*4,0,1)
        h=.35+.17*mid+.16*fine+.12*micro+.22*shape-.35*fissure
        pigment=.21+.28*mid+.15*fine+.35*tint-.23*fissure
    elif k==8:
        h+=.32*shape; pigment=.15+.24*broad+.14*fine+.44*tint
    h=np.clip(h,.025,.975).astype(np.float32)
    pigment=np.clip(pigment,0,1)
    a=np.empty((n,n,4),np.uint8)
    for channel in range(3):
        value=lo[channel]+(hi[channel]-lo[channel])*pigment
        if k==2: # exposed soil is pigment, not a directional shadow
            value=value*(1-gaps*.72)+[104,77,49][channel]*gaps*.72
        a[:,:,channel]=np.rint(np.clip(value,0,255)).astype(np.uint8)
    a[:,:,3]=np.rint(np.clip(rough+.10*(.5-h)+.06*(fine-.5),.05,.99)*255)
    # central differences across the tile boundary; physical relief not resolution dependent
    dx=(np.roll(h,-1,1)-np.roll(h,1,1))*(amplitude*n/(2*TILE))
    dy=(np.roll(h,-1,0)-np.roll(h,1,0))*(amplitude*n/(2*TILE))
    norm=np.sqrt(1+dx*dx+dy*dy)
    b=np.empty_like(a)
    b[:,:,0]=np.rint((.5-.5*dx/norm)*255)
    b[:,:,1]=np.rint((.5-.5*dy/norm)*255)
    b[:,:,2]=np.rint(h*255)
    b[:,:,3]=np.rint(np.clip(.74+.26*h-.10*(1-shape)*np.maximum(mid-.5,0),0,1)*255)
    return a,b,h

def save_png(p,pixels):
    # numpy y increases along texture +V, Unity PNG read uses bottom-left origin.
    Image.fromarray(pixels[::-1]).save(p,compress_level=4)

def verify(root,size,masters=False):
    for name in NAMES:
        for suffix in ("ColorRough","NormalHeightAO"):
            p=root/f"{name}_{suffix}.png"
            with Image.open(p) as im:
                if im.size!=(size,size) or im.mode!="RGBA": raise ValueError(f"{p}: invalid dimensions/channels")
                arr=np.array(im)
            if arr[:,:,:3].std()<3 or arr[:,:,3].std()<.6: raise ValueError(f"{p}: flat material")
        if masters:
            with Image.open(root/f"{name}_Height16.png") as im:
                arr=np.array(im)
                if im.size!=(size,size) or arr.min()<0 or arr.max()>65535 or arr.std()<500:
                    raise ValueError(f"{name}: invalid 16 bit height")

def bake(master,runtime,size=4096,small=1024):
    master.mkdir(parents=True,exist_ok=True);runtime.mkdir(parents=True,exist_ok=True)
    records=[]; master_records=[]
    for k,name in enumerate(NAMES):
        a,b,h=material(size,k)
        for suffix,pixels in (("ColorRough",a),("NormalHeightAO",b)):
            filename=f"{name}_{suffix}.png"; p=master/filename; save_png(p,pixels)
            # BOX on encoded normals retains vector average; shader reconstructs z after sampling.
            target=runtime/filename
            with Image.open(p) as im: im.resize((small,small),Image.Resampling.BOX).save(target,compress_level=6)
            records.append(dict(name=filename,sha256=sha(target),bytes=target.stat().st_size))
            master_records.append(dict(name=filename,sha256=sha(p),bytes=p.stat().st_size))
        p=master/f"{name}_Height16.png"; save_png(p,np.rint(h*65535).astype(np.uint16))
        master_records.append(dict(name=p.name,sha256=sha(p),bytes=p.stat().st_size))
        del a,b,h
        print(f"BAKED {name} {size}² -> {small}²",flush=True)
    verify(master,size,True); verify(runtime,small)
    report=dict(schema=1,masterSize=size,runtimeSize=small,tileMeters=TILE,sourceSha256=sha(Path(__file__)),
        materialNames=list(NAMES),files=records,masters=master_records)
    (runtime/"manifest.json").write_text(json.dumps(report,indent=2)+"\n")
    print(f"GROUND_MATERIALS_PASS {len(master_records)} masters, {len(records)} runtime maps",flush=True)
    return report

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--masters",type=Path,default=Path("GroundMasters"))
    p.add_argument("--runtime",type=Path,default=Path("GroundMaterials/Runtime"))
    p.add_argument("--size",type=int,default=4096)
    p.add_argument("--runtime-size",type=int,default=1024)
    a=p.parse_args()
    if not (64<=a.runtime_size<=a.size<=4096): p.error("64 <= runtime size <= master size <= 4096")
    bake(a.masters,a.runtime,a.size,a.runtime_size)
