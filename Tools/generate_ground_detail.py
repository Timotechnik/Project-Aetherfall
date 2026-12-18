"""Bake a seamless four-channel terrain relief tile using only the Python standard library."""
from array import array
from math import exp, pi, sin, sqrt
from pathlib import Path
import random
import struct
import zlib

size = 1024


def periodic_noise(radius, seed):
    cells = min(size, max(8, round(size / max(radius, .45))))
    rng = random.Random(92173 + seed)
    lattice = array("f", (rng.uniform(-1, 1) for _ in range(cells * cells)))
    values = array("f")
    x_coordinates = []
    for x in range(size):
        value = x * cells / size
        first = int(value)
        fraction = value - first
        fraction = fraction * fraction * (3 - 2 * fraction)
        x_coordinates.append((first % cells, (first + 1) % cells, fraction))

    for y in range(size):
        value = y * cells / size
        first = int(value)
        fraction = value - first
        fraction = fraction * fraction * (3 - 2 * fraction)
        row_a = (first % cells) * cells
        row_b = ((first + 1) % cells) * cells
        for x0, x1, tx in x_coordinates:
            a = lattice[row_a + x0] * (1 - tx) + lattice[row_a + x1] * tx
            b = lattice[row_b + x0] * (1 - tx) + lattice[row_b + x1] * tx
            values.append(a * (1 - fraction) + b * fraction)

    mean = sum(values) / len(values)
    deviation = sqrt(sum((value - mean) ** 2 for value in values) / len(values))
    return array("f", ((value - mean) / max(deviation, 1e-6) for value in values))


def png_chunk(kind, data):
    return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xffffffff)


fields = {
    "warp": periodic_noise(22, 0),
    "earth_broad": periodic_noise(4, 1),
    "earth_fine": periodic_noise(.7, 2),
    "earth_rock": periodic_noise(3, 3),
    "earth_clumps": periodic_noise(14, 12),
    "sand_clusters": periodic_noise(9, 13),
    "sand_broad": periodic_noise(.55, 4),
    "sand_fine": periodic_noise(.12, 5),
    "grass_broad": periodic_noise(6, 6),
    "grass_fine": periodic_noise(.38, 7),
    "rock_joint": periodic_noise(13, 8),
    "rock_joint_fine": periodic_noise(4, 9),
    "rock_broad": periodic_noise(6, 10),
    "rock_fine": periodic_noise(1, 11),
}
pixels = bytearray(size * size * 4)
for y in range(size):
    v = y / size
    for x in range(size):
        u = x / size
        index = y * size + x
        warp = fields["warp"][index]
        broad = fields["earth_broad"][index]
        earth = (.43 + .085 * broad + .055 * fields["earth_fine"][index]
                 + .16 * max(0, fields["earth_rock"][index] - .8)
                 + .07 * fields["earth_clumps"][index])
        sand = (.50 + .065 * sin(2 * pi * (5 * v + 2 * u) + 1.15 * warp)
                + .035 * sin(2 * pi * (3 * u - v) + .8 * warp)
                + .045 * fields["sand_broad"][index] + .03 * fields["sand_fine"][index]
                + .035 * fields["sand_clusters"][index])
        blade = max(0, sin(2 * pi * (31 * u + 11 * v) + warp * .8)) ** 5
        cross_blade = max(0, sin(2 * pi * (23 * v - 7 * u) + warp * .6)) ** 7
        grass = .35 + .075 * fields["grass_broad"][index] + .11 * blade + .06 * cross_blade + .035 * fields["grass_fine"][index]
        joint = fields["rock_joint"][index] + .18 * fields["rock_joint_fine"][index]
        joints = exp(-((joint / .16) ** 2))
        rock = (.56 + .10 * fields["rock_broad"][index] + .06 * fields["rock_fine"][index]
                - .30 * joints + .06 * sin(2 * pi * (4 * u + 7 * v) + warp))
        for channel, relief in enumerate((earth, sand, grass, rock)):
            pixels[index * 4 + channel] = round(max(0, min(1, relief)) * 255)
        # Alpha stores rock relief, not opacity. Preserve the fourth channel.

stride = size * 4
scanlines = b"".join(b"\0" + pixels[y * stride:(y + 1) * stride] for y in range(size))
header = b"\x89PNG\r\n\x1a\n"
header += png_chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0))
header += png_chunk(b"IDAT", zlib.compress(scanlines, 9))
header += png_chunk(b"IEND", b"")
output = Path(__file__).resolve().parents[1] / "Assets/Resources/GroundDetail.png"
assert all(max(pixels[channel::4])-min(pixels[channel::4])>32 for channel in range(4)), "Collapsed relief channel"
output.write_bytes(header)
print(f"Generated {size}x{size} four-channel ground relief: {output}")
