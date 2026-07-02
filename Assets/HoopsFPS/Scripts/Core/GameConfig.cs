using System;
using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// All gameplay tuning lives here and only here (same rule as the web
    /// build). Ships with proven defaults from the web version; create an
    /// asset via HoopsFPS > Create Config Asset to tune in the inspector,
    /// or use the in-game debug panel (P).
    /// </summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "HoopsFPS/Game Config")]
    public class GameConfig : ScriptableObject
    {
        static GameConfig _instance;

        public static GameConfig I
        {
            get
            {
                if (_instance == null)
                {
                    _instance = Resources.Load<GameConfig>("GameConfig");
                    if (_instance == null) _instance = CreateInstance<GameConfig>();
                }
                return _instance;
            }
        }

        [Serializable]
        public class PhysicsCfg
        {
            public float gravityScale = 1f;
            public float fixedDt = 1f / 60f;
        }

        [Serializable]
        public class CourtCfg
        {
            public float width = 15.24f;       // x: sideline to sideline
            public float length = 14.33f;      // z: baseline (z=0) to half-court
            public float apron = 2f;
            public float floorFriction = 0.8f;
            public float floorBounciness = 0.866f; // bounce height ratio ~ e^2
            public float lineWidth = 0.05f;
            public float keyWidth = 4.9f;
            public float keyLength = 5.8f;     // z of the free-throw line
            public float ftCircleRadius = 1.8f;
            public float threePointRadius = 6.75f;
            public float cornerThreeOffset = 0.9f;
            public float centerCircleRadius = 1.8f;
        }

        [Serializable]
        public class HoopCfg
        {
            public float rimHeight = 3.05f;
            public float rimInnerRadius = 0.2286f;
            public float rimTubeRadius = 0.021f;
            public int rimColliderCount = 24;
            public float rimBounciness = 0.55f;
            public float rimFriction = 0.6f;
            public float rimCenterZ = 1.575f;
            public float boardFaceOffset = 0.375f;
            public float boardWidth = 1.83f;
            public float boardHeight = 1.07f;
            public float boardThickness = 0.04f;
            public float boardBottomY = 2.9f;
            public float boardBounciness = 0.7f;
            public float boardFriction = 0.5f;
            public float netDepth = 0.45f;
            public float netBottomRadius = 0.13f;
            public int netStrands = 12;
            public float scoreSensorRadius = 0.17f;
            public float scoreSensorTopOffset = 0.06f;
            public float scoreSensorBottomOffset = 0.18f;
        }

        [Serializable]
        public class BallCfg
        {
            public float radius = 0.1213f;
            public float mass = 0.62f;
            public float bounciness = 0.866f;
            public float friction = 0.6f;
            public float linearDamping = 0f;   // MUST stay 0: solver assumes pure ballistics
            public float angularDamping = 0.4f;
            public Vector3 spawn = new Vector3(0.4f, 4f, 5.8f);
            public float bounceEventMinSpeed = 0.6f;
            public float bounceEventCooldown = 4f / 60f;
            public float selfGrabGraceSec = 0.4f;
        }

        [Serializable]
        public class ShotCfg
        {
            public float launchAngleNearDeg = 55f;
            public float launchAngleFarDeg = 47f;
            public float maxLaunchAngleDeg = 72f;
            public float targetHeightEps = 0.02f;
            public float depthBias = 0.03f;
            public float backspinRadPerSec = 12.6f;
            public float descentMargin = 0.1f;
            public float speedErrorScale = 0.05f;
            public float angleErrorScaleDeg = 2.5f;
            public float yawSigmaPerErrorDeg = 1.2f;
            public float yawSigmaMoveDeg = 0.8f;
            public float yawSigmaAirDeg = 1.4f;
            public float fallbackTossUp = 4.2f;
            public float fallbackTossForward = 0.8f;
            // Camera space, Unity convention: +z is forward.
            public Vector3 pocket = new Vector3(0.12f, -0.12f, 0.4f);
            public Vector3 release = new Vector3(0.14f, 0.2f, 0.42f);
            public float gatherTimeSec = 0.22f;
        }

        [Serializable]
        public class MeterCfg
        {
            public float perfectCenter = 0.82f;
            public float perfectHalfBase = 0.07f;
            public float goodHalfBase = 0.16f;
            public float chargeTimeNear = 1.25f;
            public float chargeTimeFar = 0.78f;
            public float windowShrinkFar = 0.6f;
            public float movePenaltyWindow = 0.75f;
            public float airPenaltyWindow = 0.6f;
            public float moveSpeedThreshold = 0.8f;
            public float maxError = 1.5f;
            public float contestWindowPenalty = 0.55f;
        }

        [Serializable]
        public class ScoringCfg
        {
            public float topSensorMinDownSpeed = 0.5f;
            public float scoreWindowSec = 1f;
        }

        [Serializable]
        public class PlayerCfg
        {
            public float capsuleRadius = 0.3f;
            public float capsuleHalfHeight = 0.6f; // cylinder half; total height 1.8
            public float eyeHeight = 1.68f;
            public Vector2 spawn = new Vector2(0f, 9.5f);
            public float walkSpeed = 4.2f;
            public float sprintSpeed = 6.6f;
            public float groundAccel = 38f;
            public float airAccel = 8f;
            public float jumpSpeed = 3.9f;
            public float mouseSensitivity = 2.2f;  // deg per mouse-axis unit
            public float pitchClampDeg = 87f;
            public float groundProbeExtra = 0.12f;
            public float strideLength = 1.9f;
            public float landedEventMinSpeed = 3f;
        }

        [Serializable]
        public class ArmsCfg
        {
            public Vector3 shoulder = new Vector3(0.22f, -0.2f, 0.08f); // camera space, +z forward
            public float upperArmLength = 0.3f;
            public float forearmLength = 0.28f;
            public float limbRadius = 0.05f;
            public float handSize = 0.095f;
            public float poseSpringOmega = 13f;
            public float bobAmpX = 0.02f;
            public float bobAmpY = 0.028f;
            public float lagTrail = 0.65f;
            public float lagStiffness = 90f;
            public float lagDamping = 16f;
            public float lagYawMax = 0.16f;
            public float lagPitchMax = 0.12f;
            public float breatheAmp = 0.006f;
            public float breatheHz = 0.35f;
            public float movingSpeedThreshold = 0.5f;
        }

        [Serializable]
        public class PossessionCfg
        {
            public float pickupRadius = 1.3f;
            public float dribblePeriodSec = 0.8f;
            public float dribbleTopY = 0.95f;
            public float anchorRight = 0.38f;
            public float anchorForward = 0.45f;
            public Vector3 carry = new Vector3(0.12f, 0.3f, 0.42f); // right, up, forward
            public float handSyncAmp = 0.12f;
        }

        [Serializable]
        public class PassCfg
        {
            public float lobDistance = 6f;
            public float chestAngleDeg = 12f;
            public float lobAngleDeg = 40f;
            public float leadFactor = 1f;
            public float backspinRadPerSec = 6f;
            public Vector3 holdOffset = new Vector3(0f, -0.22f, 0.42f); // camera space, +z forward
            public float receiverChestOffset = 0.4f;
            public float fallbackSpeed = 4f;
            public float fallbackUp = 2.5f;
        }

        [Serializable]
        public class BotCfg
        {
            public float jogSpeed = 3.2f;
            public float capsuleRadius = 0.3f;
            public float capsuleHalfHeight = 0.6f;
            public float chestHeight = 1.3f;
            public Vector2[] spots =
            {
                new Vector2(4.5f, 4.5f), new Vector2(-4.5f, 4.5f),
                new Vector2(5.5f, 2.2f), new Vector2(-5.5f, 2.2f),
                new Vector2(0f, 7.5f),
            };
            public Vector2 spawn = new Vector2(4.5f, 4.5f);
            public float arriveRadius = 0.5f;
            public float callDelaySec = 2f;
            public float decideDelaySec = 0.9f;
            public float shootMaxDist = 7.5f;
            public float minShootDist = 1f;
            public float minShootZ = 2f;
            public float passBias = 1f;
            public float makeProbNear = 0.88f;
            public float makeProbFar = 0.55f;
            public float missErrorMin = 0.35f;
            public float missErrorMax = 0.85f;
            public float catchRadius = 0.9f;
            public float grabRadius = 1.2f;
            public float shootWindupSec = 0.35f;
            public float passWindupSec = 0.25f;
            public float shootReleaseHeight = 1.95f;
            public float keepDistance = 1.1f;
            public float grabGuardSec = 0.5f;
            public float holdForward = 0.35f;
            public float shootPullback = 0.2f;
            public float colliderFriction = 0.5f;
            public float faceLerpRate = 10f;
            public float chaseBias = 0.5f;
        }

        [Serializable]
        public class DefenderCfg
        {
            public float speed = 5.6f;
            public float guardOffset = 1.5f;
            public float contestRadius = 2.2f;
            public float keepDistance = 0.9f;
            public Vector2 spawn = new Vector2(0f, 3.5f);
            public Color jersey = new Color(0.18f, 0.62f, 0.56f);
            public float minGuardZ = 0.8f;
            public float stallSec = 0.8f;
        }

        [Serializable]
        public class StealCfg
        {
            public float reach = 0.95f;
            public float defenderIntervalSec = 0.7f;
            public float defenderChance = 0.35f;
            public float idleSpeedThreshold = 0.8f;
            public float idleRampPerSec = 0.12f;
            public float idleChanceMax = 0.85f;
            public float defenderMaxBallY = 1.2f;
            public float playerDwellSec = 3f;
            public float playerFacingCos = 0.5f;
            public float blockMinBallY = 1.55f;
            public float blockPokeUp = 0.3f;
            public float pokeSpeed = 2.2f;
            public float pokeUp = 1.2f;
        }

        [Serializable]
        public class MatchCfg
        {
            public int targetScore = 11;
            public bool makeItTake = true;
            public Vector3 checkSpot = new Vector3(0f, 1.2f, 9f);
        }

        [Serializable]
        public class CatchCfg
        {
            public float radius = 0.6f;
            public float ahead = 0.8f;
            public float heightOffset = -0.35f;
            public float readyRadius = 4f;
            public float shakeAmp = 0.035f;
            public float shakeDurationSec = 0.18f;
            public float spawnerMinDist = 6f;
            public float spawnerMaxDist = 9f;
            public float spawnerConeDeg = 40f;
            public float spawnerHeight = 1.6f;
            public float spawnerLobAngleDeg = 52f;
            public float spawnerCourtMargin = 1f;
        }

        [Serializable]
        public class OobCfg
        {
            public float respawnDelaySec = 1f;
            public float sensorMargin = 1f;
            public Vector3 respawn = new Vector3(0f, 1.6f, 5.8f);
        }

        [Serializable]
        public class AudioCfg
        {
            public float masterVolume = 0.5f;
            public float bounceMinPitch = 0.7f;   // pitch multiplier at zero impact
            public float bouncePitchPerSpeed = 0.06f;
            public float bounceRefSpeed = 8f;
            public float footstepVolume = 0.2f;
            public float swishVolume = 0.9f;
        }

        [Serializable]
        public class UiCfg
        {
            public float toastDurationSec = 1.2f;
        }

        [Serializable]
        public class DebugCfg
        {
            public Vector3 tossRelease = new Vector3(0f, 2f, 5.8f);
            public bool trajectoryPreviewDefault = true;
        }

        public PhysicsCfg physics = new PhysicsCfg();
        public CourtCfg court = new CourtCfg();
        public HoopCfg hoop = new HoopCfg();
        public BallCfg ball = new BallCfg();
        public ShotCfg shot = new ShotCfg();
        public MeterCfg meter = new MeterCfg();
        public ScoringCfg scoring = new ScoringCfg();
        public PlayerCfg player = new PlayerCfg();
        public ArmsCfg arms = new ArmsCfg();
        public PossessionCfg possession = new PossessionCfg();
        public PassCfg pass = new PassCfg();
        public BotCfg bot = new BotCfg();
        public DefenderCfg defender = new DefenderCfg();
        public StealCfg steal = new StealCfg();
        public MatchCfg match = new MatchCfg();
        public CatchCfg catchCfg = new CatchCfg();
        public OobCfg oob = new OobCfg();
        public AudioCfg audio = new AudioCfg();
        public UiCfg ui = new UiCfg();
        public DebugCfg debugCfg = new DebugCfg();

        public float Gravity => 9.81f * physics.gravityScale;
    }
}
