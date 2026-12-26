"""Export reusable 2m ground relief patches as OBJ, outside Unity."""
import argparse
from pathlib import Path
import numpy as np
from PIL import Image

def export(source, destination, amplitude, resolution, tile_meters=2.0):
    with Image.open(source) as im:
        bits16=im.mode in ("I;16","I;16B","I")
        h=np.asarray(im.convert("F").resize((resolution,resolution),Image.Resampling.LANCZOS),dtype=np.float32)/(65535 if bits16 else 255)
        h=np.clip(h,0,1)
    h=np.pad(h,((0,1),(0,1)),mode="wrap")
    n=resolution+1
    with destination.open("w") as f:
        f.write("# Metric periodic ground relief, Y up\n")
        for z in range(n):
            for x in range(n):
                f.write(f"v {tile_meters*x/resolution:.7f} {(h[z,x]-.5)*amplitude:.7f} {tile_meters*z/resolution:.7f}\n")
        for z in range(n):
            for x in range(n):
                f.write(f"vt {x/resolution:.7f} {z/resolution:.7f}\n")
        f.write("s 1\n")
        for z in range(resolution):
            for x in range(resolution):
                a=z*n+x+1;b=a+1;c=a+n;d=c+1
                f.write(f"f {a}/{a} {c}/{c} {b}/{b}\nf {b}/{b} {c}/{c} {d}/{d}\n")

if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("--master",type=Path,required=True)
    p.add_argument("--output",type=Path,required=True)
    p.add_argument("--resolution",type=int,default=128,choices=(32,64,128,256))
    p.add_argument("--material",choices=("soil","sand","grass","rock","Earth","Sand","Grass","Rock","Mud","Gravel","Moss","Asphalt","ForestFloor"))
    p.add_argument("--production",action="store_true",help="Use current 3.5 m nine-layer 16-bit masters")
    a=p.parse_args()
    a.output.mkdir(parents=True,exist_ok=True)
    materials=(("Earth",.018),("Sand",.008),("Grass",.012),("Rock",.045),("Mud",.014),("Gravel",.025),("Moss",.012),("Asphalt",.005),("ForestFloor",.025)) if a.production else (("soil",.018),("sand",.008),("grass",.012),("rock",.045))
    if a.material and a.material not in dict(materials): p.error("material not in selected master format")
    for name,amplitude in materials:
        if a.material and name!=a.material:
            continue
        source=a.master/(f"{name}_Height16.png" if a.production else f"{name}_height.png")
        export(source,a.output/f"{name}_relief.obj",amplitude,a.resolution,3.5 if a.production else 2.)
