using Aetherfall.Audio;
using UnityEngine;
using Aetherfall.Core;
using Aetherfall.AI;

namespace Aetherfall.Player
{
    public class WeaponSystem : MonoBehaviour
    {
        public enum WeaponType
        {
            Impulspistole = 0,
            Sturmgewehr = 1,
            Schrotflinte = 2,
            Bolzenwerfer = 3,
            Raketenwerfer = 4
        }

        public WeaponType currentWeapon = WeaponType.Impulspistole;
        public int[] currentAmmo = { 18, 30, 8, 6, 3 };
        public int[] maxClipSize = { 18, 30, 8, 6, 3 };
        public int[] reserveAmmo = { 999, 180, 48, 30, 12 };
        public float[] baseDamage = { 24f, 19f, 75f, 95f, 180f };
        public float[] fireRates = { 0.25f, 0.11f, 0.85f, 0.7f, 1.4f };

        private float nextMeleeTime;
        private float nextFireTime = 0f;
        private Camera cam;
        private KineticGlove glove;
        private PlayerController player;
        private ParticleSystem impactParticles;
        private Material impactMaterial;
        public static float LastShotTime { get; private set; } = float.NegativeInfinity;
        public static Vector3 LastShotPosition { get; private set; }
        internal float ReloadStarted { get; private set; } = float.NegativeInfinity;
        internal float ReloadDuration { get; private set; }
        internal int ReloadWeapon { get; private set; } = -1;

        private void Start()
        {
            cam = GetComponentInChildren<Camera>();
            glove = GetComponent<KineticGlove>();
            player = GetComponent<PlayerController>();
            var save=GameManager.Instance.CurrentSave;
            InventoryRules.LoadAmmo(save,currentAmmo,reserveAmmo);
            int equipped=InventoryRules.WeaponIndex(InventoryRules.Equipped(save,InventoryRules.WeaponSlot));
            int selected=equipped>=0?equipped:Mathf.Clamp(save.selectedWeapon,0,currentAmmo.Length-1);
            currentWeapon=(WeaponType)selected;
            InventoryRules.Equip(save,InventoryRules.WeaponSlot,InventoryRules.WeaponId(selected));
            LastShotTime = float.NegativeInfinity;
        }

        public int CurrentWeaponIndex => (int)currentWeapon;

        internal void CaptureToSave(SaveData save) => InventoryRules.StoreAmmo(save, currentAmmo, reserveAmmo);

        public void EquipWeapon(int index)
        {
            if(index<0||index>=currentAmmo.Length||index>=maxClipSize.Length)return;
            var save=GameManager.Instance?GameManager.Instance.CurrentSave:null;
            string weaponId=InventoryRules.WeaponId(index);
            if(save!=null&&!InventoryRules.IsUnlocked(save, weaponId))return;
            currentWeapon=(WeaponType)index;
            if(save!=null)
            {
                save.selectedWeapon=index;
                InventoryRules.Equip(save,InventoryRules.WeaponSlot,weaponId);
            }
        }

        internal bool Reloading => ReloadWeapon >= 0;
        internal string AmmoLabel
        {
            get
            {
                int i=(int)currentWeapon;
                return i==0 ? $"{currentAmmo[i]}/∞" : $"{currentAmmo[i]}/{reserveAmmo[i]}";
            }
        }

        private void Update()
        {
            var input = GameInput.Current;
            if (Time.timeScale == 0f) return;
            if (player.IsInVehicle || player.currentHealth <= 0f || glove.IsHoldingObject || player.IsMotionLocked)
            {
                ReloadWeapon = -1;
                return;
            }
            if (!input) return;
            HandleWeaponSwitch();
            if (input.SwitchWeapon) EquipWeapon(((int)currentWeapon + 1) % currentAmmo.Length);
            if (Reloading)
            {
                if (ReloadWeapon != (int)currentWeapon || input.Melee) ReloadWeapon = -1;
                else if (Time.time - ReloadStarted >= ReloadDuration)
                {
                    AmmoSupply.Transfer(ReloadWeapon, maxClipSize[ReloadWeapon], currentAmmo, reserveAmmo);
                    ReloadWeapon = -1;
                }
                else return;
            }
            if (glove.ConsumedFireFrame == Time.frameCount) return;

            if(input.Melee){Melee();return;}
            if (currentWeapon == WeaponType.Sturmgewehr ? input.Fire : input.FirePressed) Fire();
            if (input.Reload) Reload();
        }

        private void HandleWeaponSwitch()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) EquipWeapon(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) EquipWeapon(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) EquipWeapon(2);
            if (Input.GetKeyDown(KeyCode.Alpha4)) EquipWeapon(3);
            if (Input.GetKeyDown(KeyCode.Alpha5)) EquipWeapon(4);

            if (Application.isMobilePlatform) return;
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (scroll > 0f) EquipWeapon(((int)currentWeapon + 1) % 5);
            if (scroll < 0f) EquipWeapon(((int)currentWeapon + 4) % 5);
        }

        public void Fire()
        {
            if (Reloading || !cam || !player || player.IsInVehicle || player.currentHealth<=0f || Time.timeScale==0f || Time.time < nextFireTime || (glove&&glove.IsHoldingObject)) return;
            int idx = (int)currentWeapon;
            if (currentAmmo[idx] <= 0)
            {
                Reload();
                return;
            }

            nextFireTime = Time.time + fireRates[idx];
            currentAmmo[idx]--;

            LastShotPosition = cam.transform.position;
            LastShotTime = Time.time;
            ProceduralAudioManager.Instance?.PlayGunshot(idx);
            var save = GameManager.Instance.CurrentSave;
            float damage = baseDamage[idx] * (1f + (save.weaponUpgradeLevel - 1 + save.plasmaUpgrades) * 0.25f);

            int pellets = currentWeapon == WeaponType.Schrotflinte ? 6 : 1;
            for (int i = 0; i < pellets; i++)
            {
                Vector3 spread = currentWeapon == WeaponType.Schrotflinte
                    ? new Vector3(Random.Range(-0.06f, 0.06f), Random.Range(-0.06f, 0.06f), 0f)
                    : Vector3.zero;

                Ray ray = new Ray(cam.transform.position, cam.transform.forward + cam.transform.TransformDirection(spread)*(GameInput.Current!=null&&GameInput.Current.Aim?.65f:1f));
                if (Physics.Raycast(ray, out RaycastHit hit, 120f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    ShowImpact(hit);
                    if(currentWeapon==WeaponType.Raketenwerfer)
                    {
                        Explode(hit.point,damage);
                        continue;
                    }
                    EnemyAI enemy = hit.collider.GetComponentInParent<EnemyAI>();
                    if (enemy != null)
                    {
                        enemy.TakeDamage(damage / pellets);
                    }
                    var boss = hit.collider.GetComponentInParent<BossMonolithCore>();
                    if (boss) boss.TakeDamage(damage / pellets);
                    var shield = hit.collider.GetComponentInParent<BossShieldGenerator>();
                    if (shield) shield.TakeDamage(damage / pellets);
                    if (hit.rigidbody != null)
                    {
                        hit.rigidbody.AddForceAtPosition(ray.direction * 14f, hit.point, ForceMode.Impulse);
                    }
                }
            }
        }

        private void ShowImpact(RaycastHit hit)
        {
            if(!impactParticles)
            {
                var shader=Shader.Find("Particles/Standard Unlit");
                if(!shader)return;
                var obj=new GameObject("Reusable impact particles");
                obj.transform.SetParent(transform,false);
                impactParticles=obj.AddComponent<ParticleSystem>();
                impactParticles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=impactParticles.main;
                main.loop=false;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.startLifetime=.25f;main.startSize=.035f;main.maxParticles=96;main.gravityModifier=.6f;
                var emission=impactParticles.emission;emission.enabled=false;
                var shape=impactParticles.shape;shape.enabled=false;
                impactMaterial=new Material(shader);
                impactParticles.GetComponent<ParticleSystemRenderer>().sharedMaterial=impactMaterial;
            }
            bool metal=hit.rigidbody||hit.collider.GetComponentInParent<EnemyAI>();
            Color tint=metal?new Color(1f,.65f,.2f):new Color(.65f,.58f,.48f);
            for(int i=0;i<5;i++)
            {
                // Visual randomness must not alter gameplay's global random sequence.
                float angle=i*2.399963f;
                Vector3 tangent=Vector3.Cross(hit.normal,Mathf.Abs(hit.normal.y)>.9f?Vector3.right:Vector3.up).normalized;
                Vector3 bitangent=Vector3.Cross(hit.normal,tangent);
                var p=new ParticleSystem.EmitParams();
                p.position=hit.point+hit.normal*.025f;
                p.velocity=hit.normal*(metal?3f:1.2f)+(tangent*Mathf.Cos(angle)+bitangent*Mathf.Sin(angle))*1.4f;
                p.startColor=tint;
                impactParticles.Emit(p,1);
            }
        }

        private void OnDestroy()
        {
            if(impactMaterial)Destroy(impactMaterial);
        }

        private void Explode(Vector3 point,float damage)
        {
            const float radius=5f;
            var damaged=new System.Collections.Generic.HashSet<Component>();
            foreach(var collider in Physics.OverlapSphere(point,radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                Vector3 target=collider.ClosestPoint(point);
                Vector3 delta=target-point;
                if(delta.sqrMagnitude>.04f&&Physics.Raycast(point+delta.normalized*.03f,delta.normalized,out var obstruction,delta.magnitude-.03f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&obstruction.collider!=collider)continue;
                float amount=damage*Mathf.Lerp(1f,.2f,Mathf.Clamp01(delta.magnitude/radius));
                var enemy=collider.GetComponentInParent<EnemyAI>();
                if(enemy&&damaged.Add(enemy))enemy.TakeDamage(amount);
                var boss=collider.GetComponentInParent<BossMonolithCore>();
                if(boss&&damaged.Add(boss))boss.TakeDamage(amount);
                var shield=collider.GetComponentInParent<BossShieldGenerator>();
                if(shield&&damaged.Add(shield))shield.TakeDamage(amount);
                var rb=collider.attachedRigidbody;
                if(rb&&!rb.isKinematic&&damaged.Add(rb))rb.AddExplosionForce(22f,point,radius,0.3f,ForceMode.Impulse);
            }
            float selfDistance=Vector3.Distance(player.transform.position,point);
            if(selfDistance<radius)player.TakeDamage(damage*.35f*(1f-selfDistance/radius));
        }

        private void Melee()
        {
            if(!cam||Time.time<nextMeleeTime)return;
            nextMeleeTime=Time.time+.65f;
            if(!Physics.SphereCast(cam.transform.position,.22f,cam.transform.forward,out var hit,2.1f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return;
            var enemy=hit.collider.GetComponentInParent<EnemyAI>();
            if(enemy)enemy.TakeDamage(35f);
            var boss=hit.collider.GetComponentInParent<BossMonolithCore>();
            if(boss)boss.TakeDamage(35f);
            var shield=hit.collider.GetComponentInParent<BossShieldGenerator>();
            if(shield)shield.TakeDamage(35f);
            if(hit.rigidbody)hit.rigidbody.AddForceAtPosition(cam.transform.forward*7f,hit.point,ForceMode.Impulse);
        }

        public void Reload()
        {
            if(Reloading||!player||player.IsInVehicle||player.currentHealth<=0f||Time.timeScale==0f||glove.IsHoldingObject)return;
            int idx = (int)currentWeapon;
            int needed = maxClipSize[idx] - currentAmmo[idx];
            if (needed <= 0 || (idx!=0 && reserveAmmo[idx] <= 0)) return;

            // The starter weapon remains usable even after every finite reserve is exhausted.
            // Commit the transfer only once the animation has actually finished.
            ReloadStarted=Time.time;
            ReloadDuration=idx==0?.65f:idx==4?1.5f:1f;
            ReloadWeapon=idx;
        }
    }
}
