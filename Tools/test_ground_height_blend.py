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
    result = [w * max(0, min(1, (s - maximum + .29) / .29))
              for w, s in zip(weights, scores)]
    total = sum(result)
    if total < .0001:
        return [1.0] + [0.0] * 6
    return [w / total for w in result]


class GroundHeightBlendTests(unittest.TestCase):
    def test_shader_excludes_inactive_materials(self):
        shader = (ROOT / "Assets/Resources/GroundSurface.shader").read_text()
        payload = (ROOT / "Tools/ground_integration/GroundSurface.shader").read_text()
        self.assertEqual(shader, payload)
        for name in NAMES:
            self.assertIn(f"{name}Weight > 0.0h ? {name}.a", shader)
        self.assertRegex(shader, r"if\s*\(totalWeight\s*<\s*\.0001h\)")

    def test_material_transfers_conserve_coverage(self):
        def smooth(a, b, x):
            t = max(0., min(1., (x-a)/(b-a)))
            return t*t*(3.-2.*t)
        shader = (ROOT / "Assets/Resources/GroundSurface.shader").read_text()
        for statement in ("grassWeight -= forestWeight;", "soilWeight -= mudWeight;",
                          "rockWeight -= gravelWeight;", "soilWeight -= soilGravelWeight;",
                          "gravelWeight += soilGravelWeight;"):
            self.assertIn(statement, shader)
        for base in itertools.product((0., .1, .5, 1.), repeat=4):
            for step in range(101):
                wet = step / 100.
                soil, sand, grass, rock = base
                forest = grass * smooth(.57, .88, wet) * .68
                grass -= forest
                mud = soil * smooth(.56, .86, wet) * .72
                soil -= mud
                gravel = rock * (1.-smooth(.35, .77, wet)) * .38
                rock -= gravel
                transfer = soil * (1.-smooth(.31, .68, wet)) * .08
                soil -= transfer
                gravel += transfer
                result = (soil, sand, grass, forest, mud, gravel, rock)
                self.assertAlmostEqual(sum(result), sum(base))
                self.assertGreaterEqual(min(result), 0.)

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
