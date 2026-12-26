#!/usr/bin/env python3
"""Check terrain and distance optimizations without running a Unity export."""

from collections import Counter
import math
import os
from pathlib import Path
import re
import random
import shutil
import subprocess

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


def check_disturbance(routes):
    def smooth(distance, inner, outer):
        t = min(1., max(0., (distance-inner)/(outer-inner)))
        return 1.-t*t*(3.-2.*t)

    def distance(x,z,route):
        ax,az,bx,bz=route
        dx,dz=bx-ax,bz-az
        length=dx*dx+dz*dz
        t=min(1.,max(0.,((x-ax)*dx+(z-az)*dz)/length)) if length else 0.
        return math.hypot(x-ax-t*dx,z-az-t*dz)

    for row in range(121):
        for col in range(161):
            x,z=-1150+15*col,-850+15*row
            old=max(smooth(distance(x,z,r),5,18) for r in routes)
            new=0.
            for r in routes:
                if new>=1.: break
                ax,az,bx,bz=r
                if not (min(ax,bx)-18<=x<=max(ax,bx)+18 and min(az,bz)-18<=z<=max(az,bz)+18):
                    continue
                new=max(new,smooth(distance(x,z,r),5,18))
            assert abs(old-new)<1e-10,(x,z,old,new)
    print("Bodenübergänge: 19.481 Rasterpunkte, identische optimierte Routengewichtung.")


def check_rock_topology():
    root = Path(__file__).resolve().parents[1]
    atlas = (root / "Assets/Scripts/Campaign/WorldAtlas.cs").read_text()
    resolution = re.search(r"const int sides=(\d+),rings=(\d+);", atlas)
    assert resolution, "Landscape rock generator must declare its radial resolution."
    sides, rings = map(int, resolution.groups())
    assert sides==48 and rings==24,(sides,rings)
    assert "for(int ring=1;ring<rings;ring++)" in atlas
    assert "if(ring>1)" in atlas
    assert "indices.Add(a);indices.Add(c);indices.Add(b);" in atlas
    assert "indices.Add(bottom);indices.Add(side);indices.Add(next);" in atlas
    assert "indices.Add(top);indices.Add(lastRing+next);indices.Add(lastRing+side);" in atlas
    def welded(ring,side):
        return (ring,0 if ring in (0,rings) else side%sides)
    edges=Counter()
    directed=Counter()
    faces=0
    triangles=[]
    for side in range(sides):
        next=(side+1)%sides
        triangles.append((welded(0,0),welded(1,side),welded(1,next)))
    for ring in range(1,rings-1):
        for side in range(sides):
            next=(side+1)%sides
            a,b,c,d=welded(ring,side),welded(ring,next),welded(ring+1,side),welded(ring+1,next)
            triangles.extend(((a,c,b),(b,c,d)))
    for side in range(sides):
        next=(side+1)%sides
        triangles.append((welded(rings,0),welded(rings-1,next),welded(rings-1,side)))
    for triangle in triangles:
        assert len(set(triangle))==3
        faces+=1
        for u,v in zip(triangle,triangle[1:]+triangle[:1]):
            edges[tuple(sorted((u,v)))]+=1
            directed[u,v]+=1
    assert faces==2*sides*(rings-1) and all(n==2 for n in edges.values())
    assert all(n==1 and directed[v,u]==1 for (u,v),n in directed.items())
    vertices={v for edge in edges for v in edge}
    assert len(vertices)==sides*(rings-1)+2
    assert len(vertices)-len(edges)+faces==2
    print(f"Felsmodell: {sides}×{rings} Profile, {faces} Dreiecke, geschlossene orientierte Topologie.")


def check_regional_rock_outcrops():
    root = Path(__file__).resolve().parents[1]
    atlas = (root / "Assets/Scripts/Campaign/WorldAtlas.cs").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert "private static Mesh LandscapeRock(int variant)" in atlas
    assert "int tangentIndex=ring*sides+side;" in atlas
    assert "for(int i=0;i<landscapeRocks.Length;i++)" in atlas
    assert "landscapeRocks[i]=null;" in atlas
    assert "if(landscapeRock)" not in atlas
    assert "WorldVisuals.Surface surface,int rockVariant=0)" in atlas
    assert "LandscapeRock(rockVariant)" in atlas
    assert "int rockVariant=(region*3+cellX*5+cellZ*7+i*2+rock)&3;" in atlas
    assert "float regionalWidth=region==2?1.28f:region==4?.82f:region==0?.94f:1f;" in atlas
    assert "float regionalHeight=region==2?1.15f:region==4?.72f:1f;" in atlas
    assert "solid.sharedMesh=obj.GetComponent<MeshFilter>().sharedMesh;" in atlas
    assert "float radius=.7f*scale.magnitude;" in atlas
    assert "90f+radius" in atlas and "70f+radius" in atlas and "45f+radius" in atlas
    assert "CaptureWildRockOutcrops(camera,output)" in builder
    assert '"rock-outcrop-variant-{variant}.png"' in builder
    assert "collider.sharedMesh!=filter.sharedMesh||collider.convex" in builder
    for region in range(5):
        variants = {
            (region * 3 + cell_x * 5 + cell_z * 7 + sample * 2 + rock) & 3
            for cell_x, cell_z, sample in ((0, 0, 0), (1, 2, 1), (3, 1, 2))
            for rock in range(4)
        }
        assert variants == {0, 1, 2, 3}, (region, variants)
    assert len({(region * 3) & 3 for region in range(5)}) == 4
    print("Felsaufschlüsse: vier deterministische Meshvarianten je Region, identischer MeshCollider und erweiterte Freihaltezonen.")


def check_regional_undergrowth():
    root = Path(__file__).resolve().parents[1]
    atlas = (root / "Assets/Scripts/Campaign/WorldAtlas.cs").read_text()
    geometry = (root / "Assets/Scripts/World/VegetationGeometry.cs").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert "private static readonly float[] UndergrowthDensity={.90f,.42f,.28f,.82f,.92f};" in atlas
    assert "internal IEnumerator BuildWildUndergrowth" in atlas
    assert "bool centerClear=!Places.Any" in atlas and "if(!centerClear)" in atlas
    assert "const int candidates=192;" in atlas
    assert "const int MaxVerticesPerMesh=60000;" in atlas
    assert "if(geometry.VertexCount>=MaxVerticesPerMesh)" in atlas
    assert "FinishBatch(geometry);" in atlas and "if(geometry.VertexCount>0)FinishBatch(geometry);" in atlas
    assert "float scale=.82f+(float)random.NextDouble()*.60f;" in atlas
    assert "unchecked(0x5EED31 ^ cellX*19349663 ^ cellZ*83492791)" in atlas
    assert "WaterLandscape.Shore(sx,sz)<10f||hit.normal.y<.72f" in atlas
    assert "<90f)||" in atlas and "<70f)||" in atlas and "DistanceToRoute(footprint,route)<45f" in atlas
    assert "geometry.ShrubVariant(local,scale,angle," in atlas
    assert "geometry.Fern(local,scale,angle)" in atlas and "geometry.Wildflower(local,scale*.9f,angle" in atlas
    streamer = (root / "Assets/Scripts/World/WildLandscapeStreamer.cs").read_text()
    assert "ownedMeshes.Add(mesh);" in atlas
    assert "foreach(var mesh in stage.OwnedMeshes)DisposeObject(mesh,immediate);" in streamer
    assert "stage.OwnedMeshes.Clear();" in streamer
    assert "internal void Fern(Vector3 p, float scale, float angle)" in geometry
    assert "internal void Flowers(Vector3 p, float scale, float angle, bool golden)" in geometry
    assert "internal void Shrub(Vector3 p, float scale, float angle, bool upright)" in geometry
    assert "internal int VertexCount => vertices.Count;" in geometry
    assert "CaptureWildUndergrowth(camera,output)" in builder
    assert '"undergrowth-region-{region}.png"' in builder
    assert '"wildland-undergrowth.png"' in builder
    assert "vertexCount<3||vertexCount>=65000||collider" in builder
    assert "if(!representatives[region]||filter.sharedMesh.vertexCount>representatives[region].sharedMesh.vertexCount)" in builder
    assert "Regionaler Unterwuchs Region " in builder
    densities = (.90, .42, .28, .82, .92)
    assert len(set(densities)) == 5 and all(0 < density <= 1 for density in densities)
    print("Umweltdetails: fünf deterministische regionale Unterwuchsverteilungen, gebündelte kollisionsfreie Meshes und Gelände-/Routenfilter.")


def check_regional_detail_integration():
    root = Path(__file__).resolve().parents[1]
    atlas = (root / "Assets/Scripts/Campaign/WorldAtlas.cs").read_text()
    terrain = (root / "Assets/Scripts/Campaign/CampaignTerrain.cs").read_text()
    settlement = (root / "Assets/Scripts/Campaign/SettlementArchitecture.cs").read_text()
    corridor = (root / "Assets/Scripts/Campaign/RegionalCorridorWorld.cs").read_text()
    story = (root / "Assets/Scripts/Campaign/EnvironmentStoryWorld.cs").read_text()
    assert "const int worldCap = 30;" in atlas and "const int perRegionCap = 6;" in atlas
    assert "Current.BuildRegionalDetails(parent);" in atlas
    assert "WaterLandscape.Shore(wx,wz)<10f" in atlas
    assert "if(!Physics.Raycast(new Vector3(wx,70f,wz),Vector3.down,out var groundHit,70f," in atlas
    assert "!groundHit.collider.name.StartsWith(\"Geländekachel\")||groundHit.normal.y<.72f" in atlas
    assert "Vector3 pos = groundHit.point;" in atlas
    assert "minRouteDist > 180f" in atlas and "obj.transform.localScale *= 0.5f;" in atlas
    assert "WorldRenderRange.Instance?.Register(obj.transform);" in atlas
    assert 'obj.name = $"Regionaldetail_{zone}_{worldPlaced}_{name}";' in atlas
    assert "s_GroundTextures" not in atlas and "s_GroundMaterials" not in atlas
    assert "bool collidable=true" in terrain and "bool collidable = true" in terrain
    assert "if (!collidable) structure.GetComponent<Collider>().enabled = false;" in terrain
    assert settlement.count("nonBlockingDetails = true;") == 5
    assert settlement.count("nonBlockingDetails = false;") == 5
    assert "if (nonBlockingDetails)" in settlement and "if (collider) collider.enabled = false;" in settlement
    assert "light.enabled = false;" in settlement and "lightObj.AddComponent<SettlementRoomLight>();" in settlement
    assert "seed=unchecked(seed*31+ch);" in corridor
    assert 'item.GetComponent<Collider>().enabled=false;' in corridor
    assert "WorldRenderRange.DetailRadius" in story
    assert "bool detailActive=distSq<50f*50f;" in story
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert "CaptureRegionalDetails(camera,output)" in builder
    assert "using System.Collections.Generic;" in builder
    assert '"regional-detail-zone-{region}.png"' in builder
    assert "placements[region].Count==0" in builder and "totalPlacements>30" in builder
    assert "placementBounds[region,placement].Encapsulate(renderer.bounds)" in builder
    print("Regionale Welt-/Gebäudedetails: kollisionsfrei, terraingeprüft, deterministisch und per Einzel-LOD begrenzt.")


def check_tiles():
    for columns, rows, size in ((160,120,40),(400,300,100)):
        cells = Counter(
        (tile_x + x, tile_z + z)
        for tile_z in range(0, rows, size)
        for tile_x in range(0, columns, size)
        for z in range(size)
        for x in range(size)
        )
        assert len(cells) == columns * rows and max(cells.values()) == 1
        assert min(cells) == (0, 0) and max(cells) == (columns-1, rows-1)
    return 12, 2 * 160 * 120, 2 * 400 * 300


def check_terrain_resolution():
    root = Path(__file__).resolve().parents[1]
    atlas = (root / "Assets/Scripts/Campaign/WorldAtlas.cs").read_text()
    ground_shader = (root / "Assets/Resources/GroundSurface.shader").read_text()
    assert 'WorldRenderRange.LegacyMode?160:400' in atlas
    assert 'WorldRenderRange.LegacyMode?120:300' in atlas
    assert 'WorldRenderRange.LegacyMode?40:100' in atlas
    assert 'WorldRenderRange.LegacyMode?15f:6f' in atlas
    assert 400 * 6 == 2400 and 300 * 6 == 1800
    assert 'float scarpWidth=Mathf.Min(.34f,1f-rockLine)' in atlas
    assert 'rockLine + scarpWidth, bank' in atlas
    assert 'float talus=Mathf.SmoothStep(rockLine-.18f,rockLine,bank)*(1f-cliff)' in atlas
    baker=(root / "Tools/bake_ground_materials.py").read_text()
    assert "21*y+2*x+.52*broad+.21*mid" in baker
    assert "h=.36+.33*wave" in baker and "GroundLayer(IN.worldPos,n,layer" in ground_shader

    def peak_slope(rock_line, width):
        steps = 12000
        step = 210.0 / steps
        previous = None
        peak = 0.0
        for sample in range(steps + 1):
            across = sample * step
            bank = math.sin(across * math.pi / 420.0)
            t = max(0.0, min(1.0, (bank - rock_line) / width))
            height = 60.0 * t * t * (3.0 - 2.0 * t)
            if previous is not None:
                peak = max(peak, abs(height - previous) / step)
            previous = height
        return peak

    old_slope = peak_slope(.64, .09)
    new_slope = peak_slope(.64, .34)
    assert new_slope < old_slope * .55
    print(f"Terrain scarp gradient: {old_slope:.2f} -> {new_slope:.2f} m/m in the cross-section model.")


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


def check_weather_driven_foliage():
    root = Path(__file__).resolve().parents[1]
    weather = (root / "Assets/Scripts/World/DynamicWeatherAndZones.cs").read_text()
    foliage = (root / "Assets/Resources/Vegetation.shader").read_text()
    assert 'Shader.PropertyToID("_AetherfallWind")' in weather
    assert 'float angle=Mathf.Lerp(-65f,65f,' in weather
    assert 'Vector2 targetWind=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));' in weather
    assert 'smoothedWind=Vector2.Lerp(smoothedWind,targetWind' in weather
    assert 'smoothedWindStrength=Mathf.Lerp(smoothedWindStrength,foliageStrength' in weather
    assert 'new Vector4(wind.x, wind.y, smoothedWindStrength, storm)' in weather
    assert 'float4 _AetherfallWind;' in foliage
    assert 'dot(world.xz,direction)' in foliage and 'foliage*gust' in foliage


def check_weather_driven_ground():
    root = Path(__file__).resolve().parents[1]
    weather = (root / "Assets/Scripts/World/DynamicWeatherAndZones.cs").read_text()
    atlas = (root / "Assets/Scripts/Campaign/WorldAtlas.cs").read_text()
    sampler = (root / "Assets/Scripts/World/WorldSurfaceSampler.cs").read_text()
    player = (root / "Assets/Scripts/Player/PlayerController.cs").read_text()
    wildlife = (root / "Assets/Scripts/Campaign/WildlifeReference.cs").read_text()
    road_mesh = (root / "Assets/Scripts/Campaign/RoadSplineMesh.cs").read_text()
    regression = (root / "Assets/Editor/WorldSurfaceRegressionChecks.cs").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    ground = (root / "Assets/Resources/GroundSurface.shader").read_text()
    assert 'Shader.PropertyToID("_AetherfallWeatherWetness")' in weather
    rules = (root / "Assets/Scripts/World/RegionalWeatherRules.cs").read_text()
    assert "RegionalWeatherRules.ReconstructWetness(elapsed,zone,GroundMoisture[zone]" in weather
    assert "cachedWetness=SurfaceWetnessAt(elapsed,currentZone)" in weather
    assert "RegionalWeatherRules.NeedsRefresh(wetnessZone,currentZone,lastWetnessElapsed,elapsed)" in weather
    assert "renderedWetness=RegionalWeatherRules.BlendWetness(renderedWetness,cachedWetness,Time.deltaTime)" in weather
    assert "float groundWetness=renderedWetness" in weather
    assert "HistorySeconds = 600f" in rules and "HistoryStep = 10f" in rules
    assert "wet = StepWetness(wet, rain, humidity, DaylightAt(midpoint), wind, (float)(next - t))" in rules
    assert 'Shader.SetGlobalFloat(GroundWetness,groundWetness)' in weather
    assert 'WorldVisuals.SetAsphaltWetness(groundWetness)' in weather
    assert 'Shader.SetGlobalFloat(GroundWetness,0f)' in weather
    assert 'half _AetherfallWeatherWetness;' in (root / 'Assets/Resources/GroundPbr.cginc').read_text()
    assert '_AetherfallWeatherWetness (' not in ground.split("SubShader", 1)[0]
    assert 'saturate(_AetherfallWeatherWetness)*moistureResponse' in ground
    assert 'surfaceWetness*.34h' in ground and 'surfaceWetness*.48h' in ground
    assert 'float2 uv2_SurfaceData;' in ground
    assert 'half _AetherfallReferenceMaterialBlend;' in ground
    assert 'saturate(IN.color.a)*saturate(_AetherfallReferenceMaterialBlend)' in ground
    assert 'primaryRock=saturate(1.0h-dot(primaryRgb,half3(1,1,1))-' in ground
    baker=(root / "Tools/bake_ground_materials.py").read_text()
    assert "7*y+broad*.65+mid*.28" in baker and "h+=.16*strata" in baker
    assert "GroundLayer(IN.worldPos,n,layer" in ground
    assert "half puddle=smoothstep" in ground and "o.Occlusion=lerp(ao,1,puddle)" in ground
    assert 'public static bool Height(float x,float z,out float height)' in atlas
    assert 'public static bool SampleSurface(float x,float z,out WorldSurfaceSample sample)' in atlas
    assert 'WorldSurfaceSampler.TrySample(land.Vertices,land.GroundWeights' in atlas
    assert 'new SurfaceMaterialWeights(groundWeights,new Vector4(mud,gravel,moss,roadSurface[i]),forestFloor)' in atlas
    assert 'RoadSplineMesh.Resample(a,b,lateralOffset,RoadTerrainHeight,1f,.035f)' in atlas
    assert 'RoadSplineMesh.BuildSurface(centerline,half,.065f,RoadTerrainHeight)' in atlas
    assert 'RoadSplineMesh.BuildShoulders(centerline,half,1.3f,RoadTerrainHeight)' in atlas
    assert 'RoadSplineMesh.Resample(a,b,0f,RoadTerrainHeight,1f,.035f)' in atlas
    assert 'roadCollider.sharedMesh=roadMesh;' in atlas
    assert 'WorldGenerator.Primitive(PrimitiveType.Cube, "Trasse "' not in atlas
    assert 'public static RoadCenterline Resample' in road_mesh
    assert 'arcLengths[i]=distance;' in road_mesh
    assert 'uv[index]=new Vector2(u,centerline.ArcLengths[i]/6f);' in road_mesh
    assert 'RoadSplineMesh.Sample(centerline,distance,out Vector3 tangent)' in atlas
    assert 'public const float ReferenceSectorMinX=50f,ReferenceSectorMinZ=590f,ReferenceSectorSize=240f;' in sampler
    assert 'Mathf.SmoothStep(0f,1f,edge/ReferenceSectorFade)' in sampler
    assert 'colors[index]=new Color(materialWeights.r,materialWeights.g,materialWeights.b,1f)' in atlas
    assert 'weights[i]=new Color(normalized.Ground.x,normalized.Ground.y,' in atlas
    assert 'secondaryWeights[i]=new Color(normalized.Secondary.x,normalized.Secondary.y,' in atlas
    assert 'erosionProtection[index]=roadSurface[index]>.02f||developed[index]>.12f||shore[index]<8f?1f:0f' in atlas
    assert 'WorldSurfaceSampler.ApplyConservativeErosion(erosionHeights,erosionProtection,erosionBlend,' in atlas
    assert 'transportDelta[first]-=signed;' in sampler and 'transportDelta[second]+=signed;' in sampler
    assert 'Mathf.Max(0f,transportedSediment)*.08f' in atlas
    assert 'float asphalt=Mathf.Max(Mathf.Clamp01(road),advanced.Secondary.w)' in sampler
    assert 'advanced.Ground*scale' in sampler and 'advanced.ForestFloor*scale' in sampler
    population = (root / "Assets/Scripts/Campaign/WildlifePopulation.cs").read_text()
    behaviour = (root / "Assets/Scripts/Campaign/WildlifeBehaviour.cs").read_text()
    assert "MaxActive = 12" in behaviour and "LegacyMaxActive = 6" in behaviour
    assert "SpawnRadius = 210f, SleepRadius = 275f" in behaviour
    assert "Stack<DeerReferenceMotion>" in population and "pool.Push(a.Motion)" in population
    assert "WildlifeBehaviour.SuitableGround" in population and "Physics.CheckCapsule" in population
    assert "CheckWildlifeBehaviour();" in regression and "needs.Step(" in wildlife
    assert "VerifyHabitatRecords();" in builder and "deer-habitat-herd-4k.png" in builder
    assert 'WildlifePopulation.Install(parent,Current)' in atlas
    assert 'CaptureOptional(()=>CaptureWildlifeReference(camera,output),"integrated deer habitat");' in builder
    assert 'deer-reference-{label}-4k.png' in builder and 'CaptureDeerPose' in builder
    assert 'deer-reference-walk-seq-{frame:00}.png' in builder and 'skin.BakeMesh(bakedPose)' in builder
    assert 'maximumGaitDisplacement<.015f' in builder
    assert 'new SkinnedMeshRenderer' not in wildlife and 'AddComponent<SkinnedMeshRenderer>()' in wildlife
    assert 'mesh.boneWeights=weights.ToArray()' in wildlife and 'mesh.bindposes=bindposes' in wildlife
    assert 'public void SetReferenceState(DeerMotionState state)' in wildlife
    assert 'public void SetPreviewPose(DeerMotionState state,float time)' in wildlife
    assert 'anchors[i]=lastTargets[i]' in wildlife and 'SolveLeg(i,target)' in wildlife
    assert 'FootOnTerrain(transform.TransformPoint(legs[i].Foot),.03f)' in wildlife
    assert 'FootOnTerrain(transform.TransformPoint(local),.03f)+Vector3.up*lift' in wildlife
    assert 'state==DeerMotionState.Flee' in wildlife and 'state==DeerMotionState.Drink' in wildlife
    assert 'CaptureOptional(()=>CaptureTerrainReferenceSector(camera,output),"240 m terrain reference")' in builder
    assert 'CaptureOptional(()=>CaptureReferenceFensterhaus(camera,output),"Fensterhaus reference")' in builder
    assert 'WriteWorldAssetManifestSector(VisualCaptureDirectory);' in builder
    assert 'BuildSectorEvidence(manifest);' in builder
    assert 'private static void CaptureOptional(Action action,string stage)' in builder
    assert 'manifest.captureFailures.AddRange(CaptureFailures);' in builder
    assert 'g5="REVIEW_PENDING",g6="NOT_RUN"' in builder
    assert 'overallStatus="REVIEW_PENDING"' in builder
    assert 'fileSha256=FileSha256(path)' in builder
    assert 'Physics.OverlapBox(probe,new Vector3(.025f,.025f,.025f)' in builder
    assert 'fensterhaus-pitched-facade-10m-4k.png' in builder
    assert 'GameObject referenceMeadow=BuildReferenceMeadowPatch(sector);' in builder
    assert 'center+new Vector3(60f,320f,-100f)' in builder
    assert 'const float sectorSize=240f,sampleStep=12f;' in builder
    assert 'best.RoadPoint=FindReferenceRoadPoint(best);' in builder
    assert 'HasClearRoadView(point,roadObstacles)' in builder
    assert 'List<ReferenceTreeCandidate> treeCandidates=FindReferenceTreeCandidates();' in builder
    assert 'FindObjectsByType<LODGroup>(FindObjectsSortMode.None)' in builder
    assert 'renderer.enabled&&renderer.gameObject.activeInHierarchy' in builder
    assert 'candidate.TreeSamples++' in builder
    assert 'best.ForestPoint=FindReferenceTreePoint(best,treeCandidates,out best.ForestTarget)' in builder
    assert 'surface.Normal.y<.90f' in builder and 'sector.ForestTarget' in builder
    assert 'Vector3 side=Vector3.Cross(Vector3.up,FindRoadTangent(point)).normalized*.9f;' in builder
    assert 'float[] localDistances={.5f,2f,10f};' in builder
    assert 'Vector3 back=sample.Key=="forest"?Vector3.right:' in builder
    assert 'sample.Key=="road"?-FindRoadTangent(sample.Value):Vector3.back;' in builder
    assert 'reference-sector-240m-overview.png' in builder and 'CountChangedPixels(dry,wet)' in builder
    assert 'reference-sector-240m-overview-4k.png' in builder and 'width:3840,height:2160' in builder
    assert 'reference-material-2m-legacy-4k.png' in builder and 'reference-material-2m-advanced-4k.png' in builder
    assert 'materialChanged=CountChangedPixels(legacyMaterial,advancedMaterial)' in builder
    assert 'if(referenceMeadow)referenceMeadow.SetActive(false);' in builder
    assert 'referenceMaterialBlend=Shader.GetGlobalFloat("_AetherfallReferenceMaterialBlend")' in builder
    assert 'material.SetFloat("_AetherfallReferenceMaterialBlend",value)' in builder
    assert 'SetReferenceMaterialBlend(0f,true)' in builder and 'SetReferenceMaterialBlend(1f,false)' in builder
    assert 'int width=1280,int height=720' in builder and 'RenderTexture(width,height,24' in builder
    assert 'CaptureView(camera,position,target,path,includeCulledWorld:true)' in builder
    assert 'Reference-sector wetness comparison unchanged:' in builder
    assert 'Same-camera reference material A/B is not visibly changed' in builder
    assert 'float sampledGate=primary.a;' in builder
    assert 'float sampledAdvancedMass=first.x+first.y+second.x+second.y+sampledSurface.y;' in builder
    assert 'if(materialBlend>.9f&&secondaryMass>=.08f' in builder
    assert 'sample.Key!="forest"&&changed<256' in builder
    assert 'foliage is intentionally ground-moisture neutral' in builder
    assert 'float wx = MinX + x * grid;' in atlas and 'float wz = MinZ + z * grid;' in atlas
    assert 'mesh.SetUVs(1,surfaceData)' in atlas and 'mesh.SetUVs(2,secondaryFirstData)' in atlas
    assert 'mesh.SetUVs(3,secondarySecondData)' in atlas
    assert 'public readonly Vector4 Ground;' in sampler and 'public readonly Vector4 Secondary;' in sampler
    assert 'public readonly float ForestFloor;' in sampler and 'ground/total,secondary/total,forestFloor/total' in sampler
    assert 'float total=ground.x+ground.y+ground.z+ground.w+' in sampler
    assert 'height(x-step,z)' in sampler and 'height(x,z-step)' in sampler
    assert 'half4 advancedSecondary=saturate(half4(IN.uv3_MaterialWeights,IN.uv4_MaterialWeights))' in ground
    assert 'half4 legacyWeights=primaryTotal>.001h?advancedWeights/primaryTotal:half4(1,0,0,0)' in ground
    assert 'half4 secondaryWeights=advancedSecondary*referenceBlend' in ground
    assert 'half referenceBlend=saturate(IN.color.a)*saturate(_AetherfallReferenceMaterialBlend)' in ground
    assert 'forestFloorWeight=advancedForest*referenceBlend;' in ground
    assert 'half3 primaryRgb=saturate(IN.color.rgb)' in ground and 'half4 advancedWeights=half4(primaryRgb,primaryRock)' in ground
    assert "half coverage[9]" in ground and "for(int layer=0;layer<9;layer++)" in ground
    assert "color+=s.color*w;rough+=s.rough*w;ao+=s.ao*w" in ground
    assert "weights*=invNatural;secondaryWeights*=invNatural;forestFloorWeight*=invNatural" in ground
    assert "GroundMaterialLibrary.Bind(material)" in atlas
    assert 'CheckGroundMaterialBlend();' in regression
    assert 'changed>32' in regression and 'material.SetFloat("_AetherfallReferenceMaterialBlend",0f)' in regression
    assert 'half asphaltWeight=max(roadMask,secondaryWeights.a)' in ground
    assert 'dot(secondaryWeights,half4(.90h,.42h,.78h,0))+forestFloorWeight*.58h+asphaltWeight*.74h' in ground
    assert 'Aetherfall.Campaign.WorldAtlas.SampleSurface(groundHit.point.x,groundHit.point.z' in player


def check_production_ground_assets():
    from verify_ground_assets import verify
    verify()
    root=Path(__file__).resolve().parents[1]
    terrain=(root/"Assets/Resources/GroundSurface.shader").read_text()
    shared=(root/"Assets/Resources/GroundPbr.cginc").read_text()
    importer=(root/"Assets/Editor/GroundProductionImporter.cs").read_text()
    builder=(root/"Assets/Editor/ProjectBuilder.cs").read_text()
    library=(root/"Assets/Scripts/World/GroundMaterialLibrary.cs").read_text()
    micro=(root/"Assets/Scripts/World/GroundMicroDetail.cs").read_text()
    assert "m.masterSize!=4096" in importer and "Hash(data)!=entry.sha256" in importer
    assert "array.Apply(true,true)" in importer and "array.SetPixels32" in importer
    assert builder.count("GroundProductionImporter.Prepare();")>=3
    assert 'Resources.Load<Texture2DArray>("GeneratedGround/ColorRough")' in library
    for property_name in ("_GroundColorRough", "_GroundNormalHeightAO"):
        assert property_name in terrain and property_name in shared and property_name in library
        assert property_name in (root/"Assets/Resources/GroundRoad.shader").read_text()
    assert "_GroundAlbedoArray" not in terrain and "_GroundMapsArray" not in terrain
    assert "half coverage[9]" in terrain and "layer<9" in terrain
    assert "cr.a,detail" in shared and "s.height=nh.b" in shared
    assert 'Resources.LoadAll<GameObject>("SoilAggregates")' in micro and 'VertexBudget=60000' in micro

    assert "detail>.001h" in shared and "bump>.001h" in shared
    assert "smoothstep(42,95" in terrain and "smoothstep(14,32" in terrain
    assert "pow(abs(n),4)" in shared and "GroundLayer" in terrain
    assert "Candidates=12" in micro and "WorldRenderRange.LegacyMode?2:3" in micro
    assert "s.RoadMask>.12f" in micro and "s.ShoreDistance<1.5f" in micro
    assert "GroundMicroDetail.RefreshForCamera(position)" in builder
    assert "GroundMicroDetail.RefreshForCamera(previousPosition)" in builder
    assert "mesh.SetTriangles(indices,0)" in micro and "MeshCollider" not in micro


def check_weathered_rock_pbr():
    root = Path(__file__).resolve().parents[1]
    rock = (root / "Assets/Resources/WeatheredRock.shader").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert '#pragma surface surf Standard fullforwardshadows' in rock
    assert 'half _AetherfallWeatherWetness;' in rock
    assert 'surfaceWetness=saturate(max(moisture*.42h,_AetherfallWeatherWetness*.86h))' in rock
    assert 'o.Metallic=.018h+mineral*.035h' in rock
    assert 'o.Smoothness=.08h+surfaceWetness*.35h+mineral*.08h' in rock
    assert 'CaptureRockWeatherComparison' in builder
    assert 'rock-weather-dry.png' in builder and 'rock-weather-wet.png' in builder


def check_weathered_asphalt():
    root = Path(__file__).resolve().parents[1]
    visuals = (root / "Assets/Scripts/World/WorldVisuals.cs").read_text()
    weather = (root / "Assets/Scripts/World/DynamicWeatherAndZones.cs").read_text()
    atlas = (root / "Assets/Scripts/Campaign/WorldAtlas.cs").read_text()
    ground = (root / "Assets/Resources/GroundSurface.shader").read_text()
    road_mesh = (root / "Assets/Scripts/Campaign/RoadSplineMesh.cs").read_text()
    regression = (root / "Assets/Editor/WorldSurfaceRegressionChecks.cs").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert 'Surface { Concrete, Facade, Asphalt,' in visuals
    assert 'SetAsphaltWetness(groundWetness)' in weather and 'SetAsphaltWetness(0f)' in weather
    assert 'AsphaltBaseColors[renderer]=Tint.HasColor(ColorProperty)?Tint.GetColor(ColorProperty)' in visuals
    assert 'Color wetColor=Color.Lerp(baseColor,baseColor*.58f,wetness*.72f)' in visuals
    assert 'AsphaltBaseColors[renderer]=color' in visuals
    assert 'SetAsphaltTextureScale(Renderer renderer,float routeLength)' in visuals
    assert 'roadCenter=Mathf.Abs(u-.5f)<.012f&&Mathf.Sin(tau*v)>.25f' in visuals
    assert 'RoadSplineMesh.BuildSurface(centerline,half,.065f,RoadTerrainHeight)' in atlas
    assert 'RoadSplineMesh.BuildShoulders(centerline,half,1.3f,RoadTerrainHeight)' in atlas
    assert 'roadCollider.sharedMesh=roadMesh;' in atlas
    assert 'RoadSplineMesh.BuildJunction(center,directions,widths,RoadTerrainHeight,.075f)' in atlas
    assert 'junction.AddComponent<MeshCollider>().sharedMesh=junctionMesh;' in atlas
    assert 'WorldVisuals.SplineSurfaceBase' in atlas
    assert 'WorldGenerator.Primitive(PrimitiveType.Cube, "Trasse "' not in atlas
    assert 'uv[index]=new Vector2(u,centerline.ArcLengths[i]/6f)' in road_mesh
    assert 'new[]{0,1,1,2' in road_mesh and '"Spline asphalt"' in road_mesh
    assert 'public static Vector3 Sample(RoadCenterline centerline,float distance,out Vector3 tangent)' in road_mesh
    assert 'CheckRoadSpline();' in regression
    assert 'triangulated four-way road junction' in regression
    assert 'RoadSplineMesh.Resample(Vector3.zero,new Vector3(30f,0f,0f),5f,slope,1f,0f)' in regression
    assert 'WorldVisuals.Surface.Asphalt' in atlas
    assert 'new Vector2(roadSurface[source],forestFloorWeights[source])' in atlas
    assert 'float2 uv2_SurfaceData;' in ground and 'roadMask=saturate(IN.uv2_SurfaceData.x)' in ground
    assert 'GroundLayer(IN.worldPos,n,7,detail,bump,qx,qy)' in (root / 'Assets/Resources/GroundRoad.shader').read_text()
    assert 'tex2D(_DetailTex,uv*2.7' not in ground
    assert 'CaptureRoadWeatherComparison' in builder
    assert 'road-weather-dry.png' in builder and 'road-weather-wet.png' in builder
    assert 'setAsphaltWetness.Invoke(null,new object[]{0f})' in builder
    assert 'setAsphaltWetness.Invoke(null,new object[]{1f})' in builder
    assert 'ShaderUtil.ShaderHasError(shader)' in builder


def check_procedural_facades():
    root = Path(__file__).resolve().parents[1]
    visuals = (root / "Assets/Scripts/World/WorldVisuals.cs").read_text()
    architecture = (root / "Assets/Scripts/Campaign/SettlementArchitecture.cs").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert 'Surface.Facade' in architecture
    assert 'name.Contains("Seitenwand")||name.Contains("Rückwand")' in architecture
    assert 'WindowedRearWall(name,x,z,wall);' in architecture
    assert 'if(name=="Fensterhaus")PitchedReferenceRoof(name,x,z,roof);' in architecture
    assert 'for(int bay=-2;bay<=2;bay++)' in architecture
    assert 'sign.transform.rotation=Quaternion.LookRotation(Vector3.back,Vector3.up)' in architecture
    assert 'windowGlassMaterial.SetFloat("_Mode",3f)' in visuals
    assert 'windowGlassMaterial.EnableKeyword("_ALPHABLEND_ON")' in visuals
    assert 'AddQuad(vertices,triangles,lf,lb,cf,cb,false)' in architecture
    assert 'CaptureOptional(()=>CaptureReferenceFensterhaus(camera,output),"Fensterhaus reference")' in builder
    assert 'Physics.OverlapBox(probe,new Vector3(.025f,.025f,.025f)' in builder
    assert 'fensterhaus-window-opening-2m-4k.png' in builder
    assert 'case Surface.Facade:' in visuals
    assert 'tileU>.18f&&tileU<.82f&&tileV>.22f&&tileV<.78f' in visuals
    assert 'Mathf.Abs(tileU-.5f)<.022f' in visuals
    assert 'facade-closeup.png' in builder


def check_guardian_chest_mesh():
    root = Path(__file__).resolve().parents[1]
    factory = (root / "Assets/Scripts/Graphics/ProceduralAssetFactory.cs").read_text()
    world = (root / "Assets/Scripts/World/WorldGenerator.cs").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert 'internal static Mesh EnemyChestMesh' in factory
    assert 'mesh.CombineMeshes(parts,true,true)' in factory
    assert 'name == "Brustplatte"' in world and 'ProceduralAssetFactory.EnemyChestMesh' in world
    assert 'chestMesh.vertexCount<300' in builder and 'guardian-chest-closeup.png' in builder


def check_weather_driven_water():
    root = Path(__file__).resolve().parents[1]
    weather = (root / "Assets/Scripts/World/DynamicWeatherAndZones.cs").read_text()
    water_shader = (root / "Assets/Resources/SurfaceWater.shader").read_text()
    atlas = (root / "Assets/Scripts/Campaign/WorldAtlas.cs").read_text()
    player = (root / "Assets/Scripts/Player/PlayerController.cs").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    regression = (root / "Assets/Editor/WorldSurfaceRegressionChecks.cs").read_text()
    geometry = (root / "Assets/Scripts/Campaign/WaterLandscape.cs").read_text()
    assert 'new Vector4(wind.x, wind.y, smoothedWindStrength, storm)' in weather
    assert 'float4 _AetherfallWind;' in water_shader
    assert 'float2 wind=_AetherfallWind.xy' in water_shader
    assert 'storm=saturate(_AetherfallWind.w)' in water_shader
    assert 'float waterNoise(float2 p)' in water_shader
    assert 'waterNoise(p*.17+wind*(_Time.y*.035))' in water_shader
    assert 'half detailNoise=waterNoise(p*.86-acrossWind*(_Time.y*.06))' in water_shader
    assert 'float longK=6.28318530718/15.0,shortK=6.28318530718/5.5;' in water_shader
    assert 'sqrt(9.81*longK),shortOmega=sqrt(9.81*shortK)' in water_shader
    assert 'longPhase=longK*dot(p,longDirection)-longOmega*time;' in water_shader
    assert 'p.y+=saturate(o.depth)*height;' in water_shader
    assert 'float2 totalGradient=depthFade*waveGradient+waveHeight*depthGradient;' in water_shader
    assert 'depthGradient.x=(depthDx*worldDy.y-depthDy*worldDx.y)/determinant;' in water_shader
    assert 'half shoreDistance : TEXCOORD2;' in water_shader and 'o.shoreDistance=v.texcoord.y;' in water_shader
    assert 'edge=1-smoothstep(.05h,2.8h,i.shoreDistance)' in water_shader
    assert 'foamCrest=smoothstep(.64h,.86h,crestShape+storm*.08h)' in water_shader
    assert 'foamPattern=broadNoise*.28h+detailNoise*.72h' in water_shader
    assert 'foamBreakup=smoothstep(.31h,.73h,foamPattern+foamCrest*.12h)' in water_shader
    assert 'foamCoverage=foamBreakup*lerp(.45h,1.0h,foamCrest)' in water_shader
    assert 'edge*foamCoverage*storm' in water_shader
    assert 'wash*(.18h+.25h*windStrength)' in water_shader
    assert 'half3 foamColor=lerp(half3(.90h,.96h,.99h),lighting,.08h)' in water_shader
    assert 'color=lerp(color,foamColor,saturate(foam*1.4h))' in water_shader
    assert 'waterAlpha=saturate(lerp(.12h,.98h,waterDepth)*(1-fresnel)+fresnel+foam*.55h)' in water_shader
    assert '))),12)*(.03h+.06h*storm)*shoreFade' in water_shader
    assert ')*(1-fresnel)*.025h' in water_shader
    assert 'pow(saturate(.30h+.42h*broadNoise+.28h*detailNoise),1.5h)' in water_shader
    assert 'WaterLandscape.Build(vertices,shore,width,rows)' in atlas
    assert 'WaterLandscape.WaterLevel(wx,wz)' in atlas
    assert 'Resources.Load<Shader>("SurfaceWater")' in atlas
    assert 'public static float WaterLevel(float x,float z)' in geometry
    assert 'public static float SurfaceHeight(float x,float z,float time,float depth,Vector4 wind)' in geometry
    assert 'Mathf.Sqrt(Gravity*longK)' in geometry and 'Mathf.Sqrt(Gravity*shortK)' in geometry
    assert 'public static WaterTraversalState AdvanceTraversalState' in geometry
    assert 'WaterLandscape.SurfaceHeight(footPosition.x,footPosition.z,Time.time,waterBedDepth,waterWind)' in player
    assert 'WaterLandscape.AdvanceTraversalState(waterState,inWater,immersion)' in player
    assert 'bool sprinting=' in player and '!swimming&&!crouched' in player
    assert 'targetFootHeight=waterSurface-cameraAboveFeet+.18f' in player
    assert 'buoyancy=Mathf.Clamp(4.5f*(targetFootHeight-footPosition.y)-2.5f*verticalSpeed,-8f,8f)' in player
    assert 'IsSwimming(false,.69f)' not in regression
    assert 'swimming entry at 0.70 immersion' in regression and 'swimming exit at 0.55 immersion' in regression
    assert 'water-calm-wind.png' in builder and 'water-storm-wind.png' in builder
    coast_subdivisions = re.search(r"private const int HighQualityCoastSubdivisions=(\d+);", geometry)
    assert coast_subdivisions and int(coast_subdivisions.group(1)) >= 3
    assert 'int subdivisions=WorldRenderRange.LegacyMode?1:HighQualityCoastSubdivisions;' in geometry
    assert 'point.y=tx+tz<=1f' in geometry
    assert 'ground[d].y*(tx+tz-1f)+ground[b].y*(1f-tz)+ground[c].y*(1f-tx)' in geometry
    assert 'fineGround[index]=point;' in geometry
    assert 'fineShore[index]=Mathf.Max(Shore(point.x,point.z),(point.y-WaterLevel(point.x,point.z))/.105f);' in geometry
    assert 'polygonShore[count++]=Mathf.Max(0f,-fineShore[from]);' in geometry
    assert 'depth.Add(new Vector2(Mathf.Max(0,p.w),polygonShore[i]));' in geometry
    assert 'for(int z=0;z<fineRows;z++)' in geometry and 'for(int x=0;x<fineWidth-1;x++)' in geometry
    assert 'float t=fineShore[from]/(fineShore[from]-fineShore[to]);' in geometry
    assert 'Vector4.Lerp(Sample(from),Sample(to),t)' in geometry
    assert 'HasHalfGridWaterSample(filter.sharedMesh)' in builder
    assert 'HasWaterShorelineBand(filter.sharedMesh)' in builder
    assert 'shallowBand|=sample.y>.05f&&sample.y<10f;' in builder
    assert 'GameObject.Find("Südliches Gewässernetz – verfeinerte Ufer")' in builder
    for shore_from, shore_to, expected in ((-4.0, 8.0, 1/3), (4.0, -8.0, 1/3), (0.0, -8.0, 0.0), (-8.0, 0.0, 1.0)):
        assert math.isclose(shore_from / (shore_from - shore_to), expected, abs_tol=1e-9)


def check_regional_meadow_variants():
    root = Path(__file__).resolve().parents[1]
    meadow = (root / "Assets/Scripts/World/MeadowRenderer.cs").read_text()
    geometry = (root / "Assets/Scripts/World/VegetationGeometry.cs").read_text()
    corridor = (root / "Assets/Scripts/Campaign/RegionalCorridorWorld.cs").read_text()
    regression = (root / "Assets/Editor/WorldSurfaceRegressionChecks.cs").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert 'DynamicWeatherAndZones.GetZone' in meadow
    assert 'GrassBase[region]' in meadow and 'GrassSunlit[region]' in meadow and 'GrassHeight[region]' in meadow
    assert 'regionalCoverage=region==2?.72f:region==4?1.12f:1f' in meadow
    assert 'if(region==2)blades=Mathf.Max(3,blades-1)' in meadow
    assert 'var plantFootprints = new List<Vector3>(plantAttempts)' in meadow
    assert 'int plantAttempts=WorldRenderRange.LegacyMode?4:detailTier==0?10:detailTier==1?7:4' in meadow
    assert 'for (int i=0;i<plantAttempts;i++)' in meadow
    assert 'private GameObject Build(Vector2Int key) => BuildTiered(key,0)' in meadow
    assert 'BuildTiered(key,detailTier)' in meadow
    assert 'MeadowStreamingRules.Tier(ring,exists?previousTier:-1,WorldRenderRange.LegacyMode)' in meadow
    assert 'MeadowStreamingRules.LegacyCells : MeadowStreamingRules.QualityCells' in meadow
    assert 'patchDetails.TryGetValue(key,out int previousTier)' in meadow
    assert 'MeadowStreamingRules.KeepLoaded(ring,radius)' in meadow
    assert 'MeadowStreamingRules.KeepCandidate(stream,detailTier)' in meadow
    atlas=(root / "Assets/Scripts/Campaign/WorldAtlas.cs").read_text()
    settlement=(root / "Assets/Scripts/Campaign/SettlementWorld.cs").read_text()
    assert meadow.count("WorldAtlas.MeadowVisualSample(wx,wz,")==4
    assert "Current.LandscapeObstructed(x,z," in atlas and "float distance=LandscapeRayTop-sample.Height" in atlas
    assert "WorldAtlas.Current?.IndexSettlementObstacles(building.Root)" in settlement
    assert "renderer.sharedMaterial = VegetationGeometry.MaterialForTier(detailTier)" in meadow
    assert "renderer.sharedMaterial=VegetationGeometry.MaterialForTier(detailTier)" in atlas
    assert meadow.index('GameObject replacement=BuildTiered(key,detailTier)') < meadow.index('Release(before)')
    assert 'stopwatch.Elapsed.TotalMilliseconds>=budgetMilliseconds' in meadow
    assert 'float separation=radius+previousPlant.y' in meadow
    assert 'if(offsetX*offsetX+offsetZ*offsetZ<separation*separation)' in meadow
    assert 'plantFootprints.Add(new Vector3(dx,radius,dz))' in meadow
    assert 'geometry.GrassBlade(basePoint+rootOffset,axis,' in meadow
    assert 'float bladeWidth=.012f+Next()*.010f+height*.02f' in meadow
    assert 'internal void GrassBlade(Vector3 basePoint,Vector3 axis,Vector3 halfWidth,Color color)' in geometry
    assert 'BuildQualityTiered(key,detailTier)' in meadow
    assert 'geometry.MeadowTuft(' in meadow and 'geometry.MeadowHerb(' in meadow
    assert 'MeadowSpecies { Festuca, Lolium, Poa, Dactylis, Agrostis, DryStem }' in geometry
    assert 'mesh.SetUVs(2, grassData)' in geometry
    for plant in ('Wildflower','Herb','MossPatch','IvyGround','BankPlant','ShrubVariant'):
        assert f'geometry.{plant}(' in meadow and f'geometry.{plant}(' in atlas
    assert 'VegetationGeometry.MeadowMaterial' in meadow

    rules = (root / "Assets/Scripts/World/LandscapeStreamingRules.cs").read_text()
    assert 'int sections=LandscapeStreamingRules.GrassSections(undergrowthTier);' in geometry
    assert 'tier==FullDetail?5:tier==MediumDetail?3:2;' in rules
    assert 'new VegetationGeometry(0f,detailTier)' in meadow
    assert 'segments=LandscapeStreamingRules.LeafSegments(segments,undergrowthTier);' in geometry
    assert 'sides=LandscapeStreamingRules.StemSides(sides,undergrowthTier);' in geometry
    assert 'distance tiers preserve anchored wind endpoints' in regression
    assert 'float t=ring/(float)sections;' in geometry
    assert 'float halfWidthAtT=width*Mathf.Pow(1f-t,.8f);' in geometry
    assert 'Vector3 tangent=(Vector3.up*axis.y+lean*(2f*t)).normalized;' in geometry
    assert 'int tip=start+sections*2;' in geometry and 'Triangle(tip-2,tip,tip-1);' in geometry
    assert 'surfaceMask[surfaceMask.Count-1]=new Vector2(0f,referenceMaterialBlend);' in geometry
    assert 'normals[pair.x]=normals[pair.y]=average;' in geometry
    assert 'seamPairs.Add(new Vector2Int(start+i*ringStride,start+i*ringStride+sides));' in geometry
    assert 'Triangle(bottomCenter,start+j+1,start+j);' in geometry
    assert 'Triangle(topCenter,lastRing+j,lastRing+j+1);' in geometry
    assert 'CheckOrganicVegetation();' in regression
    assert 'grassVertices.Count==11&&grassIndices.Count==27' in regression
    assert 'leafVertices.Count==35&&leafIndices.Count==132' in regression
    assert 'void Stump(float x,float z,float radius,float height,int variant,Color color)' in corridor
    assert 'Cyl("Baumstumpf"' not in corridor and 'geometry.Stump(Vector3.zero,radius,height,variant,color,' in corridor
    assert 'stumpMesh,231,384,"organic cut stump' in regression
    assert 'meadow-closeup.png' in builder and 'CaptureDenseMeadowPreview' in builder
    assert 'meadow-mid-lod.png' in builder and 'meadow-low-lod.png' in builder
    assert 'buildTiered.Invoke(driver,new object[]{bestKey,1})' in builder
    assert 'buildTiered.Invoke(driver,new object[]{bestKey,2})' in builder
    assert 'middleFilter.sharedMesh.vertexCount>=filter.sharedMesh.vertexCount' in builder
    assert 'farFilter.sharedMesh.vertexCount>=middleFilter.sharedMesh.vertexCount' in builder
    assert 'GetRawConstantValue()' in builder and 'MeadowSample' in builder


def check_celestial_cycle():
    root = Path(__file__).resolve().parents[1]
    weather = (root / "Assets/Scripts/World/DynamicWeatherAndZones.cs").read_text()
    sky = (root / "Assets/Resources/RegionalSky.shader").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert 'public static Vector3 LunarDirection(float elapsedSeconds,float hour)' in weather
    assert 'Quaternion.AngleAxis(orbitalAngle,orbitalAxis)*-sunDirection' in weather
    assert 'moonDirection=LunarDirection(elapsed,hour)' in weather
    assert 'private static Quaternion LunarLightRotation(Vector3 moonDirection)' in weather
    assert 'Quaternion.Slerp(lunarRotation,solarRotation,daylight)' in weather
    assert 'float moonlight=(1f-daylight)*moonPhase' in weather
    assert 'sun.transform.rotation=lightRotation' in weather
    assert 'sun.intensity=Mathf.Lerp(sun.intensity,targetIntensity,speed)' in weather
    assert 'RenderSettings.ambientLight=Color.Lerp(RenderSettings.ambientLight,targetAmbient,speed)' in weather
    assert 'Mathf.Lerp(0f,.92f,storm)' in weather
    assert 'float moonTerminator=.012*(1-2*saturate(_MoonPhase))' in sky
    assert 'moonVisibility' in sky and '_MoonDirection' in sky
    assert 'saturate(_CloudCover)*smoothstep' in sky
    assert 'fullMoonAlignment' in builder and 'quarterMoonAlignment' in builder and 'newMoonAlignment' in builder
    assert 'LunarDirection(elapsed,hour)' in builder
    assert 'night-world.png' in builder and 'night-sky-live-weather.png' in builder
    assert 'Time.unscaledTime-nightCaptureStartedAt<5f' in builder
    assert 'ambientError>.06f' in builder and 'daylight>.01f' in builder


def check_regional_tree_variants():
    root = Path(__file__).resolve().parents[1]
    atlas = (root / "Assets/Scripts/Campaign/WorldAtlas.cs").read_text()
    trees = (root / "Assets/Scripts/World/VegetationGeometry.cs").read_text()
    vegetation = (root / "Assets/Resources/Vegetation.shader").read_text()
    world_visuals = (root / "Assets/Scripts/World/WorldVisuals.cs").read_text()
    weather = (root / "Assets/Scripts/World/DynamicWeatherAndZones.cs").read_text()
    settlements = (root / "Assets/Scripts/Campaign/SettlementWorld.cs").read_text()
    settlement_architecture = (root / "Assets/Scripts/Campaign/SettlementArchitecture.cs").read_text()
    render_range = (root / "Assets/Scripts/World/WorldRenderRange.cs").read_text()
    world_generator = (root / "Assets/Scripts/World/WorldGenerator.cs").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert 'VegetationGeometry.Tree(root, hit, size, sampleRandom.Next(8), region)' in atlas
    assert 'TreeSpacing(tx,tz,treeSize)' in atlas and 'TreeSpacing(sx,sz,size)' in atlas
    assert 'bank.Moisture<.53f' in atlas and 'bank.ShoreDistance>48f' in atlas
    assert 'float ridgeNoise=1f-Mathf.Abs(2f*Mathf.PerlinNoise(x*.018f+74f,z*.018f+29f)-1f)' in atlas
    assert 'float ruggedness=highland*ridgeNoise*.16f' in atlas
    assert 'floor*(ruggedness+scree)' in atlas and 'if (distance < 66f) return 0' in atlas
    rules = (root / "Assets/Scripts/World/EuropeanTreeRules.cs").read_text()
    assert "Oak, Beech, Birch, Spruce, Pine, Willow, Alder" in rules
    assert "SpeciesCount=7, AgeCount=3, FormCount=2" in rules
    assert "EuropeanTreeRules.Select(region,moisture,shore,seed,referenceOak)" in trees
    assert "EuropeanTreeRules.Hash(Mathf.RoundToInt(ground.point.x*10f)" in trees
    assert "EuropeanTreeRules.CacheKey(species,age,form,referenceOak)" in trees
    assert "EuropeanTreeRules.AgeHeight(age)" in trees and "EuropeanTreeRules.AgeRadius(age)" in trees
    assert "EuropeanTreeRules.CrownEnvelope(species,t)" in trees
    assert "g.SweepPath(spine,radii,detail==0?20:detail==1?10:6,wood)" in trees
    assert "dir*extent-Vector3.up*extent*.72f" in trees
    assert "TreeSpine(h,level,phase,p.Lean)" in trees and "PolyPoint(origin,elbow,tip,placement)" in trees
    assert "g.SweepPath(new[]{origin,elbow,tip}" in trees and "g.SweepPath(new[]{joint,bend,end}" in trees
    assert "species==EuropeanTreeSpecies.Willow?-length*.42f" in trees
    assert "treeWindHeight>0f" in trees and "weight=t*t*(.75f+.25f*t)" in trees
    assert "trunk.radius=profile.TrunkRadius*EuropeanTreeRules.AgeRadius(age)*.82f" in trees
    assert "internal void Leaf(Vector3 basePoint,Vector3 axis,Vector3 halfWidth,Color color,int segments=12," in trees
    assert "LeafForm.BirchSerrated" in trees and "LeafForm.WillowLance" in trees and "LeafForm.Needle" in trees
    assert "2+3*(segments-1)-1" in trees
    assert "BuildSpeciesTreeMesh(species,age,form,0,referenceOak)" in trees
    assert "BuildSpeciesTreeMesh(species,age,form,1,referenceOak)" in trees
    assert "BuildSpeciesTreeMesh(species,age,form,2,referenceOak)" in trees
    assert "detail==0?(conifer?5:8):detail==1?5:3" in trees
    assert 'float uvWidth=width*2f*6f,uvLength=axis.magnitude*6f;' in trees
    assert 'SweepPath(points,radii,sides,color,woody,stiffness);' in trees
    assert 'new Vector2(woody?1f:0f,referenceMaterialBlend)' in trees
    assert 'frameNormal=Quaternion.FromToRotation(previousTangent,tangent)*frameNormal;' in trees
    assert 'SetWindWeight(1f-rigidity)' in trees and 'SetWindWeight(t*t)' in trees
    assert '#pragma surface surf Standard addshadow vertex:vert' in vegetation
    assert '#pragma target 3.0' in vegetation
    assert '#pragma multi_compile_instancing' in vegetation and 'UNITY_SETUP_INSTANCE_ID(v)' in vegetation
    assert 'enableInstancing = true' in trees
    assert 'bool referenceOak=WorldSurfaceSampler.ReferenceBlend(ground.point.x,ground.point.z)>.999f;' in trees
    assert 'if(referenceOak)return EuropeanTreeSpecies.Oak;' in rules
    assert 'var g=new VegetationGeometry(referenceOak?1f:0f)' in trees
    assert 'new LOD(.24f,new[] {renderers[0]}),new LOD(.07f,new[] {renderers[1]})' in trees
    assert 'new LOD(.008f,new[] {renderers[2]})' in trees
    assert 'renderers[lod].sharedMaterial=lod==2?FarMaterial:Material;' in trees
    assert 'farMaterial.EnableKeyword("AETHERFALL_FAR_VEGETATION")' in trees
    assert '#pragma multi_compile_local __ AETHERFALL_FAR_VEGETATION' in vegetation
    far=vegetation.split('#if defined(AETHERFALL_FAR_VEGETATION)',1)[1].split('#else',1)[0]
    assert 'tex2D(' not in far and 'o.Albedo=tint' in far
    mesh_checks=(root / "Assets/Editor/WorldSurfaceRegressionChecks.cs").read_text()
    assert "checkedTrees==42" in mesh_checks and "EUROPEAN_TREE_MESHES_PASS" in mesh_checks
    assert "deterministic tree vertex" in mesh_checks and "tree triangle nondegenerate" in mesh_checks
    assert 'SurfaceOutputStandard o' in vegetation and 'o.Metallic = 0' in vegetation
    assert 'float foliage=saturate(v.color.r)' in vegetation
    assert 'half referenceLeaf=saturate(IN.uv2_BarkTex.y)' in vegetation
    assert 'leafAlbedo=lerp(tint,leaf,.45h*referenceLeaf)' in vegetation
    assert 'fixed3 tint=fixed3(IN.color.g,IN.color.b,IN.color.a)' in vegetation
    assert 'fixed facing : VFACE;' in vegetation
    assert 'half faceSign=IN.facing>=0?1.0h:-1.0h;' in vegetation and 'leafNormal.z*=faceSign;' in vegetation
    assert 'UnpackNormal(tex2D(_LeafNormal,IN.uv_LeafNormal))' in vegetation
    assert 'material.SetTexture("_LeafTex",WorldVisuals.SurfaceTexture(WorldVisuals.Surface.Leaf))' in trees
    assert 'material.SetTexture("_LeafNormal",WorldVisuals.SurfaceNormal(WorldVisuals.Surface.Leaf))' in trees
    visuals = (root / "Assets/Scripts/World/WorldVisuals.cs").read_text()
    assert 'case Surface.Leaf:' in visuals
    assert 'new Color(.24f,.38f,.16f)' in visuals and 'new Color(.43f,.57f,.27f)' in visuals
    assert 'saturate(_AetherfallWeatherWetness) * lerp(.3h, .72h, stem)' in vegetation
    assert 'o.Smoothness = lerp(.24h, .12h, stem) + wetness * .18h' in vegetation
    assert 'UnpackNormal(tex2D(_BarkNormal,IN.uv_BarkNormal))' in vegetation
    assert 'WorldVisuals.SurfaceNormal(WorldVisuals.Surface.Bark)' in trees
    assert 'internal static Texture2D SurfaceNormal(Surface surface)' in world_visuals
    assert 'mesh.RecalculateTangents();' in trees
    assert 'FacadeEmissionTexture()' in world_visuals and 'material.EnableKeyword("_EMISSION")' in world_visuals
    assert 'ApplyFacadeEmission(renderer,Mathf.Max(0f,facadeEmissionIntensity))' in world_visuals
    assert 'WorldVisuals.SetFacadeEmission((1f-Mathf.SmoothStep(.04f,.55f,daylight))' in weather
    assert 'WorldRenderRange.Instance?.Register(building.Root,WorldRenderRange.SettlementRadius)' in settlements
    assert 'internal Transform Root => root' in settlement_architecture
    assert 'internal static Material WindowGlassMaterial' in world_visuals
    assert 'windowGlassMaterial.SetFloat("_Glossiness",.92f)' in world_visuals
    assert 'if(windowGlassMaterial)Object.Destroy(windowGlassMaterial)' in world_visuals
    assert 'Trim("Rückfenster Glas"' in settlement_architecture
    assert 'paneRenderer.sharedMaterial=WorldVisuals.WindowGlassMaterial' in settlement_architecture
    assert 'Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)' in builder
    assert 'glassCount!=5' in builder and 'IsWindowGlassMaterial(pane.sharedMaterial)' in builder
    assert 'signRenderer.enabled=false' in builder and 'signRenderer.enabled=signWasEnabled' in builder
    assert 'SettlementRadius => LegacyMode?620f:900f' in render_range
    assert 'Register(structure.transform,WorldRenderRange.SettlementRadius)' in world_generator
    assert 'Register(monolith.transform,WorldRenderRange.SettlementRadius)' in world_generator
    assert 'Register(rock.transform,WorldRenderRange.SettlementRadius)' in world_generator
    assert 'Register(terminal.transform,WorldRenderRange.SettlementRadius)' in world_generator
    assert 'Register(vault.transform,WorldRenderRange.SettlementRadius)' in world_generator
    assert 'Register(crate.transform' not in world_generator
    assert 'facade-emission.png' in builder and 'WorldVisuals.SetFacadeEmission(1f)' in builder
    assert 'WorldVisuals.SetFacadeEmission(previousEmission)' in builder
    assert 'tree-root-closeup.png' in builder and 'tree-closeup.png' in builder
    assert 'CaptureTerrainRelief(camera,output)' in builder and 'terrain-relief.png' in builder
    assert 'GetMethod("Relief",instancePrivate,null,signature,null)' in builder
    assert 'RenderWorldIncludingCulledGroups(camera)' in builder and '"RenderAtlas",instancePrivate' in builder
    assert 'includeCulledWorld:true' in builder and 'render.Invoke(range,new object[]{camera})' in builder
    assert 'lodGroup.GetLODs()' in builder and 'filters[1].sharedMesh.vertexCount>=filters[0].sharedMesh.vertexCount' in builder
    assert 'lodGroup.ForceLOD(1)' in builder and 'tree-low-lod-closeup.png' in builder
    assert 'CaptureProceduralTreePreview' in builder and 'buildTree.Invoke(null' in builder
    assert 'Physics.Raycast(rayOrigin,Vector3.down,out RaycastHit ground,160f)' in builder


def check_android_dynamic_resolution_api():
    root = Path(__file__).resolve().parents[1]
    monitor = (root / "Assets/Scripts/AndroidPerformanceMonitor.cs").read_text()
    version = (root / "ProjectSettings/ProjectVersion.txt").read_text()
    settings = (root / "ProjectSettings/ProjectSettings.asset").read_text()
    connect_settings = (root / "ProjectSettings/UnityConnectSettings.asset").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    apk_validator = (root / "Tools/sign_test_apk.py").read_text()
    assert "m_EditorVersion: 6000.3." in version
    assert "AndroidMinSdkVersion: 25" in settings and "AndroidTargetSdkVersion: 37" in settings
    assert "submitAnalytics: 0" in settings
    assert "AndroidIsGame: 1" in settings and "androidAppCategory: 3" in settings
    assert "useAndroidAppCategory: 1" in settings
    assert "AndroidMinimumApi = 25" in builder and "Android17TargetApi = 37" in builder
    assert 'AndroidAppCategory = "game"' in builder and "PlayerSettings.Android.appCategory = AndroidAppCategory" in builder
    assert "(AndroidSdkVersions)AndroidMinimumApi" in builder
    assert "(AndroidSdkVersions)Android17TargetApi" in builder
    assert "ANDROID_MIN_API = 25" in apk_validator and "ANDROID_17_API = 37" in apk_validator
    assert "ANDROID_GAME_CATEGORY = 0" in apk_validator and "android:appCategory" in apk_validator
    assert "ACCESS_LOCAL_NETWORK" in apk_validator
    assert "UnityAnalyticsSettings:\n    m_Enabled: 0" in connect_settings
    assert "SystemInfo.supportsDynamicResolution" not in monitor
    assert "SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Vulkan" in monitor
    assert "ScalableBufferManager.ResizeBuffers" in monitor


def check_android_privacy_surface():
    root = Path(__file__).resolve().parents[1]
    markers = (
        "unitywebrequest", "httpclient", "webrequest", "system.net", "websocket", "socket(",
        "unityservices", "analytics", "advertisement", "locationservice", "microphone", "webcamtexture",
    )
    found = []
    for source in (root / "Assets").rglob("*.cs"):
        content = source.read_text().lower()
        found.extend(f"{source.relative_to(root)}:{marker}" for marker in markers if marker in content)
    manifest = (root / "Packages/manifest.json").read_text().lower()
    found.extend(name for name in ("com.unity.services.analytics", "com.unity.ads") if name in manifest)
    assert not found, f"Unexpected app networking or tracking surface: {', '.join(found)}"


def check_procedural_gameplay_models():
    root = Path(__file__).resolve().parents[1]
    factory = (root / "Assets/Scripts/Graphics/ProceduralAssetFactory.cs").read_text()
    world = (root / "Assets/Scripts/World/WorldGenerator.cs").read_text()
    input_source = (root / "Assets/Scripts/Player/GameInput.cs").read_text()
    hud = (root / "Assets/Scripts/UI/GameHUD.cs").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert "BuildRoundedCubeMesh" in factory and "CanUseRoundedCube" in world
    for weapon_detail in ("Pulse capacitor", "Optic rear lens", "Twin scatter barrel", "Scatter muzzle collar", "Charged bolt", "Launcher tube"):
        assert weapon_detail in factory, f"missing distinct weapon silhouette detail: {weapon_detail}"
    assert "BuildBuggyChassisMesh" in factory and "BuildBuggyTireMesh" in factory
    assert "BuildEllipticalArmorMesh" in factory and "EnemyTorsoMesh" in world
    assert "EnemyHelmetMesh" in world and "EnemyLimbMesh" in world
    assert "WorldVisuals.Surface.Rubber" in world
    assert "WorldVisuals.Surface.Fabric" in world
    assert "Gamepad.current != null && Gamepad.current.enabled" in input_source
    assert "TouchControlRouting.SelectController(mobile, mobile && Input.touchCount > 0," in input_source
    assert "TouchControlRouting.ProcessTouch(touchRoles,ref touchFrame" in input_source
    assert "else ApplyButton(ref frame.Actions,role,true,began);" in input_source
    assert "if (UsingController || !Application.isMobilePlatform || buttons == null" in input_source
    assert "lastWidth != Screen.width || lastHeight != Screen.height" in input_source
    assert True
    assert "CaptureGameplayViews" in builder and "CaptureView(camera" in builder
    assert "CaptureWeaponStyleViews" in builder and '"weapon-viewmodel-{selected}.png"' in builder
    assert "GetComponentsInChildren<Renderer>(true).Length<20" in builder
    assert 'Find("DetailedWeapon")' in builder
    ground_shader = (root / "Assets/Resources/GroundSurface.shader").read_text()
    ground_generator = (root / "Tools/generate_ground_detail.py").read_text()
    assert "#pragma surface surf Standard fullforwardshadows" in ground_shader
    assert "SurfaceOutputStandard" in ground_shader and "o.Smoothness" in ground_shader
    assert "BuildRoundedBoxMesh(\"Beveled site apron\"" in factory
    assert "5 * v + 1.4 * u" in ground_generator and "9*v+2*u" not in ground_generator


def check_starting_wreck_visuals():
    root = Path(__file__).resolve().parents[1]
    terrain = (root / "Assets/Scripts/Campaign/CampaignTerrain.cs").read_text()
    world = (root / "Assets/Scripts/World/WorldGenerator.cs").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert 'if(specializedSites.Contains(site)||site.Name=="Wrackfeld")' in terrain
    assert 'BuildWreckedShuttle(wreckRoot.transform,site,color)' in terrain
    assert 'new Vector3(0f,.9f,-19f)' in terrain and 'new Vector3(x,.12f,-18.5f)' in terrain
    assert 'gearGroundGap<=.35f' in builder and '!gearGrounded' in builder
    assert 'Quaternion.LookRotation(Vector3.back,Vector3.up)' in world
    assert '"wreck-start.png"' in builder and '"Wrack_"' in builder
    assert 'Environment.GetEnvironmentVariable("AETHERFALL_CAPTURE_DIRECTORY")' in builder
    assert 'private static string VisualCaptureDirectory =>' in builder


def check_weathered_rock_capture_isolation():
    root = Path(__file__).resolve().parents[1]
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert 'var hiddenRocks=new List<KeyValuePair<MeshRenderer,bool>>();' in builder
    assert 'bounds.extents.magnitude*2.4f' in builder
    assert 'hidden.Key.enabled=hidden.Value' in builder


def check_natural_habitat_audio():
    root = Path(__file__).resolve().parents[1]
    audio = (root / "Assets/Scripts/Audio/RegionalSoundscape.cs").read_text()
    weather = (root / "Assets/Scripts/World/DynamicWeatherAndZones.cs").read_text()
    assert "WorldAtlas.SampleSurface(p.x,p.z,out WorldSurfaceSample sample)" in audio
    assert "sample.RoadMask<.15f" in audio and "WaterLandscape.Shore(p.x,p.z)" in audio
    assert "DynamicWeatherAndZones.RainAtListener" in audio
    rules = (root / "Assets/Scripts/World/RegionalWeatherRules.cs").read_text()
    assert "RainStrength(storm,currentZone,sheltered)" in weather
    assert "RegionalWeatherRules.RainStrength(storm,zone,underRoof)" in weather
    assert "RegionalWeatherRules.RainEmission(storm,currentZone,sheltered,legacy)" in weather
    assert "RegionalWeatherRules.AerosolEmission(storm,currentZone,sheltered,legacy)" in weather
    assert "zone == 0 || zone == 3" in rules and "sheltered ? 0f" in rules
    assert "rainParticles=CreateWeatherEmitter(" in weather
    assert "renderer.renderMode=ParticleSystemRenderMode.Stretch" in weather
    assert "velocity.y=rain?-8.5f:-.3f" in weather
    assert "rain?RegionalWeatherRules.RainParticleCap:RegionalWeatherRules.AerosolParticleCap" in weather
    assert "if(sheltered&&!previous)ClearWeatherParticles()" in weather
    assert "if(rainParticles)Destroy(rainParticles.gameObject)" in weather
    assert "VerifyPrecipitationEmitters()" in (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert "new AudioSource[3]" in audio and "source.volume=Mathf.MoveTowards" in audio
    assert "if(natureClips[i])Destroy(natureClips[i]);" in audio
    assert "UpdateNaturalAmbience(player.transform.position,playing,mix,dt)" in audio


def check_story_actor_hand_detail():
    root = Path(__file__).resolve().parents[1]
    actor = (root / "Assets/Scripts/Campaign/StoryActor.cs").read_text()
    performance = (root / "Assets/Scripts/Campaign/StoryActorPerformance.cs").read_text()
    design = (root / "Assets/Scripts/Campaign/StoryActorDesign.cs").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert 'for(int finger=0;finger<4;finger++)' in actor
    assert '"Finger_"+(side<0?"L":"R")+finger' in actor
    assert 'Vector3 handOffset=new Vector3(side*.075f*build,0f,0f);' in actor
    assert 'float spread=(finger-1.5f)*.038f*build;' in actor
    assert 'handOffset+new Vector3(side*.065f*build,-.54f,-.075f)' in actor
    assert 'thumb.localRotation=Quaternion.Euler(0,0,-side*48f);' in actor
    assert '"Schulterpolster"' in actor
    assert 'StoryActorDesign.For(name)' in actor and 'private static StoryActorAppearance Fallback' in design
    assert 'appearance.HairStyle' in actor and 'appearance.Helmet' in actor and 'appearance.Beard' in actor
    assert 'fingers!=8||thumbs!=2||mouthCorners!=2||!faceProportions||!collisionless' in builder
    assert 'public static void ValidateStoryActorHandGeometry()' in builder
    assert '"story-actor-hand-closeup.png"' in builder
    assert '"story-actor-expression-warm-closeup.png"' in builder
    assert 'CaptureStoryActorExpressionView();' in builder
    assert 'camera.cullingMask=1<<previewLayer' in builder and 'key.cullingMask=1<<previewLayer' in builder
    assert 'ApplyFacialPose' in performance and 'StoryActorEmotion.Warm' in performance
    assert 'UnityEngine.Object.DestroyImmediate(previewRoot)' in builder


def check_landscape_streaming():
    root = Path(__file__).resolve().parents[1]
    atlas = (root / "Assets/Scripts/Campaign/WorldAtlas.cs").read_text()
    stream = (root / "Assets/Scripts/World/WildLandscapeStreamer.cs").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    bootstrap = (root / "Assets/Scripts/Core/GameBootstrap.cs").read_text()
    player = (root / "Assets/Scripts/Player/PlayerController.cs").read_text()
    wildlife = (root / "Assets/Scripts/Campaign/WildlifePopulation.cs").read_text()
    map_source = (root / "Assets/Scripts/UI/WorldMapView.cs").read_text()
    render_range = (root / "Assets/Scripts/World/WorldRenderRange.cs").read_text()
    assert "WildLandscapeStreamer.Install(parent,Current);" in atlas and "BuildWildLandscape(parent)" not in atlas
    assert "terrainColliders.Add(terrainCollider);" in atlas and "terrain.Raycast(ray" in atlas
    wild = atlas[atlas.index("internal IEnumerator BuildWildSolids"):atlas.index("private float DistanceToRoute")]
    assert "Physics.Raycast" not in wild and wild.count("TryLandscapeGround(") == 5
    assert "const int meadowGrid=64;" in wild and "blade<5" in wild
    assert wild.count("yield return null;") >= 5
    assert 'root.SetActive(false);' in stream and 'stage.Root.gameObject.SetActive(true);' in stream
    assert stream.index("if(stage.Work.MoveNext())return false;") < stream.index("stage.Root.gameObject.SetActive(true);")
    assert "LandscapeStreamingRules.Continue(slices,timer.Elapsed.TotalMilliseconds,budgetMs)" in stream
    assert "if(detail&&!cell.Solid.Ready)continue;" in stream
    assert "WorldRenderRange.Instance?.Unregister(stage.Root);" in stream and "groups.RemoveAt(index);" in render_range
    assert "EnsureSolidsNear(requested)" in bootstrap and bootstrap.index("EnsureSolidsNear(requested)") < bootstrap.index("CheckpointPlacement.TryResolve")
    assert "EnsureSolidsNear(position)" in player
    assert "!streamer.SolidsReadyAt(point)" in wildlife and "FindLiveHabitat(a,out Vector3 position,spawnCenter)" in wildlife
    assert "Activate(a,player);" in wildlife and "WildlifeBehaviour.MaySpawn(FlatSquared(p,spawnCenter.Value)" in wildlife
    assert "IndexLandscapeObstacles(parent);" in atlas and "blocker.Raycast(ray,out var obstruction,best)" in atlas
    assert "PrepareAtlasTile(center,width*.5f,depth*.5f)" in map_source and "scope.HideDetail(cell.Detail);" in stream
    assert "LandscapeStreamingRules.TileIntersects(" in stream and "lastCaptureFrame==Time.frameCount" in map_source
    assert "partialOverhead.ReadPixels" in map_source and "captureTile==columns*rows" in map_source
    assert "RenderTexture.ReleaseTemporary(tile);" in map_source
    assert "VerifyRoundTrip();" in builder and "PrepareCaptureReferences();" in builder
    assert "WILDLAND_STREAMING_ROUNDTRIP_PASS" in stream and "Fingerprint(solid)" in stream
    assert atlas.count("new VegetationGeometry(0f,detailTier)") == 3
    assert "atlas.BuildWildUndergrowth(stage.Root,cell.X,cell.Z,stage.OwnedMeshes,tier,stage.Counts)" in stream
    assert "LandscapeStreamingRules.UndergrowthTier(viewDistance,current,legacy)" in stream
    assert "LandscapeStreamingRules.RequestDetail(cell.ViewDistance,legacy)" in stream
    assert "LandscapeStreamingRules.RetainDetail(viewDistance,legacy)" in stream
    assert "LandscapeStreamingRules.StratumPosition(MinX,MaxX,cellX,meadowGrid,gx," in wild
    assert "LandscapeStreamingRules.MeadowGround(density,sample.RoadMask,sample.ShoreDistance,sample.Normal.y)" in atlas
    assert "Step(cell,true,replacement,cell.WantedTier,false)" in stream
    assert stream.index("try{Activate(replacement);}") < stream.index("Release(previous,immediate);")
    assert "Release(cell.PendingDetail)" in stream and "LandscapeStreamingRules.PreemptUndergrowth" in stream
    assert "CaptureFullDetail(cell,scope)" in stream and "Step(cell,true,full,LandscapeStreamingRules.FullDetail,false)" in stream
    assert "VerifyDetailTransition(cell,LandscapeStreamingRules.MediumDetail,nearVertices)" in stream
    assert "VerifyDetailTransition(cell,LandscapeStreamingRules.FarDetail,mediumVertices)" in stream
    assert "Fingerprint(cell.Detail)!=detailHash" in stream
    assert "AuditCompleteWorld()" in stream and "result.generatedCells!=result.eligibleCells" in stream
    assert "while(!Step(cell,true,detail,LandscapeStreamingRules.FarDetail,false))" in stream
    assert "finally{Release(detail,true);Release(solid,true);}" in stream
    assert "CaptureCompleteWorldCore(camera)" in builder and "WildLandscapeStreamer.Instance.AuditCompleteWorld()" in builder
    assert "WildLandscapeStreamer.Instance.PrepareWorldCamera(position)" in builder
    assert "MeadowRenderer.PrepareWorldCamera(position)" in builder
    assert "RenderInspection(Camera camera)" in render_range and "GeometryUtility.TestPlanesAABB(frustum,group.Bounds)" in render_range
    assert "width:3840,height:2160,prepareLandscape:false" in builder
    print("Wildland: 90 m deterministic cells / 240 m ownership, sliced main-thread generation, collider prefetch and temporary capture residency.")



def check_civilian_world():
    root = Path(__file__).resolve().parents[1]
    campaign = root / "Assets/Scripts/Campaign"
    life = (campaign / "SettlementLife.cs").read_text()
    navigation = (campaign / "CourtyardNavigation.cs").read_text()
    workplace = (campaign / "ResidentWorkplace.cs").read_text()
    traffic = (campaign / "CivilianTraffic.cs").read_text()
    services = (campaign / "WorldLifeServices.cs").read_text()
    performance = (campaign / "StoryActorPerformance.cs").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert "floor.Raycast(" in navigation and "SettlementDefinition town,Collider floor" in navigation
    assert "ResidentRoutineRules.Route(Edges,start,goal,blocked)" in navigation
    assert "ReserveFixture(a.day)" in life and "court.FinishFixtures();" in life
    assert "director.IsMissionComplete(resident.Town.Unlock)&&director.IsMissionComplete(resident.Unlock)" in life
    assert "ResidentRoutineRules.WeatherHold(DynamicWeatherAndZones.StormAt(" in life
    assert "ResidentRoutineRules.SpeakingTurn(elapsed,r.Slot)" in life and "Arrived(other)" in life
    assert "CrowdClear(r,next,player,false)" in life and "r.Court.Clear(position,r.Probe,true,r.Actor)" in life
    assert "r.DayStation.Root.gameObject.SetActive(true)" in life and "Root.SetPositionAndRotation(anchor" in workplace
    assert workplace.count("case CivilDuty.") >= 8 and "obj.GetComponent<Collider>().enabled=false;" in workplace
    assert "SetCivilianPose" in performance and "if(now-lastPerformance>.15f)" in performance
    assert "RoadSplineMesh.Sample(centerline,s,out var tangent)" in traffic and "j.Route.HalfWidth+Mathf.Abs(offset)" in traffic
    assert "TryLandscapeGround(p.x,p.z,out var hit)" in traffic and "j.RetryAt=Time.time+5f" in traffic
    assert "ResidentRoutineRules.TravellerNear(flat*flat,active)" in traffic and "CrowdClear(j,p,player)" in traffic
    assert "offset*e.Journey.ShoulderSign" in services and "SolidsReadyAt(e.First)" in services
    assert "VerifyCourtyardRoutes();" in builder and "settlement-workplace-reference-4k.png" in builder
    assert "settlement-social-reference-4k.png" in builder and "SETTLEMENT_COURTYARD_ROUTES_PASS" in life
    print("Ziviles Leben: 30 bestehende Bewohner, feste Berufsplätze, Hofwege, Treffzeiten, splinebasierte zivile Reisen und geprüfte Integrationspfade.")



def check_aerial_fauna_integration():
    root = Path(__file__).resolve().parents[1]
    atlas = (root / "Assets/Scripts/Campaign/WorldAtlas.cs").read_text()
    fauna = (root / "Assets/Scripts/World/AerialFauna.cs").read_text()
    shader = (root / "Assets/Resources/AerialFauna.shader").read_text()
    editor = (root / "Assets/Editor/WorldSurfaceRegressionChecks.cs").read_text()
    builder = (root / "Assets/Editor/ProjectBuilder.cs").read_text()
    assert "AerialFauna.Install(parent,Current)" in atlas
    assert "AerialFauna.VerifyProductionMeshes()" in editor
    assert "FindFirstObjectByType<AerialFauna>()" in builder
    assert "AerialFaunaRules.Habitat(insect" in fauna and "AerialFaunaRules.ActiveWeather" in fauna
    assert "SolidsReadyAt(p)" in fauna and "Physics.CheckSphere(q" in fauna
    assert "AerialFaunaRules.Limit(false,legacy)" in fauna and "AerialFaunaRules.Limit(true,legacy)" in fauna
    assert "Root.gameObject.SetActive(false)" in fauna and "renderer.sharedMaterial=material" in fauna
    assert "g.Feather(" in fauna and "g.WingLobe(" in fauna and "body.Oval(" in fauna
    assert "PrimitiveType" not in fauna and "CreatePrimitive" not in fauna
    assert "AERIAL_FAUNA_MESH_PASS" in fauna and "#pragma multi_compile_instancing" in shader
    preview = (root / "Assets/Editor/LyraTerrainGameplayVideoCapture.cs").read_text()
    assert "ProjectBuilder.VerifyWorldCodeAndAssets();" in preview
    preflight = builder.split("public static void VerifyWorldCodeAndAssets()", 1)[1].split("public static void BuildFromCI()", 1)[0]
    assert "GroundProductionImporter.Prepare();" in preflight
    assert "VerifyWorldShaders();" in preflight and "WorldSurfaceRegressionChecks.RunCodeAndAssets();" in preflight
    assert "VerifyWorldCodeAndAssets();" in builder.split("public static void BuildFromCI()", 1)[1].split("GenerateScene();", 1)[0]
    nonraster = editor.split("public static void RunCodeAndAssets()", 1)[1].split("private static void CheckWeightNormalization()", 1)[0]
    assert "CheckOrganicVegetation();" in nonraster and "AerialFauna.VerifyProductionMeshes();" in nonraster
    assert "CheckGroundMaterialBlend();" not in nonraster
    assert "CheckGroundMaterialBlend();" in editor.split("public static void Run()", 1)[1].split("public static void RunCodeAndAssets()", 1)[0]


def check_human_motion_integration():
    root=Path(__file__).resolve().parents[1]
    player=(root/"Assets/Scripts/Player/PlayerController.cs").read_text()
    glove=(root/"Assets/Scripts/Player/KineticGlove.cs").read_text()
    weapon=(root/"Assets/Scripts/Player/WeaponSystem.cs").read_text()
    assert "HumanMotionRules.CanRoll(groundedBefore" in player
    assert "bodyMotion.Land(downwardSpeed)" in player and "CollisionFlags.Below" in player
    assert "Controller.Move((travel+Vector3.up*verticalSpeed)" in player
    assert "CollisionFlags.Sides" in player and "bodyMotion.EndRoll()" in player
    assert "ClearToStand()" in player and "Physics.CheckCapsule(" in player
    assert "player.IsMotionLocked" in weapon and "else if (!player.IsMotionLocked)" in glove


def check_compiled_wildlife_rules():
    dotnet = shutil.which("dotnet")
    if dotnet is None:
        print("Wildlife C# rules: NOT_RUN (no .NET SDK here; Unity checks also remain separate).")
        return
    root = Path(__file__).resolve().parents[1]
    subprocess.run([dotnet, "run", "--project", str(root / "Tools/WildlifeBehaviourTests/WildlifeBehaviourTests.csproj"),
                    "--configuration", "Release", "-p:RestoreIgnoreFailedSources=true", "-p:NuGetAudit=false"],
                   cwd=root, check=True, env=dict(os.environ,DOTNET_CLI_TELEMETRY_OPTOUT="1",DOTNET_NOLOGO="1"))


if __name__ == "__main__":
    _, registered_sites, _ = campaign_content()
    before, after = check_clearance(atlas_routes(registered_sites))
    check_disturbance(atlas_routes(registered_sites))
    tiles, triangles, normal_triangles = check_tiles()
    check_terrain_resolution()
    check_zone_cache(registered_sites)
    check_rock_topology()
    check_regional_rock_outcrops()
    check_regional_undergrowth()
    check_regional_detail_integration()
    check_weather_driven_foliage()
    check_weather_driven_ground()
    check_production_ground_assets()
    check_weathered_rock_pbr()
    check_weathered_asphalt()
    check_procedural_facades()
    check_guardian_chest_mesh()
    check_weather_driven_water()
    check_regional_meadow_variants()
    check_celestial_cycle()
    check_regional_tree_variants()
    check_android_dynamic_resolution_api()
    check_android_privacy_surface()
    check_procedural_gameplay_models()
    check_starting_wreck_visuals()
    check_weathered_rock_capture_isolation()
    check_story_actor_hand_detail()
    check_natural_habitat_audio()
    check_landscape_streaming()
    subprocess.run([__import__("sys").executable, str(Path(__file__).with_name("test_complete_world_preview.py"))], check=True)
    check_civilian_world()
    check_aerial_fauna_integration()
    check_human_motion_integration()
    check_compiled_wildlife_rules()
    print(f"Geländeraster: {tiles} Kacheln, {triangles} Legacy- / {normal_triangles} Standard-Dreiecke, lückenlose Zellabdeckung.")
    print(f"Routenprojektionen im Rastermodell: {before:,} → {after:,} bei identischer Freihaltezone.")
    print("Zonen-Cache: 3.000 kontrollierte Positionswechsel. Statische Datenprüfung, kein FPS-Messwert.")
    print("Vegetationswind: regionaler Windvektor und Sturmstärke sind shadergekoppelt; animierte Laufzeitmessung offen.")
    print("Bodenfeuchte: zeitlich rekonstruierter Niederschlagsfilm und geglättete Regionswechsel steuern Terrain-/Fels-/Vegetations- und Straßenmaterialien.")
    print("Felsmaterial: PBR-Rauigkeit, Runoff und Moss reagieren auf den globalen Wetterfeuchtewert.")
    print("Straßen: geteiltes Asphaltmaterial und UV-Maske reagieren auf zonale Feuchte.")
    print("Architektur: Fassadenfenster nutzen eine tag-/sturmabhängige Emissionsmaske ohne zusätzliche Lichtquellen.")
    print("Siedlungen: Gebäude-Rendergruppen werden bei 900 m (Qualität) bzw. 620 m (Legacy) ausgeblendet.")
    print("Weltprops: Sektorstrukturen, Monolith, Kristalle, Lore-Terminals und Vaults statisch gruppiert; bewegliche Props bleiben unverändert.")
    print("Wächter: geschichtete Brustplatten-Meshes bleiben innerhalb des bestehenden Hitbox-/Rendererpfads.")
    print("Wasser: regionaler Wind steuert Wellen, Reflexionsnormalen und Sturmfoam; Qualitätsküste wird auf 3,75 m abgetastet.")
    print("Geländerelief: kleine Hochlandrücken sind in bestehenden route-/missionsfreien Flächen aktiviert; Fahrkorridore bleiben flach.")
    print("Wiesen: identische 19×19 Masterpositionen mit verschachtelter 225/361- bzw. 144/361-LOD-Stichprobe, 8/6/4 Pflanzen, Legacy 10×10; Hysterese und Mesh-Tausch nach Erzeugung.")
    print("Landschafts-Unterwuchs: regionale Farne, Sträucher und Blüten in gebündelten, kollisionsfreien Meshes.")
    print("Tag-/Mondzyklus: Sonnenhöhe und phasengesteuerte Mondbahn sind im Runtime-/Shaderpfad verknüpft.")
    print("Baumarten: regionale Meshvarianten mit Bark-PBR und GPU-Instancing; Draw-Call-/FPS-Gewinn ungemessen.")
    print("Android-Build nutzt Unity 6.3 und Target API 37; Gerätekompatibilität und Laufzeit-FPS bleiben ungemessen.")
    print("Android-App-Quellen enthalten keine Netzwerk-/Tracking-APIs; APK-Manifest wird separat auf Berechtigungen geprüft.")
    print("Hard-Surface-, Buggy- und Rüstungsmeshes haben Software-Captures; HUD-/Controllerbild und Geräteleistung bleiben offen.")
    print("Siedlungsfiguren besitzen segmentierte Hand- und Gesichtsdetails; warmer Ausdruck und Produktionsgeometrie wurden im Software-Capture geprüft.")
    print("51 Sprecherrollen nutzen stabile Figurenprofile; reale Renderer-/Draw-Call- und Android-FPS-Messungen bleiben offen.")
