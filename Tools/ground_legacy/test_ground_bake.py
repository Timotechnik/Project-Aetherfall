import hashlib
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
import numpy as np
from PIL import Image

class GroundBakeTest(unittest.TestCase):
    def test_complete_export(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            out=root/"master"
            resources=root/"Resources"
            subprocess.run([sys.executable,str(Path(__file__).with_name("bake_ground_materials.py")),
                "--size","512","--atlas-size","512","--output",str(out),
                "--unity-resources",str(resources)],check=True)
            manifest=json.loads((out/"ground-bake-manifest.json").read_text())
            self.assertEqual(len(manifest),18)
            for name,info in manifest.items():
                self.assertEqual(hashlib.sha256((out/name).read_bytes()).hexdigest(),info["sha256"])
                with Image.open(out/name) as im:
                    self.assertEqual(list(im.size),info["dimensions"])
                    self.assertGreater(np.asarray(im).std(),0)
            for name in ("GroundBakedAlbedo.png","GroundBakedSurface.png"):
                self.assertEqual((out/name).read_bytes(),(resources/name).read_bytes())
                with Image.open(out/name) as im:
                    self.assertEqual(im.size,(2048,512))
            with Image.open(out/"GroundBakedSurface.png") as im:
                data=np.asarray(im)
                self.assertEqual(data.shape,(512,2048,4))
                for i in range(4):
                    strip=data[:,i*512:(i+1)*512]
                    self.assertGreater(np.ptp(strip[:,:,3]),32)
                    self.assertTrue(np.all(strip[:,:,2]>0))
                    np.testing.assert_array_equal(strip[:,:8],strip[:,-16:-8])
                    np.testing.assert_array_equal(strip[:,-8:],strip[:,8:16])

if __name__=="__main__":
    unittest.main()
