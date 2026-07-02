using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// Player possession: auto-pickup, kinematic auto-dribble (parabolic in
    /// phase — fast at the floor), chest carry while airborne, idle-dribble
    /// exposure timer for defender steal pressure.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class PossessionController : MonoBehaviour
    {
        public PlayerController player;
        public BallController ball;
        public ShootingController shooting;
        public PassController passing;

        float _phase;
        bool _holding;

        void FixedUpdate()
        {
            if (shooting != null && shooting.Active) return;
            if (passing != null && passing.Active) return;

            var cfg = GameConfig.I.possession;
            Vector3 pp = player.PhysicsPosition;

            if (!_holding)
            {
                if (ball.Holder == Actors.Player)
                {
                    Adopt(); // gained elsewhere (a catch)
                }
                else if (ball.State == BallState.Free &&
                         Vector3.Distance(ball.transform.position, pp) <= cfg.pickupRadius &&
                         ball.TryGrab(Actors.Player))
                {
                    Adopt();
                }
            }

            if (!_holding) return;

            if (ball.Holder != Actors.Player)
            {
                _holding = false;
                player.Dribble.active = false;
                player.IdleDribbleSec = 0f;
                HudState.Possession = null;
                player.Arms.SetState(PoseName.Idle);
                return;
            }

            float yawRad = player.Yaw * Mathf.Deg2Rad;
            float sinY = Mathf.Sin(yawRad), cosY = Mathf.Cos(yawRad);
            // Unity forward at yaw: (sin, 0, cos); right: (cos, 0, -sin).
            float ax = pp.x + cosY * cfg.anchorRight + sinY * cfg.anchorForward;
            float az = pp.z - sinY * cfg.anchorRight + cosY * cfg.anchorForward;

            if (player.IsGrounded)
            {
                player.Arms.SetState(PoseName.Holding);
                player.IdleDribbleSec =
                    player.HorizontalSpeed < GameConfig.I.steal.idleSpeedThreshold
                        ? player.IdleDribbleSec + Time.fixedDeltaTime
                        : 0f;

                float prev = Mathf.Repeat(_phase, 1f);
                _phase += Time.fixedDeltaTime / cfg.dribblePeriodSec;
                float p = Mathf.Repeat(_phase, 1f);
                if (prev < 0.5f && p >= 0.5f)
                {
                    // Kinematic dribble contacts don't collide; emit the bounce
                    // with the equivalent free-fall speed for audio.
                    GameEvents.EmitBounce(
                        Mathf.Sqrt(2f * GameConfig.I.Gravity * cfg.dribbleTopY), SurfaceKind.Floor);
                }
                float u = 2f * p - 1f;
                float h01 = u * u;
                float y = GameConfig.I.ball.radius + (cfg.dribbleTopY - GameConfig.I.ball.radius) * h01;
                var pos = new Vector3(ax, y, az);
                ball.SetHeldPosition(pos);
                player.Dribble = new PlayerController.DribbleInfo { active = true, height01 = h01, world = pos };
            }
            else
            {
                player.Arms.SetState(PoseName.Carry);
                player.Dribble.active = false;
                player.IdleDribbleSec = 0f;
                var c = cfg.carry;
                ball.SetHeldPosition(new Vector3(
                    pp.x + cosY * c.x + sinY * c.z,
                    pp.y + c.y,
                    pp.z - sinY * c.x + cosY * c.z));
                _phase = 0f;
            }
        }

        void Adopt()
        {
            _holding = true;
            _phase = 0f;
            player.Arms.SetState(PoseName.Holding);
            HudState.Possession = Actors.Player;
        }
    }
}
