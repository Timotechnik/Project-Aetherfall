using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Graphics
{
    public static class ProceduralAssetFactory
    {
        public static Texture2D CreateTechGridTexture(Color baseCol, Color lineCol, int size = 256)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool border = (x % 32 == 0) || (y % 32 == 0);
                    float noise = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.12f;
                    Color c = border ? lineCol : new Color(baseCol.r + noise, baseCol.g + noise, baseCol.b +
noise, 1f);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        public static GameObject BuildViewmodelWeapon(Transform cameraParent)
        {
            var existing=cameraParent.Find("PlayerViewmodelRig");
            if(existing)return existing.gameObject;
            GameObject root = new GameObject("PlayerViewmodelRig");
            root.transform.SetParent(cameraParent, false);

            // All dimensions are in camera-local metres, not scaled receiver coordinates.
            Transform Part(Transform parent,PrimitiveType type,string name,Vector3 position,Vector3 scale,Color color,Vector3 rotation)
            {
                var obj=GameObject.CreatePrimitive(type);
                obj.name=name;
                obj.GetComponent<Collider>().enabled=false;
                Object.Destroy(obj.GetComponent<Collider>());
                obj.transform.SetParent(parent,false);
                obj.transform.localPosition=position;
                obj.transform.localScale=scale;
                obj.transform.localRotation=Quaternion.Euler(rotation);
                var renderer=obj.GetComponent<Renderer>();
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                renderer.sharedMaterial=WorldVisuals.SharedPrimitive(renderer.sharedMaterial);
                WorldVisuals.SetColor(renderer,color);
                return obj.transform;
            }
            Color steel=new Color(.18f,.20f,.24f), dark=new Color(.08f,.10f,.12f), accent=new Color(.72f,.42f,.12f);
            var rifle=new GameObject("ModularRifleMesh").transform;
            rifle.SetParent(root.transform,false);
            rifle.localPosition=new Vector3(.32f,-.26f,.55f);
            Part(rifle,PrimitiveType.Cube,"Receiver",Vector3.zero,new Vector3(.09f,.12f,.40f),steel,Vector3.zero);
            Part(rifle,PrimitiveType.Cylinder,"Barrel",new Vector3(0,.018f,.30f),new Vector3(.035f,.14f,.035f),dark,new Vector3(90,0,0));
            Part(rifle,PrimitiveType.Cylinder,"Muzzle",new Vector3(0,.018f,.43f),new Vector3(.055f,.035f,.055f),steel,new Vector3(90,0,0));
            Part(rifle,PrimitiveType.Cube,"Handguard",new Vector3(0,0,.17f),new Vector3(.105f,.10f,.19f),dark,Vector3.zero);
            Part(rifle,PrimitiveType.Cube,"Magazine",new Vector3(0,-.105f,-.025f),new Vector3(.065f,.13f,.095f),dark,new Vector3(-12,0,0));
            Part(rifle,PrimitiveType.Cube,"Grip",new Vector3(0,-.105f,-.14f),new Vector3(.055f,.13f,.065f),steel,new Vector3(-18,0,0));
            Part(rifle,PrimitiveType.Cube,"Sight rail",new Vector3(0,.071f,-.02f),new Vector3(.055f,.025f,.24f),dark,Vector3.zero);
            for(int i=0;i<5;i++)
                Part(rifle,PrimitiveType.Cube,"Rail notch",new Vector3(0,.087f,-.11f+i*.045f),new Vector3(.065f,.012f,.018f),steel,Vector3.zero);
            for(int side=-1;side<=1;side+=2)
                Part(rifle,PrimitiveType.Cube,"Energy strip",new Vector3(side*.048f,.025f,.045f),new Vector3(.009f,.018f,.13f),accent,Vector3.zero);
            // Distinct visual shells share the existing weapon animation anchors.
            for(int index=0;index<5;index++)
            {
                var shell=new GameObject("WeaponStyle"+index).transform;
                shell.SetParent(rifle,false);
                Color finish=Color.Lerp(steel,accent,index*.09f);
                for(int side=-1;side<=1;side+=2)
                {
                    Part(shell,PrimitiveType.Cube,"Receiver panel",new Vector3(side*.049f,.0f,-.08f),new Vector3(.012f,.075f,.15f),finish,Vector3.zero);
                    for(int slot=0;slot<3;slot++)
                        Part(shell,PrimitiveType.Cube,"Cooling inset",new Vector3(side*.056f,.025f,.08f+slot*.045f),new Vector3(.009f,.025f,.022f),dark,Vector3.zero);
                }
                if(index==0)
                    Part(shell,PrimitiveType.Cube,"Pulse housing",new Vector3(0,.045f,.17f),new Vector3(.085f,.065f,.16f),finish,Vector3.zero);
                else if(index==1)
                    Part(shell,PrimitiveType.Cube,"Rifle optic",new Vector3(0,.115f,-.035f),new Vector3(.052f,.055f,.095f),dark,Vector3.zero);
                else if(index==2)
                    Part(shell,PrimitiveType.Cylinder,"Scatter housing",new Vector3(0,-.045f,.19f),new Vector3(.065f,.105f,.065f),finish,new Vector3(90,0,0));
                else if(index==3)
                    for(int side=-1;side<=1;side+=2)
                        Part(shell,PrimitiveType.Cube,"Bolt guide",new Vector3(side*.075f,.02f,.19f),new Vector3(.035f,.055f,.25f),finish,Vector3.zero);
                else
                    Part(shell,PrimitiveType.Cylinder,"Launcher shroud",new Vector3(0,.018f,.23f),new Vector3(.14f,.15f,.14f),finish,new Vector3(90,0,0));
                shell.gameObject.SetActive(index==0);
            }
            var glove=new GameObject("KineticGloveEmitter").transform;
            glove.SetParent(root.transform,false);
            glove.localPosition=new Vector3(-.34f,-.28f,.48f);
            Part(glove,PrimitiveType.Capsule,"Gauntlet",Vector3.zero,new Vector3(.13f,.13f,.14f),dark,new Vector3(90,0,0));
            Part(glove,PrimitiveType.Cube,"Backplate",new Vector3(0,.055f,.015f),new Vector3(.12f,.035f,.14f),steel,Vector3.zero);
            Part(glove,PrimitiveType.Cylinder,"Emitter ring",new Vector3(0,.083f,.025f),new Vector3(.085f,.014f,.085f),steel,Vector3.zero);
            Part(glove,PrimitiveType.Sphere,"Emitter core",new Vector3(0,.10f,.025f),new Vector3(.062f,.035f,.062f),new Color(.1f,.8f,1f),Vector3.zero);
            for(int i=0;i<4;i++)
                Part(glove,PrimitiveType.Capsule,"Finger armor",new Vector3(-.045f+i*.03f,0,.115f),new Vector3(.025f,.045f,.025f),steel,new Vector3(90,0,0));

            for(int side=-1;side<=1;side+=2)
            {
                Part(glove,PrimitiveType.Cube,"Wrist armor",new Vector3(side*.062f,.015f,-.055f),new Vector3(.035f,.075f,.12f),steel,Vector3.zero);
                Part(glove,PrimitiveType.Cube,"Energy conduit",new Vector3(side*.046f,.075f,-.035f),new Vector3(.018f,.015f,.075f),new Color(.12f,.65f,.85f),Vector3.zero);
            }
            return root;
        }
    }
}
