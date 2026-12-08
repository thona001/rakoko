using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PhotoIdle
{
    /// <summary>
    /// 책상 모니터 화면. 주인공이 컴퓨터를 쓰는 동안 켜져서 코딩 / 방송 화면 / 채팅을 번갈아 보여줍니다.
    /// 책상 그림과 같은 크기·피벗의 덧그림에 화면 칸만 매번 다시 칠합니다.
    /// </summary>
    public class MonitorScreen : MonoBehaviour
    {
        // desk.png (64x76) 의 화면: 왼쪽 테두리 x=22, 오른쪽 테두리 x=31, 위 테두리 y = 20 + (x-22)/2 (위에서부터 센 줄)
        const int ScreenX0 = 23, ScreenX1 = 30, ScreenTop = 20, ScreenRows = 7;
        public const int Cols = ScreenX1 - ScreenX0 + 1; // 8
        public const int Rows = ScreenRows;              // 7

        /// <summary>화면: 코딩(작업) / 방송 화면 / 채팅.</summary>
        public enum Mode { Code, Stream, Chat }

        Mode[] _allowed; // 이 화면들 중에서만 고름 (null = 모두). 방송 일정에 맞춰 CharacterWander 가 정함

        /// <summary>보여 줄 화면을 정합니다 (몇 초마다 이 중에서 바뀜). 아무것도 안 주면 모든 화면.</summary>
        public void SetModes(params Mode[] modes)
        {
            _allowed = modes != null && modes.Length > 0 ? modes : null;
            if (On) { PickMode(); Draw(); }
        }

        SpriteRenderer _sr;
        Texture2D _tex;
        Color32[] _px;
        int _texW, _texH;
        Light2D _glow;
        Mode _mode;
        float _modeUntil, _nextFrame;
        int _frame;

        // 코딩: 줄마다 글자 수와 색
        readonly int[] _lineLen = new int[3];
        readonly int[] _lineMax = new int[3];
        readonly Color32[] _lineColor = new Color32[3];
        int _line;
        // 채팅: 아래에서 올라오는 말 줄
        readonly int[] _chatLen = new int[4];
        readonly Color32[] _chatColor = new Color32[4];

        public bool On => _sr != null && _on;
        bool _on;
        /// <summary>뒷모습 책상: 화면이 반대쪽을 봐서 그림은 안 그리고 불빛만 켭니다.</summary>
        public bool hidden;
        /// <summary>지금 화면이 타자를 치는 장면인지 (방송을 볼 때는 손을 쉼).</summary>
        public bool WantsTyping => On && _mode != Mode.Stream;

        static readonly Color32 Navy = new Color32(0x2E, 0x3B, 0x5C, 0xFF);
        static readonly Color32 Paper = new Color32(0xF4, 0xF6, 0xFB, 0xFF);
        static readonly Color32 Sky = new Color32(0xA9, 0xD6, 0xF2, 0xFF);
        static readonly Color32 Grass = new Color32(0x8C, 0xC9, 0x8A, 0xFF);
        static readonly Color32 LiveRed = new Color32(0xE5, 0x4B, 0x5B, 0xFF);
        static readonly Color32 Hero = new Color32(0x2A, 0x26, 0x3A, 0xFF);
        static readonly Color32 Skin = new Color32(0xF6, 0xD6, 0xDE, 0xFF);
        static readonly Color32[] Ink =
        {
            new Color32(0x9F, 0xE2, 0xC0, 0xFF), new Color32(0xF4, 0xB6, 0xC8, 0xFF),
            new Color32(0xF5, 0xE0, 0x8E, 0xFF), new Color32(0xA9, 0xC8, 0xF5, 0xFF),
        };
        static readonly Color32[] ChatInk =
        {
            new Color32(0x83, 0x70, 0x6D, 0xFF), new Color32(0x9C, 0x6A, 0x57, 0xFF),
            new Color32(0x6D, 0x8F, 0xB8, 0xFF), new Color32(0xC9, 0x6E, 0x8A, 0xFF),
        };

        /// <summary>책상 그림 위에 화면 덧그림을 만듭니다.</summary>
        public static MonitorScreen Create(SpriteRenderer desk, Light2D glow)
        {
            var s = desk.sprite;
            if (s == null) return null;
            var go = new GameObject("MonitorScreen");
            go.transform.SetParent(desk.transform, false);
            var m = go.AddComponent<MonitorScreen>();
            m._texW = (int)s.rect.width;
            m._texH = (int)s.rect.height;
            m._tex = new Texture2D(m._texW, m._texH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            m._px = new Color32[m._texW * m._texH];
            m._sr = go.AddComponent<SpriteRenderer>();
            m._sr.sprite = Sprite.Create(m._tex, new Rect(0, 0, m._texW, m._texH), new Vector2(s.pivot.x / m._texW, s.pivot.y / m._texH), s.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            m._sr.sortingOrder = desk.sortingOrder + 1;
            m._sr.enabled = false;
            m._glow = glow;
            return m;
        }

        public void SetOn(bool on)
        {
            if (_sr == null) return;
            _on = on;
            _sr.enabled = on && !hidden;
            if (_glow != null) _glow.enabled = on;
            if (on) { PickMode(); Draw(); }
        }

        void Update()
        {
            if (!On) return;
            if (Time.time >= _modeUntil) PickMode();
            if (Time.time >= _nextFrame)
            {
                _frame++;
                _nextFrame = Time.time + (_mode == Mode.Stream ? 0.18f : 0.4f);
                if (_mode == Mode.Chat && _frame % 3 == 0) PushChat();
                Draw();
            }
            if (_glow != null)
            {
                Color c = _mode == Mode.Code ? new Color(0.7f, 0.8f, 1f) : _mode == Mode.Stream ? new Color(0.75f, 0.95f, 1f) : new Color(0.95f, 0.95f, 1f);
                _glow.color = c;
                _glow.intensity = 0.25f + Mathf.PerlinNoise(Time.time * 3f, 0f) * 0.15f;
            }
        }

        /// <summary>주인공이 키를 하나 눌렀을 때: 코딩이면 글자가 늘고, 채팅이면 내 말이 올라갑니다.</summary>
        public void Keystroke()
        {
            if (!On) return;
            if (_mode == Mode.Code)
            {
                _lineLen[_line]++;
                if (_lineLen[_line] >= _lineMax[_line])
                {
                    _line++;
                    if (_line >= _lineLen.Length) NewPage();
                }
                Draw();
            }
            else if (_mode == Mode.Chat && Random.value < 0.15f)
            {
                PushChat();
                Draw();
            }
        }

        void PickMode()
        {
            var old = _mode;
            if (_allowed != null)
            {
                _mode = _allowed[Random.Range(0, _allowed.Length)];
                if (_mode == old && _allowed.Length > 1 && Random.value < 0.5f) _mode = _allowed[(System.Array.IndexOf(_allowed, old) + 1) % _allowed.Length];
                _modeUntil = Time.time + Random.Range(3.5f, 6f);
                if (_mode == Mode.Code) NewPage();
                if (_mode == Mode.Chat) for (int i = 0; i < _chatLen.Length; i++) { _chatLen[i] = Random.Range(2, Cols - 1); _chatColor[i] = ChatInk[Random.Range(0, ChatInk.Length)]; }
                return;
            }
            float r = Random.value;
            _mode = r < 0.45f ? Mode.Code : r < 0.75f ? Mode.Stream : Mode.Chat;
            if (_mode == old && Random.value < 0.5f) _mode = (Mode)(((int)_mode + 1) % 3);
            _modeUntil = Time.time + Random.Range(3.5f, 6f);
            if (_mode == Mode.Code) NewPage();
            if (_mode == Mode.Chat) for (int i = 0; i < _chatLen.Length; i++) { _chatLen[i] = Random.Range(2, Cols - 1); _chatColor[i] = ChatInk[Random.Range(0, ChatInk.Length)]; }
        }

        void NewPage()
        {
            _line = 0;
            for (int i = 0; i < _lineLen.Length; i++)
            {
                _lineLen[i] = 0;
                _lineMax[i] = Random.Range(3, Cols - 1);
                _lineColor[i] = Ink[Random.Range(0, Ink.Length)];
            }
        }

        void PushChat()
        {
            for (int i = 0; i < _chatLen.Length - 1; i++) { _chatLen[i] = _chatLen[i + 1]; _chatColor[i] = _chatColor[i + 1]; }
            _chatLen[_chatLen.Length - 1] = Random.Range(2, Cols - 1);
            _chatColor[_chatColor.Length - 1] = ChatInk[Random.Range(0, ChatInk.Length)];
        }

        // ── 그리기: 화면 좌표 (u: 왼→오, v: 위→아래) ──

        void Set(int u, int v, Color32 c)
        {
            if (u < 0 || u >= Cols || v < 0 || v >= Rows) return;
            int x = ScreenX0 + u;
            int yTop = ScreenTop + 1 + (x - 22) / 2 + v; // 화면 아래위 테두리가 비스듬해서 열마다 반 칸씩 내려감
            int y = _texH - 1 - yTop;
            if (y < 0 || y >= _texH) return;
            _px[y * _texW + x] = c;
        }

        void Fill(Color32 c)
        {
            for (int v = 0; v < Rows; v++)
                for (int u = 0; u < Cols; u++) Set(u, v, c);
        }

        void Draw()
        {
            switch (_mode)
            {
                case Mode.Code:
                    Fill(Navy);
                    for (int i = 0; i < _lineLen.Length; i++)
                    {
                        int indent = i == 1 ? 1 : 0;
                        for (int u = 0; u < _lineLen[i]; u++) Set(u + indent, 1 + i * 2, _lineColor[i]);
                    }
                    if (_line < _lineLen.Length && _frame % 2 == 0) // 깜빡이는 커서
                        Set(_lineLen[_line] + (_line == 1 ? 1 : 0), 1 + _line * 2, Paper);
                    break;

                case Mode.Stream:
                    // 하늘 + 풀밭 위에서 통통 뛰는 작은 캐릭터, 왼쪽 위 빨간 LIVE 점
                    for (int v = 0; v < Rows; v++)
                        for (int u = 0; u < Cols; u++) Set(u, v, v >= Rows - 2 ? Grass : Sky);
                    int hx = 1 + (_frame / 2) % (Cols - 2);
                    int hop = (_frame % 4 == 1 || _frame % 4 == 2) ? 1 : 0;
                    Set(hx, Rows - 4 - hop, Hero);
                    Set(hx, Rows - 3 - hop, Skin);
                    if (_frame % 6 < 4) Set(0, 0, LiveRed);
                    break;

                case Mode.Chat:
                    Fill(Paper);
                    for (int i = 0; i < _chatLen.Length; i++)
                    {
                        bool mine = i == _chatLen.Length - 1 && _frame % 5 == 0;
                        int start = mine ? Cols - _chatLen[i] : 0; // 가끔 내 말은 오른쪽에
                        for (int u = 0; u < _chatLen[i]; u++) Set(start + u, Rows - 1 - (_chatLen.Length - 1 - i) * 2, _chatColor[i]);
                    }
                    break;
            }
            _tex.SetPixels32(_px);
            _tex.Apply(false);
        }
    }
}
