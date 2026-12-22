"""Numerical, format and repeatability coverage of the actual production baker."""
import unittest
import numpy as np
from bake_ground_materials import NAMES,material,noise
class GroundMaterials(unittest.TestCase):
    def test_nine_materials(self):
        results=[]
        for i,name in enumerate(NAMES):
            with self.subTest(name=name):
                a,b,h=material(256,i)
                self.assertEqual(a.shape,(256,256,4))
                self.assertEqual(b.shape,a.shape)
                self.assertTrue(np.isfinite(h).all())
                self.assertGreater(float(h.std()),.01)
                self.assertGreater(float(a[:,:,3].std()),.6)
                self.assertGreater(float(b[:,:,0].std()),.6)
                a2,b2,h2=material(256,i)
                np.testing.assert_array_equal(a,a2);np.testing.assert_array_equal(b,b2)
                np.testing.assert_array_equal(h,h2)
                results.append(a.tobytes())
        self.assertEqual(len(set(results)),9)
    def test_periodic_noise(self):
        a=noise(1024,24,55)
        self.assertLess(float(np.abs(a[:,0]-a[:,-1]).mean()),.06)
        self.assertLess(float(np.abs(a[0,:]-a[-1,:]).mean()),.06)
    def test_gradient_and_roughness(self):
        from bake_ground_materials import PROFILES,TILE
        for i in range(9):
            c,b,h=material(256,i)
            dx=(np.roll(h,-1,1)-np.roll(h,1,1))*PROFILES[i][2]*256/(2*TILE)
            dy=(np.roll(h,-1,0)-np.roll(h,1,0))*PROFILES[i][2]*256/(2*TILE)
            norm=np.sqrt(1+dx*dx+dy*dy)
            np.testing.assert_allclose(b[:,:,0]/255.,.5-.5*dx/norm,atol=.5/255+.00001)
            np.testing.assert_allclose(b[:,:,1]/255.,.5-.5*dy/norm,atol=.5/255+.00001)
            self.assertTrue((c[:,:,3]>0).all())
if __name__=="__main__":unittest.main()
