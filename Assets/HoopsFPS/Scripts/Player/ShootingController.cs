using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// The shot loop: hold LMB to charge (meter + gather into the pocket),
    /// release to fire via the shared ShotMath pipeline. Perfect release
    /// reproduces the analytic solution exactly. Launch is scheduled at the
    /// SHOOTING clip's release-key time on the fixed step. Includes the
    /// dotted trajectory preview (T) and the G-key reference free throw.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class ShootingController : MonoBehaviour
    {
        public PlayerController player;
        public BallController ball;
        /// <summary>0..1 defensive contest pressure (wired by Bootstrap).</summary>
        public System.Func<float> ContestLevel;
        /// <summary>Blocks charge start while passing controls the ball.</summary>
        public System.Func<bool> BlockedBy;

        enum Phase { Idle, Charging, Releasing }

        Phase _phase = Phase.Idle;
        float _meter;
        float _chargeTime;
        float _releaseTimer;
        float _releaseDuration;
        float _error;
        bool _errMoving, _errAirborne;
        Vector3 _gatherFrom, _releaseFrom;
        bool _previewOn;
        Transform[] _previewDots;
        bool _debugShotLive;

        public bool Active => _phase != Phase.Idle;

        void Start()
        {
            _previewOn = GameConfig.I.debugCfg.trajectoryPreviewDefault;
            _previewDots = new Transform[28];
            var mat = ProceduralAssets.Mat(new Color(0.62f, 0.85f, 1f, 0.85f), 0.2f);
            for (int i = 0; i < _previewDots.Length; i++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(d.GetComponent<Collider>());
                d.name = "PreviewDot";
                d.transform.localScale = Vector3.one * 0.08f;
                d.GetComponent<MeshRenderer>().sharedMaterial = mat;
                d.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                d.SetActive(false);
                _previewDots[i] = d.transform;
            }

            GameEvents.Released += OnReleased;
            GameEvents.Scored += OnScored;
            GameEvents.Missed += OnMissed;
        }

        void OnDestroy()
        {
            GameEvents.Released -= OnReleased;
            GameEvents.Scored -= OnScored;
            GameEvents.Missed -= OnMissed;
        }

        void OnReleased(ReleaseInfo i)
        {
            if (i.kind == ReleaseKind.Shot && i.by == Actors.Player && !_debugShotLive)
                HudState.Attempts++;
        }

        void OnScored(int pts, bool swish, string by)
        {
            if (by == Actors.Player && !_debugShotLive)
            {
                HudState.Score += pts;
                HudState.Makes++;
                HudState.Streak++;
            }
            _debugShotLive = false;
        }

        void OnMissed(string by)
        {
            if (by == Actors.Player && !_debugShotLive) HudState.Streak = 0;
            _debugShotLive = false;
        }

        // Key presses are latched in Update and consumed in FixedUpdate —
        // reading GetKeyDown in FixedUpdate drops presses on high-refresh
        // displays (frames with zero fixed steps).
        bool _pT, _pG, _pR;

        void LatchKeys()
        {
            if (Input.GetKeyDown(KeyCode.T)) _pT = true;
            if (Input.GetKeyDown(KeyCode.G)) _pG = true;
            if (Input.GetKeyDown(KeyCode.R)) _pR = true;
        }

        void FixedUpdate()
        {
            if (_pT) { _pT = false; _previewOn = !_previewOn; }
            if (_pG) { _pG = false; if (_phase == Phase.Idle) DebugToss(); }
            if (_pR)
            {
                _pR = false;
                if (ball.State != BallState.Held) ball.ResetTo(GameConfig.I.ball.spawn);
            }

            switch (_phase)
            {
                case Phase.Idle:
                    if (ball.Holder == Actors.Player &&
                        !(BlockedBy?.Invoke() ?? false) &&
                        Input.GetMouseButton(0) &&
                        Cursor.lockState == CursorLockMode.Locked)
                    {
                        StartCharge();
                    }
                    break;
                case Phase.Charging:
                    TickCharge();
                    break;
                case Phase.Releasing:
                    TickRelease();
                    break;
            }
        }

        void Update()
        {
            LatchKeys();
            bool show = _phase == Phase.Charging && _previewOn;
            if (show) UpdatePreview();
            else foreach (var d in _previewDots) d.gameObject.SetActive(false);
        }

        void StartCharge()
        {
            _phase = Phase.Charging;
            _meter = 0f;
            _chargeTime = 0f;
            _gatherFrom = ball.transform.position;
            player.Dribble.active = false;
            player.Arms.SetState(PoseName.ShotSet);
        }

        void TickCharge()
        {
            if (ball.Holder != Actors.Player)
            {
                _phase = Phase.Idle;
                HudState.MeterVisible = false;
                return;
            }

            Windows(out float pw, out float gw, out float chargeDur, out bool moving, out bool airborne);
            _chargeTime += Time.fixedDeltaTime;
            _meter += Time.fixedDeltaTime / chargeDur;

            Vector3 pocket = CamToWorld(GameConfig.I.shot.pocket);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, _chargeTime / GameConfig.I.shot.gatherTimeSec));
            ball.SetHeldPosition(Vector3.Lerp(_gatherFrom, pocket, k));

            float c = GameConfig.I.meter.perfectCenter;
            HudState.MeterVisible = true;
            HudState.MeterValue = Mathf.Min(1f, _meter);
            HudState.PerfectWindow = new Vector2(c - pw, c + pw);
            HudState.GoodWindow = new Vector2(c - gw, c + gw);

            if (!Input.GetMouseButton(0) || _meter >= 1f) BeginRelease(pw, gw, moving, airborne);
        }

        void BeginRelease(float pw, float gw, bool moving, bool airborne)
        {
            var m = GameConfig.I.meter;
            float val = Mathf.Min(1f, _meter);
            float eRaw = val - m.perfectCenter;

            ShotGrade grade;
            if (Mathf.Abs(eRaw) <= pw)
            {
                grade = ShotGrade.Perfect;
                _error = 0f;
            }
            else
            {
                _error = Mathf.Sign(eRaw) * Mathf.Min((Mathf.Abs(eRaw) - pw) / gw, m.maxError);
                grade = Mathf.Abs(eRaw) <= gw ? ShotGrade.Good
                    : eRaw < 0f ? ShotGrade.Early : ShotGrade.Late;
            }
            _errMoving = moving;
            _errAirborne = airborne;
            GameEvents.EmitGraded(grade, Actors.Player);

            _phase = Phase.Releasing;
            _releaseTimer = 0f;
            _releaseDuration = Mathf.Max(Time.fixedDeltaTime,
                ArmPoses.ClipEventTime(PoseName.Shooting, "release"));
            _releaseFrom = ball.transform.position;
            player.Arms.PlayClip(PoseName.Shooting);
            HudState.MeterVisible = false;
        }

        void TickRelease()
        {
            if (ball.Holder != Actors.Player)
            {
                _phase = Phase.Idle;
                return;
            }
            _releaseTimer += Time.fixedDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, _releaseTimer / _releaseDuration));
            ball.SetHeldPosition(Vector3.Lerp(_releaseFrom, CamToWorld(GameConfig.I.shot.release), k));
            if (_releaseTimer >= _releaseDuration) LaunchShot();
        }

        void LaunchShot()
        {
            var shot = ShotMath.Compute(ball.transform.position, _error, _errMoving, _errAirborne);
            _debugShotLive = false;
            ball.Launch(shot.velocity, shot.spin, ReleaseKind.Shot, Actors.Player,
                shot.flightTime, player.PhysicsPosition);
            _phase = Phase.Idle;
        }

        void DebugToss()
        {
            if (ball.State == BallState.Held) return;
            Vector3 release = GameConfig.I.debugCfg.tossRelease;
            var shot = ShotMath.Compute(release, 0f);
            if (!shot.valid) return;
            ball.ResetTo(release);
            _debugShotLive = true;
            ball.Launch(shot.velocity, shot.spin, ReleaseKind.Shot, Actors.Player, shot.flightTime);
        }

        void Windows(out float pw, out float gw, out float chargeDur, out bool moving, out bool airborne)
        {
            var m = GameConfig.I.meter;
            Vector3 pos = player.PhysicsPosition;
            float d = Mathf.Sqrt(pos.x * pos.x + Sq(pos.z - GameConfig.I.hoop.rimCenterZ));
            float dN = Mathf.Min(1f, d / GameConfig.I.court.threePointRadius);
            moving = player.HorizontalSpeed > m.moveSpeedThreshold;
            airborne = !player.IsGrounded;
            float contest = ContestLevel?.Invoke() ?? 0f;
            float scale = Mathf.Lerp(1f, m.windowShrinkFar, dN)
                * (moving ? m.movePenaltyWindow : 1f)
                * (airborne ? m.airPenaltyWindow : 1f)
                * (1f - contest * (1f - m.contestWindowPenalty));
            pw = m.perfectHalfBase * scale;
            gw = m.goodHalfBase * scale;
            chargeDur = Mathf.Lerp(m.chargeTimeNear, m.chargeTimeFar, dN);
        }

        void UpdatePreview()
        {
            Vector3 p = CamToWorld(GameConfig.I.shot.release);
            ShotMath.RimTargetFrom(p, out var target, out _, out _, out float d);
            float g = GameConfig.I.Gravity;
            var sol = ShotSolver.Solve(p, target, ShotMath.LaunchAngleFor(d), g,
                GameConfig.I.shot.maxLaunchAngleDeg * Mathf.Deg2Rad, GameConfig.I.shot.descentMargin);
            if (!sol.valid)
            {
                foreach (var dot in _previewDots) dot.gameObject.SetActive(false);
                return;
            }
            for (int i = 0; i < _previewDots.Length; i++)
            {
                float t = i / (float)(_previewDots.Length - 1) * sol.flightTime;
                _previewDots[i].position = p + sol.velocity * t + 0.5f * g * t * t * Vector3.down;
                _previewDots[i].gameObject.SetActive(true);
            }
        }

        Vector3 CamToWorld(Vector3 camSpace) => player.Cam.transform.TransformPoint(camSpace);

        static float Sq(float v) => v * v;
    }
}
