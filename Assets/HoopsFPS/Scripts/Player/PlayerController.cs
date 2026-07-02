using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// First-person controller: dynamic capsule with frozen rotation, velocity
    /// steering in FixedUpdate, mouse look per render frame. Rigidbody
    /// interpolation keeps the camera (a child) smooth at any refresh rate.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerController : MonoBehaviour
    {
        public Camera Cam { get; private set; }
        public PlayerArms Arms { get; private set; }
        public Rigidbody Body { get; private set; }

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public bool IsGrounded { get; private set; }
        public float HorizontalSpeed { get; private set; }
        public float StridePhase { get; private set; }
        public float YawDelta { get; private set; }
        public float PitchDelta { get; private set; }
        /// <summary>Set by PossessionController while dribbling.</summary>
        public DribbleInfo Dribble;
        public float IdleDribbleSec;

        public struct DribbleInfo
        {
            public bool active;
            public float height01;
            public Vector3 world;
        }

        CapsuleCollider _capsule;
        float _shakeTimer;
        float _shakeStrength;
        Vector3 _eyeLocal;

        public static PlayerController Create()
        {
            var p = GameConfig.I.player;
            var go = new GameObject("Player");
            float centerY = p.capsuleHalfHeight + p.capsuleRadius;
            go.transform.position = new Vector3(p.spawn.x, centerY + 0.02f, p.spawn.y);

            var pc = go.AddComponent<PlayerController>();
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 80f;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            pc.Body = rb;

            var cap = go.AddComponent<CapsuleCollider>();
            cap.radius = p.capsuleRadius;
            cap.height = 2f * (p.capsuleHalfHeight + p.capsuleRadius);
            cap.material = new PhysicsMaterial("PlayerMat")
            {
                bounciness = 0f,
                dynamicFriction = 0f,
                staticFriction = 0f,
                // Min: the floor's ball-tuned bounciness must not bounce us.
                bounceCombine = PhysicsMaterialCombine.Minimum,
                frictionCombine = PhysicsMaterialCombine.Minimum,
            };
            pc._capsule = cap;
            SurfaceMarker.Mark(go, SurfaceKind.Body);

            // Camera rig.
            var camGo = new GameObject("PlayerCamera");
            camGo.transform.SetParent(go.transform, false);
            pc._eyeLocal = new Vector3(0f, p.eyeHeight - centerY, 0f);
            camGo.transform.localPosition = pc._eyeLocal;
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 250f;
            camGo.AddComponent<AudioListener>();
            pc.Cam = cam;

            pc.Arms = PlayerArms.Create(camGo.transform);
            return pc;
        }

        public Vector3 PhysicsPosition => Body.position;
        public Vector3 LinearVelocity => Body.linearVelocity;

        public void AddShake(float strength)
        {
            _shakeStrength = strength;
            _shakeTimer = GameConfig.I.catchCfg.shakeDurationSec;
        }

        public void ResetToSpawn()
        {
            var p = GameConfig.I.player;
            float centerY = p.capsuleHalfHeight + p.capsuleRadius;
            Body.position = new Vector3(p.spawn.x, centerY + 0.02f, p.spawn.y);
            transform.position = Body.position;
            Body.linearVelocity = Vector3.zero;
            Yaw = 0f;
            Pitch = 0f;
            Dribble.active = false;
            IdleDribbleSec = 0f;
        }

        void FixedUpdate()
        {
            var p = GameConfig.I.player;
            Vector3 v = Body.linearVelocity;

            // Ground probe.
            float reach = p.capsuleHalfHeight + p.capsuleRadius + p.groundProbeExtra;
            bool wasGrounded = IsGrounded;
            IsGrounded = Physics.SphereCast(Body.position, p.capsuleRadius * 0.6f, Vector3.down,
                out _, reach - p.capsuleRadius * 0.6f, ~0, QueryTriggerInteraction.Ignore);
            if (!wasGrounded && IsGrounded && -v.y >= p.landedEventMinSpeed)
                GameEvents.EmitLanded(-v.y);

            // Wish direction from yaw.
            float fwd = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            float side = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            Vector3 wish = Quaternion.Euler(0f, Yaw, 0f) * new Vector3(side, 0f, fwd);
            if (wish.sqrMagnitude > 1f) wish.Normalize();

            bool sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            float speed = sprint ? p.sprintSpeed : p.walkSpeed;
            float accel = (IsGrounded ? p.groundAccel : p.airAccel) * Time.fixedDeltaTime;
            float nvx = Mathf.MoveTowards(v.x, wish.x * speed, accel);
            float nvz = Mathf.MoveTowards(v.z, wish.z * speed, accel);
            float nvy = v.y;
            if (IsGrounded && Input.GetKey(KeyCode.Space) && v.y <= 0.1f) nvy = p.jumpSpeed;
            Body.linearVelocity = new Vector3(nvx, nvy, nvz);

            HorizontalSpeed = Mathf.Sqrt(nvx * nvx + nvz * nvz);
            if (IsGrounded && HorizontalSpeed > GameConfig.I.arms.movingSpeedThreshold)
            {
                float prev = StridePhase;
                StridePhase += HorizontalSpeed * Time.fixedDeltaTime / p.strideLength * Mathf.PI * 2f;
                if (Mathf.FloorToInt(prev / Mathf.PI) != Mathf.FloorToInt(StridePhase / Mathf.PI))
                    GameEvents.EmitFootstep(HorizontalSpeed);
            }
        }

        void Update()
        {
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                YawDelta = 0f;
                PitchDelta = 0f;
            }
            else
            {
                var p = GameConfig.I.player;
                YawDelta = Input.GetAxisRaw("Mouse X") * p.mouseSensitivity;
                PitchDelta = -Input.GetAxisRaw("Mouse Y") * p.mouseSensitivity;
                Yaw += YawDelta;
                Pitch = Mathf.Clamp(Pitch + PitchDelta, -p.pitchClampDeg, p.pitchClampDeg);
            }

            Cam.transform.rotation = Quaternion.Euler(Pitch, Yaw, 0f);

            Vector3 eye = _eyeLocal;
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.deltaTime;
                float f = Mathf.Max(0f, _shakeTimer / GameConfig.I.catchCfg.shakeDurationSec);
                eye += (Vector3)(Random.insideUnitCircle * (_shakeStrength * f));
            }
            Cam.transform.localPosition = eye;

            Arms.Tick(Time.deltaTime, this);
        }
    }
}
