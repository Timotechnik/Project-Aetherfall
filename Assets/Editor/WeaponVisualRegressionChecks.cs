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
                    if (i == 4) Require(WeaponVisualFactory.FindDeep(model, "Side loading hatch") != null, "Loading hatch anchor is missing");
                    var renderers = model.GetComponentsInChildren<Renderer>(true);
                    rendererCounts.Add(renderers.Length);
                    Require(renderers.Length >= 20, $"Weapon {i} lacks visible detail");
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
                Require(opticTube && opticTube.GetComponent<Renderer>().sharedMaterial.name.Contains("dark gunmetal"),
                    "Optic housing was incorrectly assigned the glass material");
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
