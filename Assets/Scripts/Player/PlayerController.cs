using Aetherfall.Core;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }
        public float walkSpeed = 6.5f;
        public float sprintSpeed = 10.5f;
        public float jumpForce = 7.5f;
        public float gravity = -19.81f;
        public float mouseSensitivity = 2.2f;
        public float maxHealth = 100f;
        public float currentHealth = 100f;
        public float suitEnergy = 100f;

        public Camera playerCamera;
        public bool IsInVehicle { get; set; }
        public CharacterController Controller { get; private set; }

        private float verticalSpeed;
        private float pitch;

        private void Awake()
        {
            Instance = this;
            Controller = GetComponent<CharacterController>();
            gameObject.tag = "Player";
            gameObject.layer = 2; // The player's own camera rays ignore its collider.

            if (playerCamera) return;
            var cameraObject = new GameObject("PlayerCamera") { tag = "MainCamera" };
            cameraObject.transform.SetParent(transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            playerCamera = cameraObject.AddComponent<Camera>();
            playerCamera.nearClipPlane = 0.05f;
            cameraObject.AddComponent<AudioListener>();
        }

        private void Start()
        {
            var save = GameManager.Instance.CurrentSave;
            maxHealth = 100f + 25f * save.suitUpgrades;
            currentHealth = Mathf.Clamp(save.playerHealth, 1f, maxHealth);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            var input = GameInput.Current;
            if (!input || Time.timeScale == 0f || currentHealth <= 0f) return;
            pitch = Mathf.Clamp(pitch - input.Look.y * mouseSensitivity, -85f, 85f);
            playerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            transform.Rotate(0f, input.Look.x * mouseSensitivity, 0f);
            if (IsInVehicle) return;

            bool sprinting = input.Boost && input.Move.sqrMagnitude > 0.01f && suitEnergy > 5f;
            suitEnergy = Mathf.Clamp(suitEnergy + (sprinting ? -18f : 12f) * Time.deltaTime, 0f, 100f);
            Vector3 movement = transform.right * input.Move.x + transform.forward * input.Move.y;
            float activeGravity = DynamicWeatherAndZones.GetZone(transform.position) == 1 ? gravity * 0.45f : gravity;
            if (Controller.isGrounded)
            {
                if (verticalSpeed < 0f) verticalSpeed = -2f;
                if (input.Jump) verticalSpeed = jumpForce;
            }
            verticalSpeed += activeGravity * Time.deltaTime;
            Controller.Move((movement * (sprinting ? sprintSpeed : walkSpeed) + Vector3.up * verticalSpeed) * Time.deltaTime);
            if (transform.position.y < -15f) TakeDamage(currentHealth);
        }

        internal void FocusConversation(Vector3 target,float dt)
        {
            if(!playerCamera||IsInVehicle)return;
            Vector3 direction=target-playerCamera.transform.position;
            Vector3 flat=Vector3.ProjectOnPlane(direction,Vector3.up);
            if(flat.sqrMagnitude<.01f)return;
            transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(flat),120f*dt);
            float goal=-Mathf.Atan2(direction.y,flat.magnitude)*Mathf.Rad2Deg;
            pitch=Mathf.MoveTowards(pitch,Mathf.Clamp(goal,-65f,65f),95f*dt);
            playerCamera.transform.localRotation=Quaternion.Euler(pitch,0,0);
        }

        public void TakeDamage(float amount)
        {
            if (currentHealth <= 0f || amount <= 0f) return;
            currentHealth = Mathf.Max(0f, currentHealth - amount);
            if (currentHealth <= 0f) GameManager.Instance.OnPlayerDeath();
        }

        public void Heal(float amount) => currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
    }
}
