using Aetherfall.Demo;
using UnityEngine;

namespace Aetherfall.Vehicle
{
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(Rigidbody))]
    public class BuggyController : MonoBehaviour
    {
        [Header("Fahreigenschaften")]
        public float motorForce = 1800f;
        public float brakeForce = 3000f;
        public float maxSteerAngle = 32f;
        public float boostMultiplier = 1.6f;

        [Header("Rad-Collider")]
        public WheelCollider frontLeftWheel;
        public WheelCollider frontRightWheel;
        public WheelCollider rearLeftWheel;
        public WheelCollider rearRightWheel;

        [Header("Interaktion & Magnet-Winde")]
        public Transform driverSeat;
        public Transform exitPoint;
        public Camera vehicleCamera;
        public float winchRange = 20f;
        public float winchPullForce = 4500f;

        public int ExitFrame { get; private set; } = -1;
        private bool isOccupied = false;
        private GameObject playerObj;
        private Rigidbody rb;

        private void Start()
        {
            rb = GetComponent<Rigidbody>();
            rb.centerOfMass = new Vector3(0, -0.6f, 0); // Verhindert Umkippen
        }

        private void Update()
        {
            if (isOccupied && DemoInput.Current && DemoInput.Current.Interact) ExitVehicle();
        }

        private void FixedUpdate()
        {
            if (!isOccupied || !DemoInput.Current) return;
            if (DemoInput.Current.Winch) UseMagnetWinch();

            float v = DemoInput.Current.Move.y;
            float h = DemoInput.Current.Move.x;
            float boost = DemoInput.Current.Boost ? boostMultiplier : 1f;
            float brake = DemoInput.Current.Brake ? brakeForce : 0f;

            float torque = v * motorForce * boost;
            rearLeftWheel.motorTorque = torque;
            rearRightWheel.motorTorque = torque;

            frontLeftWheel.steerAngle = h * maxSteerAngle;
            frontRightWheel.steerAngle = h * maxSteerAngle;

            ApplyBrakes(brake);
        }

        private void ApplyBrakes(float force)
        {
            frontLeftWheel.brakeTorque = force;
            frontRightWheel.brakeTorque = force;
            rearLeftWheel.brakeTorque = force;
            rearRightWheel.brakeTorque = force;
        }
        public void EnterVehicle(GameObject player)
        {
            if (isOccupied || !player || !exitPoint || !vehicleCamera) return;
            playerObj = player;
            playerObj.SetActive(false);
            vehicleCamera.gameObject.SetActive(true);
            isOccupied = true;
        }

        public void ExitVehicle()
        {
            if (!isOccupied) return;
            ExitFrame = Time.frameCount;
            isOccupied = false;
            rearLeftWheel.motorTorque = 0f;
            rearRightWheel.motorTorque = 0f;
            ApplyBrakes(brakeForce);
            vehicleCamera.gameObject.SetActive(false);
            playerObj.transform.position = exitPoint.position;
            playerObj.SetActive(true);
            playerObj = null;
        }

        private void UseMagnetWinch()
        {
            if (Physics.Raycast(transform.position + Vector3.up, transform.forward, out RaycastHit hit, winchRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.rigidbody != null && hit.rigidbody != rb)
                {
                    Vector3 pullDir = (transform.position - hit.point).normalized;
                    hit.rigidbody.AddForce(pullDir * winchPullForce, ForceMode.Force);
                }
            }
        }
    }
}
