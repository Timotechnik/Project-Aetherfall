"""Install Aetherfall's ground PBR shader, texture importer, and terrain binding."""
from __future__ import annotations

import argparse
import shutil
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
PAYLOAD = ROOT / "Tools/ground_integration"
WORLD_ATLAS = Path("Assets/Scripts/Campaign/WorldAtlas.cs")
SHADER = Path("Assets/Resources/GroundSurface.shader")
IMPORTER = Path("Assets/Editor/GroundPbrTexturePostprocessor.cs")
IMPORTER_META = Path("Assets/Editor/GroundPbrTexturePostprocessor.cs.meta")
MARKER = "AETHERFALL_GROUND_PBR_V1"

OLD_MATERIAL = """            var material = new Material(Resources.Load<Shader>("GroundSurface"));
            material.mainTexture = ground;
            material.SetTexture("_DetailTex", Resources.Load<Texture2D>("GroundDetail"));
            if (!WorldRenderRange.LegacyMode) material.EnableKeyword("GROUND_BUMP");
"""
NEW_MATERIAL = """            var groundShader = Resources.Load<Shader>("GroundSurface");
            if (!groundShader || !groundShader.isSupported)
                throw new System.InvalidOperationException("The Aetherfall PBR ground shader is missing or unsupported.");
            var material = new Material(groundShader) { name = "Aetherfall terrain PBR", enableInstancing = true };
            material.mainTexture = ground;
            SetGroundTexture(material, "_SoilAlbedo", "soil_albedo");
            SetGroundTexture(material, "_SoilMaps", "soil_maps");
            SetGroundTexture(material, "_SandAlbedo", "sand_albedo");
            SetGroundTexture(material, "_SandMaps", "sand_maps");
            SetGroundTexture(material, "_GrassAlbedo", "grass_albedo");
            SetGroundTexture(material, "_GrassMaps", "grass_maps");
            SetGroundTexture(material, "_ForestAlbedo", "forest_albedo");
            SetGroundTexture(material, "_ForestMaps", "forest_maps");
            SetGroundTexture(material, "_MudAlbedo", "mud_albedo");
            SetGroundTexture(material, "_MudMaps", "mud_maps");
            SetGroundTexture(material, "_GravelAlbedo", "gravel_albedo");
            SetGroundTexture(material, "_GravelMaps", "gravel_maps");
            SetGroundTexture(material, "_RockAlbedo", "rock_albedo");
            SetGroundTexture(material, "_RockMaps", "rock_maps");
"""
TEXTURE_HELPER_ANCHOR = """        private ReliefAssets CreateReliefAssets()
"""
TEXTURE_HELPER = """        private static void SetGroundTexture(Material material,string property,string asset)
        {
            var texture=Resources.Load<Texture2D>("GroundPBR/"+asset);
            if(!texture)throw new System.InvalidOperationException("Missing terrain PBR texture Assets/Resources/GroundPBR/"+asset+".png");
            if(!material.HasProperty(property))
                throw new System.InvalidOperationException("Missing terrain shader property "+property);
            if(texture.width!=4096 || texture.height!=4096 || texture.mipmapCount<2)
                throw new System.InvalidOperationException("Invalid 4K terrain texture or missing mipmaps: "+asset);
            material.SetTexture(property,texture);
        }

        private ReliefAssets CreateReliefAssets()
"""
OLD_HEIGHT_UV = "uv[index] = new Vector2(vertex.x / 3.5f, vertex.z / 3.5f);"
NEW_HEIGHT_UV = "uv[index] = new Vector2(vertex.x / 18f, vertex.z / 18f);"
OLD_WETNESS = """                colors[index].a = 1f;
"""
NEW_WETNESS = """                float shoreMoisture=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(1f,72f,Mathf.Max(0f,shore[index])));
                float soilMoisture=Mathf.PerlinNoise(wx*.0091f+241f,wz*.0091f+53f);
                colors[index].a=Mathf.Clamp01(.08f+soilMoisture*.42f+shoreMoisture*.50f);
"""
GROUND_COLOR_ANCHOR = """                colors[index] = Color.Lerp(colors[index],new Color(.30f,.29f,.26f),developed[index]*.55f);
"""
SHORE_ANCHOR = "                shore[index] = WaterLandscape.Shore(wx,wz);"
OLD_INSTALLED_COMMENT = """                // The regional texture alpha receives generated moisture below.
"""
OLD_INSTALLED_SHORE_WETNESS = """                shore[index] = WaterLandscape.Shore(wx,wz);
                float shoreMoisture=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(1f,72f,Mathf.Max(0f,shore[index])));
                float soilMoisture=Mathf.PerlinNoise(wx*.0091f+241f,wz*.0091f+53f);
                colors[index].a=Mathf.Clamp01(.08f+soilMoisture*.42f+shoreMoisture*.50f);
"""


def replace_once(source: str, old: str, new: str, label: str) -> str:
    count = source.count(old)
    if count != 1:
        raise RuntimeError(f"Expected one {label} integration anchor, found {count}.")
    return source.replace(old, new, 1)


def write_atomic(path: Path, contents: str) -> None:
    temporary = path.with_suffix(path.suffix + ".ground-pbr.tmp")
    try:
        temporary.write_text(contents, encoding="utf-8", newline="\n")
        temporary.replace(path)
    finally:
        temporary.unlink(missing_ok=True)


def install(project: Path, check_only: bool) -> None:
    world_path = project / WORLD_ATLAS
    shader_path = project / SHADER
    importer_path = project / IMPORTER
    importer_meta_path = project / IMPORTER_META
    if not world_path.is_file() or not shader_path.is_file():
        raise RuntimeError(f"{project} is not an Aetherfall Unity project.")

    atlas = world_path.read_text(encoding="utf-8")
    shader = shader_path.read_text(encoding="utf-8")
    # The merged world uses UV2/UV3/UV4 for nine material channels.
    # Never apply the historical UV or vertex-alpha rewrite to this layout.
    if "uv4_MaterialWeights" in shader:
        if "_GroundAlbedoArray" in shader or "_GroundMapsArray" in shader:
            provider = project / "Assets/Scripts/Campaign/GroundTextureArrays.cs"
            if not provider.is_file() or "GroundTextureArrays.BindResources(material);" not in atlas:
                raise RuntimeError("Merged world ground array provider is missing or disconnected.")
            source = provider.read_text(encoding="utf-8")
            for prop in ("_GroundAlbedoArray", "_GroundMapsArray"):
                if prop not in shader or f'material.SetTexture("{prop}",' not in source:
                    raise RuntimeError(f"Merged world is missing array binding {prop}.")
            for index in range(7):
                for prop in ("_GroundAlbedoArray", "_GroundMapsArray"):
                    if f"SAMPLE_GROUND({prop},{index},pbrCoords)" not in shader:
                        raise RuntimeError(f"Missing ground array sample {prop} layer {index}.")
        else:
            required = ("_Soil", "_Sand", "_Grass", "_Forest", "_Mud", "_Gravel", "_Rock")
            for material in required:
                for suffix in ("Albedo", "Maps"):
                    prop = material + suffix
                    if f'SetGroundTexture(material, "{prop}",' not in atlas or prop not in shader:
                        raise RuntimeError(f"Merged world is missing PBR binding {prop}.")
        for channel in (1, 2, 3):
            if f"SetUVs({channel}," not in atlas and f"SetUVs({channel}, " not in atlas:
                raise RuntimeError(f"Merged world is missing UV channel {channel}.")
        if not importer_path.is_file() or importer_path.read_bytes() != (PAYLOAD / "GroundPbrTexturePostprocessor.cs").read_bytes():
            raise RuntimeError("Merged world texture import hook is missing or differs from payload.")
        if not importer_meta_path.is_file() or "6b9e8d0f66c647d6b602bc4dc7b8f017" not in importer_meta_path.read_text(encoding="utf-8"):
            raise RuntimeError("Merged world texture importer metadata is invalid.")
        print(f"Merged nine-channel ground PBR integration is installed in {project}; legacy patch skipped.")
        return
    if MARKER in shader:
        if NEW_MATERIAL in atlas and TEXTURE_HELPER in atlas and NEW_HEIGHT_UV in atlas:
            if shader != (PAYLOAD / "GroundSurface.shader").read_text(encoding="utf-8"):
                raise RuntimeError("Installed ground shader differs from the integration payload.")
            if not importer_path.is_file() or "GroundPbrTexturePostprocessor" not in importer_path.read_text(encoding="utf-8"):
                raise RuntimeError("The shader and terrain bindings are installed, but the texture import hook is missing.")
            if not importer_meta_path.is_file() or "6b9e8d0f66c647d6b602bc4dc7b8f017" not in importer_meta_path.read_text(encoding="utf-8"):
                raise RuntimeError("The Unity texture import hook metadata is missing or has changed.")
            if importer_path.read_bytes() != (PAYLOAD / "GroundPbrTexturePostprocessor.cs").read_bytes():
                raise RuntimeError("Installed ground texture import hook differs from the payload.")
            if OLD_INSTALLED_SHORE_WETNESS in atlas and OLD_INSTALLED_COMMENT in atlas:
                atlas = replace_once(
                    atlas, OLD_INSTALLED_SHORE_WETNESS, SHORE_ANCHOR, "previous moisture insertion"
                )
                atlas = replace_once(
                    atlas, OLD_INSTALLED_COMMENT, NEW_WETNESS, "previous terrain alpha assignment"
                )
                if check_only:
                    raise RuntimeError(f"Ground PBR integration needs a moisture-order correction in {project}.")
                write_atomic(world_path, atlas)
                print(f"Corrected terrain moisture ordering in {project}.")
                return
            if NEW_WETNESS not in atlas:
                raise RuntimeError("The PBR shader is installed but the regional moisture mask is missing.")
            if atlas.index(NEW_WETNESS) < atlas.index(GROUND_COLOR_ANCHOR):
                raise RuntimeError("Regional moisture is overwritten by subsequent terrain colour assignment.")
            print(f"Ground PBR integration is already installed in {project}.")
            return
        raise RuntimeError("The shader is installed but the terrain material bindings are incomplete.")
    if "#pragma surface surf Lambert" not in shader:
        raise RuntimeError("GroundSurface.shader differs from the supported legacy shader; refusing to overwrite it.")
    if importer_path.exists() and "GroundPbrTexturePostprocessor" not in importer_path.read_text(encoding="utf-8"):
        raise RuntimeError(f"Refusing to overwrite an unrelated Unity import hook: {importer_path}")
    if importer_meta_path.exists() and "6b9e8d0f66c647d6b602bc4dc7b8f017" not in importer_meta_path.read_text(encoding="utf-8"):
        raise RuntimeError(f"Refusing to overwrite unrelated Unity metadata: {importer_meta_path}")

    atlas = replace_once(atlas, OLD_MATERIAL, NEW_MATERIAL, "ground PBR material")
    atlas = replace_once(atlas, TEXTURE_HELPER_ANCHOR, TEXTURE_HELPER, "ground texture loader")
    atlas = replace_once(atlas, OLD_HEIGHT_UV, NEW_HEIGHT_UV, "world-space detail scale")
    atlas = replace_once(atlas, OLD_WETNESS, NEW_WETNESS, "legacy terrain alpha")
    if atlas.count(SHORE_ANCHOR) != 1:
        raise RuntimeError(f"Expected one terrain shoreline anchor, found {atlas.count(SHORE_ANCHOR)}.")
    if check_only:
        print(f"Ground PBR integration patch applies cleanly to {project}.")
        return

    hook_source = PAYLOAD / "GroundPbrTexturePostprocessor.cs"
    hook_meta_source = PAYLOAD / "GroundPbrTexturePostprocessor.cs.meta"
    shader_source = PAYLOAD / "GroundSurface.shader"
    for path in (hook_source, hook_meta_source, shader_source):
        if not path.is_file():
            raise RuntimeError(f"Integration payload is incomplete: {path}")
    new_shader = shader_source.read_text(encoding="utf-8")
    if MARKER not in new_shader:
        raise RuntimeError("The bundled PBR shader is missing its version marker.")

    atlas_temp = world_path.with_suffix(".cs.ground-pbr.tmp")
    shader_temp = shader_path.with_suffix(".shader.ground-pbr.tmp")
    hook_temp = importer_path.with_suffix(".cs.ground-pbr.tmp")
    meta_temp = importer_meta_path.with_suffix(".meta.ground-pbr.tmp")
    for path in (atlas_temp, shader_temp, hook_temp, meta_temp):
        path.parent.mkdir(parents=True, exist_ok=True)
    try:
        atlas_temp.write_text(atlas, encoding="utf-8", newline="\n")
        shader_temp.write_text(new_shader, encoding="utf-8", newline="\n")
        shutil.copyfile(hook_source, hook_temp)
        shutil.copyfile(hook_meta_source, meta_temp)
        atlas_temp.replace(world_path)
        shader_temp.replace(shader_path)
        hook_temp.replace(importer_path)
        meta_temp.replace(importer_meta_path)
    finally:
        for path in (atlas_temp, shader_temp, hook_temp, meta_temp):
            path.unlink(missing_ok=True)
    print(f"Installed seven-material Unity terrain PBR integration into {project}.")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "project",
        nargs="?",
        type=Path,
        default=ROOT,
        help="Unity project root (defaults to this repository)",
    )
    parser.add_argument("--check", action="store_true", help="check patch anchors without writing files")
    args = parser.parse_args()
    install(args.project.resolve(), args.check)


if __name__ == "__main__":
    main()
