using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// Catch volume + active hands: a generous sphere in front of the camera
    /// auto-catches airborne balls; facing a carried ball within reach runs
    /// the steal dwell (3-second rule); airborne + high ball = instant
    /// jump-block deflection. Also owns the B-key practice lob spawner.
    /// </summary>
    [DefaultExecutionOrder(-35)]
    public class CatchController : MonoBehaviour
    {
        public PlayerController player;
        public BallController ball;

        float _stealDwell;
        bool _pB; // latched in Update; GetKeyDown drops in FixedUpdate

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.B)) _pB = true;
        }

        void FixedUpdate()
        {
            if (_pB) { _pB = false; SpawnLob(); }

            var cfg = GameConfig.I.catchCfg;
            var arms = player.Arms;

            if (ball.State != BallState.InFlight)
            {
                if (ball.State == BallState.Held && ball.Holder != Actors.Player)
                {
                    TickSteal();
                    return;
                }
                _stealDwell = 0f;
                if (arms.State == PoseName.ReadyToCatch) arms.SetState(PoseName.Idle);
                return;
            }
            _stealDwell = 0f;

            var cam = player.Cam.transform;
            Vector3 center = cam.position + cam.forward * cfg.ahead + Vector3.up * cfg.heightOffset;
            Vector3 toCenter = center - ball.transform.position;
            float dist = toCenter.magnitude;
            bool approaching = Vector3.Dot(ball.Body.linearVelocity, toCenter) > 0f;

            if (dist <= cfg.radius && ball.TryGrab(Actors.Player))
            {
                arms.PlayClip(PoseName.Catching);
                player.AddShake(cfg.shakeAmp);
                return;
            }

            if (dist <= cfg.readyRadius && approaching)
            {
                if (arms.State == PoseName.Idle || arms.State == PoseName.Moving)
                    arms.SetState(PoseName.ReadyToCatch);
            }
            else if (arms.State == PoseName.ReadyToCatch)
            {
                arms.SetState(PoseName.Idle);
            }
        }

        void TickSteal()
        {
            var s = GameConfig.I.steal;
            var arms = player.Arms;
            var cam = player.Cam.transform;
            Vector3 ballPos = ball.transform.position;

            Vector3 to = ballPos - cam.position;
            float dist = to.magnitude;
            float facing = dist > 1e-4f ? Vector3.Dot(to / dist, cam.forward) : 0f;
            bool inZone = dist <= s.reach && facing >= s.playerFacingCos;

            // Jump-block: airborne hand on a high ball = instant deflection.
            if (inZone && !player.IsGrounded && ballPos.y >= s.blockMinBallY)
            {
                _stealDwell = 0f;
                Vector3 away = HorizontalDir(cam.position - ballPos);
                ball.KnockLoose(Actors.Player, away * s.pokeSpeed + Vector3.up * s.blockPokeUp);
                return;
            }

            if (inZone)
            {
                if (arms.State == PoseName.Idle || arms.State == PoseName.Moving)
                    arms.SetState(PoseName.ReadyToCatch);
                _stealDwell += Time.fixedDeltaTime;
                if (_stealDwell >= s.playerDwellSec)
                {
                    _stealDwell = 0f;
                    Vector3 toward = HorizontalDir(cam.position - ballPos);
                    ball.KnockLoose(Actors.Player, toward * s.pokeSpeed + Vector3.up * s.pokeUp);
                }
            }
            else
            {
                // Gentle decay: hounding counts cumulatively across re-routes.
                _stealDwell = Mathf.Max(0f, _stealDwell - Time.fixedDeltaTime);
                if (arms.State == PoseName.ReadyToCatch) arms.SetState(PoseName.Idle);
            }
        }

        void SpawnLob()
        {
            var sp = GameConfig.I.catchCfg;
            var court = GameConfig.I.court;
            Vector3 p = player.PhysicsPosition;

            float spread = (Random.value * 2f - 1f) * sp.spawnerConeDeg;
            float ang = (player.Yaw + spread) * Mathf.Deg2Rad;
            float dist = Mathf.Lerp(sp.spawnerMinDist, sp.spawnerMaxDist, Random.value);
            var spawn = new Vector3(
                Mathf.Clamp(p.x + Mathf.Sin(ang) * dist,
                    -(court.width / 2f - sp.spawnerCourtMargin), court.width / 2f - sp.spawnerCourtMargin),
                sp.spawnerHeight,
                Mathf.Clamp(p.z + Mathf.Cos(ang) * dist,
                    sp.spawnerCourtMargin, court.length - sp.spawnerCourtMargin));

            var target = new Vector3(p.x, p.y + GameConfig.I.pass.receiverChestOffset, p.z);
            var sol = ShotSolver.Solve(spawn, target, sp.spawnerLobAngleDeg * Mathf.Deg2Rad,
                GameConfig.I.Gravity, GameConfig.I.shot.maxLaunchAngleDeg * Mathf.Deg2Rad);
            if (!sol.valid) return;

            ball.ResetTo(spawn);
            ball.Launch(sol.velocity, Vector3.zero, ReleaseKind.Pass, Actors.Teammate, sol.flightTime);
            GameEvents.EmitPassIncoming(Actors.Player, sol.flightTime);
        }

        static Vector3 HorizontalDir(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }
    }
}
