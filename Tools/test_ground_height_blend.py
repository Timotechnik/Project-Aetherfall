"""CPU reference regression for ground height blending; not a GPU test."""
import itertools
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
NAMES = ("soil", "sand", "grass", "forest", "mud", "gravel", "rock")


def blend(weights, heights):
    weights = list(weights)
    if sum(weights) < .0001:
        weights[0] = 1.0
    scores = [h * .19 + w if w > 0 else -2.0
              for w, h in zip(weights, heights)]
    maximum = max(scores)
    result = [w * max(0, min(1, (s - maximum + .22) / .22))
              for w, s in zip(weights, scores)]
    total = sum(result)
    if total < .0001:
        return [1.0] + [0.0] * 6
    return [w / total for w in result]


class GroundHeightBlendTests(unittest.TestCase):
    def test_shader_excludes_inactive_materials(self):
        shader = (ROOT / "Assets/Resources/GroundSurface.shader").read_text()
        for name in NAMES:
            self.assertIn(f"h_{name}=w_{name}>0.0h?w_{name}+pbr_{name}.a*.19h:-2.0h", shader)
            self.assertIn(f"w_{name}*=saturate((h_{name}-highest+.22h)/.22h)", shader)
        self.assertIn("rcp(max(pbrTotal,.0001h))", shader)

    def test_material_transfers_conserve_coverage(self):
        shader = (ROOT / "Assets/Resources/GroundSurface.shader").read_text()
        for statement in ("secondaryCoverage=saturate(secondaryTotal)",
                          "primaryScale=(1.0-secondaryCoverage)/max(primaryTotal,1e-6)",
                          "if(primaryTotal<1e-6)w_soil=1.0-secondaryCoverage"):
            self.assertIn(statement, shader)
        for base in itertools.product((0., .1, .5, 1.), repeat=7):
            primary = list(base[:4])
            secondary = list(base[4:])
            p, q = sum(primary), sum(secondary)
            coverage = min(1., q)
            primary = [w * (1.-coverage)/max(p, 1e-6) for w in primary]
            secondary = [w * coverage/max(q, 1e-6) for w in secondary]
            if p < 1e-6:
                primary[0] = 1.-coverage
            result = primary + secondary
            self.assertAlmostEqual(sum(result), 1.)
            self.assertGreaterEqual(min(result), 0.)

    def test_array_layer_order_matches_provider(self):
        shader = (ROOT / "Assets/Resources/GroundSurface.shader").read_text()
        provider = (ROOT / "Assets/Scripts/Campaign/GroundTextureArrays.cs").read_text()
        self.assertIn('Names={"' + '","'.join(NAMES) + '"}', provider)
        for index, name in enumerate(NAMES):
            self.assertIn(f"pbr_{name}=SAMPLE_GROUND(_GroundAlbedoArray,{index},pbrCoords);", shader)
            self.assertIn(f"map_{name}=SAMPLE_GROUND(_GroundMapsArray,{index},pbrCoords);", shader)

    def test_trace_material_cannot_displace_dominant_ground(self):
        for dominant in range(7):
            for trace in range(7):
                if dominant == trace:
                    continue
                weights = [0.] * 7
                heights = [0.] * 7
                weights[dominant] = .999
                weights[trace] = .001
                heights[trace] = 1.
                self.assertGreater(blend(weights, heights)[dominant], .99)

    def test_all_binary_masks_and_extreme_heights(self):
        for weights in itertools.product((0., 1.), repeat=7):
            for heights in itertools.product((.05, .95), repeat=7):
                result = blend(weights, heights)
                self.assertAlmostEqual(sum(result), 1.0)
                for i, weight in enumerate(result):
                    self.assertGreaterEqual(weight, 0)
                    if any(weights) and not weights[i]:
                        self.assertEqual(weight, 0)


if __name__ == "__main__":
    unittest.main()
