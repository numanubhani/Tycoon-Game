using System;
using BusinessEmpire.Core;
using BusinessEmpire.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.AI;

namespace BusinessEmpire.Vehicles
{
    /// <summary>
    /// The player's car: walk up and press "Drive", then steer with the joystick and use the
    /// gas / brake pedals (keyboard: W/S or arrows, E to get out).
    ///
    /// Arcade handling made for phones: the car is a kinematic rigidbody moved by code.
    /// A box sweep stops it at walls, buildings and people (customers and staff); small kerbs (under 40 cm) are ignored,
    /// and the body follows the ground height below it. Holding the brake when stopped reverses.
    /// </summary>
    [AutoStaticsCleanup]
    [RequireComponent(typeof(Rigidbody))]
    public partial class CarController : Interactable
    {
        [Header("Driving (arcade)")]
        [SerializeField] float maxSpeed = 14f;            // m/s (about 50 km/h)
        [SerializeField] float maxReverseSpeed = 5f;
        [SerializeField] float acceleration = 5f;         // m/s^2
        [SerializeField] float brakeDeceleration = 12f;
        [SerializeField] float coastDeceleration = 2.5f;
        [SerializeField] float maxYawRate = 80f;          // deg/s at full steer
        [SerializeField] float fullSteerSpeed = 4f;       // slower than this = less steering (no spinning on the spot)

        [Header("Body")]
        [SerializeField] Vector3 sweepHalfExtents = new Vector3(0.82f, 0.42f, 1.9f);
        [SerializeField] float sweepCenterHeight = 0.85f;
        [SerializeField] BoxCollider body;
        [SerializeField] Transform seat;
        [SerializeField] Transform[] steeringWheels;      // front wheel pivots (turn left/right)
        [SerializeField] Transform[] wheelMeshes;         // all wheel meshes (spin)
        [SerializeField] float wheelRadius = 0.32f;

        const float Skin = 0.05f;
        const float MaxSteerVisual = 30f;

        /// <summary>The car the player is driving right now (null when walking).</summary>
        public static CarController Driven { get; private set; }

        /// <summary>Raised when the player gets in (car) or out (null).</summary>
        public static event Action<CarController> DrivingChanged;

        public float Speed { get; private set; }          // signed, m/s (negative = reversing)
        public float SpeedKmh => Mathf.Abs(Speed) * 3.6f;
        public bool IsDriven => Driven == this;

        /// <summary>Pedals from the driving HUD (0..1), set every frame while driving.</summary>
        public float PedalGas { get; set; }
        public float PedalBrake { get; set; }

        /// <summary>Steering from the on-screen wheel (-1..1); null = use the joystick / keyboard.</summary>
        public float? SteerOverride { get; set; }

        public override string Prompt => "Drive";

        Rigidbody rb;
        NavMeshObstacle obstacle;
        PlayerInputReader input;
        PlayerInteractor driver;
        Transform driverParent;
        ThirdPersonCamera followCamera;
        readonly RaycastHit[] hits = new RaycastHit[16];
        float steerVisual;
        float wheelSpin;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            obstacle = GetComponent<NavMeshObstacle>();
            if (body == null) body = GetComponent<BoxCollider>();
        }

        void OnDestroy()
        {
            if (Driven == this) Driven = null;
        }

        // ---------------- getting in and out ----------------

        public override bool CanInteract(PlayerInteractor who) =>
            base.CanInteract(who) && Driven == null && (who.Carry == null || !who.Carry.IsCarrying);

        public override void Interact(PlayerInteractor who) => Enter(who);

        public void Enter(PlayerInteractor who)
        {
            if (Driven != null || who == null) return;
            driver = who;
            input = who.GetComponent<PlayerInputReader>();
            driverParent = who.transform.parent;

            SetDriverWalking(false);
            who.transform.SetParent(seat != null ? seat : transform, false);
            who.transform.localPosition = Vector3.zero;
            who.transform.localRotation = Quaternion.identity;

            if (obstacle != null) obstacle.enabled = false;
            if (input != null) input.InteractPressed += Exit;   // keyboard E gets out

            followCamera = FindAnyObjectByType<ThirdPersonCamera>();
            if (followCamera != null) followCamera.SetVehicleTarget(transform);

            Driven = this;
            DrivingChanged?.Invoke(this);
        }

        /// <summary>Gets out on whichever side is free (left door first).</summary>
        public void Exit()
        {
            if (Driven != this || driver == null) return;
            Vector3 spot = FindExitSpot();
            ExitTo(spot, transform.rotation);
        }

        /// <summary>Gets out and puts the player at an exact spot (fast travel, loading).</summary>
        public void ExitTo(Vector3 position, Quaternion rotation)
        {
            if (Driven != this || driver == null) return;
            if (input != null) input.InteractPressed -= Exit;

            Speed = 0f;
            PedalGas = PedalBrake = 0f;
            SteerOverride = null;
            var who = driver;
            who.transform.SetParent(driverParent, true);
            who.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            SetDriverWalking(true);

            if (obstacle != null) obstacle.enabled = true;
            if (followCamera != null) followCamera.ClearVehicleTarget();

            driver = null;
            Driven = null;
            DrivingChanged?.Invoke(null);
        }

        void SetDriverWalking(bool walking)
        {
            var cc = driver.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = walking;
            var motor = driver.GetComponent<PlayerMotor>();
            if (motor != null) motor.enabled = walking;
            driver.enabled = walking; // the interactor: no "Pick up" prompts while driving
            foreach (var r in driver.GetComponentsInChildren<Renderer>()) r.enabled = walking;
        }

        Vector3 FindExitSpot()
        {
            Vector3[] offsets =
            {
                -transform.right * 1.6f,                       // driver side
                transform.right * 1.6f,                        // passenger side
                -transform.forward * 3.0f,                     // behind
                transform.forward * 3.0f                       // in front
            };
            foreach (var offset in offsets)
            {
                Vector3 p = transform.position + offset;
                if (!IsSpotFree(p)) continue;
                return GroundAt(p);
            }
            return GroundAt(transform.position - transform.right * 1.6f);
        }

        bool IsSpotFree(Vector3 p)
        {
            var overlaps = Physics.OverlapCapsule(p + Vector3.up * 0.45f, p + Vector3.up * 1.6f, 0.35f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var c in overlaps)
                if (!IsOwn(c) && (driver == null || !c.transform.IsChildOf(driver.transform))) return false;
            return true;
        }

        // ---------------- moving ----------------

        void FixedUpdate()
        {
            if (Driven != this) return;
            float dt = Time.fixedDeltaTime;

            Vector2 move = input != null ? input.Move : Vector2.zero;
            float steer = Mathf.Clamp(SteerOverride ?? move.x, -1f, 1f);
            float throttle = Mathf.Clamp(move.y + PedalGas - PedalBrake, -1f, 1f);
            UpdateSpeed(throttle, dt);

            float steerFactor = Mathf.Clamp01(Mathf.Abs(Speed) / fullSteerSpeed) * Mathf.Lerp(1f, 0.6f, Mathf.Abs(Speed) / maxSpeed);
            float yaw = steer * maxYawRate * steerFactor * Mathf.Sign(Speed) * dt;
            Quaternion rotation = rb.rotation * Quaternion.Euler(0f, yaw, 0f);
            steerVisual = Mathf.Lerp(steerVisual, steer * MaxSteerVisual, 1f - Mathf.Exp(-12f * dt));

            Vector3 position = rb.position;
            Vector3 delta = rotation * Vector3.forward * (Speed * dt);
            if (delta.sqrMagnitude > 1e-8f) position += Sweep(position, rotation, delta);
            position.y = GroundAt(position).y;

            rb.MovePosition(position);
            rb.MoveRotation(rotation);
        }

        void UpdateSpeed(float throttle, float dt)
        {
            if (throttle > 0.05f)
            {
                Speed = Speed < -0.1f
                    ? Mathf.MoveTowards(Speed, 0f, brakeDeceleration * dt)
                    : Mathf.MoveTowards(Speed, maxSpeed * throttle, acceleration * dt);
            }
            else if (throttle < -0.05f)
            {
                Speed = Speed > 0.1f
                    ? Mathf.MoveTowards(Speed, 0f, brakeDeceleration * -throttle * dt)
                    : Mathf.MoveTowards(Speed, -maxReverseSpeed * -throttle, acceleration * 0.8f * dt);
            }
            else Speed = Mathf.MoveTowards(Speed, 0f, coastDeceleration * dt);
        }

        /// <summary>How far the car can actually move along delta before touching something.</summary>
        Vector3 Sweep(Vector3 position, Quaternion rotation, Vector3 delta)
        {
            Vector3 center = position + Vector3.up * sweepCenterHeight;
            Vector3 dir = delta.normalized;
            float distance = delta.magnitude;
            int count = Physics.BoxCastNonAlloc(center, sweepHalfExtents, dir, hits, rotation, distance + Skin, ~0, QueryTriggerInteraction.Collide);

            float allowed = distance;
            bool blocked = false;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (IsOwn(hit.collider)) continue;
                if (hit.collider.isTrigger && !IsPerson(hit.collider)) continue; // people are triggers; other triggers are not solid
                if (hit.distance <= 0f)
                {
                    // Already touching: only allow moving away from it.
                    if (body != null && Physics.ComputePenetration(body, transform.position, transform.rotation,
                            hit.collider, hit.collider.transform.position, hit.collider.transform.rotation, out Vector3 away, out _)
                        && Vector3.Dot(away, dir) < 0f)
                    { allowed = 0f; blocked = true; }
                    continue;
                }
                if (hit.normal.y > 0.6f) continue; // ramps and kerbs
                allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - Skin));
                blocked = true;
            }
            if (blocked) Speed = Mathf.Abs(Speed) > 6f ? -Speed * 0.15f : 0f; // bump
            return dir * allowed;
        }

        Vector3 GroundAt(Vector3 p)
        {
            Vector3 from = new Vector3(p.x, p.y + 1.5f, p.z);
            int count = Physics.RaycastNonAlloc(from, Vector3.down, hits, 4f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            float y = p.y;
            for (int i = 0; i < count; i++)
            {
                if (IsOwn(hits[i].collider)) continue;
                if (driver != null && hits[i].collider.transform.IsChildOf(driver.transform)) continue;
                if (hits[i].distance < best) { best = hits[i].distance; y = hits[i].point.y; }
            }
            return new Vector3(p.x, y, p.z);
        }

        bool IsOwn(Collider c) => c != null && c.transform.IsChildOf(transform);

        static bool IsPerson(Collider c) =>
            c.GetComponentInParent<BusinessEmpire.Customers.CustomerController>() != null ||
            c.GetComponentInParent<BusinessEmpire.Employees.EmployeeWorker>() != null ||
            c.GetComponentInParent<BusinessEmpire.Restaurants.Diner>() != null ||
            c.GetComponentInParent<BusinessEmpire.Restaurants.RestaurantWorker>() != null;

        // ---------------- visuals ----------------

        void Update()
        {
            if (Driven == this) wheelSpin += Speed / Mathf.Max(0.05f, wheelRadius) * Mathf.Rad2Deg * Time.deltaTime;
            if (steeringWheels != null)
                foreach (var w in steeringWheels) if (w != null) w.localRotation = Quaternion.Euler(0f, steerVisual, 0f);
            if (wheelMeshes != null)
                foreach (var m in wheelMeshes) if (m != null) m.localRotation = Quaternion.Euler(wheelSpin, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f);
        }

        // ---------------- teleport ----------------

        /// <summary>Puts the (parked) car on a spot, e.g. after fast travel or loading a save.</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            Speed = 0f;
            Vector3 grounded = GroundAt(position + Vector3.up * 0.5f);
            Quaternion flat = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
            transform.SetPositionAndRotation(grounded, flat);
            rb.position = grounded;
            rb.rotation = flat;
            Physics.SyncTransforms();
        }
    }
}
