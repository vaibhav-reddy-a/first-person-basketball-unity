using System;
using UnityEngine;

namespace HoopsFPS
{
    public static class Actors
    {
        public const string Player = "player";
        public const string Teammate = "bot";
        public const string Def1 = "def1";
        public const string Def2 = "def2";
    }

    public enum SurfaceKind { Floor, Rim, Backboard, Body }
    public enum ReleaseKind { Shot, Pass }
    public enum ShotGrade { Perfect, Good, Early, Late }

    public struct ReleaseInfo
    {
        public ReleaseKind kind;
        public string by;
        public float flightTime;
        public Vector3 releasePosition;
        public Vector3 shooterPosition;
        public bool hasShooterPosition;
    }

    /// <summary>
    /// The typed event contract between modules — the C# port of the web
    /// build's EventBus. UI and audio subscribe and never reference gameplay.
    /// Static fields are cleared on domain reload for enter-play-mode safety.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<float, SurfaceKind> Bounce;          // impactSpeed, surface
        public static event Action<string> Grabbed;                     // holder
        public static event Action<ReleaseInfo> Released;
        public static event Action<string, string> Stolen;              // from, by
        public static event Action<Vector3> OutOfBounds;
        public static event Action<Vector3> Respawned;
        public static event Action<ShotGrade, string> Graded;
        public static event Action<int, bool, string> Scored;           // points, swish, by
        public static event Action<string> Missed;                      // by
        public static event Action<string, float> PassIncoming;         // target, eta
        public static event Action CallForBall;
        public static event Action<float> Footstep;                     // speed
        public static event Action<float> Landed;                       // impactSpeed

        public static void EmitBounce(float speed, SurfaceKind s) => Bounce?.Invoke(speed, s);
        public static void EmitGrabbed(string holder) => Grabbed?.Invoke(holder);
        public static void EmitReleased(ReleaseInfo info) => Released?.Invoke(info);
        public static void EmitStolen(string from, string by) => Stolen?.Invoke(from, by);
        public static void EmitOutOfBounds(Vector3 p) => OutOfBounds?.Invoke(p);
        public static void EmitRespawned(Vector3 p) => Respawned?.Invoke(p);
        public static void EmitGraded(ShotGrade g, string by) => Graded?.Invoke(g, by);
        public static void EmitScored(int pts, bool swish, string by) => Scored?.Invoke(pts, swish, by);
        public static void EmitMissed(string by) => Missed?.Invoke(by);
        public static void EmitPassIncoming(string target, float eta) => PassIncoming?.Invoke(target, eta);
        public static void EmitCallForBall() => CallForBall?.Invoke();
        public static void EmitFootstep(float speed) => Footstep?.Invoke(speed);
        public static void EmitLanded(float speed) => Landed?.Invoke(speed);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Bounce = null; Grabbed = null; Released = null; Stolen = null;
            OutOfBounds = null; Respawned = null; Graded = null; Scored = null;
            Missed = null; PassIncoming = null; CallForBall = null;
            Footstep = null; Landed = null;
        }
    }

    /// <summary>Continuous HUD data (web build's HUD_STATE). UI polls this.</summary>
    public static class HudState
    {
        public static bool MeterVisible;
        public static float MeterValue;
        public static Vector2 PerfectWindow = new Vector2(0.78f, 0.86f);
        public static Vector2 GoodWindow = new Vector2(0.68f, 0.96f);
        public static int Score;
        public static int Makes;
        public static int Attempts;
        public static int Streak;
        public static string Possession;
        public static bool MatchActive;
        public static int MatchYou;
        public static int MatchOpp;
        public static int MatchTarget;

        public static void Reset()
        {
            MeterVisible = false;
            MeterValue = 0f;
            Score = 0; Makes = 0; Attempts = 0; Streak = 0;
            Possession = null;
            MatchActive = false;
            MatchYou = 0; MatchOpp = 0; MatchTarget = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Reset();
    }
}
