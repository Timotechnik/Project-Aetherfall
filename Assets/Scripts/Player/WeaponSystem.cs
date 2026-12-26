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

        private float nextFireTime = 0f;
        private Camera cam;
        private KineticGlove glove;
        private PlayerController player;
        public static float LastShotTime { get; private set; } = float.NegativeInfinity;
        public static Vector3 LastShotPosition { get; private set; }

        private void Start()
        {
            cam = GetComponentInChildren<Camera>();
            glove = GetComponent<KineticGlove>();
            player = GetComponent<PlayerController>();
            LastShotTime = float.NegativeInfinity;
            var save = GameManager.Instance.CurrentSave;
            int equipped = InventoryRules.WeaponIndex(InventoryRules.Equipped(save, InventoryRules.WeaponSlot));
            if (equipped >= 0 && equipped < currentAmmo.Length) currentWeapon = (WeaponType)equipped;
            InventoryRules.LoadAmmo(save, currentAmmo, reserveAmmo);
        }

        internal int CurrentWeaponIndex => (int)currentWeapon;

        internal void CaptureToSave(SaveData save) => InventoryRules.StoreAmmo(save, currentAmmo, reserveAmmo);

        internal void EquipWeapon(int index)
        {
            if (index < 0 || index >= currentAmmo.Length || index >= maxClipSize.Length) return;
            var save = GameManager.Instance.CurrentSave;
            string weaponId = InventoryRules.WeaponId(index);
            if (save != null && !InventoryRules.IsUnlocked(save, weaponId)) return;
            currentWeapon = (WeaponType)index;
            if (save != null) InventoryRules.Equip(save, InventoryRules.WeaponSlot, weaponId);
        }

        private void Update()
        {
            var input = GameInput.Current;
            if (!input || Time.timeScale == 0f || player.IsInVehicle || player.currentHealth <= 0f) return;
            HandleWeaponSwitch();
            if (input.SwitchWeapon) EquipWeapon(((int)currentWeapon + 1) % currentAmmo.Length);
            if (glove.IsHoldingObject || glove.ConsumedFireFrame == Time.frameCount) return;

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
            if (!cam || Time.time < nextFireTime) return;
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

                Ray ray = new Ray(cam.transform.position, cam.transform.forward + spread);
                if (Physics.Raycast(ray, out RaycastHit hit, 120f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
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

        public void Reload()
        {
            int idx = (int)currentWeapon;
            int needed = maxClipSize[idx] - currentAmmo[idx];
            if (needed <= 0 || reserveAmmo[idx] <= 0) return;

            int load = Mathf.Min(needed, reserveAmmo[idx]);
            currentAmmo[idx] += load;
            reserveAmmo[idx] -= load;
        }
    }
}
