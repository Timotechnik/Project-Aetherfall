using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    // Fixed world-space props; not part of the skinned/replaceable resident. All fixtures
    // are non-blocking visual details in reserved public courtyard plots.
    internal sealed class ResidentWorkplace
    {
        internal readonly Transform Root;
        internal readonly Vector3 Facing;
        private readonly Transform item,needle;
        private readonly Vector3 itemRest;
        private readonly Quaternion itemRotation,needleRotation;
        private readonly CivilDuty duty;
        private readonly Renderer status;
        private readonly Color accent;

        internal ResidentWorkplace(Transform parent,string label,Vector3 anchor,Vector3 townCenter,CivilDuty duty,Color accent)
        {
            this.duty=duty;this.accent=accent;
            Facing=Vector3.right*Mathf.Sign(anchor.x-townCenter.x);
            Root=new GameObject(label).transform;
            Root.SetParent(parent,false);
            Root.SetPositionAndRotation(anchor-Vector3.up*.73f+Facing*.88f,Quaternion.LookRotation(-Facing));
            Color frame=new Color(.27f,.32f,.33f),metal=new Color(.54f,.58f,.59f),dark=new Color(.12f,.17f,.19f);
            Color wood=new Color(.37f,.29f,.22f);
            if(duty==CivilDuty.Patrol)
            {
                Part("Wachpfosten",PrimitiveType.Cylinder,new Vector3(0,.40f,0),new Vector3(.18f,.39f,.18f),frame);
                Part("Signalring",PrimitiveType.Cylinder,new Vector3(0,.75f,0),new Vector3(.27f,.04f,.27f),accent);
            }
            else
            {
                // Compact workbench with separate structural frame, metal fasteners and surface.
                Part("Werkfläche",PrimitiveType.Cube,new Vector3(0,.84f,0),new Vector3(1.05f,.10f,.58f),wood,WorldVisuals.Surface.Wood);
                for(int side=-1;side<=1;side+=2)
                for(int depth=-1;depth<=1;depth+=2)
                {
                    Part("Stahlstütze",PrimitiveType.Cylinder,new Vector3(side*.43f,.40f,depth*.23f),
                        new Vector3(.065f,.40f,.065f),frame);
                    Part("Fußplatte",PrimitiveType.Cube,new Vector3(side*.43f,.04f,depth*.23f),
                        new Vector3(.15f,.08f,.13f),metal);
                }
                Part("Querträger",PrimitiveType.Cube,new Vector3(0,.25f,.19f),new Vector3(.91f,.08f,.07f),frame);
            }
            switch(duty)
            {
                case CivilDuty.Meter:
                    Part("Messgehäuse",PrimitiveType.Cube,new Vector3(-.2f,1.08f,0),new Vector3(.38f,.37f,.19f),frame);
                    Part("Messskala",PrimitiveType.Cylinder,new Vector3(-.2f,1.13f,.106f),
                        new Vector3(.22f,.025f,.22f),metal).localRotation=Quaternion.Euler(90,0,0);
                    needle=Part("Messzeiger",PrimitiveType.Cube,new Vector3(-.2f,1.13f,.136f),new Vector3(.016f,.12f,.011f),accent);
                    item=Part("Prüfsonde",PrimitiveType.Cylinder,new Vector3(.25f,.94f,.02f),new Vector3(.08f,.08f,.08f),metal);
                    break;
                case CivilDuty.Repair:
                    Part("Schraubstock",PrimitiveType.Cube,new Vector3(-.2f,.98f,0),new Vector3(.32f,.18f,.28f),metal);
                    Part("Spindel",PrimitiveType.Cylinder,new Vector3(-.2f,.97f,.18f),new Vector3(.06f,.15f,.06f),frame).localRotation=Quaternion.Euler(90,0,0);
                    for(int i=0;i<3;i++)Part("Ersatzventil",PrimitiveType.Cylinder,new Vector3(.13f+i*.12f,.91f,-.13f),new Vector3(.10f,.07f,.10f),accent);
                    item=Part("Schlüssel",PrimitiveType.Capsule,new Vector3(.24f,.94f,.09f),new Vector3(.05f,.17f,.05f),metal);
                    item.localRotation=Quaternion.Euler(90,0,24);
                    break;
                case CivilDuty.Sort:
                case CivilDuty.Carry:
                    for(int side=-1;side<=1;side+=2)
                    {
                        Part("Versorgungskorb",PrimitiveType.Cube,new Vector3(side*.24f,1.0f,-.05f),new Vector3(.38f,.25f,.40f),wood,WorldVisuals.Surface.Wood);
                        Part("Korbgriff",PrimitiveType.Capsule,new Vector3(side*.24f,1.15f,-.05f),new Vector3(.045f,.17f,.045f),metal).localRotation=Quaternion.Euler(0,0,90);
                    }
                    item=Part("Versorgungspaket",PrimitiveType.Cube,new Vector3(0,.94f,.16f),new Vector3(.21f,.13f,.18f),accent);
                    break;
                case CivilDuty.Care:
                    Part("Sanitätskoffer",PrimitiveType.Cube,new Vector3(-.18f,1.0f,0),new Vector3(.45f,.24f,.38f),new Color(.72f,.73f,.68f));
                    Part("Sanitätsband",PrimitiveType.Cube,new Vector3(-.18f,1.13f,0),new Vector3(.12f,.02f,.38f),accent);
                    for(int i=0;i<3;i++)Part("Verbandrolle",PrimitiveType.Cylinder,new Vector3(.09f+i*.12f,.93f,-.12f),new Vector3(.10f,.06f,.10f),new Color(.77f,.76f,.69f));
                    item=Part("Verbandsrolle",PrimitiveType.Cylinder,new Vector3(.24f,.94f,.12f),new Vector3(.10f,.06f,.10f),metal);
                    break;
                case CivilDuty.Garden:
                    Part("Pflanzkasten",PrimitiveType.Cube,new Vector3(0,.99f,0),new Vector3(.80f,.20f,.44f),wood,WorldVisuals.Surface.Wood);
                    Part("Erde",PrimitiveType.Cube,new Vector3(0,1.10f,0),new Vector3(.73f,.035f,.37f),dark,WorldVisuals.Surface.Soil);
                    for(int i=0;i<5;i++)
                    {
                        float x=-.29f+i*.145f;
                        Part("Setzling",PrimitiveType.Capsule,new Vector3(x,1.18f,0),new Vector3(.035f,.10f,.035f),new Color(.30f,.49f,.24f));
                        var leaf=Part("Blatt",PrimitiveType.Sphere,new Vector3(x+.035f,1.23f,0),new Vector3(.09f,.035f,.05f),new Color(.38f,.61f,.26f));
                        leaf.localRotation=Quaternion.Euler(0,i*47f,24f);
                    }
                    item=Part("Gießgefäß",PrimitiveType.Cylinder,new Vector3(.38f,.97f,.05f),new Vector3(.14f,.10f,.14f),accent);
                    break;
                case CivilDuty.Radio:
                    Part("Funkstation",PrimitiveType.Cube,new Vector3(-.13f,1.03f,0),new Vector3(.48f,.27f,.30f),frame);
                    for(int i=0;i<5;i++)Part("Lautsprechersteg",PrimitiveType.Cube,new Vector3(-.20f+i*.034f,1.03f,.16f),new Vector3(.012f,.16f,.018f),dark);
                    Part("Antenne",PrimitiveType.Cylinder,new Vector3(-.33f,1.39f,0),new Vector3(.022f,.26f,.022f),metal);
                    item=Part("Handmikrofon",PrimitiveType.Capsule,new Vector3(.21f,.98f,.10f),new Vector3(.075f,.13f,.075f),dark);
                    break;
                case CivilDuty.Log:
                    Part("Registerbrett",PrimitiveType.Cube,new Vector3(-.08f,.91f,.04f),new Vector3(.50f,.035f,.36f),wood,WorldVisuals.Surface.Wood);
                    for(int i=0;i<4;i++)Part("Registerblatt",PrimitiveType.Cube,new Vector3(-.08f,.936f+i*.005f,.04f-i*.013f),new Vector3(.42f,.005f,.29f),new Color(.73f,.70f,.57f));
                    item=Part("Schreiber",PrimitiveType.Cylinder,new Vector3(.15f,.96f,.06f),new Vector3(.024f,.11f,.024f),metal);
                    item.localRotation=Quaternion.Euler(78,0,34);
                    break;
            }
            status=Part("Arbeitsstatus",PrimitiveType.Sphere,new Vector3(.38f,duty==CivilDuty.Patrol?.80f:.92f,-.22f),Vector3.one*.095f,accent).GetComponent<Renderer>();
            if(item){itemRest=item.localPosition;itemRotation=item.localRotation;}
            if(needle)needleRotation=needle.localRotation;
        }

        private Transform Part(string name,PrimitiveType type,Vector3 local,Vector3 size,Color color,
            WorldVisuals.Surface surface=WorldVisuals.Surface.Metal)
        {
            var obj=WorldGenerator.Primitive(type,name,Root.position,size,color);
            obj.GetComponent<Collider>().enabled=false;
            obj.transform.SetParent(Root,false);
            obj.transform.localPosition=local;
            obj.transform.localScale=size;
            WorldVisuals.ApplySurface(obj.GetComponent<Renderer>(),surface);
            WorldVisuals.SetColor(obj.GetComponent<Renderer>(),color);
            return obj.transform;
        }

        internal void Animate(bool working,float elapsed,int slot)
        {
            float wave=working?.5f+.5f*Mathf.Sin(elapsed*1.9f+slot):0f;
            if(item)
            {
                item.localPosition=itemRest+(working?new Vector3(Mathf.Sin(elapsed*1.9f+slot)*.06f,wave*.045f,0f):Vector3.zero);
                item.localRotation=itemRotation*Quaternion.Euler(wave*13f,0,0);
            }
            if(needle)needle.localRotation=needleRotation*Quaternion.Euler(0,0,(working?wave:0f)*42f-16f);
            if(status)WorldVisuals.SetColor(status,working?new Color(.29f,.76f,.45f):accent*.65f);
        }
    }
}
