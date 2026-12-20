using Aetherfall.World;
using Aetherfall.Core;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal static class StoryActor
    {
        internal static Transform Create(Transform parent, string name, Vector3 position, bool solid = true)
        {
            name=string.IsNullOrWhiteSpace(name)?"Zivilist":name.Trim();
            // Lyra P5 integration path: prefer the MPFB2 anatomical prefab when
            // present (Issue #31), then the blockout prefab; missing both logs a
            // diagnostic warning (never silent success) and falls back to the
            // primitive construction. Other roles keep the existing primitives.
            if (name == "Lyra")
            {
                GameObject lyraPrefab = UnityEngine.Resources.Load<GameObject>("Characters/Lyra/LyraMpfbPrefab");
                if (!lyraPrefab)
                    lyraPrefab = UnityEngine.Resources.Load<GameObject>("Characters/Lyra/LyraPrefab");
                if (lyraPrefab)
                {
                    var lyraRoot = UnityEngine.Object.Instantiate(lyraPrefab).transform;
                    lyraRoot.name = name;
                    lyraRoot.position = position;
                    lyraRoot.SetParent(parent, true);
                    lyraRoot.gameObject.AddComponent<TransientCheckpointSurface>();
                    var runtime = lyraRoot.GetComponent<LyraCharacterRuntime>();
                    if (!runtime) runtime = lyraRoot.gameObject.AddComponent<LyraCharacterRuntime>();
                    runtime.Initialize();
                    return lyraRoot;
                }
                Debug.LogWarning("[StoryActor] Lyra prefabs 'Characters/Lyra/LyraMpfbPrefab' and 'Characters/Lyra/LyraPrefab' are missing; using primitive blockout fallback. This is NOT the final anatomical character.", parent);
            }
            StoryActorAppearance appearance=StoryActorDesign.For(name);
            Color clothing=appearance.Clothing;
            var root = new GameObject(name).transform;
            root.position = position;
            root.SetParent(parent, true);
            root.localScale=Vector3.one*appearance.Stature;
            root.gameObject.AddComponent<TransientCheckpointSurface>();
            Add(root, PrimitiveType.Capsule, "Jacke", new Vector3(0, 0.39f, 0),
                new Vector3(0.7f*appearance.Build,0.72f,0.55f*appearance.Build),clothing,solid);
            uint identity=2166136261u;
            foreach(char c in name)identity=unchecked((identity^c)*16777619u);
            var skin=appearance.Skin;
            var trim=Color.Lerp(clothing,new Color(.12f,.15f,.17f),.65f);
            Add(root,PrimitiveType.Cube,"Jackenverschluss",new Vector3(0,.52f,-.27f),new Vector3(.035f,.57f,.035f),trim);
            for(int side=-1;side<=1;side+=2)
            {
                Add(root,PrimitiveType.Cube,"Brusttasche",new Vector3(side*.19f*appearance.Build,.53f,-.26f),new Vector3(.16f*appearance.Build,.19f,.07f),trim);
                Add(root,PrimitiveType.Capsule,side<0?"Linkes Hosenbein":"Rechtes Hosenbein",new Vector3(side*.19f*appearance.Build,-.12f,0),new Vector3(.22f*appearance.Build,.28f,.23f),trim);
            }
            Add(root,PrimitiveType.Cube,"Rückentasche",new Vector3(0,.48f,.29f),new Vector3(.42f,.43f,.16f),trim);
            Add(root,PrimitiveType.Sphere,"Kopf",new Vector3(0,1.20f,0),
                new Vector3(.36f*appearance.FaceWidth,.42f*appearance.FaceHeight,.35f*appearance.FaceWidth),skin);
            Add(root, PrimitiveType.Cube, "Funkabzeichen", new Vector3(-0.15f, 0.82f, -0.25f),
                new Vector3(0.15f, 0.11f, 0.04f), clothing * 1.5f);
            Add(root, PrimitiveType.Cube, "Gurt", new Vector3(0, 0.2f, 0),
                new Vector3(0.62f, 0.11f, 0.51f), new Color(0.2f, 0.21f, 0.23f));
            var boots = new Color(0.13f, 0.15f, 0.16f);
            Add(root, PrimitiveType.Capsule, "Linker Stiefel", new Vector3(-0.19f, -0.38f, 0),
                new Vector3(0.19f, 0.36f, 0.21f), boots);
            Add(root, PrimitiveType.Capsule, "Rechter Stiefel", new Vector3(0.19f, -0.38f, 0),
                new Vector3(0.19f, 0.36f, 0.21f), boots);
            if (appearance.Helmet)
                Add(root, PrimitiveType.Cylinder, "Kopfschutz", new Vector3(0, 1.36f, 0),
                    new Vector3(0.43f, 0.10f, 0.43f), clothing * 1.12f);
            float eyeSpacing=.073f*appearance.FaceWidth;
            Add(root, PrimitiveType.Sphere, "Linkes Auge", new Vector3(-eyeSpacing,1.25f,-.163f), new Vector3(.044f,.032f,.016f), new Color(.78f,.76f,.70f));
            Add(root, PrimitiveType.Sphere, "Rechtes Auge", new Vector3(eyeSpacing,1.25f,-.163f), new Vector3(.044f,.032f,.016f), new Color(.78f,.76f,.70f));
            Color iris=appearance.Iris;
            for(int side=-1;side<=1;side+=2)
            {
                Add(root,PrimitiveType.Sphere,side<0?"Linke Iris":"Rechte Iris",new Vector3(side*eyeSpacing,1.25f,-.175f),new Vector3(.019f,.021f,.006f),iris);
                Add(root,PrimitiveType.Sphere,side<0?"Linke Pupille":"Rechte Pupille",new Vector3(side*eyeSpacing,1.25f,-.180f),new Vector3(.009f,.011f,.004f),new Color(.025f,.025f,.025f));
            }
            var mouth=Add(root,PrimitiveType.Sphere,"Mund",new Vector3(0,1.13f,-.169f),new Vector3(.095f*appearance.FaceWidth,.014f,.019f),new Color(.19f,.065f,.052f));
            Color mouthColor=new Color(.19f,.065f,.052f);
            var leftMouthCorner=Add(root,PrimitiveType.Capsule,"Linker Mundwinkel",new Vector3(-.04f,1.13f,-.176f),new Vector3(.012f,.014f,.012f),mouthColor);
            var rightMouthCorner=Add(root,PrimitiveType.Capsule,"Rechter Mundwinkel",new Vector3(.04f,1.13f,-.176f),new Vector3(.012f,.014f,.012f),mouthColor);
            leftMouthCorner.localRotation=rightMouthCorner.localRotation=Quaternion.Euler(0f,0f,90f);
            Color hair=appearance.Hair;
            if(!appearance.Helmet)Add(root,PrimitiveType.Sphere,"Haar",new Vector3(0,1.34f,.025f),
                new Vector3(.37f*appearance.FaceWidth,.19f,.35f*appearance.FaceWidth),hair);
            float noseWidth=appearance.NoseWidth;
            Add(root,PrimitiveType.Sphere,"Nase",new Vector3(0,1.205f,-.176f),new Vector3(noseWidth*.45f,.044f,.03f),skin);
            for(int side=-1;side<=1;side+=2)
            {
                Add(root,PrimitiveType.Sphere,"Ohr",new Vector3(side*.17f,1.205f,.005f),new Vector3(.042f,.072f,.052f),skin);
                var brow=Add(root,PrimitiveType.Cube,side<0?"Linke Augenbraue":"Rechte Augenbraue",new Vector3(side*.073f,1.285f,-.157f),new Vector3(.067f,.012f,.018f),hair);
                brow.localRotation=Quaternion.Euler(0,0,side*((int)(identity%13)-6));
                Add(root,PrimitiveType.Cube,side<0?"Linke Stiefelsohle":"Rechte Stiefelsohle",new Vector3(side*.19f,-.70f,-.025f),new Vector3(.20f,.065f,.27f),boots*.75f);
                Add(root,PrimitiveType.Cube,"Gürteltasche",new Vector3(side*.29f,.17f,.035f),new Vector3(.13f,.19f,.22f),trim);
            }
            // Individual jaw, cheek and hair silhouettes remain deterministic across saves.
            Add(root,PrimitiveType.Sphere,"Kiefer",new Vector3(0,1.075f,.005f),
                new Vector3(appearance.JawWidth*.9f,.22f,.24f*appearance.FaceWidth),skin);
            for(int side=-1;side<=1;side+=2)
            {
                Add(root,PrimitiveType.Sphere,"Wange",new Vector3(side*.115f,1.17f,-.162f),new Vector3(.025f,.025f,.008f),skin);
                Add(root,PrimitiveType.Cube,"Jackennaht",new Vector3(side*.31f,.42f,-.12f),new Vector3(.025f,.43f,.035f),trim);
                Add(root,PrimitiveType.Cube,side<0?"Linke Stiefelkappe":"Rechte Stiefelkappe",new Vector3(side*.19f,-.62f,-.10f),new Vector3(.18f,.12f,.18f),boots);
            }
            if(appearance.Beard)
                Add(root,PrimitiveType.Sphere,"Bart",new Vector3(0,1.035f,-.155f),new Vector3(.17f,.075f,.095f),hair);
            if(appearance.FaceMark)
                Add(root,PrimitiveType.Cube,"Gesichtsmarke",new Vector3(-.12f,1.17f,-.175f),new Vector3(.012f,.095f,.012f),Color.Lerp(skin,Color.black,.35f));
            if(!appearance.Helmet)
            {
                if(appearance.HairStyle==0)Add(root,PrimitiveType.Sphere,"Hinterhaar",new Vector3(0,1.23f,.13f),new Vector3(.32f,.29f,.14f),hair);
                else if(appearance.HairStyle==1)
                {
                    var sidePart=Add(root,PrimitiveType.Capsule,"Seitenscheitel",new Vector3(.045f,1.35f,-.143f),new Vector3(.012f,.022f,.012f),hair);
                    sidePart.localRotation=Quaternion.Euler(0f,0f,-80f);
                }
                else if(appearance.HairStyle==2)Add(root,PrimitiveType.Sphere,"Kurzer Haaransatz",new Vector3(0,1.36f,-.09f),new Vector3(.30f,.09f,.18f),hair);
                else for(int side=-1;side<=1;side+=2)
                    Add(root,PrimitiveType.Capsule,side<0?"Linker Zopf":"Rechter Zopf",new Vector3(side*.25f,1.19f,.035f),new Vector3(.09f,.25f,.095f),hair);
            }
            Add(root,PrimitiveType.Cylinder,"Kragen",new Vector3(0,.99f,0),new Vector3(.32f,.065f,.31f),trim);
            Add(root,PrimitiveType.Cube,"Gurtschnalle",new Vector3(0,.2f,-.266f),new Vector3(.11f,.085f,.035f),new Color(.52f,.49f,.39f));
            // Individual equipment silhouettes without changing collision or dialogue anchors.
            if(appearance.Equipment==0)
            {
                Add(root,PrimitiveType.Cube,"Rucksack",new Vector3(0,.61f,.37f),new Vector3(.43f,.48f,.19f),trim);
                for(int side=-1;side<=1;side+=2)
                    Add(root,PrimitiveType.Cube,"Tragegurt",new Vector3(side*.22f,.65f,-.28f),new Vector3(.065f,.49f,.035f),trim);
            }
            else if(appearance.Equipment==1)
            {
                Add(root,PrimitiveType.Cube,"Funkgerät",new Vector3(.26f,.78f,-.28f),new Vector3(.11f,.19f,.065f),boots);
                Add(root,PrimitiveType.Cylinder,"Antenne",new Vector3(.26f,.94f,-.28f),new Vector3(.018f,.095f,.018f),boots);
            }
            // Role-specific protective clothing and equipment.
            if(appearance.Helmet)
            {
                Add(root,PrimitiveType.Sphere,"Helmschale",new Vector3(0,1.39f,.025f),new Vector3(.43f,.23f,.40f),trim);
                Add(root,PrimitiveType.Cube,"Helmschirm",new Vector3(0,1.34f,-.19f),new Vector3(.36f,.045f,.16f),trim);
            }
            else
            {
                Add(root,PrimitiveType.Sphere,"Hals",new Vector3(0,1.015f,0),new Vector3(.17f,.20f,.17f),skin);
            }
            for(int side=-1;side<=1;side+=2)
            {
                Add(root,PrimitiveType.Cube,"Taschenklappe",new Vector3(side*.19f,.60f,-.306f),new Vector3(.17f,.045f,.025f),clothing*.85f);
                Add(root,PrimitiveType.Cube,"Taschenverschluss",new Vector3(side*.19f,.56f,-.308f),new Vector3(.035f,.055f,.025f),boots);
            }
            var left=Arm(root,-1,clothing,skin,appearance.Build);
            var right=Arm(root,1,clothing,skin,appearance.Build);
            root.gameObject.AddComponent<StoryActorPerformance>().Initialize(mouth,left,right);
            return root;
        }

        private static Transform Arm(Transform root,int side,Color clothing,Color skin,float build)
        {
            var pivot=new GameObject(side<0?"Linke Schulter":"Rechte Schulter").transform;
            pivot.SetParent(root,false);pivot.localPosition=new Vector3(side*.35f*build,.83f,0);
            Add(pivot,PrimitiveType.Capsule,"Ärmel",new Vector3(0,-.24f,0),new Vector3(.19f*build,.26f,.19f*build),clothing);
            Add(pivot,PrimitiveType.Cylinder,"Ärmelbund",new Vector3(0,-.45f,0),new Vector3(.19f*build,.035f,.19f*build),clothing*.65f);
            Vector3 handOffset=new Vector3(side*.075f*build,0f,0f);
            Add(pivot,PrimitiveType.Sphere,"Hand",handOffset+new Vector3(0,-.52f,0),new Vector3(.14f*build,.18f,.13f*build),skin);
            Add(pivot,PrimitiveType.Sphere,"Schulterpolster",new Vector3(0,-.045f,0),new Vector3(.24f*build,.20f,.23f*build),clothing*.85f);
            for(int finger=0;finger<4;finger++)
            {
                float spread=(finger-1.5f)*.038f*build;
                float length=.055f-Mathf.Abs(finger-1.5f)*.004f;
                Add(pivot,PrimitiveType.Capsule,"Finger_"+(side<0?"L":"R")+finger,
                    handOffset+new Vector3(spread,-.62f,-.05f),new Vector3(.024f*build,length,.026f*build),skin);
            }
            Transform thumb=Add(pivot,PrimitiveType.Capsule,"Daumen",handOffset+new Vector3(side*.065f*build,-.54f,-.075f),
                new Vector3(.029f*build,.055f,.03f*build),skin);
            thumb.localRotation=Quaternion.Euler(0,0,-side*48f);
            return pivot;
        }

        private static Transform Add(Transform root, PrimitiveType type, string name, Vector3 offset, Vector3 scale,
            Color color, bool hasCollider = false)
        {
            var part = WorldGenerator.Primitive(type, name, root.position + offset, scale, color);
            part.transform.SetParent(root, false);
            part.transform.localPosition=offset;
            part.transform.localRotation=Quaternion.identity;
            part.transform.localScale=scale;
            if (!hasCollider) part.GetComponent<Collider>().enabled = false;
            return part.transform;
        }

    }
}