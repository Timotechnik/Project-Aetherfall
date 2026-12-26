using UnityEngine;
using UnityEngine.Rendering;

namespace Aetherfall.Graphics
{
    /// <summary>
    /// Original procedural hard-surface models and PBR materials for the five
    /// existing weapon slots. No gameplay data or external art is used here.
    /// </summary>
    public static class WeaponVisualFactory
    {
        private static Material metal;
        private static Material darkMetal;
        private static Material wood;
        private static Material polymer;
        private static Material accent;
        private static Material glass;
        private static Material emissive;
        private static Material rubber;
        private static Material brass;
        private static Material composite;
        private static Material cyan;
        private static Material warning;
        private static readonly string[] AtlasSlugs = { "impulse-pistol", "storm-rifle", "scatter-shotgun", "bolt-launcher", "rocket-launcher" };
        private static readonly Material[] AtlasMaterials = new Material[5];

        private static Texture2D Texture(string name)
        {
            return Resources.Load<Texture2D>("Weapons/Textures/" + name);
        }

        private static Material Pbr(string texture, string name, Color tint)
        {
            var shader = Shader.Find("Standard");
            if (!shader) throw new System.InvalidOperationException("Unity Standard shader is unavailable for " + name);
            var maps = new[]
            {
                Texture(texture + "_albedo"), Texture(texture + "_normal"),
                Texture(texture + "_metallicgloss")
            };
            if (System.Array.Exists(maps, map => !map))
                throw new System.InvalidOperationException("Missing PBR maps for " + texture);
            var material = new Material(shader) { name = name };
            material.SetTexture("_MainTex", maps[0]);
            material.SetTexture("_BumpMap", maps[1]);
            material.SetTexture("_MetallicGlossMap", maps[2]);
            float bumpScale = texture == "wood" ? .38f : texture == "polymer" ? .22f : .28f;
            material.SetFloat("_BumpScale", bumpScale);
            material.SetColor("_Color", tint);
            material.SetFloat("_Glossiness", 1f);
            material.SetFloat("_Metallic", 1f);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICGLOSSMAP");
            return material;
        }

        private static Texture2D AtlasTexture(int index, string channel)
        {
            string path = $"Weapons/Atlases/Weapon{index}_{AtlasSlugs[index]}/{channel}";
            var texture = Resources.Load<Texture2D>(path);
            if (!texture) throw new System.InvalidOperationException("Missing weapon-specific baked atlas map: " + path);
            return texture;
        }

        private static Material AtlasMaterial(int index)
        {
            if (AtlasMaterials[index]) return AtlasMaterials[index];
            var shader = Shader.Find("Standard");
            if (!shader) throw new System.InvalidOperationException("Unity Standard shader is unavailable for the baked weapon atlas");
            var material = new Material(shader) { name = $"Weapon {index} | baked PBR atlas" };
            // Standard can apply occlusion natively.  Use the plain albedo in
            // that case so AO is not multiplied twice; retain the pre-multiplied
            // fallback for Standard variants without an occlusion slot.
            bool nativeOcclusion = material.HasProperty("_OcclusionMap");
            material.SetTexture("_MainTex", AtlasTexture(index, nativeOcclusion ? "albedo" : "albedo_ao"));
            material.SetTexture("_BumpMap", AtlasTexture(index, "normal"));
            material.SetTexture("_MetallicGlossMap", AtlasTexture(index, "metallicgloss"));
            material.SetColor("_Color", Color.white);
            material.SetFloat("_BumpScale", 1f);
            material.SetFloat("_Glossiness", 1f);
            material.SetFloat("_Metallic", 1f);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICGLOSSMAP");
            if (nativeOcclusion)
            {
                material.SetTexture("_OcclusionMap", AtlasTexture(index, "ao"));
                material.SetFloat("_OcclusionStrength", 1f);
                material.EnableKeyword("_OCCLUSIONMAP");
            }
            AtlasMaterials[index] = material;
            return material;
        }

        private static Material Simple(string name, Color color, float smoothness, float metallic, Color emission = default(Color))
        {
            var shader = Shader.Find("Standard");
            if (!shader) throw new System.InvalidOperationException("Unity Standard shader is unavailable for " + name);
            var material = new Material(shader) { name = name };
            material.SetColor("_Color", color);
            material.SetFloat("_Glossiness", smoothness);
            material.SetFloat("_Metallic", metallic);
            material.EnableKeyword("_METALLIC_SET");
            if (emission != default(Color))
            {
                material.SetColor("_EmissionColor", emission);
                material.EnableKeyword("_EMISSION");
            }
            return material;
        }

        private static void Materials()
        {
            if (metal) return;
            // Keep runtime tints aligned with the editable Blender materials.
            metal = Pbr("metal", "Weapon | brushed steel with wear", new Color(1f, 1f, 1f));
            darkMetal = Pbr("metal", "Weapon | dark gunmetal", new Color(.62f, .70f, .82f));
            wood = Pbr("wood", "Weapon | oiled procedural wood", new Color(.58f, .38f, .23f));
            polymer = Pbr("polymer", "Weapon | textured polymer", new Color(.72f, .80f, .90f));
            accent = Pbr("metal", "Weapon | heat-treated accent", new Color(.55f, .38f, .22f));
            brass = Pbr("metal", "Weapon | brass cartridge", new Color(.72f, .52f, .28f));
            rubber = Pbr("polymer", "Weapon | rubber grip", new Color(.25f, .30f, .36f));
            composite = Pbr("polymer", "Weapon | dark composite", new Color(.52f, .62f, .76f));
            glass = Simple("Weapon | coated optic glass", new Color(.003f, .012f, .025f), .75f, 0f);
            emissive = Simple("Weapon | aether energy", new Color(.02f, .18f, .24f), .65f, .1f, new Color(.04f, .65f, 1f));
            cyan = Simple("Weapon | diffuse cyan optics", new Color(.008f, .050f, .070f), .38f, .10f, new Color(.004f, .060f, .090f));
            warning = Simple("Weapon | fictional warning marks", new Color(.30f, .14f, .040f), .52f, .10f);
        }

        private static Transform Part(Transform parent, PrimitiveType type, string name, Vector3 position,
            Vector3 scale, Material material, Vector3 rotation = default(Vector3), bool rounded = true)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            var collider = obj.GetComponent<Collider>();
            if (collider)
            {
                collider.enabled = false;
                if (Application.isPlaying) Object.Destroy(collider);
                else Object.DestroyImmediate(collider);
            }
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            obj.transform.localRotation = Quaternion.Euler(rotation);
            if (type == PrimitiveType.Cube && rounded && ProceduralAssetFactory.CanUseRoundedCube(scale))
                obj.GetComponent<MeshFilter>().sharedMesh = ProceduralAssetFactory.RoundedCubeMesh;
            var renderer = obj.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (material) renderer.sharedMaterial = material;
            return obj.transform;
        }

        private static Transform Box(Transform parent, string name, Vector3 position, Vector3 scale,
            Material material, Vector3 rotation = default(Vector3))
        {
            return Part(parent, PrimitiveType.Cube, name, position, scale, material, rotation);
        }

        private static Transform Cylinder(Transform parent, string name, Vector3 position, Vector3 scale,
            Material material, Vector3 rotation = default(Vector3))
        {
            // Unity cylinders are Y-aligned; the default rotation points them down +Z.
            if (rotation == default(Vector3)) rotation = new Vector3(90f, 0f, 0f);
            return Part(parent, PrimitiveType.Cylinder, name, position, scale, material, rotation, false);
        }

        private static Transform Sphere(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            return Part(parent, PrimitiveType.Sphere, name, position, scale, material, default(Vector3), false);
        }

        private static Transform Anchor(Transform parent, string name, Vector3 position)
        {
            var anchor = new GameObject(name).transform;
            anchor.SetParent(parent, false);
            anchor.localPosition = position;
            return anchor;
        }

        private static void Screws(Transform parent, float x, float y, float z, int count, float spacing)
        {
            for (int i = 0; i < count; i++)
            {
                Cylinder(parent, "Hex screw", new Vector3(x, y, z + i * spacing),
                    new Vector3(.009f, .004f, .009f), darkMetal, new Vector3(0f, 0f, 90f));
            }
        }

        private static void Rail(Transform parent, float y, float z, float length)
        {
            Box(parent, "Picatinny rail", new Vector3(0f, y, z), new Vector3(.058f, .018f, length), darkMetal);
            int notches = Mathf.Max(3, Mathf.RoundToInt(length / .035f));
            for (int i = 0; i < notches; i++)
                Box(parent, "Rail tooth", new Vector3(0f, y + .012f, z - length * .5f + .018f + i * (length - .036f) / Mathf.Max(1, notches - 1)),
                    new Vector3(.064f, .009f, .014f), metal);
        }

        private static void Grip(Transform parent, Vector3 position, Material material)
        {
            Box(parent, "Ergonomic grip", position, new Vector3(.060f, .155f, .072f), material, new Vector3(-18f, 0f, 0f));
            for (int i = 0; i + 1 < 5; i++)
                Box(parent, "Grip groove", position + new Vector3(0f, -.048f + i * .025f, .037f),
                    new Vector3(.064f, .006f, .008f), rubber, new Vector3(-18f, 0f, 0f));
            Box(parent, "Grip cap", position + new Vector3(0f, -.082f, -.014f), new Vector3(.068f, .018f, .078f), darkMetal, new Vector3(-18f, 0f, 0f));
        }

        private static Transform Magazine(Transform parent, Vector3 position, Vector3 size, Material material, bool curved = true)
        {
            var anchor = Anchor(parent, "MagazineAnchor", position);
            Box(anchor, "Detachable magazine", Vector3.zero, size, material, new Vector3(curved ? -10f : 0f, 0f, 0f));
            Box(anchor, "Magazine base plate", new Vector3(0f, -size.y * .52f, -.008f),
                new Vector3(size.x * 1.12f, .018f, size.z * 1.10f), darkMetal, new Vector3(curved ? -10f : 0f, 0f, 0f));
            for (int i = 0; i < 3; i++)
                Box(anchor, "Magazine reinforcing rib", new Vector3(size.x * .52f, -.025f + i * .035f, 0f),
                    new Vector3(.006f, .012f, size.z * .82f), darkMetal);
            return anchor;
        }

        private static void Optic(Transform parent, Vector3 position, float length = .13f)
        {
            Box(parent, "Optic mount", position + new Vector3(0f, -.055f, 0f), new Vector3(.075f, .035f, length * .72f), darkMetal);
            Cylinder(parent, "Optic tube", position, new Vector3(.072f, length, .072f), darkMetal);
            Cylinder(parent, "Optic objective lens", position + new Vector3(0f, 0f, length * .51f),
                new Vector3(.062f, .008f, .062f), glass);
            Cylinder(parent, "Optic ocular lens", position + new Vector3(0f, 0f, -length * .51f),
                new Vector3(.058f, .008f, .058f), glass);
            Box(parent, "Optic elevation turret", position + new Vector3(0f, .047f, 0f), new Vector3(.032f, .025f, .032f), metal);
        }

        private static void IronSights(Transform parent, float z, float y)
        {
            Box(parent, "Rear sight base", new Vector3(0f, y, z - .08f), new Vector3(.055f, .018f, .035f), darkMetal);
            Box(parent, "Rear sight left", new Vector3(-.022f, y + .025f, z - .08f), new Vector3(.008f, .045f, .012f), metal);
            Box(parent, "Rear sight right", new Vector3(.022f, y + .025f, z - .08f), new Vector3(.008f, .045f, .012f), metal);
            Box(parent, "Front sight base", new Vector3(0f, y, z + .15f), new Vector3(.045f, .018f, .030f), darkMetal);
            Box(parent, "Front sight blade", new Vector3(0f, y + .030f, z + .15f), new Vector3(.008f, .050f, .010f), metal);
        }

        private static void ReceiverDetails(Transform parent, Vector3 size, Material finish)
        {
            Box(parent, "Receiver", Vector3.zero, size, finish);
            Box(parent, "Upper receiver", new Vector3(0f, size.y * .48f, -.01f),
                new Vector3(size.x * 1.03f, size.y * .20f, size.z * .88f), darkMetal);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(parent, "Receiver side panel", new Vector3(side * (size.x * .52f), 0f, -.025f),
                    new Vector3(.010f, size.y * .62f, size.z * .64f), polymer);
                Screws(parent, side * (size.x * .59f), size.y * .20f, -size.z * .28f, 3, size.z * .22f);
                Box(parent, "Ejection port", new Vector3(side * (size.x * .58f), size.y * .12f, size.z * .12f),
                    new Vector3(.008f, size.y * .25f, size.z * .22f), rubber);
            }
            Box(parent, "Charging handle", new Vector3(size.x * .62f, size.y * .22f, -size.z * .18f),
                new Vector3(.055f, .018f, .025f), metal);
            // Thin bright edge strips make the generated wear readable at close range.
            Box(parent, "Edge wear upper", new Vector3(0f, size.y * .51f, size.z * .42f),
                new Vector3(size.x * .82f, .003f, .012f), accent);
        }

        private static Transform Muzzle(Transform parent, Vector3 position, float diameter)
        {
            Cylinder(parent, "Muzzle brake", position, new Vector3(diameter, .055f, diameter), darkMetal);
            for (int i = 0; i < 3; i++)
                Cylinder(parent, "Muzzle brake ring", position + new Vector3(0f, 0f, -.018f + i * .018f),
                    new Vector3(diameter * 1.12f, .006f, diameter * 1.12f), accent);
            return Anchor(parent, "MuzzleAnchor", position + new Vector3(0f, 0f, .045f));
        }

        private static void BuildPistol(Transform root)
        {
            ReceiverDetails(root, new Vector3(.085f, .10f, .24f), metal);
            Box(root, "Slide", new Vector3(0f, .065f, .025f), new Vector3(.092f, .042f, .28f), darkMetal);
            Cylinder(root, "Short barrel", new Vector3(0f, .025f, .19f), new Vector3(.034f, .16f, .034f), darkMetal);
            Muzzle(root, new Vector3(0f, .025f, .29f), .044f);
            Grip(root, new Vector3(0f, -.115f, -.07f), polymer);
            Magazine(root, new Vector3(0f, -.19f, -.07f), new Vector3(.052f, .12f, .058f), rubber);
            Box(root, "Trigger guard front", new Vector3(0f, -.075f, .055f), new Vector3(.012f, .065f, .012f), darkMetal);
            Box(root, "Trigger guard bottom", new Vector3(0f, -.105f, .015f), new Vector3(.012f, .012f, .09f), darkMetal);
            Box(root, "Trigger", new Vector3(0f, -.065f, .005f), new Vector3(.012f, .040f, .012f), accent, new Vector3(-20f, 0f, 0f));
            Cylinder(root, "Pulse capacitor", new Vector3(0f, .125f, .04f), new Vector3(.052f, .12f, .052f), darkMetal);
            for (int i = 0; i < 3; i++)
                Cylinder(root, "Capacitor coil", new Vector3(0f, .125f, .005f + i * .035f), new Vector3(.060f, .008f, .060f), accent);
            Sphere(root, "Pulse charge lens", new Vector3(0f, .125f, .108f), new Vector3(.036f, .036f, .012f), emissive);
            Rail(root, .105f, -.04f, .12f);
            IronSights(root, .02f, .12f);
        }

        private static void BuildRifle(Transform root)
        {
            ReceiverDetails(root, new Vector3(.10f, .12f, .38f), metal);
            Cylinder(root, "Rifle barrel", new Vector3(0f, .018f, .34f), new Vector3(.034f, .30f, .034f), darkMetal);
            Box(root, "Ventilated handguard", new Vector3(0f, 0f, .20f), new Vector3(.105f, .10f, .22f), polymer);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 4; i++)
                    Cylinder(root, "Handguard vent", new Vector3(side * .054f, .012f, .13f + i * .045f),
                        new Vector3(.018f, .006f, .018f), rubber, new Vector3(0f, 0f, 90f));
            Muzzle(root, new Vector3(0f, .018f, .51f), .047f);
            Grip(root, new Vector3(0f, -.12f, -.15f), polymer);
            Magazine(root, new Vector3(0f, -.14f, -.015f), new Vector3(.068f, .17f, .095f), polymer);
            Box(root, "Rifle stock", new Vector3(0f, -.005f, -.31f), new Vector3(.082f, .105f, .22f), polymer);
            Box(root, "Butt plate", new Vector3(0f, -.005f, -.43f), new Vector3(.092f, .12f, .022f), rubber);
            Rail(root, .085f, -.02f, .25f);
            Optic(root, new Vector3(0f, .18f, -.035f), .14f);
            IronSights(root, .02f, .10f);
        }

        private static void BuildShotgun(Transform root)
        {
            ReceiverDetails(root, new Vector3(.11f, .12f, .30f), darkMetal);
            for (int side = -1; side <= 1; side += 2)
            {
                Cylinder(root, "Twin scatter barrel", new Vector3(side * .042f, .025f, .34f),
                    new Vector3(.043f, .36f, .043f), metal);
                Cylinder(root, "Scatter muzzle collar", new Vector3(side * .042f, .025f, .525f),
                    new Vector3(.055f, .035f, .055f), accent);
            }
            Anchor(root, "MuzzleAnchor", new Vector3(0f, .025f, .57f));
            Anchor(root, "MuzzleAnchorLeft", new Vector3(-.042f, .025f, .57f));
            Anchor(root, "MuzzleAnchorRight", new Vector3(.042f, .025f, .57f));
            Cylinder(root, "Magazine tube", new Vector3(0f, -.045f, .30f), new Vector3(.035f, .31f, .035f), darkMetal);
            var pump = Anchor(root, "PumpAnchor", new Vector3(0f, -.06f, .19f));
            Box(pump, "Pump grip", Vector3.zero, new Vector3(.14f, .07f, .19f), wood);
            for (int i = 0; i < 5; i++)
                Box(pump, "Pump rib", new Vector3(0f, .037f, -.07f + i * .035f), new Vector3(.145f, .008f, .012f), darkMetal);
            Grip(root, new Vector3(0f, -.12f, -.14f), wood);
            Box(root, "Wooden stock", new Vector3(0f, -.01f, -.29f), new Vector3(.09f, .11f, .25f), wood);
            Box(root, "Recoil pad", new Vector3(0f, -.01f, -.43f), new Vector3(.10f, .13f, .025f), rubber);
            Rail(root, .085f, -.02f, .16f);
            IronSights(root, .02f, .10f);
            for (int i = 0; i < 4; i++)
                Cylinder(root, "Spare shell", new Vector3(.065f, -.01f + i * .026f, -.06f),
                    new Vector3(.018f, .055f, .018f), i % 2 == 0 ? brass : accent, new Vector3(0f, 0f, 90f));
        }

        private static void BuildBoltLauncher(Transform root)
        {
            ReceiverDetails(root, new Vector3(.10f, .12f, .36f), darkMetal);
            Cylinder(root, "Bolt launcher barrel", new Vector3(0f, .018f, .36f), new Vector3(.032f, .38f, .032f), metal);
            Muzzle(root, new Vector3(0f, .018f, .57f), .046f);
            Grip(root, new Vector3(0f, -.12f, -.15f), polymer);
            Magazine(root, new Vector3(0f, -.14f, -.02f), new Vector3(.062f, .15f, .085f), polymer);
            Box(root, "Bolt launcher stock", new Vector3(0f, -.005f, -.30f), new Vector3(.085f, .11f, .23f), polymer);
            Box(root, "Butt plate", new Vector3(0f, -.005f, -.43f), new Vector3(.095f, .12f, .022f), rubber);
            Rail(root, .085f, -.02f, .24f);
            Optic(root, new Vector3(0f, .18f, -.04f), .15f);
            var bolt = Anchor(root, "BoltAnchor", new Vector3(.07f, .045f, .015f));
            Cylinder(bolt, "Bolt handle", Vector3.zero, new Vector3(.018f, .09f, .018f), metal, new Vector3(0f, 0f, 90f));
            Sphere(bolt, "Bolt knob", new Vector3(.055f, 0f, 0f), new Vector3(.032f, .032f, .032f), accent);
            for (int side = -1; side <= 1; side += 2)
                Cylinder(root, "Charged bolt guide", new Vector3(side * .075f, .04f, .16f),
                    new Vector3(.016f, .25f, .016f), darkMetal);
            Cylinder(root, "Charged bolt core", new Vector3(0f, .12f, .18f), new Vector3(.018f, .30f, .018f), emissive);
            IronSights(root, .02f, .10f);
        }

        private static void BuildLauncher(Transform root)
        {
            Cylinder(root, "Launcher tube", new Vector3(0f, .025f, .18f), new Vector3(.18f, .58f, .18f), darkMetal);
            Cylinder(root, "Launcher muzzle ring", new Vector3(0f, .025f, .49f), new Vector3(.21f, .055f, .21f), accent);
            Cylinder(root, "Launcher rear ring", new Vector3(0f, .025f, -.13f), new Vector3(.20f, .045f, .20f), metal);
            Anchor(root, "MuzzleAnchor", new Vector3(0f, .025f, .68f));
            Box(root, "Launcher receiver", new Vector3(0f, -.015f, -.04f), new Vector3(.16f, .15f, .22f), polymer);
            Grip(root, new Vector3(0f, -.15f, -.08f), rubber);
            Box(root, "Launcher trigger guard", new Vector3(0f, -.10f, .055f), new Vector3(.012f, .075f, .10f), darkMetal);
            Box(root, "Launcher sight", new Vector3(0f, .16f, -.015f), new Vector3(.065f, .065f, .12f), darkMetal);
            Cylinder(root, "Launcher sight lens", new Vector3(0f, .16f, .049f), new Vector3(.045f, .008f, .045f), glass);
            Box(root, "Side loading hatch", new Vector3(.10f, .025f, .02f), new Vector3(.018f, .11f, .16f), metal);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(root, "Launcher side rail", new Vector3(side * .095f, .025f, .20f), new Vector3(.018f, .025f, .30f), accent);
                Box(root, "Launcher side handle", new Vector3(side * .13f, -.015f, .08f), new Vector3(.045f, .035f, .12f), polymer);
                Cylinder(root, "Launcher reinforcement screw", new Vector3(side * .105f, .07f, -.04f),
                    new Vector3(.012f, .006f, .012f), metal, new Vector3(0f, 0f, 90f));
            }
            for (int i = 0; i < 4; i++)
                Cylinder(root, "Launcher tube reinforcing rib", new Vector3(0f, .025f, -.07f + i * .11f),
                    new Vector3(.19f, .012f, .19f), metal);
            Box(root, "Launcher rear exhaust", new Vector3(0f, .025f, -.165f), new Vector3(.12f, .12f, .025f), rubber);
            Cylinder(root, "Visible rocket tip", new Vector3(0f, .025f, .515f), new Vector3(.09f, .06f, .09f), accent);
        }

        /// <summary>Find an imported anchor even when FBX added a wrapper node.</summary>
        public static Transform FindDeep(Transform root, string name)
        {
            if (!root) return null;
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = FindDeep(child, name);
                if (found) return found;
            }
            return null;
        }

        private static bool IsAnchorName(string name)
        {
            return name.IndexOf("Anchor", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name == "Side loading hatch" || name == "SideLoadingHatch";
        }

        private static Material ImportedMaterial(Material source, string objectName)
        {
            // The Blender material name is authoritative. Object names such as
            // "Optic tube" must not turn the complete optic into glass.
            string key = (source ? source.name : objectName).ToLowerInvariant();
            if (key.Contains("wood")) return wood;
            if (key.Contains("composite")) return composite;
            if (key.Contains("rubber")) return rubber;
            if (key.Contains("warning")) return warning;
            if (key.Contains("cyan") || key.Contains("energy")) return cyan;
            if (key.Contains("glass")) return glass;
            if (key.Contains("accent") || key.Contains("warm")) return accent;
            if (key.Contains("dark")) return darkMetal;
            if (key.Contains("polymer") || key.Contains("graphite")) return polymer;
            if (key.Contains("metal")) return metal;
            if (objectName.IndexOf("lens", System.StringComparison.OrdinalIgnoreCase) >= 0) return glass;
            return metal;
        }

        private static void ConfigureImported(Transform root, int index)
        {
            var atlas = AtlasMaterial(index);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var collider = renderer.GetComponent<Collider>();
                if (collider) collider.enabled = false;
                var source = renderer.sharedMaterials;
                var mapped = new Material[source.Length];
                for (int i = 0; i < source.Length; i++)
                {
                    string key = (source[i] ? source[i].name : renderer.name).ToLowerInvariant();
                    bool energy = key.Contains("cyan") || key.Contains("energy") ||
                        renderer.name.IndexOf("charge", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        renderer.name.IndexOf("core status", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    bool glass = key.Contains("glass") ||
                        (!energy && renderer.name.IndexOf("lens", System.StringComparison.OrdinalIgnoreCase) >= 0);
                    // Baked weapon atlases already contain the source tint and
                    // wear.  Only transparent/emissive parts keep a special shader.
                    mapped[i] = energy || glass ? ImportedMaterial(source[i], renderer.name) : atlas;
                }
                if (mapped.Length == 1) renderer.sharedMaterial = mapped[0];
                else if (mapped.Length > 1) renderer.sharedMaterials = mapped;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
        }

        private static void SetWorldMatrix(Transform target, Matrix4x4 world)
        {
            Matrix4x4 local = target.parent ? target.parent.worldToLocalMatrix * world : world;
            Vector3 x = new Vector3(local.m00, local.m10, local.m20);
            Vector3 y = new Vector3(local.m01, local.m11, local.m21);
            Vector3 z = new Vector3(local.m02, local.m12, local.m22);
            float sx = x.magnitude;
            float sy = y.magnitude;
            float sz = z.magnitude;
            target.localPosition = new Vector3(local.m03, local.m13, local.m23);
            target.localRotation = sx > 0.000001f && sy > 0.000001f && sz > 0.000001f
                ? Quaternion.LookRotation(z / sz, y / sy) : Quaternion.identity;
            target.localScale = new Vector3(sx, sy, sz);
        }

        private static void NormalizeImported(Transform imported, Transform style, int index)
        {
            // Blender's FBX exporter stores centimetres and an axis conversion on
            // the root.  Re-parent without changing world transforms, then give
            // animation anchors a metre-scale, identity root.  Mesh geometry and
            // the visual pose remain exactly as imported.
            var normalized = new GameObject("DetailedWeapon");
            normalized.transform.SetParent(style, false);
            normalized.transform.localPosition = Vector3.zero;
            normalized.transform.localRotation = Quaternion.identity;
            normalized.transform.localScale = Vector3.one;
            var topLevel = new Transform[imported.childCount];
            for (int i = 0; i < imported.childCount; i++) topLevel[i] = imported.GetChild(i);
            foreach (var child in topLevel) child.SetParent(normalized.transform, true);
            if (Application.isPlaying) Object.Destroy(imported.gameObject);
            else Object.DestroyImmediate(imported.gameObject);

            var anchors = new System.Collections.Generic.List<Transform>();
            foreach (Transform candidate in normalized.GetComponentsInChildren<Transform>(true))
            {
                if (candidate == normalized.transform || !IsAnchorName(candidate.name)) continue;
                // The launcher has an empty "Side loading hatch" anchor and a
                // mesh child named "SideLoadingHatch".  Animate only the empty
                // anchor; treating both as anchors would detach the visual mesh.
                // Check all ancestors so FBX wrapper nodes cannot defeat this.
                bool hasAnchorAncestor = false;
                for (var ancestor = candidate.parent; ancestor && ancestor != normalized.transform; ancestor = ancestor.parent)
                    if (IsAnchorName(ancestor.name)) { hasAnchorAncestor = true; break; }
                if (hasAnchorAncestor && candidate.name.StartsWith("SideLoadingHatch", System.StringComparison.Ordinal)) continue;
                anchors.Add(candidate);
            }
            foreach (var anchor in anchors)
            {
                // FBX wrappers can place an anchor below a scaled/rotated node.
                // Flatten only that anchor to the normalized root, preserving its
                // world matrix, so runtime local-space offsets use metres/axes.
                if (anchor.parent != normalized.transform)
                {
                    var anchorWorld = anchor.localToWorldMatrix;
                    anchor.SetParent(normalized.transform, true);
                    SetWorldMatrix(anchor, anchorWorld);
                }
                int count = anchor.childCount;
                var children = new Transform[count];
                var worlds = new Matrix4x4[count];
                for (int i = 0; i < count; i++)
                {
                    children[i] = anchor.GetChild(i);
                    worlds[i] = children[i].localToWorldMatrix;
                }
                Vector3 worldPosition = anchor.position;
                Quaternion worldRotation = anchor.rotation;
                anchor.localPosition = normalized.transform.InverseTransformPoint(worldPosition);
                anchor.localRotation = Quaternion.Inverse(normalized.transform.rotation) * worldRotation;
                anchor.localScale = Vector3.one;
                for (int i = 0; i < count; i++)
                {
                    children[i].SetParent(anchor, false);
                    SetWorldMatrix(children[i], worlds[i]);
                }
            }
            ConfigureImported(normalized.transform, index);
        }

        private static bool TryBuildImported(Transform style, int index)
        {
            var template = Resources.Load<GameObject>("Weapons/Models/Weapon" + index);
            if (!template) return false;
            var instance = Object.Instantiate(template);
            instance.name = "ImportedWeapon" + index;
            instance.transform.SetParent(style, false);
            NormalizeImported(instance.transform, style, index);
            var model = style.Find("DetailedWeapon");
            return model && model.GetComponentsInChildren<Renderer>(true).Length > 0;
        }

        private static void BuildWeapon(Transform style, int index)
        {
            if (TryBuildImported(style, index)) return;
            var root = Anchor(style, "DetailedWeapon", Vector3.zero);
            switch (index)
            {
                case 0: BuildPistol(root); break;
                case 1: BuildRifle(root); break;
                case 2: BuildShotgun(root); break;
                case 3: BuildBoltLauncher(root); break;
                default: BuildLauncher(root); break;
            }
        }

        /// <summary>Replace only the visual renderers; anchors and the hand remain intact.</summary>
        public static void Enhance(Transform root)
        {
            Materials();
            var rifle = root ? root.Find("ModularRifleMesh") : null;
            if (!rifle) return;
            // Validate every atlas before disabling the existing renderers.  A
            // missing map therefore leaves the previous viewmodel intact.
            for (int i = 0; i < 5; i++) AtlasMaterial(i);
            var activeStates = new bool[5];
            for (int i = 0; i < 5; i++)
            {
                var style = rifle.Find("WeaponStyle" + i);
                if (style) activeStates[i] = style.gameObject.activeSelf;
            }
            var arm = rifle.Find("RightArmViewmodel");
            var effects = rifle.Find("DetailedWeaponEffects");
            foreach (var renderer in rifle.GetComponentsInChildren<Renderer>(true))
            {
                bool keep = (arm && renderer.transform.IsChildOf(arm)) ||
                    (effects && renderer.transform.IsChildOf(effects));
                for (int styleIndex = 0; !keep && styleIndex < 5; styleIndex++)
                {
                    var detailed = rifle.Find("WeaponStyle" + styleIndex + "/DetailedWeapon");
                    keep = detailed && renderer.transform.IsChildOf(detailed);
                }
                if (!keep) renderer.enabled = false;
            }
            for (int i = 0; i < 5; i++)
            {
                var style = rifle.Find("WeaponStyle" + i);
                if (!style) continue;
                // Do not return early because style 0 exists: a previous partial
                // import must be able to repair styles 1-4 on the next call.
                if (!style.Find("DetailedWeapon")) BuildWeapon(style, i);
                style.gameObject.SetActive(activeStates[i]);
            }
        }
    }
}
