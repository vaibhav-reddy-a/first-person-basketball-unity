using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// Make detection: descending crossing of the top sensor arms the score;
    /// the bottom sensor (still descending, within the window) confirms it.
    /// Swish = no rim/board contact since release. 2 vs 3 judged from the
    /// shooter's feet, including the straight corner-three segments.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class ScoringSensors : MonoBehaviour
    {
        public BallController ball;

        static ScoringSensors _active;

        string _pendingBy;
        Vector3 _shooterPos;
        bool _touched;
        float _armedAt = -1f;
        float _clock;

        void OnEnable()
        {
            _active = this;
            GameEvents.Released += OnReleased;
            GameEvents.Bounce += OnBounce;
            GameEvents.OutOfBounds += OnOob;
            GameEvents.Grabbed += OnGrabbedSafety;
        }

        void OnDisable()
        {
            GameEvents.Released -= OnReleased;
            GameEvents.Bounce -= OnBounce;
            GameEvents.OutOfBounds -= OnOob;
            GameEvents.Grabbed -= OnGrabbedSafety;
            if (_active == this) _active = null;
        }

        void FixedUpdate() => _clock += Time.fixedDeltaTime;

        public static void NotifyRimOrBoardTouch()
        {
            if (_active != null) _active._touched = true;
        }

        void OnReleased(ReleaseInfo info)
        {
            if (info.kind == ReleaseKind.Shot)
            {
                _pendingBy = info.by;
                _shooterPos = info.hasShooterPosition ? info.shooterPosition : info.releasePosition;
                _touched = false;
                _armedAt = -1f;
            }
            else
            {
                _pendingBy = null; // passes don't score
            }
        }

        public void OnTopSensor(BallController b)
        {
            if (_pendingBy == null || b != ball) return;
            if (b.Body.linearVelocity.y < -GameConfig.I.scoring.topSensorMinDownSpeed)
                _armedAt = _clock;
        }

        public void OnBottomSensor(BallController b)
        {
            if (_pendingBy == null || _armedAt < 0f || b != ball) return;
            if (_clock - _armedAt > GameConfig.I.scoring.scoreWindowSec) return;
            if (b.Body.linearVelocity.y >= 0f) return; // deflections from outside

            GameEvents.EmitScored(IsThree(_shooterPos) ? 3 : 2, !_touched, _pendingBy);
            _pendingBy = null;
            _armedAt = -1f;
        }

        void OnBounce(float speed, SurfaceKind surface)
        {
            if (surface == SurfaceKind.Floor) ResolveMiss();
        }

        void OnOob(Vector3 _) => ResolveMiss();

        // The floor-bounce event is gated; a pickup settles any pending shot.
        void OnGrabbedSafety(string _) => ResolveMiss();

        void ResolveMiss()
        {
            if (_pendingBy == null) return;
            GameEvents.EmitMissed(_pendingBy);
            _pendingBy = null;
            _armedAt = -1f;
        }

        static bool IsThree(Vector3 s)
        {
            var c = GameConfig.I.court;
            float rimZ = GameConfig.I.hoop.rimCenterZ;
            float cornerX = c.width / 2f - c.cornerThreeOffset;
            float r = c.threePointRadius;
            float zJoin = rimZ + Mathf.Sqrt(Mathf.Max(0f, r * r - cornerX * cornerX));
            if (s.z <= zJoin) return Mathf.Abs(s.x) > cornerX;
            return Mathf.Sqrt(s.x * s.x + (s.z - rimZ) * (s.z - rimZ)) > r;
        }
    }
}
