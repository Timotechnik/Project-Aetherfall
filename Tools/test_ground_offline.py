import tempfile
import unittest
from pathlib import Path
import numpy as np
from PIL import Image
import bake_ground_offline as ground

class GroundTests(unittest.TestCase):
    def test_profiles(self):
        ground.validate()

    def test_periodic_negative_coordinates(self):
        x = np.linspace(-2.17, 1.83, 91)[None, :]
        y = np.linspace(-1.39, 2.61, 73)[:, None]
        for c in range(len(ground.PROFILES)):
            np.testing.assert_allclose(ground.height(x,y,c),
                ground.height(x+3,y-2,c), atol=1e-8)

    def test_bake_and_verify(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            ground.bake(root, 128)
            ground.verify_outputs(root, 128)
            first = {p.name:p.read_bytes() for p in root.glob("*.png")}
            ground.bake(root, 128)
            self.assertEqual(first, {p.name:p.read_bytes() for p in root.glob("*.png")})
            target = root / "GroundSecondary.png"
            with Image.open(target) as im:
                pixels = np.array(im)
            pixels[:,:,0] = 255
            Image.fromarray(pixels).save(target)
            with self.assertRaises(ValueError):
                ground.verify_outputs(root,128)

    def test_wrong_resolution(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            ground.bake(root,64)
            with self.assertRaises(ValueError):
                ground.verify_outputs(root,128)

if __name__ == "__main__":
    unittest.main()
