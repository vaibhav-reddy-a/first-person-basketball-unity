// Pipeline-agnostic: runs on Built-in or URP. URP post-processing (bloom,
// vignette, ACES) is opt-in via the HOOPS_URP scripting define — see PostFx.cs.
using UnityEngine;
using UnityEngine.Rendering;

namespace HoopsFPS
{
    /// <summary>
    /// Builds the entire game at runtime in any empty scene — press Play and
    /// everything (gym, hoop, ball, player, bots, modes, HUD, audio) is
    /// constructed and wired. No scene authoring, no prefabs, no tags/layers.
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Object.FindFirstObjectByType<ModeManager>() != null) return; // already built

            Time.fixedDeltaTime = GameConfig.I.physics.fixedDt;
            Physics.gravity = new Vector3(0f, -GameConfig.I.Gravity, 0f);
            // The rim ring is small geometry; tighter solver settings help rattles.
            Physics.defaultSolverIterations = 10;
            Physics.bounceThreshold = 0.4f;

            var root = new GameObject("HoopsFPS").transform;

            SetupLighting(root);

            var ball = BallController.Create();
            ball.transform.SetParent(root, true);

            CourtBuilder.Build(root, ball);
            HoopBuilder.Build(root, ball);

            var player = PlayerController.Create();
            player.transform.SetParent(root, true);
            SetupCameraExtras(player.Cam);

            var teammate = TeammateAI.Create(player, ball);
            teammate.transform.SetParent(root, true);
            var def1 = DefenderAI.Create(player, teammate, ball, Actors.Def1, Actors.Player);
            def1.transform.SetParent(root, true);
            var def2 = DefenderAI.Create(player, teammate, ball, Actors.Def2, Actors.Teammate);
            def2.transform.SetParent(root, true);

            // Gameplay controllers on a systems object, wired by reference.
            var systems = new GameObject("Systems");
            systems.transform.SetParent(root, false);

            var shooting = systems.AddComponent<ShootingController>();
            shooting.player = player;
            shooting.ball = ball;
            shooting.ContestLevel = () => Mathf.Max(def1.ContestLevel, def2.ContestLevel);

            var passing = systems.AddComponent<PassController>();
            passing.player = player;
            passing.ball = ball;
            passing.shooting = shooting;
            passing.target = teammate;
            shooting.BlockedBy = () => passing.Active;

            var possession = systems.AddComponent<PossessionController>();
            possession.player = player;
            possession.ball = ball;
            possession.shooting = shooting;
            possession.passing = passing;

            var catching = systems.AddComponent<CatchController>();
            catching.player = player;
            catching.ball = ball;

            var audio = systems.AddComponent<AudioDirector>();
            audio.ball = ball;
            audio.player = player;

            systems.AddComponent<HudController>();
            systems.AddComponent<DebugPanel>();

            var manager = systems.AddComponent<ModeManager>();
            manager.World = new ModeWorld
            {
                player = player,
                ball = ball,
                teammate = teammate,
                defender1 = def1,
                defender2 = def2,
            };
            manager.Modes.Add(new SandboxMode(false));
            manager.Modes.Add(new SandboxMode(true));
            manager.Modes.Add(new Match1v1());
            manager.Modes.Add(new Match2v2());

            // Start in sandbox arrangement behind the menu.
            new SandboxMode(false).Setup(manager.World, manager);
        }

        static void SetupLighting(Transform root)
        {
            // Replace any template lighting with gym lighting.
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) l.gameObject.SetActive(false);

            var key = new GameObject("KeyLight").transform;
            key.SetParent(root, false);
            var sun = key.gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.15f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Soft;
            key.rotation = Quaternion.Euler(55f, 35f, 0f);

            var fill = new GameObject("FillLight").transform;
            fill.SetParent(root, false);
            var f = fill.gameObject.AddComponent<Light>();
            f.type = LightType.Directional;
            f.intensity = 0.35f;
            f.color = new Color(0.8f, 0.86f, 1f);
            f.shadows = LightShadows.None;
            fill.rotation = Quaternion.Euler(40f, -130f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.58f, 0.64f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.42f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.22f, 0.2f);
        }

        static void SetupCameraExtras(Camera cam)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.09f, 0.1f, 0.12f);

            // Disable any template camera so ours is the only one.
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (c != cam) c.gameObject.SetActive(false);
            foreach (var l in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (l.gameObject != cam.gameObject) l.enabled = false;

            PostFx.TrySetup(cam); // no-op unless HOOPS_URP is defined
        }
    }
}
