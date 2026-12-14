using UnityEngine;

namespace SpeedGame
{
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
    public sealed class SpeedCarController : MonoBehaviour
    {
        [Header("Driving (metres / seconds)")]
        [SerializeField] float acceleration = 12f;
        [SerializeField] float reverseAcceleration = 7f;
        [SerializeField] float braking = 24f;
        [SerializeField] float topSpeed = 45f;
        [SerializeField] float reverseTopSpeed = 12f;
        [SerializeField] float grip = 8f;
        [SerializeField] float rollingResistance = 0.12f;
        [Header("Steering")]
        [SerializeField] float steeringDegrees = 32f;
        [SerializeField] float wheelbase = 2.7f;
        [SerializeField] float maxYawRate = 1.5f;
        [SerializeField] float steeringResponse = 8f;

        Rigidbody body;
        BoxCollider hull;
        PhysicMaterial contactMaterial;
        Vector3 spawnPosition;
        Quaternion spawnRotation;
        float throttle;
        float steer;
        bool handbrake;
        bool resetRequested;
        readonly RaycastHit[] groundHits = new RaycastHit[8];
        public float SpeedKph => body == null ? 0 : body.velocity.magnitude * 3.6f;
        public bool Grounded { get; private set; }
        public bool Braking { get; private set; }
        public bool Driving => Grounded && !Braking && throttle != 0;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            hull = GetComponent<BoxCollider>();
            contactMaterial = new PhysicMaterial("Car contact")
            {
                staticFriction = 0, dynamicFriction = 0, bounciness = 0,
                frictionCombine = PhysicMaterialCombine.Minimum,
                bounceCombine = PhysicMaterialCombine.Minimum
            };
            hull.sharedMaterial = contactMaterial;
            body.mass = 1200;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            // Flat-ground arcade driving: physics controls translation and yaw.
            body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            body.centerOfMass = new Vector3(0, 0.35f, 0);
            body.angularDrag = 1f;
            spawnPosition = body.position;
            spawnRotation = body.rotation;
        }

        void Update()
        {
            throttle = (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0);
            steer = Mathf.MoveTowards(steer,
                (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0), Time.deltaTime * 4);
            handbrake = Input.GetKey(KeyCode.Space);
            resetRequested |= Input.GetKeyDown(KeyCode.R);
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) { throttle = steer = 0; handbrake = false; }
        }

        void OnDestroy()
        {
            if (contactMaterial) Destroy(contactMaterial);
        }

        bool IsGrounded()
        {
            var bounds = hull.bounds;
            int count = Physics.RaycastNonAlloc(bounds.center, Vector3.down, groundHits,
                bounds.extents.y + 0.15f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (groundHits[i].rigidbody != body && groundHits[i].normal.y > 0.5f) return true;
            return false;
        }

        void FixedUpdate()
        {
            if (resetRequested || body.position.y < -10)
            {
                body.position = spawnPosition;
                body.rotation = spawnRotation;
                body.velocity = body.angularVelocity = Vector3.zero;
                resetRequested = false;
                return;
            }
            Grounded = IsGrounded();
            Braking = false;
            if (!Grounded) return;

            float forwardSpeed = Vector3.Dot(body.velocity, transform.forward);
            float sideSpeed = Vector3.Dot(body.velocity, transform.right);
            float dt = Time.fixedDeltaTime;
            bool opposing = throttle * forwardSpeed < -0.1f;
            Braking = handbrake || opposing;
            float drive = 0;
            if (handbrake || opposing)
                drive = -Mathf.Sign(forwardSpeed) * Mathf.Min(braking, Mathf.Abs(forwardSpeed) / dt);
            else if (throttle != 0)
            {
                float limit = throttle > 0 ? topSpeed : reverseTopSpeed;
                float power = throttle > 0 ? acceleration : reverseAcceleration;
                drive = throttle * power * Mathf.Clamp01((limit - Mathf.Abs(forwardSpeed)) / 5f);
            }
            float resistance = Mathf.Clamp(-forwardSpeed * rollingResistance, -Mathf.Abs(forwardSpeed) / dt, Mathf.Abs(forwardSpeed) / dt);
            if (handbrake || opposing) resistance = 0;
            body.AddForce(transform.forward * (drive + resistance), ForceMode.Acceleration);
            body.AddForce(-transform.right * sideSpeed * Mathf.Min(handbrake ? grip * 0.3f : grip, 1 / dt), ForceMode.Acceleration);

            // Bicycle steering reverses naturally when backing up; no rotation at rest.
            float yaw = forwardSpeed / wheelbase * Mathf.Tan(steer * steeringDegrees * Mathf.Deg2Rad);
            yaw = Mathf.Clamp(yaw, -maxYawRate, maxYawRate);
            float yawError = yaw - Vector3.Dot(body.angularVelocity, Vector3.up);
            body.AddTorque(Vector3.up * yawError * steeringResponse, ForceMode.Acceleration);
        }

        void OnGUI()
        {
            GUI.Box(new Rect(16, 16, 310, 78), "SPEED  |  " + SpeedKph.ToString("0") + " km/h");
            GUI.Label(new Rect(28, 42, 290, 24), "W / S  Drive / Reverse      C  Camera");
            GUI.Label(new Rect(28, 64, 290, 24), "A / D  Steer     Space  Brake     R  Reset");
        }
    }
}
