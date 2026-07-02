using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// P toggles a live tuning panel bound to GameConfig (only point-of-use
    /// values — nothing baked into colliders at startup, so it never lies).
    /// Works while paused; uses its own key handling.
    /// </summary>
    public class DebugPanel : MonoBehaviour
    {
        bool _visible;
        Vector2 _scroll;

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.P)) _visible = !_visible;
        }

        void OnGUI()
        {
            if (!_visible) return;
            var cfg = GameConfig.I;
            var r = new Rect(10f, 10f, 330f, Mathf.Min(640f, Screen.height - 20f));
            GUI.color = new Color(0.07f, 0.09f, 0.11f, 0.93f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUILayout.BeginArea(new Rect(r.x + 10f, r.y + 8f, r.width - 20f, r.height - 16f));
            GUILayout.Label("TUNING (P)");
            _scroll = GUILayout.BeginScrollView(_scroll);

            Header("Shot meter");
            cfg.meter.perfectCenter = Slider("perfect center", cfg.meter.perfectCenter, 0.5f, 0.95f);
            cfg.meter.perfectHalfBase = Slider("perfect half", cfg.meter.perfectHalfBase, 0.01f, 0.15f);
            cfg.meter.goodHalfBase = Slider("good half", cfg.meter.goodHalfBase, 0.05f, 0.3f);
            cfg.meter.chargeTimeNear = Slider("charge near", cfg.meter.chargeTimeNear, 0.4f, 2.5f);
            cfg.meter.chargeTimeFar = Slider("charge far", cfg.meter.chargeTimeFar, 0.3f, 2f);
            cfg.meter.contestWindowPenalty = Slider("contest penalty", cfg.meter.contestWindowPenalty, 0.2f, 1f);

            Header("Shot flight");
            cfg.shot.launchAngleNearDeg = Slider("angle near", cfg.shot.launchAngleNearDeg, 40f, 70f);
            cfg.shot.launchAngleFarDeg = Slider("angle far", cfg.shot.launchAngleFarDeg, 38f, 60f);
            cfg.shot.speedErrorScale = Slider("speed err", cfg.shot.speedErrorScale, 0f, 0.15f);
            cfg.shot.backspinRadPerSec = Slider("backspin", cfg.shot.backspinRadPerSec, 0f, 25f);

            Header("Steals");
            cfg.steal.reach = Slider("reach", cfg.steal.reach, 0.5f, 1.6f);
            cfg.steal.defenderChance = Slider("def chance", cfg.steal.defenderChance, 0f, 1f);
            cfg.steal.idleRampPerSec = Slider("idle ramp", cfg.steal.idleRampPerSec, 0f, 0.5f);
            cfg.steal.playerDwellSec = Slider("player dwell", cfg.steal.playerDwellSec, 0.5f, 6f);

            Header("Defender");
            cfg.defender.speed = Slider("speed", cfg.defender.speed, 3f, 8f);
            cfg.defender.guardOffset = Slider("guard offset", cfg.defender.guardOffset, 0.8f, 3f);
            cfg.defender.contestRadius = Slider("contest radius", cfg.defender.contestRadius, 1f, 4f);

            Header("Bots");
            cfg.bot.jogSpeed = Slider("jog speed", cfg.bot.jogSpeed, 2f, 6f);
            cfg.bot.shootMaxDist = Slider("shoot max d", cfg.bot.shootMaxDist, 4f, 10f);
            cfg.bot.makeProbNear = Slider("make near", cfg.bot.makeProbNear, 0f, 1f);
            cfg.bot.makeProbFar = Slider("make far", cfg.bot.makeProbFar, 0f, 1f);

            Header("Player");
            cfg.player.walkSpeed = Slider("walk", cfg.player.walkSpeed, 2f, 7f);
            cfg.player.sprintSpeed = Slider("sprint", cfg.player.sprintSpeed, 4f, 10f);
            cfg.player.jumpSpeed = Slider("jump", cfg.player.jumpSpeed, 2.5f, 6f);
            cfg.player.mouseSensitivity = Slider("sensitivity", cfg.player.mouseSensitivity, 0.5f, 6f);

            Header("Feel");
            cfg.possession.dribblePeriodSec = Slider("dribble period", cfg.possession.dribblePeriodSec, 0.4f, 1.5f);
            cfg.catchCfg.radius = Slider("catch radius", cfg.catchCfg.radius, 0.3f, 1.2f);
            cfg.arms.lagTrail = Slider("arm lag", cfg.arms.lagTrail, 0f, 1.5f);

            Header("Audio");
            cfg.audio.masterVolume = Slider("master", cfg.audio.masterVolume, 0f, 1f);
            cfg.audio.swishVolume = Slider("swish", cfg.audio.swishVolume, 0f, 1.5f);
            cfg.audio.footstepVolume = Slider("footsteps", cfg.audio.footstepVolume, 0f, 0.6f);

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        static void Header(string s)
        {
            GUILayout.Space(8f);
            GUILayout.Label(s.ToUpperInvariant());
        }

        static float Slider(string label, float value, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(110f));
            float v = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.Label(v.ToString("0.00"), GUILayout.Width(44f));
            GUILayout.EndHorizontal();
            return v;
        }
    }
}
