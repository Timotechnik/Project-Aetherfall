using UnityEngine;

namespace Aetherfall.Campaign
{
    public struct StoryActorAppearance
    {
        public string Name;
        public Color Clothing, Skin, Hair, Iris;
        public float Stature, Build, FaceWidth, FaceHeight, JawWidth, NoseWidth;
        public int HairStyle, Equipment;
        public bool Helmet, Beard, FaceMark;
    }

    public static class StoryActorDesign
    {
        public static StoryActorAppearance For(string name)
        {
            name=string.IsNullOrWhiteSpace(name)?"Zivilist":name.Trim();
            uint identity=Identity(name);
            var profile=Fallback(name,identity);

            switch(name)
            {
                case "Kaelen": Set(ref profile,new Color(.15f,.31f,.43f),new Color(.57f,.36f,.25f),new Color(.06f,.05f,.04f),new Color(.33f,.56f,.63f),1.04f,1.03f,2,1); break;
                case "Lyra": Set(ref profile,new Color(.15f,.48f,.57f),new Color(.69f,.46f,.32f),new Color(.18f,.08f,.04f),new Color(.34f,.55f,.41f),.98f,.92f,1,2); break;
                case "Nera": Set(ref profile,new Color(.24f,.37f,.31f),new Color(.48f,.31f,.22f),new Color(.04f,.04f,.04f),new Color(.26f,.39f,.35f),.99f,1.02f,3,0); break;
                case "Selin": Set(ref profile,new Color(.58f,.35f,.21f),new Color(.72f,.51f,.38f),new Color(.34f,.18f,.09f),new Color(.42f,.35f,.21f),1.01f,.95f,1,1); break;
                case "Yara": Set(ref profile,new Color(.62f,.20f,.17f),new Color(.36f,.23f,.17f),new Color(.10f,.07f,.05f),new Color(.43f,.29f,.20f),1.03f,1.08f,0,0,true); break;
                case "Meret": Set(ref profile,new Color(.37f,.28f,.52f),new Color(.76f,.58f,.45f),new Color(.66f,.65f,.58f),new Color(.35f,.38f,.53f),.95f,.90f,3,1); break;
                case "Bo": Set(ref profile,new Color(.57f,.42f,.18f),new Color(.52f,.35f,.23f),new Color(.13f,.10f,.08f),new Color(.30f,.34f,.25f),1.01f,1.10f,0,0,false,true); break;
                case "Imani": Set(ref profile,new Color(.55f,.67f,.55f),new Color(.22f,.12f,.08f),new Color(.07f,.06f,.05f),new Color(.47f,.35f,.22f),.99f,.92f,3,1,true); break;
                case "Mara": Set(ref profile,new Color(.20f,.34f,.61f),new Color(.64f,.42f,.29f),new Color(.08f,.07f,.07f),new Color(.19f,.28f,.41f),.97f,.98f,3,2); break;
                case "Tarek": Set(ref profile,new Color(.51f,.28f,.17f),new Color(.44f,.29f,.19f),new Color(.12f,.08f,.05f),new Color(.32f,.23f,.13f),1.04f,1.12f,2,0,false,true); break;
                case "Vex": Set(ref profile,new Color(.32f,.19f,.28f),new Color(.58f,.42f,.34f),new Color(.35f,.33f,.31f),new Color(.40f,.26f,.23f),1.02f,1.05f,2,1,true,false,true); break;
                case "Asra": Set(ref profile,new Color(.12f,.44f,.49f),new Color(.70f,.47f,.33f),new Color(.10f,.08f,.06f),new Color(.20f,.35f,.38f),.96f,.90f,1,2); break;
                case "Oren": Set(ref profile,new Color(.28f,.33f,.25f),new Color(.56f,.39f,.25f),new Color(.43f,.30f,.20f),new Color(.33f,.29f,.22f),1.06f,1.12f,0,0,false,true); break;
                case "Ankervertreterin Jale": Set(ref profile,new Color(.19f,.43f,.48f),new Color(.54f,.34f,.24f),new Color(.08f,.06f,.05f),new Color(.27f,.39f,.42f),1.02f,.96f,1,1); break;
                case "Stadtschreiberin Lio": Set(ref profile,new Color(.43f,.35f,.57f),new Color(.73f,.53f,.40f),new Color(.27f,.18f,.13f),new Color(.32f,.38f,.48f),.95f,.92f,3,1); break;
                case "Wartungshelferin Esra": Set(ref profile,new Color(.67f,.39f,.15f),new Color(.59f,.38f,.25f),new Color(.16f,.12f,.08f),new Color(.25f,.31f,.24f),.98f,.95f,2,1); break;
                case "Windenführer Tam": Set(ref profile,new Color(.31f,.37f,.38f),new Color(.64f,.45f,.32f),new Color(.22f,.16f,.12f),new Color(.31f,.35f,.38f),1.06f,1.10f,0,0,true,true); break;
                case "Zeichnerin Ada": Set(ref profile,new Color(.31f,.51f,.33f),new Color(.77f,.58f,.43f),new Color(.49f,.31f,.17f),new Color(.35f,.47f,.29f),.96f,.91f,1,2); break;
            }
            return profile;
        }

        private static StoryActorAppearance Fallback(string name,uint identity)
        {
            float tone=(identity%101)/100f;
            return new StoryActorAppearance
            {
                Name=name,
                Clothing=Clothing(name,identity),
                Skin=Color.Lerp(new Color(.29f,.17f,.12f),new Color(.78f,.56f,.40f),tone),
                Hair=Color.Lerp(new Color(.09f,.065f,.045f),new Color(.42f,.29f,.16f),((identity>>8)%17)/16f),
                Iris=Color.Lerp(new Color(.19f,.32f,.28f),new Color(.38f,.24f,.13f),((identity>>16)%11)/10f),
                Stature=.94f+((identity>>2)%15)*.01f,
                Build=.90f+((identity>>7)%13)*.02f,
                FaceWidth=.92f+((identity>>12)%17)*.01f,
                FaceHeight=.92f+((identity>>18)%15)*.01f,
                JawWidth=.24f+(identity%8)*.008f,
                NoseWidth=.055f+(identity%9)*.004f,
                HairStyle=(int)((identity>>23)%4),
                Equipment=(int)((identity>>25)%3)
            };
        }

        private static void Set(ref StoryActorAppearance profile,Color clothing,Color skin,Color hair,Color iris,
            float stature,float build,int hairStyle,int equipment,bool helmet=false,bool beard=false,bool faceMark=false)
        {
            profile.Clothing=clothing;profile.Skin=skin;profile.Hair=hair;profile.Iris=iris;
            profile.Stature=stature;profile.Build=build;profile.HairStyle=hairStyle;profile.Equipment=equipment;
            profile.Helmet=helmet;profile.Beard=beard;profile.FaceMark=faceMark;
        }

        private static uint Identity(string name)
        {
            uint hash=2166136261u;
            foreach(char character in name)hash=unchecked((hash^character)*16777619u);
            return hash;
        }

        private static Color Clothing(string name,uint identity)
        {
            switch(name)
            {
                case "Lyra":return new Color(.15f,.48f,.57f);
                case "Nera":return new Color(.35f,.59f,.62f);
                case "Selin":return new Color(.65f,.43f,.26f);
                case "Yara":return new Color(.65f,.28f,.24f);
                case "Meret":return new Color(.42f,.36f,.56f);
                case "Bo":return new Color(.64f,.49f,.18f);
                case "Imani":return new Color(.62f,.72f,.62f);
                case "Mara":return new Color(.27f,.44f,.75f);
                case "Vex":return new Color(.38f,.23f,.30f);
                default:return Color.HSVToRGB((identity%360)/360f,.25f+(identity%17)/100f,.48f+(identity%19)/100f);
            }
        }
    }
}