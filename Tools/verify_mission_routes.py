"""Campaign placement and clearance model. Unity tests cover actual colliders."""
from math import dist, cos, sin, pi
from pathlib import Path
import re
from verify_campaign import campaign_content, require

scripts = Path(__file__).resolve().parents[1] / 'Assets/Scripts'
landmark = (scripts / 'Campaign/ChapterLandmark.cs').read_text()
placement = (scripts / 'Core/CheckpointPlacement.cs').read_text()


def numbers(line):
    return [float(v) for v in re.findall(r'(?<![A-Za-z])(-?\d+(?:\.\d+)?)f?\b', line)]


def check_platforms(source):
    lift, rail = [numbers(line) for line in source.splitlines() if 'CreateDeck(At(' in line]
    beam = numbers(next(line for line in source.splitlines() if 'Box("Kopfträger"' in line))
    standing = numbers(next(line for line in placement.splitlines() if 'const float StandingHeight' in line))[0]
    clearance = beam[1] - beam[4]/2 - (lift[4] + lift[7]/2)
    require(clearance >= standing + .2, 'Lastaufzug: zu wenig Kopffreiheit')
    require(lift[0] == lift[3] and lift[2] == lift[5] and lift[4] > lift[1], 'Schachtversatz')
    require(rail[1:3] == rail[4:6] and rail[3] > rail[0], 'Versorgungsgleis versetzt')
    for deck in (lift, rail):
        for fps in (15, 30, 60, 120):
            for start, end in ((deck[:3], deck[3:6]), (deck[3:6], deck[:3])):
                length = dist(start, end)
                require(length > 0, 'Plattformfahrweg darf nicht leer sein')
                step = (1.65 if deck is lift else 7) / fps
                travelled = 0
                for frame in range(12 * fps):
                    previous = travelled
                    travelled = min(length, travelled + step)
                    require(previous <= travelled <= length, 'Plattform überschreitet Fahrweg')
                    require(travelled - previous <= step + 1e-8, 'Plattform überschreitet Schrittweite')
                    if travelled == length:
                        break
                require(travelled == length, 'Plattformziel im Modell nicht erreicht')
                require(abs((frame + 1) / fps - length / (step * fps)) <= 1 / fps + 1e-8,
                        'Plattformfahrzeit außerhalb der Zeitschritt-Toleranz')
    return clearance


def check_sites():
    quests, sites, _ = campaign_content()
    defense = escort = waves = attackers = 0
    for mission, profile in quests.items():
        for index, (kind, site) in enumerate(profile['objectives']):
            if kind not in ('D','E'):
                continue
            name, x, z = sites[site]
            if name == 'Fundament von Sektor 09':
                x, z = x - 9, z - 7 + index
            else:
                x, z = x + (-7 if index % 2 == 0 else 7), z + index % 3 * 3 - 3
            if kind == 'E':
                escort += 1
                require(-1150 < x < 1250 and -850 < z - 17 < z + 17 < 950, mission)
                continue
            defense += 1
            main = mission.startswith('H')
            for wave in range(2 + (profile['chapter'] >= 3) if main else 1):
                waves += 1
                count = 3 if main and wave > 0 else 2
                attackers += count
                group = []
                for i in range(count):
                    angle = .78 * (wave + 1) + i * 2 * pi / count
                    point = (x + 10*cos(angle), z + 10*sin(angle))
                    require(-1150 < point[0] < 1250 and -850 < point[1] < 950, mission)
                    require(all(dist(p, point) >= 3 for p in group), mission)
                    group.append(point)
    require((defense, escort, waves, attackers) == (23,20,51,130), 'Einsatzumfang verändert')
    print(f'{defense} Verteidigungsziele, {waves} Wellen, {attackers} Angreifer, {escort} Begleitziele')


if __name__ == '__main__':
    check_sites()
    print(f'Kopffreiheit {check_platforms(landmark):.3f} m · 16 modellierte Plattformfahrten')
    print('Statisches Modell ohne Unity-Physik.')
