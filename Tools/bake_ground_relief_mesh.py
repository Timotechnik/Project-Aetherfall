"""Export reusable 2m ground relief patches as OBJ, outside Unity."""
import argparse
from pathlib import Path
import numpy as np
from PIL import Image

def export(source, destination, amplitude, resolution):
    with Image.open(source) as im:
        h=np.asarray(im.convert("L").resize((resolution,resolution),Image.Resampling.LANCZOS),dtype=np.float32)/255
    h=np.pad(h,((0,1),(0,1)),mode="wrap")
    n=resolution+1
    with destination.open("w") as f:
        f.write("# Metric periodic ground relief, Y up\n")
        for z in range(n):
            for x in range(n):
                f.write(f"v {2*x/resolution:.7f} {(h[z,x]-.5)*amplitude:.7f} {2*z/resolution:.7f}\n")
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
    p.add_argument("--material",choices=("soil","sand","grass","rock"))
    a=p.parse_args()
    a.output.mkdir(parents=True,exist_ok=True)
    for name,amplitude in (("soil",.018),("sand",.008),("grass",.012),("rock",.045)):
        if a.material and name!=a.material:
            continue
        export(a.master/f"{name}_height.png",a.output/f"{name}_relief.obj",amplitude,a.resolution)
