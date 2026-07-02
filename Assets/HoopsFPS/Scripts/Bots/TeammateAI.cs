using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// The friendly teammate: kinematic capsule + BotVisual + FSM
    /// (GET_OPEN → CALL → catch → DECIDE → DRIVE/SHOOT/PASS_BACK + CHASE),
    /// same shared shot pipeline, positional shoot/pass decision, and help
    /// defense (ball→rim line) when a listed opponent holds the ball.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public class TeammateAI : MonoBehaviour, IPassTarget
    {
        public PlayerController player;
        public BallController ball;
        public string Id = Actors.Teammate;
        public string[] Opponents = System.Array.Empty<string>();

        enum S { GetOpen, Call, Chase, Decide, Drive, WindupShoot, WindupPass }

        Rigidbody _body;
        BotVisual _visual;
        S _state = S.GetOpen;
        Vector2 _spot;
        Vector3 _vel, _prevPos;
        float _playerHoldTime, _decideTimer, _windupTimer, _grabGuard;
        float _speedH, _facing = 180f, _facingTarget = 180f;
        ReleaseKind? _lastReleaseKind;
        bool _active = true;

        public bool IsActive => _active;
        public Vector3 ChestPosition
        {
            get
            {
                Vector3 t = _body.position;
                return new Vector3(t.x, FeetY(t.y) + GameConfig.I.bot.chestHeight, t.z);
            }
        }
        public Vector3 Velocity => _vel;

        public static TeammateAI Create(PlayerController player, BallController ball)
        {
            var b = GameConfig.I.bot;
            float centerY = b.capsuleHalfHeight + b.capsuleRadius;
            var go = new GameObject("Teammate");
            go.transform.position = new Vector3(b.spawn.x, centerY, b.spawn.y);

            var ai = go.AddComponent<TeammateAI>();
            ai.player = player;
            ai.ball = ball;

            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            ai._body = rb;

            var cap = go.AddComponent<CapsuleCollider>();
            cap.radius = b.capsuleRadius;
            cap.height = 2f * centerY;
            cap.material = new PhysicsMaterial("BotMat")
            {
                dynamicFriction = b.colliderFriction,
                staticFriction = b.colliderFriction,
                bounceCombine = PhysicsMaterialCombine.Average,
            };
            SurfaceMarker.Mark(go, SurfaceKind.Body);

            ai._visual = BotVisual.Create(go.transform, new Color(0.89f, 0.33f, 0.17f));
            ai._visual.Root.localPosition = new Vector3(0f, -centerY, 0f);

            ai._spot = b.spawn;
            ai._prevPos = go.transform.position;

            GameEvents.Missed += ai.OnMissed;
            GameEvents.Released += ai.OnReleased;
            return ai;
        }

        void OnDestroy()
        {
            GameEvents.Missed -= OnMissed;
            GameEvents.Released -= OnReleased;
        }

        void OnMissed(string _) => ConsiderRebound();
        void OnReleased(ReleaseInfo i) => _lastReleaseKind = i.kind;

        public void SetActive(bool active)
        {
            _active = active;
            _visual.Root.gameObject.SetActive(active);
            GetComponent<CapsuleCollider>().enabled = active;
        }

        public void ResetToSpawn()
        {
            var b = GameConfig.I.bot;
            float centerY = b.capsuleHalfHeight + b.capsuleRadius;
            _body.position = new Vector3(b.spawn.x, centerY, b.spawn.y);
            transform.position = _body.position;
            _prevPos = _body.position;
            _spot = b.spawn;
            _state = S.GetOpen;
            _playerHoldTime = 0f;
            _grabGuard = 0f;
            _lastReleaseKind = null;
            _speedH = 0f;
            _visual.SetPose(BotPose.Idle);
        }

        void FixedUpdate()
        {
            if (!_active) return;
            float dt = Time.fixedDeltaTime;
            var b = GameConfig.I.bot;
            Vector3 t = _body.position;
            _vel = (t - _prevPos) / dt;
            _vel.y = 0f;
            _prevPos = t;
            if (_grabGuard > 0f) _grabGuard -= dt;

            _playerHoldTime = ball.Holder == Actors.Player ? _playerHoldTime + dt : 0f;

            // Facing integrates on the fixed step (held-ball placement uses it).
            float dFace = Mathf.DeltaAngle(_facing, _facingTarget);
            _facing += dFace * Mathf.Min(1f, dt * b.faceLerpRate);

            // Stale-possession recovery before any override path.
            if ((_state == S.Decide || _state == S.Drive || _state == S.WindupShoot || _state == S.WindupPass)
                && ball.Holder != Id)
            {
                PickNewSpot();
                _state = S.GetOpen;
                if (HudState.Possession == Id) HudState.Possession = null;
            }

            // Help defense when a listed opponent carries.
            string holderNow = ball.Holder;
            if (holderNow != null && System.Array.IndexOf(Opponents, holderNow) >= 0)
            {
                DefendTick(t, dt);
                return;
            }

            // Assisted catch — passes only.
            if (ball.Holder != Id && ball.State == BallState.InFlight &&
                _lastReleaseKind == ReleaseKind.Pass && _grabGuard <= 0f)
            {
                if (Vector3.Distance(ball.transform.position, ChestPosition) <= b.catchRadius &&
                    ball.TryGrab(Id))
                {
                    EnterDecide();
                }
            }

            switch (_state)
            {
                case S.GetOpen:
                {
                    bool arrived = MoveToward(t, _spot, dt);
                    _visual.SetPose(arrived ? BotPose.Idle : BotPose.Jog);
                    if (arrived) FaceToward(player.PhysicsPosition, t);
                    if (_playerHoldTime >= b.callDelaySec)
                    {
                        _state = S.Call;
                        _speedH = 0f;
                        _visual.SetPose(BotPose.Call);
                        GameEvents.EmitCallForBall();
                        break;
                    }
                    if (ball.State == BallState.Free && ball.Holder == null)
                    {
                        Vector3 bp = ball.transform.position;
                        Vector3 pp = player.PhysicsPosition;
                        float botDist = Flat(bp, t);
                        float playerDist = Flat(bp, pp);
                        if (botDist + b.chaseBias < playerDist) _state = S.Chase;
                    }
                    break;
                }
                case S.Call:
                {
                    FaceToward(player.PhysicsPosition, t);
                    if (ball.Holder != Actors.Player)
                    {
                        _state = S.GetOpen;
                        _visual.SetPose(BotPose.Idle);
                    }
                    break;
                }
                case S.Chase:
                {
                    if (ball.Holder == Actors.Player)
                    {
                        PickNewSpot();
                        _state = S.GetOpen;
                        break;
                    }
                    Vector2 dest = ChaseDest();
                    MoveToward(t, dest, dt);
                    _visual.SetPose(BotPose.Jog);
                    if (ball.State == BallState.Free &&
                        Flat(ball.transform.position, t) <= b.grabRadius && ball.TryGrab(Id))
                    {
                        EnterDecide();
                    }
                    break;
                }
                case S.Decide:
                {
                    HoldBallAtChest(t);
                    FaceToward(ShotMath.RimCenter, t);
                    _decideTimer -= dt;
                    if (_decideTimer <= 0f) Decide(t);
                    break;
                }
                case S.Drive:
                {
                    HoldBallAtChest(t);
                    _visual.SetPose(BotPose.Hold);
                    if (MoveToward(t, _spot, dt)) Decide(t);
                    break;
                }
                case S.WindupShoot:
                {
                    FaceToward(ShotMath.RimCenter, t);
                    _windupTimer -= dt;
                    LiftBallForShot(t, 1f - Mathf.Max(0f, _windupTimer / b.shootWindupSec));
                    if (_windupTimer <= 0f) Shoot(t);
                    break;
                }
                case S.WindupPass:
                {
                    _windupTimer -= dt;
                    HoldBallAtChest(t);
                    FaceToward(player.PhysicsPosition, t);
                    if (_windupTimer <= 0f) PassBack(t);
                    break;
                }
            }
        }

        void Update()
        {
            _visual.Root.localRotation = Quaternion.Euler(0f, _facing, 0f);
            _visual.Tick(Time.deltaTime, _speedH);
        }

        void DefendTick(Vector3 t, float dt)
        {
            Vector3 bp = ball.transform.position;
            Vector3 rim = ShotMath.RimCenter;
            Vector2 dir = new Vector2(rim.x - bp.x, rim.z - bp.z);
            if (dir.sqrMagnitude < 1e-6f) dir = Vector2.up;
            dir.Normalize();
            var c = GameConfig.I.court;
            var d = GameConfig.I.defender;
            var dest = new Vector2(
                Mathf.Clamp(bp.x + dir.x * d.guardOffset, -c.width / 2f + 0.5f, c.width / 2f - 0.5f),
                Mathf.Clamp(bp.z + dir.y * d.guardOffset, d.minGuardZ, c.length - 0.5f));
            bool arrived = MoveToward(t, dest, dt);
            _visual.SetPose(arrived ? BotPose.Idle : BotPose.Jog);
            FaceToward(bp, t);
        }

        void EnterDecide()
        {
            _state = S.Decide;
            _decideTimer = GameConfig.I.bot.decideDelaySec;
            _speedH = 0f;
            _visual.SetPose(BotPose.Hold);
            HudState.Possession = Id;
        }

        void Decide(Vector3 t)
        {
            var b = GameConfig.I.bot;
            float rimZ = GameConfig.I.hoop.rimCenterZ;
            float dBot = Mathf.Sqrt(t.x * t.x + Sq(t.z - rimZ));
            Vector3 pp = player.PhysicsPosition;
            float dPlayer = Mathf.Sqrt(pp.x * pp.x + Sq(pp.z - rimZ));

            if (dPlayer + b.passBias < dBot)
            {
                _state = S.WindupPass;
                _windupTimer = b.passWindupSec;
                _visual.SetPose(BotPose.Hold);
                return;
            }
            bool canShoot = dBot <= b.shootMaxDist && dBot >= b.minShootDist && t.z >= b.minShootZ;
            if (canShoot)
            {
                _state = S.WindupShoot;
                _windupTimer = b.shootWindupSec;
                _visual.SetPose(BotPose.Shoot);
                FaceToward(ShotMath.RimCenter, t);
                return;
            }
            // Drive to the nearest legal spot, then re-decide (which shoots).
            Vector2 best = b.spots[0];
            float bestD = float.MaxValue;
            foreach (var s in b.spots)
            {
                float d = Sq(s.x - t.x) + Sq(s.y - t.z);
                if (d < bestD) { bestD = d; best = s; }
            }
            _spot = best;
            _state = S.Drive;
        }

        void Shoot(Vector3 t)
        {
            var b = GameConfig.I.bot;
            Vector3 release = ball.transform.position; // solve where the ball IS
            float dRim = Mathf.Sqrt(t.x * t.x + Sq(t.z - GameConfig.I.hoop.rimCenterZ));
            float dN = Mathf.Min(1f, dRim / GameConfig.I.court.threePointRadius);
            float pMake = Mathf.Lerp(b.makeProbNear, b.makeProbFar, dN);
            float e = Random.value < pMake
                ? 0f
                : (Random.value < 0.5f ? -1f : 1f) * Random.Range(b.missErrorMin, b.missErrorMax);
            var shot = ShotMath.Compute(release, e);
            ball.Launch(shot.velocity, shot.spin, ReleaseKind.Shot, Id, shot.flightTime,
                new Vector3(t.x, FeetY(t.y), t.z));
            AfterRelease();
        }

        void PassBack(Vector3 t)
        {
            var p = GameConfig.I.pass;
            Vector3 from = ball.transform.position;
            Vector3 chest = player.PhysicsPosition + Vector3.up * p.receiverChestOffset;

            var sol = PassController.PassSolve(from, chest);
            if (sol.flightTime > 0f)
            {
                Vector3 lead = player.LinearVelocity * (sol.flightTime * p.leadFactor);
                sol = PassController.PassSolve(from, chest + new Vector3(lead.x, 0f, lead.z));
            }
            Vector3 dirH = chest - t;
            dirH.y = 0f;
            dirH = dirH.sqrMagnitude > 1e-6f ? dirH.normalized : Vector3.forward;
            Vector3 vel = sol.velocity == Vector3.zero
                ? dirH * p.fallbackSpeed + Vector3.up * p.fallbackUp
                : sol.velocity;
            ball.Launch(vel, new Vector3(-dirH.z, 0f, dirH.x) * p.backspinRadPerSec,
                ReleaseKind.Pass, Id, sol.flightTime);
            GameEvents.EmitPassIncoming(Actors.Player, sol.flightTime);
            AfterRelease();
        }

        void AfterRelease()
        {
            HudState.Possession = null;
            _grabGuard = GameConfig.I.bot.grabGuardSec;
            PickNewSpot();
            _state = S.GetOpen;
            _visual.SetPose(BotPose.Jog);
        }

        void ConsiderRebound()
        {
            if (!_active) return;
            Vector3 bp = ball.transform.position;
            float botDist = Flat(bp, _body.position);
            float playerDist = Flat(bp, player.PhysicsPosition);
            if (botDist <= playerDist) _state = S.Chase;
        }

        Vector2 ChaseDest()
        {
            Vector3 bp = ball.transform.position;
            if (ball.State != BallState.InFlight) return new Vector2(bp.x, bp.z);
            Vector3 v = ball.Body.linearVelocity;
            float g = GameConfig.I.Gravity;
            float h = Mathf.Max(0f, bp.y - GameConfig.I.ball.radius);
            float tLand = (v.y + Mathf.Sqrt(v.y * v.y + 2f * g * h)) / g;
            var c = GameConfig.I.court;
            return new Vector2(
                Mathf.Clamp(bp.x + v.x * tLand, -c.width / 2f, c.width / 2f),
                Mathf.Clamp(bp.z + v.z * tLand, 0f, c.length));
        }

        bool MoveToward(Vector3 t, Vector2 dest, float dt)
        {
            var b = GameConfig.I.bot;
            float dx = dest.x - t.x, dz = dest.y - t.z;
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            if (dist <= b.arriveRadius) { _speedH = 0f; return true; }

            float step = Mathf.Min(b.jogSpeed * dt, dist);
            float nx = t.x + dx / dist * step;
            float nz = t.z + dz / dist * step;

            Vector3 pp = player.PhysicsPosition;
            if (Mathf.Sqrt(Sq(nx - pp.x) + Sq(nz - pp.z)) < b.keepDistance)
            {
                _speedH = 0f;
                return true; // close enough — never shove the player
            }

            bool wasStill = _speedH < 0.1f;
            _body.MovePosition(new Vector3(nx, t.y, nz));
            _speedH = step / dt;
            // Unity yaw: forward (sin, cos) -> heading = atan2(dx, dz).
            _facingTarget = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
            if (wasStill) _facing = _facingTarget; // snap-turn from standstill
            return false;
        }

        void HoldBallAtChest(Vector3 t)
        {
            if (ball.Holder != Id) return;
            var b = GameConfig.I.bot;
            Vector3 fwd = Quaternion.Euler(0f, _facing, 0f) * Vector3.forward;
            ball.SetHeldPosition(new Vector3(t.x, FeetY(t.y) + b.chestHeight, t.z) + fwd * b.holdForward);
        }

        void LiftBallForShot(Vector3 t, float k)
        {
            if (ball.Holder != Id) return;
            var b = GameConfig.I.bot;
            Vector3 fwd = Quaternion.Euler(0f, _facing, 0f) * Vector3.forward;
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));
            float y = Mathf.Lerp(FeetY(t.y) + b.chestHeight, FeetY(t.y) + b.shootReleaseHeight, s);
            float f = b.holdForward - b.shootPullback * s;
            ball.SetHeldPosition(new Vector3(t.x + fwd.x * f, y, t.z + fwd.z * f));
        }

        void PickNewSpot()
        {
            var spots = GameConfig.I.bot.spots;
            _spot = spots[Random.Range(0, spots.Length)];
        }

        void FaceToward(Vector3 worldPoint, Vector3 t) =>
            _facingTarget = Mathf.Atan2(worldPoint.x - t.x, worldPoint.z - t.z) * Mathf.Rad2Deg;

        float FeetY(float centerY) =>
            centerY - (GameConfig.I.bot.capsuleHalfHeight + GameConfig.I.bot.capsuleRadius);

        static float Flat(Vector3 a, Vector3 b) =>
            Mathf.Sqrt(Sq(a.x - b.x) + Sq(a.z - b.z));

        static float Sq(float v) => v * v;
    }
}
