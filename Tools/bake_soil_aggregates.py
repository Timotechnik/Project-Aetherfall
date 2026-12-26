"""Original procedural soil aggregates, metric Y-up OBJ, no Unity dependency."""
import argparse
import math
import random
from pathlib import Path

def mesh(seed, radius, sides=12, rings=5):
    rng=random.Random(seed)
    aspect=rng.uniform(.65,1.35)
    height=radius*rng.uniform(.45,.95)
    radial=[rng.uniform(.78,1.15) for _ in range(sides)]
    vertices=[(0,-height*.35,0)]
    for j in range(1,rings+1):
        phi=math.pi*j/(rings+1)
        for i in range(sides):
            theta=2*math.pi*i/sides
            r=radius*math.sin(phi)*radial[i]*rng.uniform(.9,1.1)
            vertices.append((r*math.cos(theta),height*(.35-.7*math.cos(phi)),r*math.sin(theta)*aspect))
    vertices.append((0,height*1.05,0))
    faces=[]
    for i in range(sides):
        k=(i+1)%sides
        faces.append((0,1+i,1+k))
        for j in range(rings-1):
            a=1+j*sides+i;b=1+j*sides+k
            c=a+sides;d=b+sides
            faces.extend(((a,c,b),(b,c,d)))
        a=1+(rings-1)*sides+i;b=1+(rings-1)*sides+k
        faces.append((a,len(vertices)-1,b))
    # Orient every triangle outward, including the caps.
    return vertices,faces

def validate(vertices, faces):
    from collections import Counter
    edges=Counter()
    volume=0.0
    for a,b,c in faces:
        if len({a,b,c})!=3 or not all(0<=i<len(vertices) for i in (a,b,c)):
            raise ValueError("Invalid triangle")
        for u,v in ((a,b),(b,c),(c,a)):
            edges[u,v]+=1
        x,y,z=vertices[a];p,q,r=vertices[b];s,t,u=vertices[c]
        volume+=(x*(q*u-r*t)+y*(r*s-p*u)+z*(p*t-q*s))/6
    if any(n!=1 or edges[v,u]!=1 for (u,v),n in edges.items()):
        raise ValueError("Open or inconsistently wound aggregate")
    if volume<=0:
        raise ValueError("Non-positive signed volume")
    return volume

def export(path, vertices, faces):
    validate(vertices,faces)
    with path.open("w") as f:
        f.write("# Soil aggregate, metres, Y up\n")
        for v in vertices:
            f.write("v %.7f %.7f %.7f\n"%v)
        f.write("s 1\n")
        for a,b,c in faces:
            f.write(f"f {a+1} {b+1} {c+1}\n")

def main():
    p=argparse.ArgumentParser()
    p.add_argument("--output",type=Path,required=True)
    a=p.parse_args()
    a.output.mkdir(parents=True,exist_ok=True)
    for i in range(24):
        radius=.008+.065*(i/23)**2
        for lod,sides,rings in ((0,16,7),(1,10,4),(2,6,2)):
            export(a.output/f"soil_aggregate_{i:02d}_lod{lod}.obj",*mesh(29100+i,radius,sides,rings))

if __name__=="__main__":
    main()
