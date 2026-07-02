using UnityEngine;

namespace HoopsFPS
{
    public enum DefenderRole { Defense, Offense, Support }

    /// <summary>
    /// Defender: ball-aware defense (press the carrier when marking them —
    /// that's what brings the ball into poke reach — sag off-ball, hold the
    /// ball→rim line on flights), active hands (pokes with the stationary-
    /// dribble danger ramp), shot contest pressure, and a full offense
    /// (fetch → drive with stall re-routes → windup → shoot via the shared
    /// pipeline) plus a Support spacing role for 2v2.
    /// </summary>
    [DefaultExecutionOrder(-25)]
    public class DefenderAI : MonoBehaviour
    {
        public PlayerController player;
        public TeammateAI teammate;
        public BallController ball;
        public string Id = Actors.Def1;
        public string MarkId = Actors.Player;

        enum OffPhase { Fetch, Attack, Windup }

        Rigidbody _body;
        BotVisual _visual;
        DefenderRole _role = DefenderRole.Defense;
        bool _competitive;
        bool _active;
        OffPhase _offPhase = OffPhase.Fetch;
        Vector2 _attackSpot;
        float _blockTimer, _windupTimer, _pokeTimer, _pokeFlash, _contest;
        float _speedH, _facing, _facingTarget;

        public float ContestLevel => _active ? _contest : 0f;

        public static DefenderAI Create(PlayerController player, TeammateAI teammate,
            BallController ball, string id, string markId)
        {
            var b = GameConfig.I.bot;
            var d = GameConfig.I.defender;
            float centerY = b.capsuleHalfHeight + b.capsuleRadius;
            var go = new GameObject("Defender_" + id);
            go.transform.position = new Vector3(d.spawn.x, centerY, d.spawn.y);

            var ai = go.AddComponent<DefenderAI>();
            ai.player = player;
            ai.teammate = teammate;
            ai.ball = ball;
            ai.Id = id;
            ai.MarkId = markId;

            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            ai._body = rb;

            var cap = go.AddComponent<CapsuleCollider>();
            cap.radius = b.capsuleRadius;
            cap.height = 2f * centerY;
            cap.material = new PhysicsMaterial("DefMat")
            {
                dynamicFriction = b.colliderFriction,
                staticFriction = b.colliderFriction,
                bounceCombine = PhysicsMaterialCombine.Average,
            };
            SurfaceMarker.Mark(go, SurfaceKind.Body);

            ai._visual = BotVisual.Create(go.transform, d.jersey);
            ai._visual.Root.localPosition = new Vector3(0f, -centerY, 0f);
            ai.SetActive(false);
            return ai;
        }

        public void SetActive(bool active)
        {
            _active = active;
            _visual.Root.gameObject.SetActive(active);
            GetComponent<CapsuleCollider>().enabled = active;
        }

        public void SetCompetitive(bool competitive) => _competitive = competitive;

        public void SetRole(DefenderRole role)
        {
            if (_role == role) return;
            _role = role;
            _blockTimer = 0f;
            _contest = 0f;
            _visual.SetPose(BotPose.Idle);
            if (role == DefenderRole.Offense && ball.Holder == Id)
            {
                PickAttackSpot();
                _offPhase = OffPhase.Attack;
            }
            else
            {
                _offPhase = OffPhase.Fetch;
            }
            if (role == DefenderRole.Support) PickAttackSpot();
        }

        public void ResetToSpawn()
        {
            var b = GameConfig.I.bot;
            var d = GameConfig.I.defender;
            float centerY = b.capsuleHalfHeight + b.capsuleRadius;
            _body.position = new Vector3(d.spawn.x, centerY, d.spawn.y);
            transform.position = _body.position;
            _contest = 0f;
            _speedH = 0f;
            _visual.SetPose(BotPose.Idle);
        }

        void FixedUpdate()
        {
            if (!_active) return;
            float dt = Time.fixedDeltaTime;
            Vector3 t = _body.position;

            if (_role == DefenderRole.Defense) DefenseTick(t, dt);
            else if (_role == DefenderRole.Offense) OffenseTick(t, dt);
            else SupportTick(t, dt);

            float dFace = Mathf.DeltaAngle(_facing, _facingTarget);
            _facing += dFace * Mathf.Min(1f, dt * GameConfig.I.bot.faceLerpRate);
        }

        void Update()
        {
            if (!_active) return;
            _visual.Root.localRotation = Quaternion.Euler(0f, _facing, 0f);
            _visual.Tick(Time.deltaTime, _speedH);
        }

        Vector3 MarkPosition() =>
            MarkId == Actors.Player ? player.PhysicsPosition : teammate.ChestPosition;

        void DefenseTick(Vector3 t, float dt)
        {
            var d = GameConfig.I.defender;
            Vector3 bp = ball.transform.position;

            // Match play: a loose ball is a rebound battle.
            if (_competitive && ball.State == BallState.Free && ball.Holder == null)
            {
                StepToward(t, new Vector2(bp.x, bp.z), dt, 0.2f);
                _visual.SetPose(_speedH > 0.3f ? BotPose.Jog : BotPose.Idle);
                if (Flat(bp, t) <= GameConfig.I.bot.grabRadius) ball.TryGrab(Id);
                // ball:grabbed flips our role via the match rules.
                return;
            }

            // Positioning: press my mark's ball; sag vs others; line on flights.
            float rimZ = GameConfig.I.hoop.rimCenterZ;
            string holder = ball.Holder;
            Vector2 target;
            if (holder != null && holder == MarkId)
            {
                target = new Vector2(bp.x, bp.z);
            }
            else if (holder != null && holder != Id)
            {
                Vector3 mp = MarkPosition();
                Vector2 g = Toward(new Vector2(mp.x, mp.z), new Vector2(0f, rimZ));
                target = new Vector2(mp.x, mp.z) + g * d.guardOffset;
            }
            else
            {
                Vector2 g = Toward(new Vector2(bp.x, bp.z), new Vector2(0f, rimZ));
                target = new Vector2(bp.x, bp.z) + g * d.guardOffset;
            }
            var c = GameConfig.I.court;
            target.x = Mathf.Clamp(target.x, -c.width / 2f + 0.5f, c.width / 2f - 0.5f);
            target.y = Mathf.Clamp(target.y, d.minGuardZ, c.length - 0.5f);
            StepToward(t, target, dt, 0.15f);

            FaceToward(bp, t);

            // Contest pressure.
            float ballDist = Flat(bp, t);
            bool contesting = holder != null && ballDist <= d.contestRadius;
            float want = contesting ? 1f - ballDist / d.contestRadius : 0f;
            _contest += (want - _contest) * Mathf.Min(1f, dt * 8f);

            // Active hands: jab at a low/dribbled ball in horizontal reach.
            var s = GameConfig.I.steal;
            if (_pokeFlash > 0f) _pokeFlash -= dt;
            if (holder != null && holder == MarkId && bp.y <= s.defenderMaxBallY && ballDist <= s.reach)
            {
                _pokeTimer += dt;
                if (_pokeTimer >= s.defenderIntervalSec)
                {
                    _pokeTimer = 0f;
                    _pokeFlash = 0.25f;
                    float idle = holder == Actors.Player ? player.IdleDribbleSec : 0f;
                    float chance = Mathf.Min(s.idleChanceMax, s.defenderChance + idle * s.idleRampPerSec);
                    if (Random.value < chance)
                    {
                        Vector2 dir = Toward(new Vector2(bp.x, bp.z), new Vector2(t.x, t.z));
                        ball.KnockLoose(Id, new Vector3(dir.x, 0f, dir.y) * s.pokeSpeed + Vector3.up * s.pokeUp);
                    }
                }
            }
            else
            {
                _pokeTimer = 0f;
            }

            _visual.SetPose(contesting
                ? (_pokeFlash > 0f ? BotPose.Catch : BotPose.Call)
                : _speedH > 0.3f ? BotPose.Jog : BotPose.Idle);
        }

        void SupportTick(Vector3 t, float dt)
        {
            _contest = 0f;
            bool moving = !StepToward(t, _attackSpot, dt, GameConfig.I.bot.arriveRadius);
            if (!moving)
            {
                Vector3 bp = ball.transform.position;
                FaceToward(bp, t);
            }
            _visual.SetPose(_speedH > 0.3f ? BotPose.Jog : BotPose.Idle);
        }

        void OffenseTick(Vector3 t, float dt)
        {
            _contest = 0f;
            var b = GameConfig.I.bot;

            if (ball.Holder != Id)
            {
                _offPhase = OffPhase.Fetch;
                Vector3 bp = ball.transform.position;
                if (ball.State == BallState.Held)
                {
                    _speedH = 0f;
                    _visual.SetPose(BotPose.Idle);
                    return; // match rules flip our role shortly
                }
                StepToward(t, new Vector2(bp.x, bp.z), dt, 0.2f);
                _visual.SetPose(_speedH > 0.3f ? BotPose.Jog : BotPose.Idle);
                if (ball.State == BallState.Free && Flat(bp, t) <= b.grabRadius && ball.TryGrab(Id))
                {
                    PickAttackSpot();
                    _offPhase = OffPhase.Attack;
                    _visual.SetPose(BotPose.Hold);
                }
                return;
            }

            if (_offPhase == OffPhase.Fetch)
            {
                PickAttackSpot();
                _offPhase = OffPhase.Attack;
            }

            if (_offPhase == OffPhase.Windup)
            {
                FaceToward(ShotMath.RimCenter, t);
                _windupTimer -= dt;
                LiftBallForShot(t, 1f - Mathf.Max(0f, _windupTimer / b.shootWindupSec));
                if (_windupTimer <= 0f) Shoot(t);
                return;
            }

            // Attack: drive; if the player walls us off, re-route.
            HoldBallAtChest(t);
            _visual.SetPose(BotPose.Hold);
            bool arrived = StepToward(t, _attackSpot, dt, b.arriveRadius);
            bool blocked = !arrived && _speedH < 0.05f;
            if (arrived)
            {
                _offPhase = OffPhase.Windup;
                _windupTimer = b.shootWindupSec;
                _visual.SetPose(BotPose.Shoot);
                FaceToward(ShotMath.RimCenter, t);
            }
            else if (blocked)
            {
                _blockTimer += dt;
                if (_blockTimer >= GameConfig.I.defender.stallSec)
                {
                    PickAttackSpot();
                    _blockTimer = 0f;
                }
            }
            else
            {
                _blockTimer = 0f;
            }
        }

        void Shoot(Vector3 t)
        {
            var b = GameConfig.I.bot;
            Vector3 release = ball.transform.position;
            float dRim = Mathf.Sqrt(t.x * t.x + Sq(t.z - GameConfig.I.hoop.rimCenterZ));
            float dN = Mathf.Min(1f, dRim / GameConfig.I.court.threePointRadius);
            float pMake = Mathf.Lerp(b.makeProbNear, b.makeProbFar, dN);
            float e = Random.value < pMake
                ? 0f
                : (Random.value < 0.5f ? -1f : 1f) * Random.Range(b.missErrorMin, b.missErrorMax);
            var shot = ShotMath.Compute(release, e);
            ball.Launch(shot.velocity, shot.spin, ReleaseKind.Shot, Id, shot.flightTime,
                new Vector3(t.x, t.y - (b.capsuleHalfHeight + b.capsuleRadius), t.z));
            _offPhase = OffPhase.Fetch;
            _visual.SetPose(BotPose.Idle);
        }

        void HoldBallAtChest(Vector3 t)
        {
            if (ball.Holder != Id) return;
            var b = GameConfig.I.bot;
            Vector3 fwd = Quaternion.Euler(0f, _facing, 0f) * Vector3.forward;
            float feetY = t.y - (b.capsuleHalfHeight + b.capsuleRadius);
            ball.SetHeldPosition(new Vector3(t.x, feetY + b.chestHeight, t.z) + fwd * b.holdForward);
        }

        void LiftBallForShot(Vector3 t, float k)
        {
            if (ball.Holder != Id) return;
            var b = GameConfig.I.bot;
            Vector3 fwd = Quaternion.Euler(0f, _facing, 0f) * Vector3.forward;
            float feetY = t.y - (b.capsuleHalfHeight + b.capsuleRadius);
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));
            float y = Mathf.Lerp(feetY + b.chestHeight, feetY + b.shootReleaseHeight, s);
            float f = b.holdForward - b.shootPullback * s;
            ball.SetHeldPosition(new Vector3(t.x + fwd.x * f, y, t.z + fwd.z * f));
        }

        void PickAttackSpot()
        {
            var spots = GameConfig.I.bot.spots;
            _attackSpot = spots[Random.Range(0, spots.Length)];
        }

        bool StepToward(Vector3 t, Vector2 dest, float dt, float arriveRadius)
        {
            var d = GameConfig.I.defender;
            float dx = dest.x - t.x, dz = dest.y - t.z;
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            if (dist <= arriveRadius) { _speedH = 0f; return true; }

            float step = Mathf.Min(d.speed * dt, dist);
            float nx = t.x + dx / dist * step;
            float nz = t.z + dz / dist * step;

            Vector3 pp = player.PhysicsPosition;
            bool blocked = Mathf.Sqrt(Sq(nx - pp.x) + Sq(nz - pp.z)) < d.keepDistance;
            if (!blocked && teammate != null && teammate.IsActive)
            {
                Vector3 mp = teammate.ChestPosition;
                blocked = Mathf.Sqrt(Sq(nx - mp.x) + Sq(nz - mp.z)) < d.keepDistance;
            }
            if (blocked) { _speedH = 0f; return false; }

            bool wasStill = _speedH < 0.1f;
            _body.MovePosition(new Vector3(nx, t.y, nz));
            _speedH = step / dt;
            _facingTarget = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
            if (wasStill) _facing = _facingTarget;
            return false;
        }

        void FaceToward(Vector3 worldPoint, Vector3 t) =>
            _facingTarget = Mathf.Atan2(worldPoint.x - t.x, worldPoint.z - t.z) * Mathf.Rad2Deg;

        static Vector2 Toward(Vector2 from, Vector2 to)
        {
            Vector2 d = to - from;
            return d.sqrMagnitude < 1e-6f ? Vector2.up : d.normalized;
        }

        static float Flat(Vector3 a, Vector3 b) => Mathf.Sqrt(Sq(a.x - b.x) + Sq(a.z - b.z));
        static float Sq(float v) => v * v;
    }
}
