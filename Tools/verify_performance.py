#!/usr/bin/env python3
"""Check terrain and distance optimizations without running a Unity export."""

from collections import Counter
import math
from pathlib import Path
import random

from verify_campaign import campaign_content


def atlas_routes(sites):
    routes = []
    for line in (Path(__file__).resolve().parents[1] / "Assets/Resources/WorldAtlas.txt").read_text().splitlines():
        if line.startswith("R|"):
            _, first, start, last, end = line.split("|")
            a, b = sites[int(first), start], sites[int(last), end]
            routes.append((a[1], a[2], b[1], b[2]))
    return routes


def capped_clearance(x, z, route):
    ax, az, bx, bz = route
    dx, dz = bx - ax, bz - az
    t = min(1.0, max(0.0, ((x - ax) * dx + (z - az) * dz) / (dx * dx + dz * dz)))
    return min(1.0, max(0.0, (math.hypot(x - ax - t * dx, z - az - t * dz) - 26) / 34))


def in_route_bounds(x, z, route):
    ax, az, bx, bz = route
    return min(ax, bx) - 60 <= x <= max(ax, bx) + 60 and min(az, bz) - 60 <= z <= max(az, bz) + 60


def check_clearance(routes):
    old_projections, new_projections = 0, 0
    for row in range(121):
        for column in range(161):
            x, z = -1150 + 15 * column, -850 + 15 * row
            old = min(capped_clearance(x, z, route) for route in routes)
            old_projections += len(routes)
            near = [route for route in routes if in_route_bounds(x, z, route)]
            new = min((capped_clearance(x, z, route) for route in near), default=1.0)
            new_projections += len(near)
            assert abs(old - new) < 1e-10, (x, z, old, new)
    assert new_projections < old_projections // 4
    return old_projections, new_projections


def check_tiles():
    for columns, rows, size in ((160,120,40),(320,240,80)):
        cells = Counter(
        (tile_x + x, tile_z + z)
        for tile_z in range(0, rows, size)
        for tile_x in range(0, columns, size)
        for z in range(size)
        for x in range(size)
        )
        assert len(cells) == columns * rows and max(cells.values()) == 1
        assert min(cells) == (0, 0) and max(cells) == (columns-1, rows-1)
    return 12, 2 * 160 * 120, 2 * 320 * 240


def check_zone_cache(sites):
    points = [(row[1], row[2]) for row in sites.values()]
    random_source = random.Random(1907)

    def closest(x, z):
        return sorted((math.hypot(x - px, z - pz), index) for index, (px, pz) in enumerate(points))

    for _ in range(3000):
        x, z = random_source.uniform(-1150, 1250), random_source.uniform(-850, 950)
        ranked = closest(x, z)
        radius = (ranked[1][0] - ranked[0][0]) * .49
        direction = random_source.uniform(0, 2 * math.pi)
        moved = closest(x + radius * math.cos(direction), z + radius * math.sin(direction))
        assert moved[0][1] == ranked[0][1]


if __name__ == "__main__":
    _, registered_sites, _ = campaign_content()
    before, after = check_clearance(atlas_routes(registered_sites))
    tiles, triangles, normal_triangles = check_tiles()
    check_zone_cache(registered_sites)
    print(f"Geländeraster: {tiles} Kacheln, {triangles} Legacy- / {normal_triangles} Standard-Dreiecke, lückenlose Zellabdeckung.")
    print(f"Routenprojektionen im Rastermodell: {before:,} → {after:,} bei identischer Freihaltezone.")
    print("Zonen-Cache: 3.000 kontrollierte Positionswechsel. Statische Datenprüfung, kein FPS-Messwert.")
