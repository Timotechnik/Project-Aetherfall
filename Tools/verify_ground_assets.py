"""Fail closed on missing/corrupt generated ground maps; standard library only."""
import argparse, hashlib, json, struct, zlib
from pathlib import Path

NAMES=("Earth","Sand","Grass","Rock","Mud","Gravel","Moss","Asphalt","ForestFloor")
ROOT=Path(__file__).resolve().parents[1]
def sha(p):
    with p.open("rb") as f: return hashlib.file_digest(f,"sha256").hexdigest()
def png_check(path,size,depth,kind):
    data=path.read_bytes()
    if data[:8]!=b"\x89PNG\r\n\x1a\n":raise ValueError(f"{path}: invalid PNG signature")
    i=8; image=[]; ended=False; header=False
    while i<len(data):
        if i+12>len(data):raise ValueError(f"{path}: truncated chunk")
        length,tag=struct.unpack_from(">I4s",data,i); payload=data[i+8:i+8+length]
        if len(payload)!=length or i+12+length>len(data):raise ValueError(f"{path}: truncated data")
        crc=struct.unpack_from(">I",data,i+8+length)[0]
        if zlib.crc32(tag+payload)&0xffffffff!=crc:raise ValueError(f"{path}: invalid CRC")
        if tag==b"IHDR":
            if header or struct.unpack(">IIBBBBB",payload)!=(size,size,depth,kind,0,0,0):
                raise ValueError(f"{path}: invalid master/runtime resolution or channels")
            header=True
        elif tag==b"IDAT":image.append(payload)
        elif tag==b"IEND":ended=True
        i+=length+12
        if ended:break
    if not(header and ended and i==len(data) and image):raise ValueError(f"{path}: incomplete PNG")
    raw=zlib.decompress(b"".join(image))
    width=size*(4 if kind==6 else 2)+1
    if len(raw)!=size*width or any(raw[n]>4 for n in range(0,len(raw),width)):
        raise ValueError(f"{path}: invalid scanlines")

def verify(root=ROOT,master_dir=None):
    runtime=root/"GroundMaterials/Runtime";m=json.loads((runtime/"manifest.json").read_text())
    if (m["schema"],m["masterSize"],m["runtimeSize"],m["tileMeters"],tuple(m["materialNames"]))!=(1,4096,1024,3.5,NAMES):
        raise ValueError("Ground manifest schema, layer order, dimensions or tile scale mismatch")
    if m["sourceSha256"]!=sha(root/"Tools/bake_ground_materials.py"):raise ValueError("Ground source hash mismatch")
    def check(records,folder,names,size):
        if len(records)!=len(names) or {r["name"] for r in records}!=names:
            raise ValueError("Ground material set missing/duplicate")
        if len({r["sha256"] for r in records})!=len(records):raise ValueError("Identical map substituted for distinct family")
        for r in records:
            if len(r["sha256"])!=64 or r["bytes"]<=0:raise ValueError("Invalid asset evidence")
            if folder is not None:
                p=folder/r["name"]
                if p.stat().st_size!=r["bytes"] or sha(p)!=r["sha256"]:raise ValueError(f"Ground asset hash mismatch: {p}")
                height=p.name.endswith("Height16.png")
                png_check(p,size,16 if height else 8,0 if height else 6)
    maps={f"{n}_{s}.png" for n in NAMES for s in ("ColorRough","NormalHeightAO")}
    masters=maps|{f"{n}_Height16.png" for n in NAMES}
    check(m["files"],runtime,maps,1024);check(m["masters"],master_dir,masters,4096)
    print("GROUND_ASSET_INTEGRITY_PASS 18/18 runtime PNGs; "+("27/27 decoded 4K masters" if master_dir else "27 recorded master hashes"))
    return m

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--masters",type=Path)
    verify(master_dir=p.parse_args().masters)
