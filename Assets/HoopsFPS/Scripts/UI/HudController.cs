using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// IMGUI HUD: crosshair (orange while you hold the ball), shot meter with
    /// good/perfect bands, score panel, match scoreboard, toasts, possession
    /// chip, controls overlay (H). Reads HudState + GameEvents only.
    /// </summary>
    public class HudController : MonoBehaviour
    {
        string _toast;
        Color _toastColor;
        float _toastAge = float.MaxValue;
        bool _controls;
        GUIStyle _toastStyle, _panelStyle, _bigStyle, _smallStyle, _chipStyle;

        void OnEnable()
        {
            GameEvents.Graded += OnGraded;
            GameEvents.Scored += OnScored;
            GameEvents.OutOfBounds += OnOob;
            GameEvents.Stolen += OnStolen;
        }

        void OnDisable()
        {
            GameEvents.Graded -= OnGraded;
            GameEvents.Scored -= OnScored;
            GameEvents.OutOfBounds -= OnOob;
            GameEvents.Stolen -= OnStolen;
        }

        void OnGraded(ShotGrade g, string by)
        {
            if (by != Actors.Player) return;
            switch (g)
            {
                case ShotGrade.Perfect: Toast("PERFECT", new Color(0.37f, 0.86f, 0.49f)); break;
                case ShotGrade.Good: Toast("GOOD", Color.white); break;
                case ShotGrade.Early: Toast("EARLY", new Color(1f, 0.63f, 0.3f)); break;
                case ShotGrade.Late: Toast("LATE", new Color(1f, 0.42f, 0.32f)); break;
            }
        }

        void OnScored(int pts, bool swish, string by)
        {
            if (by == Actors.Player)
                Toast(swish ? $"+{pts}  SWISH!" : $"+{pts}", swish ? new Color(1f, 0.84f, 0.37f) : Color.white);
            else if (by == Actors.Teammate)
                Toast($"TEAMMATE +{pts}", Color.white);
            else
                Toast($"OPPONENT +{pts}", new Color(0.73f, 0.76f, 0.81f));
        }

        void OnOob(Vector3 _) => Toast("OUT OF BOUNDS", new Color(1f, 0.54f, 0.44f));

        void OnStolen(string from, string by)
        {
            if (by == Actors.Player) Toast("STOLEN!", new Color(0.37f, 0.86f, 0.49f));
            else if (from == Actors.Player) Toast("STRIPPED!", new Color(1f, 0.42f, 0.32f));
            else Toast("STEAL", new Color(0.73f, 0.76f, 0.81f));
        }

        void Toast(string text, Color color)
        {
            _toast = text;
            _toastColor = color;
            _toastAge = 0f;
        }

        void Update()
        {
            _toastAge += Time.unscaledDeltaTime;
            if (Input.GetKeyDown(KeyCode.H)) _controls = !_controls;
        }

        void OnGUI()
        {
            EnsureStyles();
            float cx = Screen.width / 2f, cy = Screen.height / 2f;

            // Crosshair.
            bool hasBall = HudState.Possession == Actors.Player;
            GUI.color = hasBall ? new Color(1f, 0.69f, 0.3f) : new Color(1f, 1f, 1f, 0.6f);
            GUI.DrawTexture(new Rect(cx - 3f, cy - 3f, 6f, 6f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // Possession chip.
            if (hasBall)
            {
                Panel(new Rect(cx - 44f, Screen.height * 0.87f, 88f, 26f));
                GUI.Label(new Rect(cx - 44f, Screen.height * 0.87f, 88f, 26f), "● BALL", _chipStyle);
            }

            // Score panel (top right).
            var sp = new Rect(Screen.width - 170f, 14f, 156f, 86f);
            Panel(sp);
            GUI.Label(new Rect(sp.x, sp.y + 6f, sp.width - 14f, 34f), HudState.Score.ToString(), _bigStyle);
            GUI.Label(new Rect(sp.x, sp.y + 40f, sp.width - 14f, 20f),
                $"{HudState.Makes} / {HudState.Attempts}", _smallStyle);
            GUI.Label(new Rect(sp.x, sp.y + 60f, sp.width - 14f, 20f),
                $"STREAK {HudState.Streak}", _smallStyle);

            // Match scoreboard (top center).
            if (HudState.MatchActive)
            {
                var mr = new Rect(cx - 140f, 14f, 280f, 34f);
                Panel(mr);
                GUI.Label(mr, $"YOU {HudState.MatchYou}   ·   {HudState.MatchOpp} OPP    —  to {HudState.MatchTarget}",
                    _panelStyle);
            }

            // Shot meter.
            if (HudState.MeterVisible)
            {
                var track = new Rect(cx + 72f, cy - 120f, 14f, 240f);
                GUI.color = new Color(0.07f, 0.09f, 0.11f, 0.55f);
                GUI.DrawTexture(track, Texture2D.whiteTexture);
                DrawBand(track, HudState.GoodWindow, new Color(0.92f, 0.8f, 0.39f, 0.45f));
                DrawBand(track, HudState.PerfectWindow, new Color(0.35f, 0.86f, 0.49f, 0.8f));
                float fillH = Mathf.Clamp01(HudState.MeterValue) * track.height;
                GUI.color = new Color(1f, 1f, 1f, 0.92f);
                GUI.DrawTexture(new Rect(track.x + 3f, track.yMax - fillH, track.width - 6f, fillH),
                    Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            // Toast.
            float dur = GameConfig.I.ui.toastDurationSec;
            if (_toastAge < dur && _toast != null)
            {
                float a = Mathf.Clamp01(1f - (_toastAge - dur * 0.6f) / (dur * 0.4f));
                _toastStyle.normal.textColor = new Color(_toastColor.r, _toastColor.g, _toastColor.b, a);
                GUI.Label(new Rect(0f, Screen.height * 0.18f, Screen.width, 40f), _toast, _toastStyle);
            }

            if (_controls) DrawControls(cx, cy);
        }

        void DrawBand(Rect track, Vector2 win, Color c)
        {
            float lo = Mathf.Clamp01(win.x), hi = Mathf.Clamp01(win.y);
            GUI.color = c;
            GUI.DrawTexture(new Rect(track.x + 3f, track.yMax - hi * track.height,
                track.width - 6f, (hi - lo) * track.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void DrawControls(float cx, float cy)
        {
            string[,] rows =
            {
                { "Mouse", "Look" }, { "WASD", "Move" }, { "Shift", "Sprint" }, { "Space", "Jump" },
                { "LMB hold/release", "Shoot" }, { "T", "Trajectory preview" }, { "E", "Pass to teammate" },
                { "B", "Spawn practice ball" }, { "R", "Reset ball" }, { "G", "Debug free throw" },
                { "H", "This help" }, { "P", "Debug panel" },
            };
            int n = rows.GetLength(0);
            var r = new Rect(cx - 180f, cy - (n * 24f + 50f) / 2f, 360f, n * 24f + 50f);
            Panel(r);
            GUI.Label(new Rect(r.x, r.y + 8f, r.width, 22f), "CONTROLS", _panelStyle);
            for (int i = 0; i < n; i++)
            {
                GUI.Label(new Rect(r.x + 16f, r.y + 38f + i * 24f, 160f, 22f), rows[i, 0], _smallStyle);
                GUI.Label(new Rect(r.x + 186f, r.y + 38f + i * 24f, 170f, 22f), rows[i, 1], _smallStyle);
            }
        }

        static void Panel(Rect r)
        {
            GUI.color = new Color(0.07f, 0.09f, 0.11f, 0.55f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void EnsureStyles()
        {
            if (_toastStyle != null) return;
            _toastStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
            };
            _panelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
            };
            _panelStyle.normal.textColor = new Color(0.91f, 0.92f, 0.93f);
            _bigStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight,
            };
            _bigStyle.normal.textColor = Color.white;
            _smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleRight };
            _smallStyle.normal.textColor = new Color(0.66f, 0.69f, 0.73f);
            _chipStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
            };
            _chipStyle.normal.textColor = new Color(1f, 0.69f, 0.3f);
        }
    }
}
