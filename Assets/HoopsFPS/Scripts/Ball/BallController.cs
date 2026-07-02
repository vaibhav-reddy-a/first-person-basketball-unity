using UnityEngine;

namespace HoopsFPS
{
    public enum BallState { Free, Held, InFlight }

    /// <summary>
    /// The one ball. Owns its state machine and the grab/launch/knock-loose
    /// API every other system uses. Rigidbody with continuous-dynamic CCD
    /// (the rim tube is 4.2cm; a fast ball moves ~17cm per fixed step).
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class BallController : MonoBehaviour
    {
        public BallState State { get; private set; } = BallState.Free;
        public string Holder { get; private set; }
        public Rigidbody Body { get; private set; }

        string _lastLauncher;
        float _grabGrace;
        float _bounceCooldown;
        float _respawnTimer = -1f;
        Vector3 _heldTarget;
        bool _hasHeldTarget;
        SphereCollider _collider;

        public static BallController Create()
        {
            var cfg = GameConfig.I.ball;
            var go = new GameObject("Ball");
            go.transform.position = cfg.spawn;

            var ball = go.AddComponent<BallController>();
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = cfg.mass;
            rb.linearDamping = cfg.linearDamping;
            rb.angularDamping = cfg.angularDamping;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.maxAngularVelocity = 50f;
            ball.Body = rb;

            var col = go.AddComponent<SphereCollider>();
            col.radius = cfg.radius;
            var mat = new PhysicsMaterial("BallMat")
            {
                bounciness = cfg.bounciness,
                dynamicFriction = cfg.friction,
                staticFriction = cfg.friction,
                bounceCombine = PhysicsMaterialCombine.Average,
                frictionCombine = PhysicsMaterialCombine.Average,
            };
            col.material = mat;
            ball._collider = col;

            // Visual tiering: a downloaded ball model at
            // Resources/HoopsFPS/BallModel replaces the procedural sphere
            // (auto-scaled to the collider diameter); otherwise the generated
            // pebbled+seamed texture ships complete.
            var modelPrefab = Resources.Load<GameObject>("HoopsFPS/BallModel");
            if (modelPrefab != null)
            {
                var model = Instantiate(modelPrefab, go.transform, false);
                model.name = "BallVisual";
                foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
                var rends = model.GetComponentsInChildren<Renderer>();
                if (rends.Length > 0)
                {
                    var bounds = rends[0].bounds;
                    foreach (var r in rends) bounds.Encapsulate(r.bounds);
                    float biggest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                    if (biggest > 1e-4f)
                        model.transform.localScale *= cfg.radius * 2f / biggest;
                }
            }
            else
            {
                var vis = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                vis.name = "BallVisual";
                Destroy(vis.GetComponent<Collider>());
                vis.transform.SetParent(go.transform, false);
                vis.transform.localScale = Vector3.one * (cfg.radius * 2f);
                var rend = vis.GetComponent<MeshRenderer>();
                rend.sharedMaterial = ProceduralAssets.TexturedMat(ProceduralAssets.BasketballTexture(), 0.35f);
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }

            return ball;
        }

        void FixedUpdate()
        {
            if (_bounceCooldown > 0f) _bounceCooldown -= Time.fixedDeltaTime;
            if (_grabGrace > 0f) _grabGrace -= Time.fixedDeltaTime;

            if (_respawnTimer >= 0f)
            {
                _respawnTimer -= Time.fixedDeltaTime;
                if (_respawnTimer < 0f) ResetTo(GameConfig.I.oob.respawn);
            }

            if (State == BallState.Held && _hasHeldTarget)
            {
                Body.MovePosition(_heldTarget);
            }
        }

        public bool TryGrab(string holder)
        {
            if (State == BallState.Held) return false;
            if (holder == _lastLauncher && _grabGrace > 0f) return false;
            State = BallState.Held;
            Holder = holder;
            _respawnTimer = -1f;
            Body.isKinematic = true;
            // Held kinematic ball must not shove dynamic bodies.
            _collider.isTrigger = true;
            _hasHeldTarget = false;
            GameEvents.EmitGrabbed(holder);
            return true;
        }

        public void SetHeldPosition(Vector3 pos)
        {
            if (State != BallState.Held) return;
            _heldTarget = pos;
            _hasHeldTarget = true;
        }

        public void Launch(Vector3 vel, Vector3 spin, ReleaseKind kind, string by,
            float flightTime = 0f, Vector3? shooterPosition = null)
        {
            ReleaseToDynamic();
            State = BallState.InFlight;
            Holder = null;
            _lastLauncher = by;
            _grabGrace = GameConfig.I.ball.selfGrabGraceSec;
            Body.linearVelocity = vel;
            Body.angularVelocity = spin;
            GameEvents.EmitReleased(new ReleaseInfo
            {
                kind = kind,
                by = by,
                flightTime = flightTime,
                releasePosition = transform.position,
                shooterPosition = shooterPosition ?? Vector3.zero,
                hasShooterPosition = shooterPosition.HasValue,
            });
        }

        public bool KnockLoose(string by, Vector3 vel)
        {
            if (State != BallState.Held || Holder == null || Holder == by) return false;
            string from = Holder;
            ReleaseToDynamic();
            State = BallState.Free;
            Holder = null;
            // The victim is closest — grace keeps them from re-securing instantly.
            _lastLauncher = from;
            _grabGrace = GameConfig.I.ball.selfGrabGraceSec;
            Body.linearVelocity = vel;
            Body.angularVelocity = Vector3.zero;
            GameEvents.EmitStolen(from, by);
            return true;
        }

        public void ResetTo(Vector3 pos)
        {
            ReleaseToDynamic();
            State = BallState.Free;
            Holder = null;
            _respawnTimer = -1f;
            Body.position = pos;
            transform.position = pos;
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            GameEvents.EmitRespawned(pos);
        }

        public void ScheduleOobRespawn()
        {
            if (_respawnTimer < 0f && State != BallState.Held)
                _respawnTimer = GameConfig.I.oob.respawnDelaySec;
        }

        void ReleaseToDynamic()
        {
            Body.isKinematic = false;
            _collider.isTrigger = false;
            _hasHeldTarget = false;
        }

        void OnCollisionEnter(Collision c)
        {
            // Marker components instead of tags/layers: zero editor setup.
            var marker = c.collider.GetComponentInParent<SurfaceMarker>();
            if (marker == null) return;
            SurfaceKind surface = marker.kind;

            if (surface == SurfaceKind.Floor && State == BallState.InFlight)
                State = BallState.Free;

            // Swish tracking is ungated (ScoringSensors listens to rim/board
            // contacts directly); the audio event is gated to avoid spam.
            if (surface == SurfaceKind.Rim || surface == SurfaceKind.Backboard)
                ScoringSensors.NotifyRimOrBoardTouch();

            if (_bounceCooldown <= 0f)
            {
                float speed = c.relativeVelocity.magnitude;
                if (surface == SurfaceKind.Floor) speed = Mathf.Abs(c.relativeVelocity.y);
                if (speed >= GameConfig.I.ball.bounceEventMinSpeed)
                {
                    GameEvents.EmitBounce(speed, surface);
                    _bounceCooldown = GameConfig.I.ball.bounceEventCooldown;
                }
            }
        }
    }
}
