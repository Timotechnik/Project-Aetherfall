"""Static combat budget from game data. Does not execute Unity physics or player input."""
import math
import re
from pathlib import Path

root = Path(__file__).resolve().parents[1] / "Assets"
player = root / "Scripts/Player"
weapon = (player / "WeaponSystem.cs").read_text()
supply = (player / "AmmoSupply.cs").read_text()
core = (root / "Scripts/AI/BossMonolithCore.cs").read_text()


def values(source, key):
    raw = re.search(rf"\b{key}\s*=\s*\{{([^}}]+)\}}", source)[1]
    result = [int(x.strip().rstrip("f")) for x in raw.split(",")]
    assert len(result) == 5
    return result


clips = values(weapon, "maxClipSize")
damage = values(weapon, "baseDamage")
caps = values(supply, "ReserveLimits")
boss = values(supply, "BossMinimum")
retry = values(supply, "RetryMinimum")
reward = values(supply, "Restock")
assert caps[1:] == values(weapon, "reserveAmmo")[1:]
assert all(0 < retry[i] <= boss[i] <= caps[i] and 0 < reward[i] <= caps[i] for i in range(1, 5))
cases = 0
for i in range(5):
    for loaded in range(clips[i] + 1):
        for reserve in range(caps[i] + 1):
            for floor in (retry[i], boss[i]):
                after = max(reserve, floor - loaded)
                assert reserve <= after <= caps[i] and after + loaded >= floor
                assert max(after, floor - loaded) == after
            cases += 1
hp = int(re.search(r"float maxHealth = (\d+)f", core)[1])
shield = int(re.search(r"float health = (\d+)f", core)[1])
formation_source = re.search(r"Vector3\[\]\[\] formations\s*=\s*\{([\s\S]*?)\n\s*\};", core)[1]
formations = re.findall(r"new\[\]\s*\{([^}]+)\}", formation_source)
shield_counts = [formation.count("new Vector3") for formation in formations]
assert shield_counts == [3, 3, 3]
count = shield_counts[0]
# Idealized direct hits only. Excludes drones, misses, reload time, blast falloff and upgrades.
shots = count * math.ceil(shield / damage[0]) + math.ceil(hp / damage[0])
budget = sum(n * d for n, d in zip(boss, damage))
assert budget >= hp + shield * count
print(f"{cases} magazine/reserve combinations, two retry floors (model only)")
print(f"Archon + shields: {hp + shield * count} HP, {budget} theoretical finite damage, {shots} pistol hits alone")
