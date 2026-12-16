using Aetherfall.Core;
using Aetherfall.Player;
using UnityEngine;

namespace Aetherfall.Vehicles
{
    [RequireComponent(typeof(Rigidbody))]
    public class BuggyController : MonoBehaviour
    {
        public float motorForce = 28f;
        public float steerSpeed = 75f;
        public float boostMultiplier = 1.65f;
        public float maxForwardSpeed=27f;
        public float maxReverseSpeed=9f;
        public float enterDistance = 4.5f;

        private Rigidbody body;
        private PlayerController driver;
        private float lastVehicleYaw;
        private Vector3 seatOffset = new Vector3(0f, 0.75f, 0.25f);

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.mass = 850f;
            body.drag = 1.5f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            body.centerOfMass = new Vector3(0f, -0.4f, 0f);
        }

        private void Update()
        {
            var input = GameInput.Current;
            var player = PlayerController.Instance;
            if (!input || !player || player.currentHealth <= 0f || Time.timeScale == 0f) return;

            if (input.Interact)
            {
                if (driver) {input.ConsumeInteraction();ExitBuggy();}
                else if (!player.IsInVehicle && Vector3.Distance(player.transform.position, transform.position) <= enterDistance)
                {input.ConsumeInteraction();EnterBuggy(player);}
            }
            if (driver && input.Glove) UseMagnetWinch();
        }

        private void LateUpdate()
        {
            if (!driver) return;
            float yaw=transform.eulerAngles.y;
            driver.transform.Rotate(0,Mathf.DeltaAngle(lastVehicleYaw,yaw),0,Space.World);
            lastVehicleYaw=yaw;
            driver.transform.position = transform.TransformPoint(seatOffset);
            if (transform.position.y < -15f) driver.TakeDamage(driver.currentHealth);
        }

        private void FixedUpdate()
        {
            var input = GameInput.Current;
            if (!driver || !input) return;

            float throttle = input.ControllerConnected ? input.Accelerate-input.Brake : input.Move.y;
            float steer = input.Move.x;
            float boost = input.Boost ? boostMultiplier : 1f;
            float speed=Vector3.Dot(body.velocity,transform.forward);
            bool braking=throttle*speed<0f&&Mathf.Abs(speed)>1f;
            float limit=throttle>=0?maxForwardSpeed*boost:maxReverseSpeed;
            if(braking||Mathf.Abs(speed)<limit)
                body.AddForce(transform.forward*(throttle*motorForce*(braking?1.6f:boost)),ForceMode.Acceleration);
            Vector3 lateral=transform.right*Vector3.Dot(body.velocity,transform.right);
            body.AddForce(-lateral*(input.Handbrake?2f:5f),ForceMode.Acceleration);
            if(input.Handbrake)
                body.AddForce(-Vector3.ProjectOnPlane(body.velocity,Vector3.up)*5f,ForceMode.Acceleration);
            if (body.velocity.sqrMagnitude > 0.64f)
            {
                float direction = Vector3.Dot(body.velocity, transform.forward) < 0f ? -1f : 1f;
                body.MoveRotation(body.rotation * Quaternion.Euler(0, steer * steerSpeed * direction * Time.fixedDeltaTime, 0));
            }
        }

        private void EnterBuggy(PlayerController player)
        {
            player.GetComponent<KineticGlove>().ReleaseObject(false);
            driver = player;
            player.IsInVehicle = true;
            player.Controller.enabled = false;
            player.transform.rotation = transform.rotation;
            lastVehicleYaw=transform.eulerAngles.y;
            GameManager.Instance.ShowStoryBanner(GameInput.Current.ControllerConnected?"Buggy: R2 Gas · L2 Bremse/Rückwärts · X Handbremse · L3 Boost · R1 Winde · Dreieck Aussteigen":"Buggy: Bewegen zum Fahren, Sprint für Boost, Handschuh für die Winde, Aktion zum Aussteigen.", 6f);
        }

        private void ExitBuggy()
        {
            if(Vector3.ProjectOnPlane(body.velocity,Vector3.up).magnitude>3f)
            {GameManager.Instance.ShowStoryBanner("Zum Aussteigen zuerst bremsen.",2f);return;}
            Vector3 exit = transform.position - transform.right * 2.5f + Vector3.up * 1.2f;
            if (Physics.CheckCapsule(exit - Vector3.up * 0.4f, exit + Vector3.up * 0.4f, 0.4f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                exit = transform.position + transform.right * 2.5f + Vector3.up * 1.2f;
                if (Physics.CheckCapsule(exit - Vector3.up * 0.4f, exit + Vector3.up * 0.4f, 0.4f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            }
            driver.transform.position = exit;
            driver.Controller.enabled = true;
            driver.IsInVehicle = false;
            driver = null;
        }

        private void UseMagnetWinch()
        {
            Vector3 origin = transform.position + Vector3.up;
            if (!Physics.Raycast(origin, transform.forward, out RaycastHit hit, 20f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            if (hit.rigidbody && hit.rigidbody != body && !hit.rigidbody.isKinematic)
                hit.rigidbody.AddForce((origin - hit.point).normalized * 25f, ForceMode.Impulse);
        }
    }
}
