using UnityEngine;

namespace HoopsFPS
{
    public interface IPassTarget
    {
        bool IsActive { get; }
        Vector3 ChestPosition { get; }
        Vector3 Velocity { get; }
    }

    /// <summary>
    /// E-key pass: chest pass (flat) inside lobDistance, lob beyond, one
    /// fixed-point lead iteration for a moving receiver. Launch scheduled at
    /// the PASSING clip's release key on the fixed step.
    /// </summary>
    [DefaultExecutionOrder(-45)]
    public class PassController : MonoBehaviour
    {
        public PlayerController player;
        public BallController ball;
        public ShootingController shooting;
        public IPassTarget target;

        enum Phase { Idle, Winding }

        Phase _phase = Phase.Idle;
        float _timer, _duration;
        Vector3 _windFrom;

        public bool Active => _phase != Phase.Idle;

        bool _pE; // latched in Update; GetKeyDown drops in FixedUpdate

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.E)) _pE = true;
        }

        void FixedUpdate()
        {
            bool pressedE = _pE;
            _pE = false;
            if (_phase == Phase.Idle)
            {
                if (pressedE && ball.Holder == Actors.Player &&
                    target != null && target.IsActive && shooting != null && !shooting.Active)
                {
                    _phase = Phase.Winding;
                    _timer = 0f;
                    _duration = Mathf.Max(Time.fixedDeltaTime,
                        ArmPoses.ClipEventTime(PoseName.Passing, "release"));
                    _windFrom = ball.transform.position;
                    player.Dribble.active = false;
                    player.Arms.PlayClip(PoseName.Passing);
                }
                return;
            }

            if (ball.Holder != Actors.Player)
            {
                _phase = Phase.Idle;
                return;
            }
            _timer += Time.fixedDeltaTime;
            Vector3 hold = player.Cam.transform.TransformPoint(GameConfig.I.pass.holdOffset);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, _timer / _duration));
            ball.SetHeldPosition(Vector3.Lerp(_windFrom, hold, k));
            if (_timer >= _duration) Release();
        }

        void Release()
        {
            var p = GameConfig.I.pass;
            Vector3 from = ball.transform.position;
            Vector3 chest = target.ChestPosition;

            var sol = PassSolve(from, chest);
            if (sol.flightTime > 0f)
            {
                Vector3 lead = target.Velocity * (sol.flightTime * p.leadFactor);
                sol = PassSolve(from, chest + new Vector3(lead.x, 0f, lead.z));
            }

            Vector3 dirH = chest - from;
            dirH.y = 0f;
            dirH = dirH.sqrMagnitude > 1e-6f ? dirH.normalized : Vector3.forward;
            Vector3 vel = sol.velocity == Vector3.zero
                ? dirH * p.fallbackSpeed + Vector3.up * p.fallbackUp
                : sol.velocity;
            Vector3 spin = new Vector3(-dirH.z, 0f, dirH.x) * p.backspinRadPerSec;

            ball.Launch(vel, spin, ReleaseKind.Pass, Actors.Player, sol.flightTime);
            GameEvents.EmitPassIncoming(Actors.Teammate, sol.flightTime);
            _phase = Phase.Idle;
        }

        public static ShotSolution PassSolve(Vector3 from, Vector3 to)
        {
            var p = GameConfig.I.pass;
            float d = Mathf.Sqrt(Sq(to.x - from.x) + Sq(to.z - from.z));
            float angle = (d > p.lobDistance ? p.lobAngleDeg : p.chestAngleDeg) * Mathf.Deg2Rad;
            return ShotSolver.Solve(from, to, angle, GameConfig.I.Gravity,
                GameConfig.I.shot.maxLaunchAngleDeg * Mathf.Deg2Rad);
        }

        static float Sq(float v) => v * v;
    }
}
