using System;
using System.Collections.Generic;
using Aetherfall.Player;
using Aetherfall.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aetherfall.Campaign
{
    public enum DeerMotionState { Stand, Graze, Walk, Flee, Drink }

    public static class WildlifeReference
    {
        private static Material hideMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            if(hideMaterial)UnityEngine.Object.Destroy(hideMaterial);
            hideMaterial=null;
        }

        internal static GameObject SpawnReferenceDeer(Transform parent,int seed)
        {
            Vector3 position=FindHabitat();
            GameObject deer=CreateReferenceDeer(parent,position,seed);
            Debug.Log($"Reference deer and wildlife habitat initialized at ({position.x:F1},{position.y:F1},{position.z:F1}); additional species use habitat spawning.");
            for(int i=0;i<3;i++)
            {
                float angle=i*2.39996f+seed*.17f;
                Vector3 candidate=position+new Vector3(Mathf.Cos(angle)*7f,0f,Mathf.Sin(angle)*7f);
                if(!WorldAtlas.SampleSurface(candidate.x,candidate.z,out WorldSurfaceSample sample)||
                    sample.ShoreDistance<2f||sample.Normal.y<.85f||sample.RoadMask>.12f)continue;
                candidate.y=sample.Height;
                CreateHare(parent,candidate,seed+i+1);
            }
            for(int i=0;i<5;i++)
                CreateBird(parent,position+new Vector3(i*2.4f,12f+i*.7f,8f),seed+i+17);
            for(int i=0;i<2;i++)
            {
                Vector3 p=position+new Vector3(22f+i*18f,0,18f+i*9f);
                if(WorldAtlas.SampleSurface(p.x,p.z,out WorldSurfaceSample sample)&&sample.ShoreDistance>3f&&sample.Normal.y>.82f&&sample.RoadMask<.12f)
                {p.y=sample.Height;CreateForestMammal(parent,p,seed+i+31,i==1);}
            }
            int fishCount=0;
            for(int i=0;i<80&&fishCount<8;i++)
            {
                float angle=i*2.39996f,radius=3f+Mathf.Sqrt(i)*5f;
                Vector3 p=position+new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius);
                if(WaterLandscape.Shore(p.x,p.z)>-2f||!WorldAtlas.Height(p.x,p.z,out float bed))continue;
                float level=WaterLandscape.WaterLevel(p.x,p.z);
                if(level-bed<.8f)continue;
                p.y=level-.45f;CreateSmallWildlife(parent,p,seed+i+71,true);fishCount++;
            }
            for(int i=0;i<12;i++)
            {
                float angle=i*2.39996f;
                Vector3 p=position+new Vector3(Mathf.Cos(angle)*10f,0,Mathf.Sin(angle)*10f);
                if(!WorldAtlas.SampleSurface(p.x,p.z,out WorldSurfaceSample sample)||sample.ShoreDistance<1f||sample.VegetationDensity<.06f)continue;
                p.y=sample.Height+1f;CreateSmallWildlife(parent,p,seed+i+151,false);
            }
            return deer;
        }

        private static void CreateSmallWildlife(Transform parent,Vector3 position,int seed,bool fish)
        {
            var animal=new GameObject(fish?"Wildlife Freshwater Fish":"Wildlife Butterfly");
            animal.transform.SetParent(parent,false);animal.transform.position=position;
            var body=CreateBone(animal.transform,"Body",Vector3.zero);
            var left=CreateBone(body,"LeftAppendage",Vector3.zero);
            var right=CreateBone(body,"RightAppendage",Vector3.zero);
            var mesh=new SkinMeshData();
            Color color=fish?new Color(.38f,.49f,.43f):new Color(.21f,.15f,.09f);
            float length=fish?.22f:.025f,width=fish?.035f:.004f;
            mesh.AddTube(new[]{new Vector3(0,0,-length),Vector3.zero,new Vector3(0,0,length)},
                new[]{new Vector2(width*.25f,width*.35f),new Vector2(width,width*1.6f),new Vector2(width*.3f,width*.4f)},
                UniformWeights(0,3),20,color);
            for(int side=-1;side<=1;side+=2)
            {
                int bone=side<0?1:2;
                if(fish)
                {
                    mesh.AddTube(new[]{new Vector3(0,0,-length*.85f),new Vector3(0,side*.075f,-length*1.35f)},
                        new[]{new Vector2(.008f,.025f),new Vector2(.002f,.015f)},UniformWeights(bone,2),10,color);
                    mesh.AddTube(new[]{new Vector3(0,0,.03f),new Vector3(side*.065f,-.015f,-.045f)},
                        new[]{new Vector2(.008f,.018f),new Vector2(.002f,.008f)},UniformWeights(0,2),10,color);
                }
                else
                {
                    Color wing=(seed&1)==0?new Color(.85f,.44f,.10f):new Color(.35f,.57f,.83f);
                    for(int lobe=0;lobe<2;lobe++)
                    {
                        float z=lobe==0?.014f:-.012f;
                        mesh.AddTube(new[]{new Vector3(0,0,z),new Vector3(side*.035f,0,z+.009f),new Vector3(side*.058f,0,z)},
                            new[]{new Vector2(.009f,.001f),new Vector2(.023f,.0015f),new Vector2(.002f,.0008f)},UniformWeights(bone,3),12,wing);
                    }
                }
            }
            var bones=new[]{body,left,right};
            var renderer=animal.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh=mesh.Build(animal.transform,bones,animal.name);
            renderer.sharedMaterial=SkinMaterial;renderer.bones=bones;renderer.rootBone=body;
            var appearance=new MaterialPropertyBlock();appearance.SetFloat("_FurStrength",fish?0f:0.12f);appearance.SetFloat("_Glossiness",fish?.65f:.22f);renderer.SetPropertyBlock(appearance);
            renderer.localBounds=new Bounds(Vector3.zero,Vector3.one);
            animal.AddComponent<SmallWildlifeMotion>().Initialize(left,right,seed,fish);
            WorldRenderRange.Instance?.Register(animal.transform,fish?90f:45f);
        }

        private static GameObject CreateForestMammal(Transform parent,Vector3 position,int seed,bool boar)
        {
            var animal=new GameObject(boar?"Wildlife Boar":"Wildlife Fox");
            animal.transform.SetParent(parent,false);animal.transform.position=position;
            float h=boar?.64f:.43f, length=boar?.72f:.49f, width=boar?.24f:.12f;
            Color coat=boar?new Color(.27f,.22f,.17f):new Color(.72f,.32f,.12f);
            var bones=new List<Transform>();
            bones.Add(CreateBone(animal.transform,"Torso",Vector3.zero));
            bones.Add(CreateBone(bones[0],"Head",new Vector3(0,h,length*.65f)));
            bones.Add(CreateBone(bones[0],"Tail",new Vector3(0,h,-length*.85f)));
            var mesh=new SkinMeshData();
            mesh.AddTube(new[]{new Vector3(0,h,-length),new Vector3(0,h,-length*.55f),new Vector3(0,h,length*.3f),new Vector3(0,h,length*.72f)},
                new[]{new Vector2(width*.4f,width*.5f),new Vector2(width,width*1.1f),new Vector2(width*.92f,width*1.15f),new Vector2(width*.55f,width*.65f)},UniformWeights(0,4),28,coat);
            mesh.AddTube(new[]{new Vector3(0,h,length*.65f),new Vector3(0,h+.06f,length*.9f),new Vector3(0,h-.06f,length*1.4f)},
                new[]{new Vector2(width*.55f,width*.65f),new Vector2(width*.65f,width*.65f),new Vector2(width*.27f,width*.23f)},UniformWeights(1,3),24,coat);
            mesh.AddTube(new[]{new Vector3(0,h,-length*.85f),new Vector3(0,h-.04f,-length*1.3f),new Vector3(0,h-.12f,-length*(boar?1.5f:2.1f))},
                new[]{new Vector2(width*.2f,width*.2f),new Vector2(width*(boar?.08f:.65f),width*(boar?.08f:.65f)),new Vector2(.008f,.008f)},UniformWeights(2,3),18,coat);
            for(int side=-1;side<=1;side+=2)
            {
                mesh.AddTube(new[]{new Vector3(side*width*.4f,h+width*.4f,length*.88f),new Vector3(side*width*.7f,h+width*(boar?1.1f:1.6f),length*.8f)},
                    new[]{new Vector2(width*.24f,width*.18f),new Vector2(.009f,.006f)},UniformWeights(1,2),12,coat);
                mesh.AddTube(new[]{new Vector3(side*width*.57f,h+.065f,length*1.03f),new Vector3(side*width*.65f,h+.065f,length*1.07f)},
                    new[]{new Vector2(.015f,.015f),new Vector2(.012f,.012f)},UniformWeights(1,2),10,new Color(.06f,.04f,.025f));
                if(boar)mesh.AddTube(new[]{new Vector3(side*.07f,h-.09f,length*1.24f),new Vector3(side*.12f,h-.02f,length*1.35f)},
                    new[]{new Vector2(.018f,.018f),new Vector2(.003f,.003f)},UniformWeights(1,2),10,new Color(.85f,.81f,.68f));
            }
            var legs=new Transform[4];
            for(int i=0;i<4;i++)
            {
                float side=i%2==0?-1f:1f,z=i<2?length*.52f:-length*.55f;
                Vector3 hip=new Vector3(side*width*.68f,h-width*.45f,z);
                legs[i]=CreateBone(animal.transform,"Leg"+i,hip);bones.Add(legs[i]);
                mesh.AddTube(new[]{hip,new Vector3(hip.x,h*.35f,z-.035f),new Vector3(hip.x,.045f,z+.035f)},
                    new[]{new Vector2(width*.35f,width*.38f),new Vector2(width*.22f,width*.24f),new Vector2(width*.19f,width*.23f)},UniformWeights(3+i,3),16,coat);
            }
            var renderer=animal.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh=mesh.Build(animal.transform,bones.ToArray(),boar?"Boar anatomy":"Fox anatomy");
            renderer.sharedMaterial=SkinMaterial;renderer.bones=bones.ToArray();renderer.rootBone=bones[0];
            renderer.localBounds=new Bounds(new Vector3(0,h,0),new Vector3(2,2,4));
            animal.AddComponent<ForestMammalMotion>().Initialize(bones[1],bones[2],legs,seed,boar);
            WorldRenderRange.Instance?.Register(animal.transform,260f);
            return animal;
        }

        private static GameObject CreateBird(Transform parent,Vector3 position,int seed)
        {
            var bird=new GameObject("Wildlife Woodland Bird");
            bird.transform.SetParent(parent,false);
            bird.transform.position=position;
            var body=CreateBone(bird.transform,"BirdBody",Vector3.zero);
            var left=CreateBone(body,"LeftWing",new Vector3(-.055f,0,0));
            var right=CreateBone(body,"RightWing",new Vector3(.055f,0,0));
            var mesh=new SkinMeshData();
            Color plumage=new Color(.32f,.29f,.23f);
            mesh.AddTube(new[]{new Vector3(0,0,-.18f),new Vector3(0,0,-.07f),new Vector3(0,.015f,.07f),new Vector3(0,.055f,.16f),new Vector3(0,.055f,.21f)},
                new[]{new Vector2(.018f,.022f),new Vector2(.075f,.065f),new Vector2(.068f,.075f),new Vector2(.044f,.045f),new Vector2(.022f,.024f)},UniformWeights(0,5),20,plumage);
            mesh.AddTube(new[]{new Vector3(0,.045f,.20f),new Vector3(0,.035f,.27f)},new[]{new Vector2(.024f,.018f),new Vector2(.003f,.003f)},UniformWeights(0,2),10,new Color(.45f,.32f,.16f));
            for(int side=-1;side<=1;side+=2)
            {
                int bone=side<0?1:2;
                mesh.AddTube(new[]{new Vector3(side*.04f,0,.03f),new Vector3(side*.18f,0,.01f),new Vector3(side*.32f,0,-.05f)},
                    new[]{new Vector2(.065f,.025f),new Vector2(.085f,.018f),new Vector2(.025f,.008f)},UniformWeights(bone,3),12,plumage);
                for(int feather=0;feather<10;feather++)
                {
                    float x=.10f+feather*.025f;
                    Vector3 basePoint=new Vector3(side*x,0,-.025f);
                    Vector3 tip=basePoint+new Vector3(side*(.06f+feather*.009f),-.008f,-.15f+feather*.005f);
                    mesh.AddTube(new[]{basePoint,Vector3.Lerp(basePoint,tip,.45f),tip},
                        new[]{new Vector2(.019f,.004f),new Vector2(.023f,.003f),new Vector2(.002f,.001f)},UniformWeights(bone,3),8,plumage);
                }
            }
            for(int feather=-2;feather<=2;feather++)
                mesh.AddTube(new[]{new Vector3(feather*.013f,0,-.13f),new Vector3(feather*.035f,0,-.32f)},
                    new[]{new Vector2(.018f,.004f),new Vector2(.013f,.002f)},UniformWeights(0,2),8,plumage);
            var bones=new[]{body,left,right};
            var renderer=bird.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh=mesh.Build(bird.transform,bones,"Woodland bird with flight feathers");
            renderer.sharedMaterial=SkinMaterial;renderer.bones=bones;renderer.rootBone=body;
            var appearance=new MaterialPropertyBlock();appearance.SetFloat("_FurStrength",.22f);renderer.SetPropertyBlock(appearance);
            renderer.localBounds=new Bounds(Vector3.zero,new Vector3(1.5f,1.5f,1.5f));
            bird.AddComponent<WoodlandBirdMotion>().Initialize(left,right,seed);
            WorldRenderRange.Instance?.Register(bird.transform,300f);
            return bird;
        }

        private static GameObject CreateHare(Transform parent,Vector3 position,int seed)
        {
            var hare=new GameObject("Wildlife Hare");
            hare.transform.SetParent(parent,false);
            hare.transform.position=position;
            var body=CreateBone(hare.transform,"HareBody",Vector3.zero);
            var head=CreateBone(body,"HareHead",new Vector3(0,.27f,.22f));
            var ears=CreateBone(head,"HareEars",new Vector3(0,.10f,.03f));
            var mesh=new SkinMeshData();
            Color fur=new Color(.64f,.48f,.32f);
            mesh.AddTube(new[]{new Vector3(0,.21f,-.27f),new Vector3(0,.25f,-.15f),new Vector3(0,.23f,.08f),new Vector3(0,.27f,.22f)},
                new[]{new Vector2(.065f,.08f),new Vector2(.145f,.18f),new Vector2(.12f,.13f),new Vector2(.065f,.07f)},
                UniformWeights(0,4),24,fur);
            mesh.AddTube(new[]{new Vector3(0,.27f,.17f),new Vector3(0,.34f,.25f),new Vector3(0,.30f,.39f)},
                new[]{new Vector2(.07f,.07f),new Vector2(.085f,.095f),new Vector2(.038f,.04f)},UniformWeights(1,3),20,fur);
            for(int side=-1;side<=1;side+=2)
            {
                mesh.AddTube(new[]{new Vector3(side*.04f,.39f,.24f),new Vector3(side*.065f,.51f,.20f),new Vector3(side*.09f,.66f,.16f)},
                    new[]{new Vector2(.028f,.018f),new Vector2(.035f,.017f),new Vector2(.009f,.006f)},UniformWeights(2,3),12,fur);
                mesh.AddTube(new[]{new Vector3(side*.10f,.23f,-.15f),new Vector3(side*.13f,.09f,-.22f),new Vector3(side*.13f,.04f,.02f)},
                    new[]{new Vector2(.075f,.085f),new Vector2(.045f,.05f),new Vector2(.03f,.025f)},UniformWeights(0,3),16,fur);
                mesh.AddTube(new[]{new Vector3(side*.065f,.22f,.13f),new Vector3(side*.07f,.045f,.20f),new Vector3(side*.07f,.035f,.29f)},
                    new[]{new Vector2(.028f,.035f),new Vector2(.022f,.023f),new Vector2(.025f,.016f)},UniformWeights(0,3),12,fur);
                mesh.AddTube(new[]{new Vector3(side*.072f,.35f,.29f),new Vector3(side*.085f,.35f,.31f)},
                    new[]{new Vector2(.012f,.012f),new Vector2(.011f,.011f)},UniformWeights(1,2),10,new Color(.08f,.055f,.035f));
            }
            mesh.AddTube(new[]{new Vector3(0,.24f,-.26f),new Vector3(0,.28f,-.34f)},new[]{new Vector2(.055f,.055f),new Vector2(.028f,.028f)},UniformWeights(0,2),12,new Color(.85f,.79f,.67f));
            var bones=new[]{body,head,ears};
            var renderer=hare.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh=mesh.Build(hare.transform,bones,"Hare anatomy");
            renderer.sharedMaterial=SkinMaterial;renderer.bones=bones;renderer.rootBone=body;
            renderer.localBounds=new Bounds(new Vector3(0,.4f,0),new Vector3(1,1.4f,1.4f));
            hare.AddComponent<HareMotion>().Initialize(body,head,ears,seed);
            WorldRenderRange.Instance?.Register(hare.transform,180f);
            return hare;
        }

        public static GameObject CreateReferenceDeer(Transform parent,Vector3 position,int seed)
        {
            var deer=new GameObject("Wildlife Reference Deer");
            deer.transform.SetParent(parent,false);
            deer.transform.position=position;
            deer.transform.rotation=Quaternion.Euler(0f,(seed&1)==0?0f:180f,0f);

            var bones=new List<Transform>(13);
            Transform body=CreateBone(deer.transform,"BodyRoot",new Vector3(0f,1.35f,0f));
            bones.Add(body);
            Transform neck=CreateBone(body,"NeckBase",new Vector3(0f,.13f,.38f));
            bones.Add(neck);
            Transform head=CreateBone(neck,"HeadRoot",new Vector3(0f,.60f,.58f));
            bones.Add(head);
            Transform earLeft=CreateBone(head,"LeftEarRoot",new Vector3(-.10f,.06f,-.08f));
            bones.Add(earLeft);
            Transform earRight=CreateBone(head,"RightEarRoot",new Vector3(.10f,.06f,-.08f));
            bones.Add(earRight);

            var geometry=new SkinMeshData(true);
            Color hide=new Color(.91f,.87f,.78f);
            geometry.AddTube(
                new[]{new Vector3(0f,1.34f,-.68f),new Vector3(0f,1.40f,-.50f),new Vector3(0f,1.44f,-.24f),
                    new Vector3(0f,1.44f,.04f),new Vector3(0f,1.40f,.30f),new Vector3(0f,1.46f,.43f),
                    new Vector3(0f,1.62f,.49f),new Vector3(0f,1.82f,.62f),new Vector3(0f,2.02f,.78f),
                    new Vector3(0f,2.08f,.94f),new Vector3(0f,2.06f,1.10f),new Vector3(0f,2.015f,1.25f)},
                new[]{new Vector2(.08f,.15f),new Vector2(.22f,.36f),new Vector2(.30f,.46f),new Vector2(.32f,.48f),
                    new Vector2(.25f,.35f),new Vector2(.16f,.21f),new Vector2(.14f,.18f),new Vector2(.11f,.15f),
                    new Vector2(.12f,.145f),new Vector2(.11f,.13f),new Vector2(.08f,.075f),new Vector2(.035f,.04f)},
                new[]{Single(0),Single(0),Single(0),Single(0),Blend(0,1,.40f),Single(1),Single(1),
                    Blend(1,2,.45f),Single(2),Single(2),Single(2),Single(2)},32,hide);

            for(int side=-1;side<=1;side+=2)
            {
                int earBone=side<0?3:4;
                geometry.AddTube(
                    new[]{new Vector3(side*.075f,2.15f,.82f),new Vector3(side*.13f,2.25f,.76f),
                        new Vector3(side*.20f,2.35f,.69f),new Vector3(side*.26f,2.41f,.63f)},
                    new[]{new Vector2(.050f,.060f),new Vector2(.043f,.050f),new Vector2(.026f,.035f),new Vector2(.006f,.010f)},
                    UniformWeights(earBone,4),16,new Color(.65f,.43f,.34f));
                geometry.AddTube(
                    new[]{new Vector3(side*.105f,2.12f,1.00f),new Vector3(side*.125f,2.13f,1.035f),
                        new Vector3(side*.11f,2.12f,1.065f)},
                    new[]{new Vector2(.020f,.020f),new Vector2(.021f,.020f),new Vector2(.015f,.015f)},
                    UniformWeights(2,3),16,new Color(.10f,.075f,.045f));
            }
            geometry.AddTube(
                new[]{new Vector3(0f,2.05f,1.16f),new Vector3(0f,2.035f,1.25f),new Vector3(0f,2.03f,1.31f)},
                new[]{new Vector2(.014f,.014f),new Vector2(.013f,.012f),new Vector2(.009f,.009f)},
                UniformWeights(2,3),8,new Color(.17f,.08f,.045f));

            // Tail and branching antlers are bound to the existing body and head bones.
            geometry.AddTube(new[]{new Vector3(0f,1.43f,-.65f),new Vector3(0f,1.37f,-.77f),
                new Vector3(0f,1.25f,-.82f)},new[]{new Vector2(.055f,.065f),new Vector2(.047f,.045f),new Vector2(.012f,.018f)},
                UniformWeights(0,3),16,hide);
            if((seed&1)==0)
            for(int side=-1;side<=1;side+=2)
            {
                Color antler=new Color(.58f,.47f,.33f);
                Vector3[] beam={new Vector3(side*.075f,2.18f,.85f),new Vector3(side*.14f,2.36f,.79f),
                    new Vector3(side*.23f,2.56f,.68f),new Vector3(side*.32f,2.72f,.60f),
                    new Vector3(side*.35f,2.85f,.55f)};
                geometry.AddTube(beam,new[]{new Vector2(.035f,.035f),new Vector2(.029f,.029f),
                    new Vector2(.022f,.022f),new Vector2(.014f,.014f),new Vector2(.004f,.004f)},
                    UniformWeights(2,5),12,antler);
                for(int tine=1;tine<=3;tine++)
                {
                    Vector3 joint=beam[tine];
                    geometry.AddTube(new[]{joint,joint+new Vector3(side*.025f,.09f,.10f),
                        joint+new Vector3(side*.045f,.19f,.15f)},
                        new[]{new Vector2(.018f,.018f),new Vector2(.011f,.011f),new Vector2(.003f,.003f)},
                        UniformWeights(2,3),10,antler);
                }
            }

            var legs=new DeerLegRig[4];
            for(int i=0;i<legs.Length;i++)
            {
                bool front=i<2;
                float side=i%2==0?-.19f:.19f;
                float hipZ=front?.34f:-.45f;
                Vector3 hip=new Vector3(side,1.09f,hipZ);
                Vector3 knee=front?new Vector3(side,.59f,hipZ+.08f):new Vector3(side,.62f,hipZ+.17f);
                Vector3 ankle=front?new Vector3(side,.14f,hipZ+.13f):new Vector3(side,.15f,hipZ-.12f);
                Vector3 foot=front?new Vector3(side,.07f,hipZ+.20f):new Vector3(side,.07f,hipZ-.21f);
                int upperIndex=bones.Count;
                Transform upper=CreateBone(deer.transform,(front?"Fore":"Hind")+(side<0?"Left":"Right")+"Upper",hip);
                bones.Add(upper);
                int lowerIndex=bones.Count;
                Transform lower=CreateBone(deer.transform,(front?"Fore":"Hind")+(side<0?"Left":"Right")+"Lower",knee);
                bones.Add(lower);
                geometry.AddTube(new[]{hip,Vector3.Lerp(hip,knee,.52f),knee,Vector3.Lerp(knee,ankle,.55f),ankle},
                    new[]{new Vector2(.075f,.075f),new Vector2(.058f,.060f),new Vector2(.043f,.045f),
                        new Vector2(.032f,.034f),new Vector2(.025f,.027f)},
                    new[]{Single(upperIndex),Blend(upperIndex,lowerIndex,.18f),Blend(upperIndex,lowerIndex,.55f),
                        Blend(upperIndex,lowerIndex,.92f),Single(lowerIndex)},20,hide);
                geometry.AddTube(new[]{ankle,Vector3.Lerp(ankle,foot,.5f),foot},
                    new[]{new Vector2(.031f,.033f),new Vector2(.054f,.034f),new Vector2(.055f,.025f)},
                    UniformWeights(lowerIndex,3),16,new Color(.16f,.11f,.065f));
                legs[i]=new DeerLegRig
                {
                    Upper=upper,Lower=lower,Hip=hip,Knee=knee,Foot=foot,
                    UpperLength=Vector3.Distance(hip,knee),LowerLength=Vector3.Distance(knee,foot),
                    PhaseOffset=new[]{0f,.5f,.5f,0f}[i],Front=front
                };
            }

            Mesh mesh=geometry.Build(deer.transform,bones.ToArray(),"Skinned reference deer");
            var skinned=deer.AddComponent<SkinnedMeshRenderer>();
            skinned.sharedMesh=mesh;
            skinned.sharedMaterial=SkinMaterial;
            skinned.rootBone=body;
            skinned.bones=bones.ToArray();
            skinned.quality=SkinQuality.Bone4;
            skinned.updateWhenOffscreen=true;
            skinned.localBounds=new Bounds(new Vector3(0f,1.25f,0f),new Vector3(3.2f,4.0f,3.6f));
            var collider=deer.AddComponent<CapsuleCollider>();
            collider.center=new Vector3(0f,1.05f,.02f);
            collider.height=2.15f;
            collider.radius=.34f;
            collider.direction=1;
            collider.isTrigger=true;
            deer.AddComponent<DeerReferenceMotion>().Initialize(body,neck,head,
                new[]{earLeft,earRight},new[]{bones[5],bones[7],bones[9],bones[11]},
                new[]{bones[6],bones[8],bones[10],bones[12]},legs,seed);
            WorldRenderRange.Instance?.Register(deer.transform,420f);
            return deer;
        }

        private static Vector3 FindHabitat()
        {
            WorldAtlas atlas=WorldAtlas.Current;
            if(atlas==null)return new Vector3(170f,0f,710f);
            Vector3 best=Vector3.zero;
            float bestScore=float.NegativeInfinity;
            for(float x=-420f;x<=-180f;x+=12f)
            for(float z=-700f;z<=-500f;z+=12f)
            {
                if(!WorldAtlas.SampleSurface(x,z,out WorldSurfaceSample sample)||sample.ShoreDistance<2f||
                   sample.ShoreDistance>30f||sample.Normal.y<.86f||sample.RoadMask>.12f||sample.VegetationDensity<.06f)continue;
                Vector2 point=new Vector2(x,z);
                if(atlas.Places.Exists(p=>Vector2.Distance(point,new Vector2(p.Site.Position.x,p.Site.Position.z))<85f))continue;
                bool nearRoute=false;
                foreach(WorldAtlas.Route route in atlas.Routes)
                {
                    float t=Mathf.Clamp01(Vector2.Dot(point-route.Start,route.Delta)*route.InverseSquaredLength);
                    if(Vector2.Distance(point,route.Start+route.Delta*t)<42f){nearRoute=true;break;}
                }
                if(nearRoute)continue;
                float score=sample.VegetationDensity*2f-Mathf.Abs(sample.ShoreDistance-9f)*.018f+sample.Normal.y*.08f;
                if(score<=bestScore)continue;
                bestScore=score;
                best=new Vector3(x,sample.Height,z);
            }
            if(float.IsNegativeInfinity(bestScore))
            {
                if(WorldAtlas.Height(170f,710f,out float fallbackHeight))return new Vector3(170f,fallbackHeight,710f);
                throw new InvalidOperationException("No safe terrain sample exists for the reference deer.");
            }
            return best;
        }

        private static Transform CreateBone(Transform parent,string name,Vector3 position)
        {
            var bone=new GameObject(name).transform;
            bone.SetParent(parent,false);
            bone.localPosition=position;
            return bone;
        }

        private static BoneWeight Single(int index) => new BoneWeight{boneIndex0=index,weight0=1f};

        private static BoneWeight Blend(int first,int second,float secondWeight) =>
            new BoneWeight{boneIndex0=first,boneIndex1=second,weight0=1f-secondWeight,weight1=secondWeight};

        private static BoneWeight[] UniformWeights(int bone,int count)
        {
            var weights=new BoneWeight[count];
            for(int i=0;i<count;i++)weights[i]=Single(bone);
            return weights;
        }

        private sealed class SkinMeshData
        {
            private readonly bool deerCoat;
            internal SkinMeshData(bool deerCoat=false){this.deerCoat=deerCoat;}
            private readonly List<Vector3> vertices=new List<Vector3>();
            private readonly List<Color> colors=new List<Color>();
            private readonly List<Vector2> uv=new List<Vector2>();
            private readonly List<BoneWeight> weights=new List<BoneWeight>();
            private readonly List<int> triangles=new List<int>();
            private readonly List<Vector2Int> seams=new List<Vector2Int>();

            internal void AddTube(Vector3[] centers,Vector2[] radii,BoneWeight[] ringWeights,int sides,Color color)
            {
                if(centers==null||radii==null||ringWeights==null||centers.Length<2||
                   centers.Length!=radii.Length||centers.Length!=ringWeights.Length||sides<4)
                    throw new ArgumentException("Invalid deer skin cross-section profile.");
                int start=vertices.Count,ringStride=sides+1;
                float distance=0f;
                Vector3 previousTangent=Vector3.zero,frameNormal=Vector3.zero;
                for(int ring=0;ring<centers.Length;ring++)
                {
                    if(radii[ring].x<=0f||radii[ring].y<=0f)throw new ArgumentException("Deer skin radii must be positive.");
                    if(ring>0)distance+=Vector3.Distance(centers[ring],centers[ring-1]);
                    int before=Mathf.Max(0,ring-1),after=Mathf.Min(centers.Length-1,ring+1);
                    Vector3 tangent=(centers[after]-centers[before]).normalized;
                    if(tangent.sqrMagnitude<.99f)throw new ArgumentException("Deer skin sweep contains a zero tangent.");
                    if(ring==0)
                    {
                        frameNormal=Vector3.ProjectOnPlane(Vector3.right,tangent).normalized;
                        if(frameNormal.sqrMagnitude<1e-6f)frameNormal=Vector3.ProjectOnPlane(Vector3.up,tangent).normalized;
                    }
                    else
                    {
                        frameNormal=Quaternion.FromToRotation(previousTangent,tangent)*frameNormal;
                        frameNormal=Vector3.ProjectOnPlane(frameNormal,tangent).normalized;
                    }
                    Vector3 binormal=Vector3.Cross(tangent,frameNormal).normalized;
                    for(int side=0;side<=sides;side++)
                    {
                        int wrapped=side%sides;
                        float angle=2f*Mathf.PI*wrapped/sides;
                        Vector3 vertex=centers[ring]+frameNormal*(Mathf.Cos(angle)*radii[ring].x)+
                            binormal*(Mathf.Sin(angle)*radii[ring].y);
                        vertices.Add(vertex);
                        float belly=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((1.28f-vertex.y)*3f));
                        float dorsal=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((vertex.y-1.48f)*3f));
                        bool fur=deerCoat&&color.r>.8f&&color.g>.8f;
                        Color coat=fur?Color.Lerp(Color.Lerp(new Color(.60f,.39f,.24f),new Color(.83f,.72f,.55f),belly),
                            new Color(.40f,.26f,.17f),dorsal*.65f):color;
                        colors.Add(coat);
                        uv.Add(new Vector2((float)side/sides,distance*2f));
                        weights.Add(ringWeights[ring]);
                        if(side==sides)seams.Add(new Vector2Int(start+ring*ringStride,start+ring*ringStride+sides));
                    }
                    if(ring>0)
                    {
                        int previous=start+(ring-1)*ringStride,current=start+ring*ringStride;
                        for(int side=0;side<sides;side++)
                        {
                            int a=previous+side,b=a+1,c=current+side,d=c+1;
                            triangles.Add(a);triangles.Add(b);triangles.Add(c);
                            triangles.Add(b);triangles.Add(d);triangles.Add(c);
                        }
                    }
                    previousTangent=tangent;
                }
                int bottom=vertices.Count;
                AddVertex(centers[0],color,new Vector2(.5f,0f),ringWeights[0]);
                int top=vertices.Count;
                AddVertex(centers[centers.Length-1],color,new Vector2(.5f,distance*2f),ringWeights[ringWeights.Length-1]);
                int last=start+(centers.Length-1)*ringStride;
                for(int side=0;side<sides;side++)
                {
                    triangles.Add(bottom);triangles.Add(start+side+1);triangles.Add(start+side);
                    triangles.Add(top);triangles.Add(last+side);triangles.Add(last+side+1);
                }
            }

            private void AddVertex(Vector3 vertex,Color color,Vector2 texcoord,BoneWeight weight)
            {
                vertices.Add(vertex);colors.Add(color);uv.Add(texcoord);weights.Add(weight);
            }

            internal Mesh Build(Transform root,Transform[] bones,string name)
            {
                var mesh=new Mesh{name=name,indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetUVs(0,uv);
                mesh.SetTriangles(triangles,0);
                mesh.boneWeights=weights.ToArray();
                var bindposes=new Matrix4x4[bones.Length];
                for(int i=0;i<bones.Length;i++)bindposes[i]=bones[i].worldToLocalMatrix*root.localToWorldMatrix;
                mesh.bindposes=bindposes;
                mesh.RecalculateNormals();
                Vector3[] normals=mesh.normals;
                foreach(Vector2Int seam in seams)
                {
                    Vector3 average=normals[seam.x]+normals[seam.y];
                    if(average.sqrMagnitude>1e-8f)average.Normalize();
                    else average=Vector3.up;
                    normals[seam.x]=normals[seam.y]=average;
                }
                mesh.normals=normals;
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private static Material SkinMaterial
        {
            get
            {
                if(hideMaterial)return hideMaterial;
                Shader shader=Resources.Load<Shader>("WildlifeSurface");
                if(!shader)throw new InvalidOperationException("Wildlife surface shader is unavailable.");
                hideMaterial=new Material(shader){name="Procedural deer hide",enableInstancing=true};
                hideMaterial.SetTexture("_MainTex",WorldVisuals.SurfaceTexture(WorldVisuals.Surface.DeerHide));
                hideMaterial.SetTexture("_BumpMap",WorldVisuals.SurfaceNormal(WorldVisuals.Surface.DeerHide));
                hideMaterial.SetFloat("_Glossiness",.24f);
                hideMaterial.SetFloat("_Metallic",0f);
                return hideMaterial;
            }
        }
    }

    internal sealed class SmallWildlifeMotion:MonoBehaviour
    {
        private Transform left,right;
        private Vector3 home;
        private int seed;
        private bool fish;
        internal void Initialize(Transform l,Transform r,int value,bool aquatic)
        {left=l;right=r;seed=value;fish=aquatic;home=transform.position;}
        private void Update()
        {
            if(!left||!right)return;
            float t=Time.time*(fish?.48f:1.1f)+seed*.73f;
            float radius=fish?2.5f:1.8f;
            Vector3 next=home+new Vector3(Mathf.Cos(t)*radius,0,Mathf.Sin(t)*radius);
            if(!WorldAtlas.Height(next.x,next.z,out float bed))return;
            if(fish)
            {
                float level=WaterLandscape.WaterLevel(next.x,next.z);
                if(WaterLandscape.Shore(next.x,next.z)>-1f||level-bed<.65f)next=home;
                else next.y=Mathf.Clamp(level-.42f+Mathf.Sin(t*2f)*.12f,bed+.18f,level-.18f);
            }
            else
            {
                if(WaterLandscape.Shore(next.x,next.z)<0f)next=home;
                else next.y=bed+.8f+Mathf.Sin(t*2.3f)*.35f;
            }
            Vector3 delta=next-transform.position;
            if(delta.sqrMagnitude>.00001f)
            {
                Vector3 step=Vector3.MoveTowards(transform.position,next,(fish?1.5f:2.5f)*Time.deltaTime);
                if(!WorldAtlas.Height(step.x,step.z,out float stepBed))return;
                if(fish)
                {
                    float stepLevel=WaterLandscape.WaterLevel(step.x,step.z);
                    if(WaterLandscape.Shore(step.x,step.z)>-1f||stepLevel-stepBed<.65f)return;
                    step.y=Mathf.Clamp(step.y,stepBed+.18f,stepLevel-.18f);
                }
                else
                {
                    if(WaterLandscape.Shore(step.x,step.z)<0f)return;
                    step.y=Mathf.Max(step.y,stepBed+.35f);
                }
                transform.position=step;
                transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(delta),240f*Time.deltaTime);
            }
            float flap=Mathf.Sin(Time.time*(fish?12f:42f)+seed)*(fish?24f:65f);
            left.localRotation=fish?Quaternion.Euler(0,flap,0):Quaternion.Euler(0,0,flap);
            right.localRotation=fish?Quaternion.Euler(0,flap,0):Quaternion.Euler(0,0,-flap);
        }
    }

    internal sealed class ForestMammalMotion:MonoBehaviour
    {
        private Transform head,tail;
        private Transform[] legs;
        private Vector3 home;
        private int seed;
        private bool boar;
        internal void Initialize(Transform h,Transform t,Transform[] l,int value,bool isBoar)
        {head=h;tail=t;legs=l;seed=value;boar=isBoar;home=transform.position;}
        private void Update()
        {
            if(legs==null)return;
            float t=Time.time+seed*.37f;
            var player=PlayerController.Instance;
            Vector3 away=player?transform.position-player.transform.position:Vector3.zero;away.y=0;
            bool flee=player&&away.sqrMagnitude<(boar?81f:144f);
            bool moving=flee||Mathf.Repeat(t,19f)<8f;
            Vector3 direction=flee?away.normalized:new Vector3(Mathf.Sin(t*.19f),0,Mathf.Cos(t*.19f));
            if(!flee&&Vector3.Distance(home,transform.position)>22f){direction=home-transform.position;direction.y=0;direction.Normalize();}
            if(moving&&direction.sqrMagnitude>.001f)
            {
                Vector3 next=transform.position+direction*(flee?(boar?3f:4f):.65f)*Mathf.Min(Time.deltaTime,.05f);
                Vector3 offset=next-home;offset.y=0f;
                if(offset.sqrMagnitude>44f*44f)
                {
                    Vector3 bounded=home+offset.normalized*44f;
                    next.x=bounded.x;next.z=bounded.z;
                }
                if(WorldAtlas.SampleSurface(next.x,next.z,out WorldSurfaceSample sample)&&sample.ShoreDistance>1f&&sample.Normal.y>.75f&&sample.RoadMask<.2f)
                {next.y=sample.Height;transform.position=next;transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(direction),120f*Time.deltaTime);}
                else moving=false;
            }
            for(int i=0;i<legs.Length;i++)
                legs[i].localRotation=Quaternion.Euler(moving?Mathf.Sin(t*(flee?15f:6f)+(i==0||i==3?0:Mathf.PI))*(flee?35f:18f):0,0,0);
            head.localRotation=Quaternion.Euler(!moving&&boar?25f:Mathf.Sin(t)*4f,Mathf.Sin(t*.7f)*8f,0);
            tail.localRotation=Quaternion.Euler(0,Mathf.Sin(t*3f)*(boar?8f:18f),0);
        }
    }

    internal sealed class WoodlandBirdMotion:MonoBehaviour
    {
        private Transform left,right;
        private Vector3 home;
        private int seed;
        internal void Initialize(Transform l,Transform r,int value)
        {left=l;right=r;seed=value;home=transform.position;}
        private void Update()
        {
            if(!left||!right)return;
            float t=Time.time*.23f+seed*2.39996f;
            float radius=14f+(seed&3)*3f;
            Vector3 next=home+new Vector3(Mathf.Cos(t)*radius,Mathf.Sin(t*1.7f)*2f,Mathf.Sin(t)*radius);
            if(WorldAtlas.Height(next.x,next.z,out float ground))next.y=Mathf.Max(next.y,ground+7f);
            Vector3 delta=next-transform.position;
            if(delta.sqrMagnitude>.0001f)
            {
                Vector3 candidate=Vector3.MoveTowards(transform.position,next,8f*Mathf.Min(Time.deltaTime,.05f));
                if(WorldAtlas.Height(candidate.x,candidate.z,out float localGround))
                {
                    candidate.y=Mathf.Max(candidate.y,localGround+7f);
                    transform.position=candidate;
                }
                transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(delta),140f*Time.deltaTime);
            }
            float glide=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((Mathf.Sin(t*3f)+.2f)*2f));
            float flap=Mathf.Sin(Time.time*26f+seed)*48f*(1f-glide);
            left.localRotation=Quaternion.Euler(0,0,flap);
            right.localRotation=Quaternion.Euler(0,0,-flap);
        }
    }

    internal sealed class HareMotion:MonoBehaviour
    {
        private Transform body,head,ears;
        private Vector3 home;
        private int seed;
        internal void Initialize(Transform b,Transform h,Transform e,int value)
        {body=b;head=h;ears=e;seed=value;home=transform.position;}
        private void Update()
        {
            if(!body)return;
            float time=Time.time+seed*.71f;
            var player=PlayerController.Instance;
            Vector3 away=player?transform.position-player.transform.position:Vector3.zero;
            away.y=0;
            bool flee=player&&away.sqrMagnitude<64f;
            bool move=flee||Mathf.Repeat(time,12f)<3f;
            Vector3 direction=flee?away.normalized:new Vector3(Mathf.Sin(time*.27f),0,Mathf.Cos(time*.27f));
            if(!flee&&Vector3.Distance(home,transform.position)>12f){direction=home-transform.position;direction.y=0;direction.Normalize();}
            if(move&&direction.sqrMagnitude>.001f)
            {
                Vector3 next=transform.position+direction*(flee?2.8f:.65f)*Mathf.Min(Time.deltaTime,.05f);
                Vector3 offset=next-home;offset.y=0f;
                if(offset.sqrMagnitude>24f*24f)
                {
                    Vector3 bounded=home+offset.normalized*24f;
                    next.x=bounded.x;next.z=bounded.z;
                }
                if(WorldAtlas.SampleSurface(next.x,next.z,out WorldSurfaceSample sample)&&sample.ShoreDistance>1f&&sample.Normal.y>.78f&&sample.RoadMask<.2f)
                {next.y=sample.Height;transform.position=next;transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(direction),180f*Time.deltaTime);}
                else move=false;
            }
            float hop=move?Mathf.Abs(Mathf.Sin(time*(flee?12f:7f))):0f;
            body.localPosition=Vector3.up*hop*(flee?.18f:.065f);
            body.localRotation=Quaternion.Euler(hop*-9f,0,0);
            head.localRotation=Quaternion.Euler(move?0:Mathf.Sin(time*1.5f)*8f,Mathf.Sin(time*.8f)*12f,0);
            ears.localRotation=Quaternion.Euler(Mathf.Sin(time*2.1f)*7f,0,Mathf.Sin(time*1.7f)*5f);
        }
    }

    internal struct DeerLegRig
    {
        internal Transform Upper,Lower;
        internal Vector3 Hip,Knee,Foot;
        internal float UpperLength,LowerLength,PhaseOffset;
        internal bool Front;
    }

    internal sealed class DeerReferenceMotion:MonoBehaviour
    {
        private MaterialPropertyBlock tint;
        private SkinnedMeshRenderer hideRenderer;
        private Transform body,neck,head;
        private Transform[] ears;
        private Transform[] upper,lower;
        private DeerLegRig[] legs;
        private Vector3[] anchors,lastTargets;
        private bool[] stance,anchorValid;
        private Vector3 home;
        private int seed;
        private bool preview;
        private DeerMotionState previewState;
        internal DeerMotionState CurrentState { get; private set; }

        internal void Initialize(Transform bodyBone,Transform neckBone,Transform headBone,Transform[] earBones,
            Transform[] upperBones,Transform[] lowerBones,DeerLegRig[] legRigs,int randomSeed)
        {
            body=bodyBone;neck=neckBone;head=headBone;ears=earBones;upper=upperBones;lower=lowerBones;legs=legRigs;
            hideRenderer=GetComponent<SkinnedMeshRenderer>();
            tint=new MaterialPropertyBlock();
            seed=randomSeed;home=transform.position;
            anchors=new Vector3[legs.Length];lastTargets=new Vector3[legs.Length];
            stance=new bool[legs.Length];anchorValid=new bool[legs.Length];
            for(int i=0;i<legs.Length;i++)
            {
                anchors[i]=FootOnTerrain(transform.TransformPoint(legs[i].Foot),.03f);
                lastTargets[i]=anchors[i];
                anchorValid[i]=true;
                stance[i]=true;
            }
        }

        public void SetReferenceState(DeerMotionState state)
        {
            SetPreviewPose(state,Time.time);
        }

        public void SetPreviewPose(DeerMotionState state,float time)
        {
            preview=true;
            previewState=state;
            ApplyPose(state,0f,time);
        }

        public void ResumeAutonomy() => preview=false;

        private void Update()
        {
            if(legs==null)return;
            float dt=Mathf.Clamp(Time.deltaTime,0f,.05f);
            DeerMotionState state=preview?previewState:ChooseState();
            Vector4 wind=Shader.GetGlobalVector("_AetherfallWind");
            Vector2 direction=new Vector2(wind.x,wind.y);
            if(direction.sqrMagnitude>.001f)direction.Normalize();
            else direction=new Vector2(.6f,.8f);
            Vector3 forward=new Vector3(direction.x,0f,direction.y);
            if(state==DeerMotionState.Flee)
            {
                var player=PlayerController.Instance;
                if(player)forward=new Vector3(transform.position.x-player.transform.position.x,0f,
                    transform.position.z-player.transform.position.z).normalized;
            }
            bool moving=state==DeerMotionState.Walk||state==DeerMotionState.Flee;
            if(moving&&!preview&&dt>0f)
            {
                float speed=state==DeerMotionState.Flee?2.1f:.62f;
                if(Vector3.Distance(transform.position,home)>9f)forward=(home-transform.position).normalized;
                Vector3 next=transform.position+forward*speed*dt;
                if(WorldAtlas.SampleSurface(next.x,next.z,out WorldSurfaceSample surface)&&
                   surface.Normal.y>.72f&&surface.ShoreDistance>0f&&surface.RoadMask<.2f)
                {
                    next.y=surface.Height;
                    transform.position=next;
                    transform.rotation=Quaternion.RotateTowards(transform.rotation,
                        Quaternion.LookRotation(forward,Vector3.up),90f*dt);
                }
            }
            ApplyPose(state,preview?0f:dt,Time.time);
            UpdateWeather(wind);
        }

        private DeerMotionState ChooseState()
        {
            var player=PlayerController.Instance;
            if(player&&Vector3.Distance(player.transform.position,transform.position)<10f)return DeerMotionState.Flee;
            float shore=WaterLandscape.Shore(transform.position.x,transform.position.z);
            float cycle=Mathf.Repeat(Time.time+seed*.37f,18f);
            if(shore>0f&&shore<18f&&cycle>13f&&cycle<16f)return DeerMotionState.Drink;
            if(cycle>4f&&cycle<10f)return DeerMotionState.Walk;
            return cycle>10f&&cycle<13f?DeerMotionState.Graze:DeerMotionState.Stand;
        }

        private void ApplyPose(DeerMotionState state,float dt,float time)
        {
            CurrentState=state;
            float wind=Shader.GetGlobalVector("_AetherfallWind").z;
            float rain=Shader.GetGlobalFloat("_AetherfallWeatherWetness");
            if(body){body.localPosition=new Vector3(0f,1.35f+Mathf.Sin(time*2.1f+seed)*.009f,0f);body.localRotation=Quaternion.Euler(0f,0f,Mathf.Sin(time*1.2f+seed)*.6f*rain);}
            if(neck)neck.localRotation=Quaternion.Euler(state==DeerMotionState.Drink?26f:
                state==DeerMotionState.Graze?18f:Mathf.Sin(time*.8f)*1.5f,
                0f,Mathf.Sin(time*1.4f+seed)*wind*3f);
            if(head)head.localRotation=Quaternion.Euler(state==DeerMotionState.Drink?12f:
                state==DeerMotionState.Graze?20f:Mathf.Sin(time*1.6f+seed)*2f,
                Mathf.Sin(time*.7f+seed)*2f,Mathf.Sin(time*1.1f+seed)*wind*2f);
            if(ears!=null&&ears.Length>=2)
            {
                ears[0].localRotation=Quaternion.Euler(0f,0f,wind*7f+Mathf.Sin(time*3f+seed)*2f);
                ears[1].localRotation=Quaternion.Euler(0f,0f,-wind*7f-Mathf.Sin(time*3.2f+seed)*2f);
            }

            float frequency=state==DeerMotionState.Flee?2.2f:.92f;
            for(int i=0;i<legs.Length;i++)
            {
                float phase=Mathf.Repeat(time*frequency+legs[i].PhaseOffset,1f);
                Vector3 target;
                if(state==DeerMotionState.Walk||state==DeerMotionState.Flee)
                {
                    if(phase<.62f)
                    {
                        if(!stance[i])
                        {
                            anchors[i]=lastTargets[i];
                            anchorValid[i]=true;
                        }
                        stance[i]=true;
                        target=anchorValid[i]?anchors[i]:FootOnTerrain(transform.TransformPoint(legs[i].Foot),.03f);
                    }
                    else
                    {
                        stance[i]=false;
                        float swing=(phase-.62f)/.38f;
                        Vector3 local=legs[i].Foot+Vector3.forward*((swing-.5f)*(state==DeerMotionState.Flee?.34f:.16f));
                        float lift=Mathf.Sin(swing*Mathf.PI)*(state==DeerMotionState.Flee?.22f:.11f);
                        target=FootOnTerrain(transform.TransformPoint(local),.03f)+Vector3.up*lift;
                        lastTargets[i]=target;
                    }
                }
                else
                {
                    target=FootOnTerrain(transform.TransformPoint(legs[i].Foot),.03f);
                    anchors[i]=target;lastTargets[i]=target;anchorValid[i]=true;stance[i]=true;
                }
                SolveLeg(i,target);
            }
        }

        private void SolveLeg(int index,Vector3 footTarget)
        {
            DeerLegRig leg=legs[index];
            Vector3 hip=transform.TransformPoint(leg.Hip);
            Vector3 toFoot=footTarget-hip;
            float distance=Mathf.Clamp(toFoot.magnitude,Mathf.Abs(leg.UpperLength-leg.LowerLength)+.001f,
                leg.UpperLength+leg.LowerLength-.005f);
            Vector3 direction=toFoot.sqrMagnitude>1e-8f?toFoot.normalized:Vector3.down;
            Vector3 bend=transform.forward*(leg.Front?-1f:1f);
            bend=Vector3.ProjectOnPlane(bend,direction).normalized;
            if(bend.sqrMagnitude<1e-6f)bend=transform.right;
            float along=(leg.UpperLength*leg.UpperLength+distance*distance-leg.LowerLength*leg.LowerLength)/(2f*distance);
            float lift=Mathf.Sqrt(Mathf.Max(0f,leg.UpperLength*leg.UpperLength-along*along));
            Vector3 knee=hip+direction*along+bend*lift;
            leg.Upper.position=hip;
            leg.Upper.rotation=Quaternion.FromToRotation(transform.rotation*Vector3.down,knee-hip)*transform.rotation;
            leg.Lower.position=knee;
            leg.Lower.rotation=Quaternion.FromToRotation(leg.Upper.rotation*Vector3.down,footTarget-knee)*leg.Upper.rotation;
        }

        private static Vector3 FootOnTerrain(Vector3 point,float clearance)
        {
            if(WorldAtlas.Height(point.x,point.z,out float height))point.y=height+clearance;
            return point;
        }

        private void UpdateWeather(Vector4 wind)
        {
            if(!hideRenderer||tint==null)return;
            float wet=Mathf.Clamp01(Shader.GetGlobalFloat("_AetherfallWeatherWetness"));
            tint.Clear();
            hideRenderer.GetPropertyBlock(tint);
            tint.SetColor("_Color",Color.Lerp(new Color(.91f,.87f,.78f),new Color(.66f,.66f,.63f),wet*.35f));
            tint.SetFloat("_Glossiness",Mathf.Lerp(.24f,.43f,wet));
            hideRenderer.SetPropertyBlock(tint);
            tint.Clear();
        }
    }
}