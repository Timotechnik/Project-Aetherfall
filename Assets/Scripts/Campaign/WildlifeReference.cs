using System;
using System.Collections.Generic;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aetherfall.Campaign
{
    public static class WildlifeReference
    {
        private static Material hideMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            if(hideMaterial)UnityEngine.Object.Destroy(hideMaterial);
            hideMaterial=null;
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

            var geometry=new SkinMeshData();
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
                    Blend(1,2,.45f),Single(2),Single(2),Single(2),Single(2)},14,hide);

            for(int side=-1;side<=1;side+=2)
            {
                int earBone=side<0?3:4;
                geometry.AddTube(
                    new[]{new Vector3(side*.075f,2.15f,.82f),new Vector3(side*.13f,2.25f,.76f),
                        new Vector3(side*.20f,2.35f,.69f),new Vector3(side*.26f,2.41f,.63f)},
                    new[]{new Vector2(.050f,.060f),new Vector2(.043f,.050f),new Vector2(.026f,.035f),new Vector2(.006f,.010f)},
                    UniformWeights(earBone,4),8,new Color(.65f,.43f,.34f));
                geometry.AddTube(
                    new[]{new Vector3(side*.105f,2.12f,1.00f),new Vector3(side*.125f,2.13f,1.035f),
                        new Vector3(side*.11f,2.12f,1.065f)},
                    new[]{new Vector2(.020f,.020f),new Vector2(.021f,.020f),new Vector2(.015f,.015f)},
                    UniformWeights(2,3),8,new Color(.10f,.075f,.045f));
            }
            geometry.AddTube(
                new[]{new Vector3(0f,2.05f,1.16f),new Vector3(0f,2.035f,1.25f),new Vector3(0f,2.03f,1.31f)},
                new[]{new Vector2(.014f,.014f),new Vector2(.013f,.012f),new Vector2(.009f,.009f)},
                UniformWeights(2,3),8,new Color(.17f,.08f,.045f));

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
                        Blend(upperIndex,lowerIndex,.92f),Single(lowerIndex)},10,hide);
                geometry.AddTube(new[]{ankle,Vector3.Lerp(ankle,foot,.5f),foot},
                    new[]{new Vector2(.031f,.033f),new Vector2(.054f,.034f),new Vector2(.055f,.025f)},
                    UniformWeights(lowerIndex,3),8,new Color(.16f,.11f,.065f));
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
            skinned.updateWhenOffscreen=false;
            skinned.localBounds=new Bounds(new Vector3(0f,1.25f,0f),new Vector3(3.2f,3.2f,3.6f));
            var collider=deer.AddComponent<CapsuleCollider>();
            collider.center=new Vector3(0f,1.05f,.02f);
            collider.height=2.15f;
            collider.radius=.34f;
            collider.direction=1;
            collider.isTrigger=true;
            deer.AddComponent<DeerReferenceMotion>().Initialize(body,neck,head,
                new[]{earLeft,earRight},new[]{bones[5],bones[7],bones[9],bones[11]},
                new[]{bones[6],bones[8],bones[10],bones[12]},legs,seed);
            return deer;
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
                        colors.Add(color);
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
                Shader shader=Shader.Find("Standard");
                if(!shader)throw new InvalidOperationException("Standard shader is unavailable for procedural deer skin.");
                hideMaterial=new Material(shader){name="Procedural deer hide",enableInstancing=true};
                hideMaterial.SetTexture("_MainTex",WorldVisuals.SurfaceTexture(WorldVisuals.Surface.DeerHide));
                hideMaterial.SetTexture("_BumpMap",WorldVisuals.SurfaceNormal(WorldVisuals.Surface.DeerHide));
                hideMaterial.SetFloat("_Glossiness",.24f);
                hideMaterial.SetFloat("_Metallic",0f);
                return hideMaterial;
            }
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
        private Mesh ownedMesh;
        private Transform body,neck,head;
        private Transform[] ears;
        private Transform[] upper,lower;
        private DeerLegRig[] legs;
        private Vector3[] anchors,lastTargets;
        private bool[] stance,anchorValid;
        private Vector3 home;
        private int seed;
        private WildlifePopulation population;
        private DeerNeeds needs;
        private int group;
        private float nextPlan, gaitTime, nextWeather, localStorm;
        private Vector3 heading;
        private bool preview;
        private DeerMotionState previewState;
        internal DeerMotionState CurrentState { get; private set; }

        internal void Initialize(Transform bodyBone,Transform neckBone,Transform headBone,Transform[] earBones,
            Transform[] upperBones,Transform[] lowerBones,DeerLegRig[] legRigs,int randomSeed)
        {
            body=bodyBone;neck=neckBone;head=headBone;ears=earBones;upper=upperBones;lower=lowerBones;legs=legRigs;
            hideRenderer=GetComponent<SkinnedMeshRenderer>();
            ownedMesh=hideRenderer.sharedMesh;
            tint=new MaterialPropertyBlock();
            seed=randomSeed & 0xFFFF;home=transform.position;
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

        internal void BindPopulation(WildlifePopulation owner, int herd, int randomSeed, Vector3 habitat, DeerNeeds record)
        {
            population=owner;group=herd;seed=randomSeed & 0xFFFF;home=habitat;needs=record;
            preview=false;nextPlan=0f;nextWeather=0f;localStorm=0f;gaitTime=0f;heading=transform.forward;
            ApplyPose(DeerMotionState.Stand,0f,0f);
        }

        private void OnDestroy()
        {
            // Generated meshes belong to the pooled actor, never to an imported shared asset.
            if(!ownedMesh)return;
            if(hideRenderer)hideRenderer.sharedMesh=null;
            if(Application.isPlaying)Destroy(ownedMesh);else DestroyImmediate(ownedMesh);
            ownedMesh=null;
        }

        private void Update()
        {
            if(legs==null)return;
            if(preview){ApplyPose(previewState,0f,Time.time);return;}
            var player=PlayerController.Instance;
            var game=GameManager.Instance;
            if(!population||needs==null||!player||!game||!game.HasStarted||
               player.currentHealth<=0f||Time.deltaTime<=0f)return;
            float dt=Mathf.Min(Time.deltaTime,.10f);
            Vector3 position=transform.position;
            if(!WorldAtlas.SampleSurface(position.x,position.z,out WorldSurfaceSample surface))return;
            float playerDistance=Vector2.Distance(new Vector2(player.transform.position.x,player.transform.position.z),
                new Vector2(position.x,position.z));
            if(Time.time>=nextWeather)
            {
                float targetStorm=DynamicWeatherAndZones.StormAt(position,game.CurrentSave.playTimeSeconds);
                localStorm=Mathf.Lerp(localStorm,targetStorm,.45f);
                nextWeather=Time.time+.5f;
            }
            float storm=localStorm;
            Vector4 wind=Shader.GetGlobalVector("_AetherfallWind");
            Vector3 towardsWater=WaterDirection(position);
            bool faceWater=towardsWater.sqrMagnitude>.01f&&Vector3.Dot(transform.forward,towardsWater)>.8f;
            DeerMotionState desired=needs.Step(dt,DynamicWeatherAndZones.WorldHour,storm,surface.ShoreDistance,
                surface.VegetationDensity,playerDistance,population.HerdAlarm(group),CurrentState,faceWater,surface.Moisture);

            bool moving=desired==DeerMotionState.Walk||desired==DeerMotionState.Flee;
            Vector3 preferred=heading;
            bool approachWater=needs.Thirst>=.65f||needs.State==DeerMotionState.Drink;
            bool turnAtShore=desired!=DeerMotionState.Flee&&approachWater&&
                surface.ShoreDistance<=WildlifeBehaviour.DrinkDistance&&towardsWater.sqrMagnitude>.01f;
            if(turnAtShore)
            {
                transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(towardsWater),90f*dt);
                if(desired==DeerMotionState.Walk)moving=false;
            }
            if(moving)
            {
                Vector3 away=position-player.transform.position;away.y=0f;
                if(desired==DeerMotionState.Flee)
                    preferred=away.sqrMagnitude>.001f?away.normalized:transform.forward;
                else if(Vector2.Distance(new Vector2(position.x,position.z),new Vector2(home.x,home.z))>WildlifeBehaviour.HomeRadius)
                {
                    preferred=home-position;preferred.y=0f;preferred.Normalize();
                }
                else if(approachWater&&towardsWater.sqrMagnitude>.01f)preferred=towardsWater;
                else if(Time.time>=nextPlan)
                {
                    float angle=seed*.0187f+Time.time*.071f;
                    preferred=new Vector3(Mathf.Cos(angle),0f,Mathf.Sin(angle));
                }

                if(Time.time>=nextPlan||desired==DeerMotionState.Flee&&Vector3.Dot(heading,preferred)<.4f)
                {
                    heading=SelectHeading(position,preferred,desired==DeerMotionState.Flee,approachWater,
                        player.transform.position);
                    nextPlan=Time.time+(desired==DeerMotionState.Flee?.3f:1.2f);
                }
                if(heading.sqrMagnitude>.01f)
                {
                    transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(heading),
                        (desired==DeerMotionState.Flee?210f:105f)*dt);
                    float alignment=Mathf.Max(0f,Vector3.Dot(transform.forward,heading));
                    float speed=(desired==DeerMotionState.Flee?3.1f:.68f)*alignment;
                    Vector3 next=position+transform.forward*speed*dt;
                    bool escapeSafe=desired!=DeerMotionState.Flee||
                        FlatDistance(next,player.transform.position)>=FlatDistance(position,player.transform.position)-.001f;
                    if(alignment>.55f&&speed>.05f&&escapeSafe&&population.TryGround(next,false,out next,out _)&&
                        population.HasSpace(this,next))
                    {
                        transform.position=next;
                        gaitTime+=dt;
                    }
                    else { moving=false;nextPlan=0f; }
                }
                else moving=false;
            }
            // In-place walk/flucht gait would slide feet when blocked or turning.
            DeerMotionState actual=(desired==DeerMotionState.Walk||desired==DeerMotionState.Flee)&&!moving
                ?DeerMotionState.Stand:desired;
            ApplyPose(actual,dt,Time.time);
            UpdateWeather(wind);
        }

        private static float FlatDistance(Vector3 a,Vector3 b)
        {
            float x=a.x-b.x,z=a.z-b.z;return Mathf.Sqrt(x*x+z*z);
        }

        private static Vector3 WaterDirection(Vector3 p)
        {
            // Signed-distance gradient points toward the nearest bank; flat dry inland gives zero.
            float x=WaterLandscape.Shore(p.x-2f,p.z)-WaterLandscape.Shore(p.x+2f,p.z);
            float z=WaterLandscape.Shore(p.x,p.z-2f)-WaterLandscape.Shore(p.x,p.z+2f);
            return new Vector3(x,0f,z).normalized;
        }

        private Vector3 SelectHeading(Vector3 position,Vector3 preferred,bool flee,bool water,Vector3 player)
        {
            Vector3 best=Vector3.zero;
            float score=float.NegativeInfinity;
            if(preferred.sqrMagnitude<.01f)preferred=transform.forward;
            for(int i=0;i<9;i++)
            {
                float angle=i==0?0f:((i+1)/2)*30f*(i%2==0?1f:-1f);
                Vector3 dir=Quaternion.Euler(0f,angle,0f)*preferred;
                Vector3 probe=position+dir*(flee?2.8f:1.8f);
                if(!population.TryGround(probe,false,out probe,out WorldSurfaceSample sample)||
                   !population.HasSpace(this,probe))continue;
                // A frightened animal must never elect a detour toward the threat.
                if(flee&&FlatDistance(probe,player)<FlatDistance(position,player))continue;
                float value=Vector3.Dot(preferred,dir)*2f+sample.VegetationDensity*.3f;
                if(water&&!flee)value-=Mathf.Min(sample.ShoreDistance,80f)*.025f;
                if(value>score){score=value;best=dir;}
            }
            return best;
        }

        private void ApplyPose(DeerMotionState state,float dt,float time)
        {
            CurrentState=state;
            float wind=Shader.GetGlobalVector("_AetherfallWind").z;
            float rain=Shader.GetGlobalFloat("_AetherfallWeatherWetness");
            if(body)body.localRotation=Quaternion.Euler(0f,0f,Mathf.Sin(time*1.2f+seed)*.6f*rain);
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
                float phase=Mathf.Repeat((preview?time:gaitTime)*frequency+legs[i].PhaseOffset,1f);
                Vector3 target;
                if(state==DeerMotionState.Walk||state==DeerMotionState.Flee)
                {
                    if(phase<.62f)
                    {
                        if(!stance[i])
                        {
                            anchors[i]=lastTargets[i];
                            anchors[i]=FootOnTerrain(anchors[i],.03f);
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
            footTarget=hip+direction*distance;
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