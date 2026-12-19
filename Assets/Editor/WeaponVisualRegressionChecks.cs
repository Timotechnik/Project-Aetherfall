using System;
using System.Collections.Generic;
using System.Reflection;
using Aetherfall.Graphics;
using Aetherfall.Player;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    internal static class WeaponVisualRegressionChecks
    {
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        [MenuItem("Aetherfall/12. Weapon visual regressions")]
        public static void Run()
        {
            var root = new GameObject("Temporary weapon visual regression");
            try
            {
                var cameraObject = new GameObject("Regression camera");
                cameraObject.transform.SetParent(root.transform, false);
                cameraObject.AddComponent<Camera>();
                var weapons = root.AddComponent<WeaponSystem>();
                weapons.currentWeapon = WeaponSystem.WeaponType.Bolzenwerfer;
                var viewmodel = ProceduralAssetFactory.BuildViewmodelWeapon(cameraObject.transform);
                var rifle = viewmodel.transform.Find("ModularRifleMesh");
                Require(rifle != null, "Production rifle anchor is missing");
                var runtime = rifle.gameObject.AddComponent<WeaponVisualRuntime>();
                runtime.Initialize(weapons);
                Require(rifle.Find("WeaponStyle3").gameObject.activeSelf && !rifle.Find("WeaponStyle0").gameObject.activeSelf,
                    "Initial visual weapon does not match the equipped slot");
                // Enhance must be repair-safe and must not disable an already
                // imported model or its effects on a second invocation.
                WeaponVisualFactory.Enhance(rifle.parent);
                Require(rifle.Find("WeaponStyle3/DetailedWeapon") != null && rifle.Find("WeaponStyle3").gameObject.activeSelf,
                    "Repeated Enhance lost the selected detailed model");
                foreach (var renderer in rifle.Find("WeaponStyle3/DetailedWeapon").GetComponentsInChildren<Renderer>(true))
                    Require(renderer.enabled, $"Repeated Enhance disabled renderer {renderer.name}");

                string[] requiredMaps = { "albedo", "normal", "roughness", "metallic", "ao", "metallicgloss" };
                foreach (string material in new[] { "metal", "wood", "polymer" })
                {
                    foreach (string map in requiredMaps)
                    {
                        var texture = Resources.Load<Texture2D>($"Weapons/Textures/{material}_{map}");
                        Require(texture != null, $"Missing generated map {material}_{map}");
                        Require(texture.width == 4096 && texture.height == 4096,
                            $"Wrong dimensions for {material}_{map}: {texture.width}x{texture.height}");
                        var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture)) as TextureImporter;
                        Require(importer != null, $"Missing texture importer for {material}_{map}");
                        if (map == "normal") Require(importer.textureType == TextureImporterType.NormalMap,
                            $"Normal map has wrong importer type for {material}");
                        if (map != "albedo") Require(!importer.sRGBTexture, $"Data map is sRGB for {material}_{map}");
                    }
                }

                string[] atlasSlugs = { "impulse-pistol", "storm-rifle", "scatter-shotgun", "bolt-launcher", "rocket-launcher" };
                string[] atlasMaps = { "albedo", "albedo_ao", "normal", "metallicgloss", "ao", "roughness", "metallic" };
                for (int i = 0; i < 5; i++)
                {
                    foreach (string map in atlasMaps)
                    {
                        var texture = Resources.Load<Texture2D>($"Weapons/Atlases/Weapon{i}_{atlasSlugs[i]}/{map}");
                        Require(texture != null, $"Missing baked atlas map Weapon{i}_{map}");
                        Require(texture.width == 4096 && texture.height == 4096,
                            $"Wrong baked atlas dimensions for Weapon{i}_{map}: {texture.width}x{texture.height}");
                        var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture)) as TextureImporter;
                        Require(importer != null, $"Missing baked atlas importer for Weapon{i}_{map}");
                        if (map == "normal") Require(importer.textureType == TextureImporterType.NormalMap,
                            $"Baked normal map has wrong importer type for Weapon{i}");
                        if (map == "albedo" || map == "albedo_ao")
                            Require(importer.sRGBTexture, $"Baked color map is not sRGB for Weapon{i}_{map}");
                        else Require(!importer.sRGBTexture, $"Baked data map is sRGB for Weapon{i}_{map}");
                    }
                }

                var rendererCounts = new List<int>();
                for (int i = 0; i < 5; i++)
                {
                    var style = rifle.Find("WeaponStyle" + i);
                    Require(style != null, $"Weapon style {i} is missing");
                    var model = style.Find("DetailedWeapon");
                    Require(model != null, $"Detailed model {i} is missing");
                    Require(WeaponVisualFactory.FindDeep(model, "MuzzleAnchor") != null, $"Muzzle anchor {i} is missing");
                    Require(model.localPosition == Vector3.zero && model.localRotation == Quaternion.identity && model.localScale == Vector3.one,
                        $"Imported root {i} was not normalized to identity/metre scale");
                    if (i == 0 || i == 1 || i == 3) Require(WeaponVisualFactory.FindDeep(model, "MagazineAnchor") != null, $"Magazine anchor {i} is missing");
                    if (i == 2) Require(WeaponVisualFactory.FindDeep(model, "PumpAnchor") != null, "Pump anchor is missing");
                    if (i == 3) Require(WeaponVisualFactory.FindDeep(model, "BoltAnchor") != null, "Bolt anchor is missing");
                    if (i == 4)
                    {
                        var hatch = WeaponVisualFactory.FindDeep(model, "Side loading hatch");
                        var hatchMesh = WeaponVisualFactory.FindDeep(model, "SideLoadingHatch");
                        Require(hatch && hatchMesh && hatchMesh.transform.IsChildOf(hatch),
                            "Loading hatch mesh was detached from its animated anchor");
                    }
                    var renderers = model.GetComponentsInChildren<Renderer>(true);
                    rendererCounts.Add(renderers.Length);
                    Require(renderers.Length >= 20, $"Weapon {i} lacks visible detail");
                    bool usesBakedAtlas = false;
                    foreach (var renderer in renderers)
                        usesBakedAtlas |= System.Array.Exists(renderer.sharedMaterials,
                            material => material && material.name.Contains("baked PBR atlas"));
                    Require(usesBakedAtlas, $"Weapon {i} does not use its weapon-specific baked atlas");
                    foreach (var renderer in renderers)
                    {
                        var collider = renderer.GetComponent<Collider>();
                        Require(!collider || !collider.enabled, $"Visual collider enabled on weapon {i}");
                        Require(renderer.sharedMaterials.Length > 0 && System.Array.TrueForAll(renderer.sharedMaterials, material => material && material.shader),
                            $"Missing material/shader on weapon {i} renderer {renderer.name}");
                        var filter = renderer.GetComponent<MeshFilter>();
                        Require(filter && filter.sharedMesh && filter.sharedMesh.uv.Length > 0,
                            $"Missing UVs on weapon {i} renderer {renderer.name}");
                    }
                }
                Require(new HashSet<int>(rendererCounts).Count > 1, "Weapon silhouettes unexpectedly share one renderer count");
                Require(rifle.Find("DetailedWeaponEffects/Detailed muzzle fire") != null, "Muzzle fire particles are missing");
                Require(rifle.Find("DetailedWeaponEffects/Detailed muzzle smoke") != null, "Muzzle smoke particles are missing");
                Require(rifle.Find("DetailedWeaponEffects/Detailed ejected shells") != null, "Shell particles are missing");
                foreach (string effectName in new[] { "Detailed muzzle fire", "Detailed muzzle smoke", "Detailed ejected shells" })
                {
                    var effect = rifle.Find("DetailedWeaponEffects/" + effectName);
                    var particleRenderer = effect.GetComponent<ParticleSystemRenderer>();
                    Require(particleRenderer.sharedMaterial != null, $"Particle material is missing for {effectName}");
                }
                var rifleModel=rifle.Find("WeaponStyle1/DetailedWeapon");
                var opticTube=WeaponVisualFactory.FindDeep(rifleModel,"Optic tube");
                var opticMaterial=opticTube ? opticTube.GetComponent<Renderer>().sharedMaterial : null;
                Require(opticMaterial && opticMaterial.name.Contains("baked PBR atlas") &&
                    !opticMaterial.name.Contains("glass"),
                    "Optic housing was incorrectly assigned the glass material instead of the baked atlas");
                var magazine=WeaponVisualFactory.FindDeep(rifleModel,"MagazineAnchor");
                Vector3 magazineRest=magazine.localPosition;
                runtime.PreviewReload(1,.7f);
                Require((magazine.localPosition-magazineRest).magnitude>.05f,"Reload did not move the detailed magazine");
                runtime.ResetPreview();
                const BindingFlags privateInstance=BindingFlags.Instance|BindingFlags.NonPublic;
                var flashField=typeof(WeaponVisualRuntime).GetField("flashParticles",privateInstance);
                var shellField=typeof(WeaponVisualRuntime).GetField("shellParticles",privateInstance);
                Require(flashField!=null&&shellField!=null,"Effect fields are unavailable for regression");
                for(int i=0;i<5;i++)
                {
                    runtime.PreviewShot(i);
                    var flash=(ParticleSystem)flashField.GetValue(runtime);
                    var shells=(ParticleSystem)shellField.GetValue(runtime);
                    Require(flash.particleCount>0,$"Fire {i} emitted no visible flash particles");
                    if(i==1||i==2||i==3)Require(shells.particleCount>0,$"Fire {i} emitted no shell particles");
                    if(i==0||i==4)Require(shells.particleCount==0,$"Fire {i} emitted shells for a weapon that must not eject them");
                    runtime.ResetPreview();
                }
                Debug.Log($"Weapon visual regression passed: five detailed models, renderer counts {string.Join("/", rendererCounts)}, original 4K PBR maps, reload motion and fire/shell effects present.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
