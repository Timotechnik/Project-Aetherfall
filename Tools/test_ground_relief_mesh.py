import tempfile
import unittest
from pathlib import Path
import numpy as np
from PIL import Image
from bake_ground_relief_mesh import export

class ReliefTest(unittest.TestCase):
    def test_metric_mesh(self):
        with tempfile.TemporaryDirectory() as tmp:
            src=Path(tmp)/"height.png"
            dst=Path(tmp)/"mesh.obj"
            Image.fromarray(np.arange(1024,dtype=np.uint16).reshape(32,32).astype(np.uint8)).save(src)
            export(src,dst,.045,32)
            lines=dst.read_text().splitlines()
            v=np.array([[float(x) for x in l.split()[1:]] for l in lines if l.startswith("v ")])
            f=np.array([[int(x.split("/")[0])-1 for x in l.split()[1:]] for l in lines if l.startswith("f ")])
            self.assertEqual(v.shape,(1089,3))
            self.assertEqual(f.shape,(2048,3))
            self.assertTrue(np.all(f>=0))
            self.assertTrue(np.all(f<len(v)))
            self.assertAlmostEqual(np.ptp(v[:,0]),2)
            self.assertAlmostEqual(np.ptp(v[:,2]),2)
            self.assertLessEqual(np.ptp(v[:,1]),.045001)
            grid=v.reshape(33,33,3)
            np.testing.assert_array_equal(grid[0,:,1],grid[-1,:,1])
            np.testing.assert_array_equal(grid[:,0,1],grid[:,-1,1])
            normals=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]])
            self.assertTrue(np.all(normals[:,1]>0))

if __name__=="__main__":
    unittest.main()
