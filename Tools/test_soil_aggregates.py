"""Verify baked source meshes, reproducibility, topology and runtime hookup."""
import tempfile
import unittest
from pathlib import Path
from bake_soil_aggregates import export, mesh, validate

ROOT=Path(__file__).resolve().parents[1]
class SoilAggregates(unittest.TestCase):
    def test_all_lods(self):
        folder=ROOT/'Assets/Resources/SoilAggregates'
        self.assertEqual(len(list(folder.glob('*.obj'))),72)
        with tempfile.TemporaryDirectory() as tmp:
            for i in range(24):
                radius=.008+.065*(i/23)**2
                previous=10**9
                for lod,sides,rings in ((0,16,7),(1,10,4),(2,6,2)):
                    p=folder/f'soil_aggregate_{i:02d}_lod{lod}.obj'
                    verts,faces=mesh(29100+i,radius,sides,rings)
                    self.assertGreater(validate(verts,faces),0)
                    self.assertLess(len(verts),previous)
                    previous=len(verts)
                    out=Path(tmp)/p.name
                    export(out,verts,faces)
                    self.assertEqual(p.read_bytes(),out.read_bytes())
                    # Validate actual quantized asset, too.
                    baked_v=[];baked_f=[]
                    for line in p.read_text().splitlines():
                        if line.startswith('v '): baked_v.append(tuple(map(float,line.split()[1:])))
                        if line.startswith('f '): baked_f.append(tuple(int(x)-1 for x in line.split()[1:]))
                    self.assertGreater(validate(baked_v,baked_f),0)
                    self.assertTrue(p.with_suffix('.obj.meta').is_file())
    def test_runtime_contract(self):
        code=(ROOT/'Assets/Scripts/World/GroundMicroDetail.cs').read_text()
        for token in ('Resources.LoadAll<GameObject>("SoilAggregates")','list.Count!=24','VertexBudget=60000','Soil(p,n,tangent,side,lod,random)','TryLandscapeGround(wx,wz'):
            self.assertIn(token,code)
        shader=(ROOT/'Assets/Resources/GroundClutter.shader').read_text()
        self.assertIn('soil.a',shader)
        self.assertIn('relief.a',shader)
if __name__=='__main__': unittest.main()
