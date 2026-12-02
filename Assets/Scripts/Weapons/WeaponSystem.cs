using System;
using System.Collections.Generic;
using Aetherfall.Core;
using Aetherfall.Demo;
using UnityEngine;

namespace Aetherfall.Weapons
{
    public enum WeaponType { PulsePistol, AssaultRifle, ScatterShotgun, BoltLauncher, ArcRocket }

    [Serializable]
    public class WeaponData
    {
        public string weaponName;
        public WeaponType type;
        public float baseDamage = 25f;
        public float fireRate = 0.2f;
        public float range = 80f;
        public int magazineSize = 12;
        public int currentAmmo = 12;
        public int reserveAmmo = 60;
        public bool isUnlocked = false;

        // Werkbank-Upgrades (durch Tresor-Bauplaene freischaltbar)
        public bool hasThermalMod = false;     // +35% Schaden
        public bool hasExtendedMag = false;    // +50% Magazingroesse
        public bool hasSmartSight = false;     // Reduziert Streuung auf 0
    }

    public class WeaponSystem : MonoBehaviour
    {
        [Header("Referenzen")]
        public Camera fpsCamera;
        public LayerMask hitMask;
        public List<WeaponData> arsenal = new List<WeaponData>();

        private int activeIndex = 0;
        private float nextFireTime;
        public static Vector3 LastShotPosition { get; private set; }
        public static float LastShotTime { get; private set; } = float.NegativeInfinity;
        public string AmmoStatus => arsenal.Count > activeIndex
            ? $"{arsenal[activeIndex].weaponName} {arsenal[activeIndex].currentAmmo}/{arsenal[activeIndex].reserveAmmo}"
            : "–";

        private void Start()
        {
            LastShotTime = float.NegativeInfinity;
            if (arsenal.Count == 0) InitializeDefaultArsenal();
        }

        private void InitializeDefaultArsenal()
        {
            arsenal.Add(new WeaponData { weaponName = "Impulspistole P-9", type = WeaponType.PulsePistol, baseDamage = 22f, fireRate = 0.22f, magazineSize = 15, currentAmmo = 15, reserveAmmo = 90, isUnlocked = true });
            arsenal.Add(new WeaponData { weaponName = "Helios Sturmgewehr", type = WeaponType.AssaultRifle, baseDamage = 18f, fireRate = 0.10f, magazineSize = 30, currentAmmo = 30, reserveAmmo = 150, isUnlocked = false });
            arsenal.Add(new WeaponData { weaponName = "Brecher-Schrotflinte", type = WeaponType.ScatterShotgun, baseDamage = 85f, fireRate = 0.85f, range = 25f, magazineSize = 8, currentAmmo = 8, reserveAmmo = 32, isUnlocked = false });
            arsenal.Add(new WeaponData { weaponName = "Magnet-Bolzenwerfer", type = WeaponType.BoltLauncher, baseDamage = 110f, fireRate = 1.1f, range = 120f, magazineSize = 5, currentAmmo = 5, reserveAmmo = 20, isUnlocked = false });
            arsenal.Add(new WeaponData { weaponName = "Aether-Raketenwerfer", type = WeaponType.ArcRocket, baseDamage = 220f, fireRate = 1.8f, range = 150f, magazineSize = 3, currentAmmo = 3, reserveAmmo = 9, isUnlocked = false });
        }

        private void Update()
        {
            if (!DemoInput.Current || !PlayerController.CanMove(GameManager.Instance.CurrentState)) return;
            if (Input.GetKeyDown(KeyCode.Alpha1)) SelectWeapon(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SelectWeapon(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SelectWeapon(2);
            if (Input.GetKeyDown(KeyCode.Alpha4)) SelectWeapon(3);
            if (Input.GetKeyDown(KeyCode.Alpha5)) SelectWeapon(4);
            if (DemoInput.Current.Reload) Reload();
            if (DemoInput.Current.SwitchWeapon)
            {
                for (int offset = 1; offset < arsenal.Count; offset++)
                {
                    int candidate = (activeIndex + offset) % arsenal.Count;
                    if (!arsenal[candidate].isUnlocked) continue;
                    SelectWeapon(candidate);
                    break;
                }
            }
            if (DemoInput.Current.Fire) FireActiveWeapon();
        }

        public void SelectWeapon(int index)
        {
            if (index >= 0 && index < arsenal.Count && arsenal[index].isUnlocked)
                activeIndex = index;
        }

        public void FireActiveWeapon()
        {
            if (!fpsCamera || activeIndex >= arsenal.Count || Time.time < nextFireTime) return;
            WeaponData w = arsenal[activeIndex];
            if (!w.isUnlocked || w.currentAmmo <= 0) return;

            nextFireTime = Time.time + w.fireRate;
            w.currentAmmo--;
            LastShotPosition = fpsCamera.transform.position;
            LastShotTime = Time.time;

            float finalDamage = w.hasThermalMod ? w.baseDamage * 1.35f : w.baseDamage;
            Vector3 spread = w.hasSmartSight ? Vector3.zero : UnityEngine.Random.insideUnitSphere * 0.015f;
            Ray ray = new Ray(fpsCamera.transform.position, fpsCamera.transform.forward + spread);

            if (Physics.Raycast(ray, out RaycastHit hit, w.range, hitMask, QueryTriggerInteraction.Ignore))
            {
                var health = hit.collider.GetComponentInParent<AI.HealthComponent>();
                if (health != null) health.TakeDamage(finalDamage);

                if (hit.rigidbody != null)
                    hit.rigidbody.AddForceAtPosition(ray.direction * (finalDamage * 6f), hit.point, ForceMode.Impulse);
            }
        }

        public void Reload()
        {
            if (activeIndex >= arsenal.Count) return;
            WeaponData w = arsenal[activeIndex];
            int maxMag = w.hasExtendedMag ? Mathf.RoundToInt(w.magazineSize * 1.5f) : w.magazineSize;
            int needed = maxMag - w.currentAmmo;
            if (needed <= 0 || w.reserveAmmo <= 0) return;

            int toLoad = Mathf.Min(needed, w.reserveAmmo);
            w.currentAmmo += toLoad;
            w.reserveAmmo -= toLoad;
        }

        public void ApplyUpgrade(int weaponIdx, string modName)
        {
            if (weaponIdx < 0 || weaponIdx >= arsenal.Count) return;
            WeaponData w = arsenal[weaponIdx];
            if (modName == "Thermal") w.hasThermalMod = true;
            if (modName == "ExtendedMag") w.hasExtendedMag = true;
            if (modName == "SmartSight") w.hasSmartSight = true;
        }
    }
}
