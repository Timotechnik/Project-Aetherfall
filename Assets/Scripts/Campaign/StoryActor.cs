using Aetherfall.World;
using Aetherfall.Core;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal static class StoryActor
    {
        internal static Transform Create(Transform parent, string name, Vector3 position, bool solid = true)
        {
            Color clothing = Clothing(name);
            var root = new GameObject(name).transform;
            root.position = position;
            root.SetParent(parent, true);
            root.gameObject.AddComponent<TransientCheckpointSurface>();
            Add(root, PrimitiveType.Capsule, "Jacke", new Vector3(0, 0.39f, 0),
                new Vector3(0.7f, 0.72f, 0.55f), clothing, solid);
            uint identity=2166136261u;
            foreach(char c in name)identity=unchecked((identity^c)*16777619u);
            var skin=Color.Lerp(new Color(.29f,.17f,.12f),new Color(.78f,.56f,.40f),(identity%101)/100f);
            var trim=Color.Lerp(clothing,new Color(.12f,.15f,.17f),.65f);
            Add(root,PrimitiveType.Cube,"Jackenverschluss",new Vector3(0,.52f,-.27f),new Vector3(.035f,.57f,.035f),trim);
            for(int side=-1;side<=1;side+=2)
            {
                Add(root,PrimitiveType.Cube,"Brusttasche",new Vector3(side*.19f,.53f,-.26f),new Vector3(.16f,.19f,.07f),trim);
                Add(root,PrimitiveType.Capsule,side<0?"Linkes Hosenbein":"Rechtes Hosenbein",new Vector3(side*.19f,-.12f,0),new Vector3(.22f,.28f,.23f),trim);
            }
            Add(root,PrimitiveType.Cube,"Rückentasche",new Vector3(0,.48f,.29f),new Vector3(.42f,.43f,.16f),trim);
            Add(root, PrimitiveType.Sphere, "Kopf", new Vector3(0, 1.20f, 0),
                new Vector3(0.36f, 0.42f, 0.35f), skin);
            Add(root, PrimitiveType.Cube, "Funkabzeichen", new Vector3(-0.15f, 0.82f, -0.25f),
                new Vector3(0.15f, 0.11f, 0.04f), clothing * 1.5f);
            Add(root, PrimitiveType.Cube, "Gurt", new Vector3(0, 0.2f, 0),
                new Vector3(0.62f, 0.11f, 0.51f), new Color(0.2f, 0.21f, 0.23f));
            var boots = new Color(0.13f, 0.15f, 0.16f);
            Add(root, PrimitiveType.Capsule, "Linker Stiefel", new Vector3(-0.19f, -0.38f, 0),
                new Vector3(0.19f, 0.36f, 0.21f), boots);
            Add(root, PrimitiveType.Capsule, "Rechter Stiefel", new Vector3(0.19f, -0.38f, 0),
                new Vector3(0.19f, 0.36f, 0.21f), boots);
            if (name == "Imani" || name == "Vex" || name == "Yara")
                Add(root, PrimitiveType.Cylinder, "Kopfschutz", new Vector3(0, 1.36f, 0),
                    new Vector3(0.43f, 0.10f, 0.43f), clothing * 1.12f);
            Add(root, PrimitiveType.Sphere, "Linkes Auge", new Vector3(-.073f,1.25f,-.163f), new Vector3(.048f,.035f,.023f), new Color(.78f,.76f,.70f));
            Add(root, PrimitiveType.Sphere, "Rechtes Auge", new Vector3(.073f,1.25f,-.163f), new Vector3(.048f,.035f,.023f), new Color(.78f,.76f,.70f));
            Color iris=Color.Lerp(new Color(.19f,.32f,.28f),new Color(.38f,.24f,.13f),(identity%11)/10f);
            for(int side=-1;side<=1;side+=2)
            {
                Add(root,PrimitiveType.Sphere,side<0?"Linke Iris":"Rechte Iris",new Vector3(side*.073f,1.25f,-.175f),new Vector3(.021f,.024f,.008f),iris);
                Add(root,PrimitiveType.Sphere,side<0?"Linke Pupille":"Rechte Pupille",new Vector3(side*.073f,1.25f,-.180f),new Vector3(.010f,.013f,.005f),new Color(.025f,.025f,.025f));
            }
            var mouth=Add(root,PrimitiveType.Sphere,"Mund",new Vector3(0,1.13f,-.169f),new Vector3(.095f,.014f,.019f),new Color(.19f,.065f,.052f));
            if(name!="Imani"&&name!="Vex"&&name!="Yara")
                Add(root,PrimitiveType.Sphere,"Haar",new Vector3(0,1.34f,.025f),new Vector3(.37f,.19f,.35f),Color.Lerp(new Color(.09f,.065f,.045f),new Color(.42f,.29f,.16f),(identity%17)/16f));
            // Stable individual facial proportions and clothing details.
            Color hair=Color.Lerp(new Color(.09f,.065f,.045f),new Color(.42f,.29f,.16f),(identity%17)/16f);
            float noseWidth=.055f+(identity%9)*.004f;
            Add(root,PrimitiveType.Sphere,"Nase",new Vector3(0,1.205f,-.176f),new Vector3(noseWidth,.075f,.065f),skin);
            for(int side=-1;side<=1;side+=2)
            {
                Add(root,PrimitiveType.Sphere,"Ohr",new Vector3(side*.174f,1.205f,.005f),new Vector3(.055f,.095f,.07f),skin);
                var brow=Add(root,PrimitiveType.Cube,"Augenbraue",new Vector3(side*.073f,1.285f,-.157f),new Vector3(.067f,.012f,.018f),hair);
                brow.localRotation=Quaternion.Euler(0,0,side*((int)(identity%13)-6));
                Add(root,PrimitiveType.Cube,side<0?"Linke Stiefelsohle":"Rechte Stiefelsohle",new Vector3(side*.19f,-.70f,-.025f),new Vector3(.20f,.065f,.27f),boots*.75f);
                Add(root,PrimitiveType.Cube,"Gürteltasche",new Vector3(side*.29f,.17f,.035f),new Vector3(.13f,.19f,.22f),trim);
            }
            // Individual jaw, cheek and hair silhouettes remain deterministic across saves.
            float jaw=.25f+(identity%7)*.009f;
            Add(root,PrimitiveType.Sphere,"Kiefer",new Vector3(0,1.105f,-.015f),new Vector3(jaw,.19f,.29f),skin);
            for(int side=-1;side<=1;side+=2)
            {
                Add(root,PrimitiveType.Sphere,"Wange",new Vector3(side*.105f,1.18f,-.108f),new Vector3(.105f,.105f,.10f),skin);
                Add(root,PrimitiveType.Cube,"Jackennaht",new Vector3(side*.31f,.42f,-.12f),new Vector3(.025f,.43f,.035f),trim);
                Add(root,PrimitiveType.Cube,side<0?"Linke Stiefelkappe":"Rechte Stiefelkappe",new Vector3(side*.19f,-.62f,-.10f),new Vector3(.18f,.12f,.18f),boots);
            }
            if(name!="Imani"&&name!="Vex"&&name!="Yara")
            {
                int style=(int)(identity%3);
                if(style==0) Add(root,PrimitiveType.Sphere,"Hinterhaar",new Vector3(0,1.23f,.13f),new Vector3(.32f,.29f,.14f),hair);
                else if(style==1) Add(root,PrimitiveType.Sphere,"Seitenscheitel",new Vector3(.075f,1.37f,-.035f),new Vector3(.22f,.13f,.29f),hair);
                else Add(root,PrimitiveType.Sphere,"Kurzer Haaransatz",new Vector3(0,1.36f,-.09f),new Vector3(.30f,.09f,.18f),hair);
            }
            Add(root,PrimitiveType.Cylinder,"Kragen",new Vector3(0,.99f,0),new Vector3(.32f,.065f,.31f),trim);
            Add(root,PrimitiveType.Cube,"Gurtschnalle",new Vector3(0,.2f,-.266f),new Vector3(.11f,.085f,.035f),new Color(.52f,.49f,.39f));
            // Individual equipment silhouettes without changing collision or dialogue anchors.
            if(identity%3==0)
            {
                Add(root,PrimitiveType.Cube,"Rucksack",new Vector3(0,.61f,.37f),new Vector3(.43f,.48f,.19f),trim);
                for(int side=-1;side<=1;side+=2)
                    Add(root,PrimitiveType.Cube,"Tragegurt",new Vector3(side*.22f,.65f,-.28f),new Vector3(.065f,.49f,.035f),trim);
            }
            else if(identity%3==1)
            {
                Add(root,PrimitiveType.Cube,"Funkgerät",new Vector3(.26f,.78f,-.28f),new Vector3(.11f,.19f,.065f),boots);
                Add(root,PrimitiveType.Cylinder,"Antenne",new Vector3(.26f,.94f,-.28f),new Vector3(.018f,.095f,.018f),boots);
            }
            // Role-specific protective clothing and equipment.
            if(name=="Imani" || name=="Vex" || name=="Yara")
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
            var left=Arm(root,-1,clothing,skin);
            var right=Arm(root,1,clothing,skin);
            root.gameObject.AddComponent<StoryActorPerformance>().Initialize(mouth,left,right);
            return root;
        }

        private static Transform Arm(Transform root,int side,Color clothing,Color skin)
        {
            var pivot=new GameObject(side<0?"Linke Schulter":"Rechte Schulter").transform;
            pivot.SetParent(root,false);pivot.localPosition=new Vector3(side*.35f,.83f,0);
            Add(pivot,PrimitiveType.Capsule,"Ärmel",new Vector3(0,-.24f,0),new Vector3(.19f,.26f,.19f),clothing);
            Add(pivot,PrimitiveType.Cylinder,"Ärmelbund",new Vector3(0,-.45f,0),new Vector3(.19f,.035f,.19f),clothing*.65f);
            Vector3 handOffset=new Vector3(side*.075f,0f,0f);
            Add(pivot,PrimitiveType.Sphere,"Hand",handOffset+new Vector3(0,-.52f,0),new Vector3(.14f,.18f,.13f),skin);
            Add(pivot,PrimitiveType.Sphere,"Schulterpolster",new Vector3(0,-.045f,0),new Vector3(.24f,.20f,.23f),clothing*.85f);
            for(int finger=0;finger<4;finger++)
            {
                float spread=(finger-1.5f)*.038f;
                float length=.055f-Mathf.Abs(finger-1.5f)*.004f;
                Add(pivot,PrimitiveType.Capsule,"Finger_"+(side<0?"L":"R")+finger,
                    handOffset+new Vector3(spread,-.62f,-.05f),new Vector3(.024f,length,.026f),skin);
            }
            Transform thumb=Add(pivot,PrimitiveType.Capsule,"Daumen",handOffset+new Vector3(side*.065f,-.54f,-.075f),
                new Vector3(.029f,.055f,.03f),skin);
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

        private static Color Clothing(string name)
        {
            switch (name)
            {
                case "Lyra": return new Color(0.15f, 0.48f, 0.57f);
                case "Nera": return new Color(0.35f, 0.59f, 0.62f);
                case "Selin": return new Color(0.65f, 0.43f, 0.26f);
                case "Yara": return new Color(0.65f, 0.28f, 0.24f);
                case "Meret": return new Color(0.42f, 0.36f, 0.56f);
                case "Bo": return new Color(0.64f, 0.49f, 0.18f);
                case "Imani": return new Color(0.62f, 0.72f, 0.62f);
                case "Mara": return new Color(0.27f, 0.44f, 0.75f);
                case "Vex": return new Color(0.38f, 0.23f, 0.30f);
                default:
                    uint hash=2166136261u;
                    foreach(char c in name)hash=unchecked((hash^c)*16777619u);
                    return Color.HSVToRGB((hash%360)/360f,.25f+(hash%17)/100f,.48f+(hash%19)/100f);
            }
        }
    }
}