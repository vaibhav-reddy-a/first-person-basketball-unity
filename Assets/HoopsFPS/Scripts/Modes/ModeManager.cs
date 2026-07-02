using System.Collections.Generic;
using UnityEngine;

namespace HoopsFPS
{
    public class ModeWorld
    {
        public PlayerController player;
        public BallController ball;
        public TeammateAI teammate;
        public DefenderAI defender1;
        public DefenderAI defender2;
    }

    public interface IGameMode
    {
        string Id { get; }
        string Label { get; }
        void Setup(ModeWorld world, ModeManager manager);
        void Teardown(ModeWorld world);
    }

    /// <summary>
    /// Menu flow + active mode. Boots paused into the main menu; Esc in game
    /// pauses back to it; after Start/Resume the world stays frozen until the
    /// cursor is actually locked again. Pause = Time.timeScale 0 (FixedUpdate
    /// stops; menus run on unscaled time). IMGUI menu — zero asset setup.
    /// </summary>
    public class ModeManager : MonoBehaviour
    {
        public ModeWorld World;
        public List<IGameMode> Modes = new List<IGameMode>();

        enum Flow { Menu, WaitLock, Playing, Paused }

        Flow _flow = Flow.Menu;
        IGameMode _current;
        string _title = "FIRST-PERSON BASKETBALL";
        GUIStyle _titleStyle, _btnStyle, _hintStyle;

        void Start()
        {
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void EndMode(string message)
        {
            _flow = Flow.Menu;
            _title = message;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Update()
        {
            switch (_flow)
            {
                case Flow.Playing:
                    if (Input.GetKeyDown(KeyCode.Escape) || Cursor.lockState != CursorLockMode.Locked)
                    {
                        _flow = Flow.Paused;
                        _title = "PAUSED";
                        Time.timeScale = 0f;
                        Cursor.lockState = CursorLockMode.None;
                        Cursor.visible = true;
                    }
                    break;
                case Flow.WaitLock:
                    if (Input.GetMouseButtonDown(0))
                    {
                        Cursor.lockState = CursorLockMode.Locked;
                        Cursor.visible = false;
                    }
                    if (Cursor.lockState == CursorLockMode.Locked)
                    {
                        _flow = Flow.Playing;
                        Time.timeScale = 1f;
                    }
                    break;
            }
        }

        void StartMode(IGameMode mode)
        {
            // Always teardown (even restarting the same mode) so event
            // subscriptions taken in Setup never stack.
            _current?.Teardown(World);
            _current = mode;
            mode.Setup(World, this);
            AwaitLock();
        }

        void Resume()
        {
            if (_current == null) return;
            AwaitLock();
        }

        void AwaitLock()
        {
            _flow = Flow.WaitLock;
            _title = "FIRST-PERSON BASKETBALL";
        }

        void OnGUI()
        {
            EnsureStyles();
            if (_flow == Flow.WaitLock)
            {
                var r = new Rect(0f, Screen.height * 0.55f, Screen.width, 40f);
                GUI.Label(r, "Click to play  ·  H for controls", _hintStyle);
                return;
            }
            if (_flow != Flow.Menu && _flow != Flow.Paused) return;

            float w = 360f;
            float h = 130f + Modes.Count * 56f + (_flow == Flow.Paused ? 56f : 0f);
            var panel = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            GUI.color = new Color(0.07f, 0.09f, 0.11f, 0.92f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = Color.white;

            float y = panel.y + 24f;
            GUI.Label(new Rect(panel.x, y, w, 30f), _title, _titleStyle);
            y += 56f;

            if (_flow == Flow.Paused)
            {
                if (GUI.Button(new Rect(panel.x + 30f, y, w - 60f, 44f), "RESUME", _btnStyle)) Resume();
                y += 56f;
            }
            foreach (var mode in Modes)
            {
                if (GUI.Button(new Rect(panel.x + 30f, y, w - 60f, 44f), mode.Label.ToUpperInvariant(), _btnStyle))
                    StartMode(mode);
                y += 56f;
            }
            GUI.Label(new Rect(panel.x, panel.yMax - 30f, w, 22f), "Esc opens this menu in game", _hintStyle);
        }

        void EnsureStyles()
        {
            if (_titleStyle != null) return;
            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
            };
            _titleStyle.normal.textColor = new Color(0.96f, 0.94f, 0.9f);
            _btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 14, fontStyle = FontStyle.Bold };
            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter,
            };
            _hintStyle.normal.textColor = new Color(0.75f, 0.79f, 0.84f);
        }
    }
}
