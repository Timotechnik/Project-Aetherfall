using Aetherfall.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aetherfall.Graphics
{
    /// <summary>Visual-only animation and effects for the detailed weapon models.</summary>
    public sealed class WeaponVisualRuntime : MonoBehaviour
    {
        private WeaponSystem weapons;
        private Transform rifle;
        private Vector3 rifleRest;
        private Quaternion rifleRestRotation;
        private readonly Transform[] styles = new Transform[5];
        private readonly Transform[] magazines = new Transform[5];
        private readonly Transform[] pumps = new Transform[5];
        private readonly Transform[] bolts = new Transform[5];
        private readonly Transform[] hatches = new Transform[5];
        private readonly Transform[] muzzles = new Transform[5];
        private readonly Renderer[] grips = new Renderer[5];
        private Transform handRoot;
        private Vector3[] magazineRest = new Vector3[5];
        private readonly Quaternion[] magazineRotation = new Quaternion[5];
        private readonly Vector3[] pumpRest = new Vector3[5];
        private readonly Quaternion[] boltRest = new Quaternion[5];
        private readonly Quaternion[] hatchRest = new Quaternion[5];
        private int displayed = -1;
        private float observedShot = float.NegativeInfinity;

        private GameObject effectsRoot;
        private Light muzzleLight;
        private ParticleSystem flashParticles;
        private ParticleSystem smokeParticles;
        private ParticleSystem shellParticles;
        private Material flashMaterial;
        private Material smokeMaterial;
        private Material shellMaterial;
        private Mesh shellMesh;

        public void Initialize(WeaponSystem weaponSystem)
        {
            weapons = weaponSystem;
            rifle = transform;
            rifleRest = rifle.localPosition;
            rifleRestRotation = rifle.localRotation;
            WeaponVisualFactory.Enhance(rifle.parent);
            handRoot = rifle.Find("RightArmViewmodel");
            for (int i = 0; i < 5; i++)
            {
                styles[i] = rifle.Find("WeaponStyle" + i);
                var model = styles[i] ? styles[i].Find("DetailedWeapon") : null;
                if (!model) continue;
                foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.name.IndexOf("ergonomic rounded grip", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        grips[i] = renderer;
                        break;
                    }
                }
                magazines[i] = WeaponVisualFactory.FindDeep(model, "MagazineAnchor");
                pumps[i] = WeaponVisualFactory.FindDeep(model, "PumpAnchor");
                bolts[i] = WeaponVisualFactory.FindDeep(model, "BoltAnchor");
                hatches[i] = WeaponVisualFactory.FindDeep(model, "Side loading hatch");
                muzzles[i] = WeaponVisualFactory.FindDeep(model, "MuzzleAnchor");
                if (magazines[i])
                {
                    magazineRest[i] = magazines[i].localPosition;
                    magazineRotation[i] = magazines[i].localRotation;
                }
                if (pumps[i]) pumpRest[i] = pumps[i].localPosition;
                if (bolts[i]) boltRest[i] = bolts[i].localRotation;
                if (hatches[i]) hatchRest[i] = hatches[i].localRotation;
            }
            CreateEffects();
            int initialWeapon = weapons ? Mathf.Clamp((int)weapons.currentWeapon, 0, 4) : 0;
            Select(initialWeapon);
        }

        private static Material ParticleMaterial(string textureName, Color color)
        {
            string resourceName = textureName == "particle_flash" ? "Weapons/WeaponParticleAdditive" : "Weapons/WeaponParticleAlpha";
            var shader = Resources.Load<Shader>(resourceName);
            if (!shader) shader = Shader.Find(textureName == "particle_flash" ? "Aetherfall/WeaponParticleAdditive" : "Aetherfall/WeaponParticleAlpha");
            if (!shader) return null;
            var material = new Material(shader) { name = "Weapon | " + textureName };
            material.SetTexture("_MainTex", Resources.Load<Texture2D>("Weapons/Textures/" + textureName));
            material.color = color;
            material.SetColor("_TintColor", color);
            return material;
        }

        private ParticleSystem CreateParticles(string name, Material material, bool meshParticles = false)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(effectsRoot.transform, false);
            var particles = obj.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = meshParticles ? 32 : 48;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = meshParticles ? 24f : 18f;
            shape.radius = .012f;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (meshParticles)
            {
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = shellMesh;
            }
            else renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return particles;
        }

        private void CreateEffects()
        {
            effectsRoot = new GameObject("DetailedWeaponEffects");
            effectsRoot.transform.SetParent(rifle, false);
            effectsRoot.transform.localPosition = Vector3.zero;

            var template = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            template.name = "Shell mesh template";
            template.transform.SetParent(effectsRoot.transform, false);
            template.SetActive(false);
            shellMesh = template.GetComponent<MeshFilter>().sharedMesh;
            var templateCollider = template.GetComponent<Collider>();
            if (templateCollider) templateCollider.enabled = false;

            flashMaterial = ParticleMaterial("particle_flash", new Color(1f, .72f, .25f, 1f));
            smokeMaterial = ParticleMaterial("particle_soft", new Color(.42f, .45f, .48f, .32f));
            flashParticles = CreateParticles("Detailed muzzle fire", flashMaterial);
            var flashMain = flashParticles.main;
            flashMain.startLifetime = .065f;
            flashMain.startSpeed = 2.2f;
            flashMain.startSize = .045f;
            flashMain.startColor = new Color(1f, .62f, .16f, 1f);
            flashMain.gravityModifier = 0f;

            smokeParticles = CreateParticles("Detailed muzzle smoke", smokeMaterial);
            var smokeMain = smokeParticles.main;
            smokeMain.startLifetime = .85f;
            smokeMain.startSpeed = .32f;
            smokeMain.startSize = new ParticleSystem.MinMaxCurve(.025f, .065f);
            smokeMain.startColor = new Color(.42f, .45f, .48f, .28f);
            smokeMain.gravityModifier = -.08f;
            var smokeShape = smokeParticles.shape;
            smokeShape.shapeType = ParticleSystemShapeType.Sphere;
            smokeShape.radius = .025f;

            var shellShader = Shader.Find("Standard");
            if (shellShader)
            {
                shellMaterial = new Material(shellShader) { name = "Weapon | ejected brass shell" };
                shellMaterial.SetColor("_Color", new Color(.72f, .48f, .18f));
                shellMaterial.SetFloat("_Glossiness", .55f);
                shellMaterial.SetFloat("_Metallic", .85f);
                shellMaterial.EnableKeyword("_METALLIC_SET");
            }
            shellParticles = CreateParticles("Detailed ejected shells", shellMaterial, true);
            var shellMain = shellParticles.main;
            shellMain.startLifetime = .72f;
            shellMain.startSpeed = 1.8f;
            shellMain.startSize = .018f;
            shellMain.startColor = new Color(.72f, .48f, .18f, 1f);
            shellMain.gravityModifier = 9.81f;
            var shellShape = shellParticles.shape;
            shellShape.shapeType = ParticleSystemShapeType.Sphere;
            shellShape.radius = .008f;

            var lightObject = new GameObject("Detailed muzzle light");
            lightObject.transform.SetParent(effectsRoot.transform, false);
            muzzleLight = lightObject.AddComponent<Light>();
            muzzleLight.type = LightType.Point;
            muzzleLight.color = new Color(1f, .62f, .24f);
            muzzleLight.range = 2.2f;
            muzzleLight.shadows = LightShadows.None;
            muzzleLight.enabled = false;
        }

        private void Select(int index)
        {
            displayed = index;
            for (int i = 0; i < styles.Length; i++)
                if (styles[i]) styles[i].gameObject.SetActive(i == index);
            AlignHand(index);
        }

        // Keep the articulated hand wrapped around the active detailed model's
        // grip.  The original viewmodel placed the palm 0.11 m above a grip at
        // (0, .03, -.20); the imported detailed grips sit at different heights,
        // so the hand is re-anchored per weapon instead of floating beside it.
        private void AlignHand(int index)
        {
            if (!handRoot || !grips[index]) return;
            Vector3 gripLocal = rifle.InverseTransformPoint(grips[index].bounds.center);
            Vector3 palmTarget = gripLocal + new Vector3(0f, .11f, 0f);
            handRoot.localPosition = palmTarget - new Vector3(0f, .14f, -.20f);
        }

        private Vector3 MuzzlePosition(int index, bool left = false, bool right = false)
        {
            if (!muzzles[index]) return transform.position + transform.forward * .5f;
            if (index == 2)
            {
                var side = left ? WeaponVisualFactory.FindDeep(muzzles[index].parent, "MuzzleAnchorLeft") : right ? WeaponVisualFactory.FindDeep(muzzles[index].parent, "MuzzleAnchorRight") : null;
                if (side) return side.position;
            }
            return muzzles[index].position;
        }

        private void EmitFlash(Vector3 position, int count)
        {
            if (!flashParticles) return;
            flashParticles.transform.position = position;
            flashParticles.Emit(count);
            if (muzzleLight)
            {
                muzzleLight.transform.position = position;
                muzzleLight.enabled = true;
            }
        }

        private void FireEffects(int index)
        {
            if (flashParticles) flashParticles.Play();
            if (smokeParticles) smokeParticles.Play();
            if (shellParticles) shellParticles.Play();
            if (index == 2)
            {
                EmitFlash(MuzzlePosition(index, true), 10);
                EmitFlash(MuzzlePosition(index, false, true), 10);
            }
            else EmitFlash(MuzzlePosition(index), 18);
            if (smokeParticles)
            {
                smokeParticles.transform.position = MuzzlePosition(index);
                smokeParticles.Emit(index == 4 ? 18 : 10);
            }
            if (shellParticles && (index == 1 || index == 2 || index == 3))
            {
                var origin = magazines[index] ? magazines[index].position + Vector3.up * .12f : transform.position + transform.right * .08f;
                var parameters = new ParticleSystem.EmitParams
                {
                    position = origin,
                    velocity = transform.right * (index == 2 ? 1.4f : 1.8f) + Vector3.up * 1.25f + transform.forward * .25f,
                    startColor = new Color(.72f, .48f, .18f, 1f),
                    startSize = .018f,
                    startLifetime = .72f
                };
                shellParticles.Emit(parameters, index == 2 ? 3 : 1);
            }
        }

        public void UpdateVisuals()
        {
            if (!isActiveAndEnabled || !weapons || !rifle) return;
            int selected = Mathf.Clamp((int)weapons.currentWeapon, 0, 4);
            if (selected != displayed) Select(selected);
            float shotAge = Time.time - WeaponSystem.LastShotTime;
            if (WeaponSystem.LastShotTime != observedShot && shotAge >= 0f && shotAge < .2f)
            {
                observedShot = WeaponSystem.LastShotTime;
                FireEffects(selected);
            }
            if (muzzleLight)
            {
                muzzleLight.enabled = shotAge >= 0f && shotAge < .055f;
                if (muzzleLight.enabled) muzzleLight.intensity = 2.8f * (1f - shotAge / .055f);
            }

            float kick = shotAge >= 0f && shotAge < .22f ? Mathf.Exp(-shotAge * 19f) : 0f;
            float reload = 0f;
            if (weapons.ReloadWeapon == selected && weapons.ReloadDuration > 0f)
            {
                float t = (Time.time - weapons.ReloadStarted) / weapons.ReloadDuration;
                if (t >= 0f && t < 1f) reload = Mathf.Sin(t * Mathf.PI);
            }
            float visualKick = selected == 4 ? 1.35f : selected == 2 ? 1.2f : 1f;
            rifle.localPosition = rifleRest + new Vector3(0f, -reload * .19f, -kick * .065f * visualKick);
            rifle.localRotation = rifleRestRotation * Quaternion.Euler(-kick * 8f * visualKick + reload * 32f, 0f, reload * 18f);

            if (magazines[selected])
            {
                magazines[selected].localPosition = magazineRest[selected] + Vector3.down * reload * .15f;
                magazines[selected].localRotation = magazineRotation[selected] * Quaternion.Euler(-reload * 24f, 0f, 0f);
            }
            if (pumps[selected])
            {
                float pump = selected == 2 ? reload * .07f + (shotAge >= 0f && shotAge < .32f ? Mathf.Sin(shotAge / .32f * Mathf.PI) * .025f : 0f) : 0f;
                pumps[selected].localPosition = pumpRest[selected] - Vector3.forward * pump;
            }
            if (bolts[selected]) bolts[selected].localRotation = boltRest[selected] * Quaternion.Euler(0f, reload * 65f, 0f);
            if (hatches[selected]) hatches[selected].localRotation = hatchRest[selected] * Quaternion.Euler(reload * 75f, 0f, 0f);
        }

        // Editor capture hooks: they only pose the existing visual objects and
        // never touch ammo, damage, fire-rate, or other gameplay values.
        public void PreviewReload(int index, float amount)
        {
            index = Mathf.Clamp(index, 0, 4);
            amount = Mathf.Clamp01(amount);
            Select(index);
            if (magazines[index])
            {
                magazines[index].localPosition = magazineRest[index] + Vector3.down * amount * .15f;
                magazines[index].localRotation = magazineRotation[index] * Quaternion.Euler(-amount * 24f, 0f, 0f);
            }
            if (pumps[index]) pumps[index].localPosition = pumpRest[index] - Vector3.forward * amount * .07f;
            if (bolts[index]) bolts[index].localRotation = boltRest[index] * Quaternion.Euler(0f, amount * 65f, 0f);
            if (hatches[index]) hatches[index].localRotation = hatchRest[index] * Quaternion.Euler(amount * 75f, 0f, 0f);
            rifle.localPosition = rifleRest + new Vector3(0f, -amount * .19f, 0f);
            rifle.localRotation = rifleRestRotation * Quaternion.Euler(amount * 32f, 0f, amount * 18f);
        }

        public void PreviewShot(int index)
        {
            index = Mathf.Clamp(index, 0, 4);
            Select(index);
            FireEffects(index);
            if (flashParticles) flashParticles.Simulate(.016f, true, false);
            if (smokeParticles) smokeParticles.Simulate(.06f, true, false);
            if (shellParticles) shellParticles.Simulate(.08f, true, false);
            if (muzzleLight)
            {
                muzzleLight.enabled = true;
                muzzleLight.intensity = 2.8f;
            }
        }

        public void ResetPreview()
        {
            HideEffects();
            rifle.localPosition = rifleRest;
            rifle.localRotation = rifleRestRotation;
            for (int i = 0; i < 5; i++)
            {
                if (magazines[i])
                {
                    magazines[i].localPosition = magazineRest[i];
                    magazines[i].localRotation = magazineRotation[i];
                }
                if (pumps[i]) pumps[i].localPosition = pumpRest[i];
                if (bolts[i]) bolts[i].localRotation = boltRest[i];
                if (hatches[i]) hatches[i].localRotation = hatchRest[i];
            }
        }

        public void HideEffects()
        {
            if (muzzleLight) muzzleLight.enabled = false;
            if (flashParticles) flashParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (smokeParticles) smokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (shellParticles) shellParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void OnDestroy()
        {
            if (flashMaterial) Destroy(flashMaterial);
            if (smokeMaterial) Destroy(smokeMaterial);
            if (shellMaterial) Destroy(shellMaterial);
        }
    }
}
