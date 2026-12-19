using System.Collections.Generic;
using ModernDrone.Core;
using ModernDrone.Drone;
using UnityEngine;

namespace ModernDrone.UI
{
    /// <summary>
    /// Developer console: a drop-down panel from the top of the screen with a text line, command history and a scrollback.
    /// The open key is the <see cref="PilotAction.DevConsole"/> binding (backquote by default). It does not pause the game:
    /// it is for watching values while things move. While it is open it takes the typed keys (<see cref="ControlInput.TextEntryOpen"/>):
    /// the drone does not fly and the pause menu does not open. Commands live in <see cref="DevConsoleRegistry"/>.
    /// </summary>
    public sealed class DevConsole : MonoBehaviour
    {
        const int MaxLines = 400, MaxHistory = 50, PageLines = 8, WheelLines = 3;

        static DevConsole _instance;

        readonly DevConsoleRegistry _registry = new DevConsoleRegistry();
        readonly List<string> _log = new List<string>();
        readonly List<string> _history = new List<string>();
        string _input = "", _draft = "";
        int _historyPos = -1;
        int _scroll;
        bool _open;
        int _openedFrame = -1;

        GUIStyle _line, _prompt, _hint;
        int _styleHeight = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject("DevConsole");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<DevConsole>();
        }

        void Awake()
        {
            DevConsoleCommands.RegisterBuiltIn(_registry, () => _log.Clear());
            _log.Add("Консоль разработчика. help — список команд.");
        }

        void Update()
        {
            if (ControlInput.WasPressed(PilotAction.DevConsole)) SetOpen(!_open);
        }

        void OnDisable()
        {
            _open = false;
            ControlInput.TextEntryOpen = false;
        }

        void SetOpen(bool open)
        {
            _open = open;
            ControlInput.TextEntryOpen = open;
            if (open)
            {
                _openedFrame = Time.frameCount;
                _scroll = 0;
            }
        }

        void OnGUI()
        {
            if (!_open) return;
            GUI.depth = -1100; // above the pause menu, the FPS counter and the OSD
            EnsureStyles();
            HandleEvents();
            Draw();
        }

        void EnsureStyles()
        {
            if (_line != null && _styleHeight == Screen.height) return;
            _styleHeight = Screen.height;
            _line = UiTheme.Style(UiTheme.Mono, 18f, UiTheme.TextBody);
            _prompt = UiTheme.Style(UiTheme.MonoBold, 18f, UiTheme.Accent);
            _hint = UiTheme.Style(UiTheme.Mono, 18f, UiTheme.TextSecondary, TextAnchor.MiddleRight);
        }

        void HandleEvents()
        {
            var e = Event.current;
            if (e.type == EventType.ScrollWheel)
            {
                // Wheel down (positive delta) moves towards the newest lines.
                _scroll = Mathf.Max(0, _scroll + (e.delta.y > 0f ? -WheelLines : WheelLines));
                e.Use();
                return;
            }
            if (e.type != EventType.KeyDown) return;
            // The key that opened the console is not text for it.
            if (Time.frameCount == _openedFrame) return;

            switch (e.keyCode)
            {
                case KeyCode.Escape: SetOpen(false); e.Use(); return;
                case KeyCode.Return:
                case KeyCode.KeypadEnter: Submit(); e.Use(); return;
                case KeyCode.Backspace:
                    if (_input.Length > 0) _input = _input.Substring(0, _input.Length - 1);
                    e.Use();
                    return;
                case KeyCode.UpArrow: Recall(older: true); e.Use(); return;
                case KeyCode.DownArrow: Recall(older: false); e.Use(); return;
                case KeyCode.PageUp: _scroll += PageLines; e.Use(); return;
                case KeyCode.PageDown: _scroll = Mathf.Max(0, _scroll - PageLines); e.Use(); return;
            }

            // The open key's own characters never enter the line.
            char c = e.character;
            if (c != '\0' && !char.IsControl(c) && c != '`' && c != '~')
            {
                _input += c;
                e.Use();
            }
        }

        void Submit()
        {
            string line = _input.Trim();
            _input = "";
            _draft = "";
            _historyPos = -1;
            _scroll = 0;
            if (line.Length == 0) return;

            _log.Add("> " + line);
            if (_history.Count == 0 || _history[_history.Count - 1] != line) _history.Add(line);
            if (_history.Count > MaxHistory) _history.RemoveAt(0);

            foreach (var reply in _registry.Execute(line)) _log.Add(reply);
            if (_log.Count > MaxLines) _log.RemoveRange(0, _log.Count - MaxLines);
        }

        /// <summary>Up / down through the history; the line being typed is kept as a draft while browsing.</summary>
        void Recall(bool older)
        {
            if (_history.Count == 0) return;
            if (older)
            {
                if (_historyPos < 0)
                {
                    _draft = _input;
                    _historyPos = _history.Count;
                }
                if (_historyPos > 0) _historyPos--;
            }
            else
            {
                if (_historyPos < 0) return;
                _historyPos++;
                if (_historyPos >= _history.Count)
                {
                    _historyPos = -1;
                    _input = _draft;
                    return;
                }
            }
            _input = _history[_historyPos];
        }

        void Draw()
        {
            float w = Screen.width, h = Screen.height;
            float ph = Mathf.Clamp(h * 0.42f, UiTheme.Px(260f), UiTheme.Px(560f));
            var panel = new Rect(0, 0, w, ph);
            UiTheme.Fill(panel, new Color(UiTheme.Surface.r, UiTheme.Surface.g, UiTheme.Surface.b, 0.94f));
            UiTheme.Fill(new Rect(0, ph - UiTheme.Hair(2f), w, UiTheme.Hair(2f)), UiTheme.Accent);

            float m = UiTheme.Px(24f), lineH = UiTheme.Px(24f);
            float textW = w - 2f * m;

            UiTheme.Text(new Rect(m, UiTheme.Px(10f), textW, lineH),
                "help — команды · Esc — закрыть · ↑ ↓ — история · PgUp PgDn — журнал", _hint, UiTheme.TextSecondary);

            // The input line sits at the bottom of the panel; the log fills what is above it, newest at the bottom.
            float inputY = ph - UiTheme.Px(12f) - lineH;
            UiTheme.Fill(new Rect(0, inputY - UiTheme.Px(6f), w, lineH + UiTheme.Px(12f)), UiTheme.SurfaceRaised);
            float promptW = UiTheme.Width("> ", _prompt);
            UiTheme.Text(new Rect(m, inputY, promptW, lineH), "> ", _prompt, UiTheme.Accent);
            string caret = Time.unscaledTime % 1f < 0.5f ? "_" : " ";
            UiTheme.Text(new Rect(m + promptW, inputY, textW - promptW, lineH), _input + caret, _line, UiTheme.TextPrimary);

            float logTop = UiTheme.Px(40f), logBottom = inputY - UiTheme.Px(10f);
            int visible = Mathf.Max(1, Mathf.FloorToInt((logBottom - logTop) / lineH));
            _scroll = Mathf.Clamp(_scroll, 0, Mathf.Max(0, _log.Count - visible));
            int last = _log.Count - _scroll;
            int first = Mathf.Max(0, last - visible);
            float y = logBottom - (last - first) * lineH;
            for (int i = first; i < last; i++, y += lineH)
            {
                string s = _log[i];
                Color color = s.StartsWith("> ") ? UiTheme.Accent
                    : s.StartsWith("неизвестная") || s.StartsWith("ошибка") ? UiTheme.Warning
                    : UiTheme.TextBody;
                UiTheme.Text(new Rect(m, y, textW, lineH), s, _line, color);
            }
        }
    }
}
