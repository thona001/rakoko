using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PhotoIdle
{
    /// <summary>
    /// 가구 옮기기: 가구를 길게 누르면(또는 누른 채 끌면) 들어 올려 칸에 맞춰 따라오고, 놓으면 그 자리에 놓입니다.
    /// 끄는 동안 바닥에 격자가 보이고, 가구가 차지할 칸이 초록(놓을 수 있음) / 빨강(못 놓음)으로 칠해집니다.
    /// 의자를 끌면 책상 앞 자리가 반짝이고, 거기 놓으면 의자가 저절로 책상을 봅니다.
    /// 창문은 뒷벽을 따라 옮겨집니다 (두 벽 모두).
    /// 끄는 동안 R 키·오른쪽 클릭으로 90도 돌리고, 놓은 뒤에는 가구 위에 [회전] [완료] 버튼이 뜹니다.
    /// </summary>
    public class FurnitureMover : MonoBehaviour
    {
        const float HoldToMove = 0.4f;
        const float DragStartPx = 24f;

        // 바닥 격자 정렬 순서: 바닥(-32000 근처) · 러그(+500) 위, 가구·주인공 아래
        const int GridOrder = -32000 + 600;

        enum State { Idle, Pressing, Dragging }

        State _state;
        string _item;            // 누르고 있는 / 끄는 가구
        string _selected;        // 놓은 뒤 버튼이 떠 있는 가구
        float _pressTime;
        Vector2 _pressPos;

        // 끄는 중
        Furniture _f;
        Vector2Int _grab;        // 누른 칸 - 가구 뒤쪽 칸
        int _c, _r;
        int _rot;               // 방향 0..3 (WorldBuilder.Placement.rot)
        bool _valid;
        WorldBuilder.Placement _from;
        readonly List<(SpriteRenderer sr, int order)> _renderers = new List<(SpriteRenderer, int)>();

        // 창문 끄는 중 (벽 자리)
        bool _wall;
        WorldBuilder.WallSlot _fromSlot, _slot;
        Vector2 _wallGrab;       // 누른 점 - 창문 가운데

        // 의자: 책상 앞 자리
        readonly List<Vector2Int> _seatCells = new List<Vector2Int>();
        bool _hasDesk;
        int _seatRot;

        // 바닥 격자
        Transform _grid;
        readonly List<SpriteRenderer> _gridCells = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> _fills = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> _seatMarks = new List<SpriteRenderer>();

        static readonly Color Invalid = new Color(1f, 0.55f, 0.55f, 0.9f);
        static readonly Color Lifted = new Color(1f, 1f, 1f, 0.92f);
        static readonly Color WallLifted = new Color(1f, 0.93f, 0.75f, 1f);
        static readonly Color GridLine = new Color(1f, 1f, 1f, 0.42f);
        static readonly Color FillOk = new Color(0.45f, 1f, 0.55f, 0.5f);
        static readonly Color FillBad = new Color(1f, 0.35f, 0.35f, 0.55f);
        static readonly Color SeatMark = new Color(1f, 0.8f, 0.2f, 1f);

        public static bool Dragging => _instance != null && _instance._state == State.Dragging;
        static FurnitureMover _instance;

        void Awake() => _instance = this;

        void Update()
        {
            var p = Pointer.current;
            if (p == null || WorldBuilder.Room == null || Camera.main == null) return;
            Vector2 pos = p.position.ReadValue();

            switch (_state)
            {
                case State.Idle:
                    if (!p.press.wasPressedThisFrame) break;
                    if (OverUiOrHero(pos)) break;
                    var f = Furniture.AtMovable(ToWorld(pos));
                    if (f == null) { Deselect(); break; }
                    _state = State.Pressing;
                    _item = f.item;
                    _pressTime = Time.unscaledTime;
                    _pressPos = pos;
                    break;

                case State.Pressing:
                    if (!p.press.isPressed) { _state = State.Idle; break; } // 짧게 누름: 아무것도 안 함
                    if (Time.unscaledTime - _pressTime >= HoldToMove || (pos - _pressPos).magnitude > DragStartPx)
                        BeginDrag(_pressPos);
                    break;

                case State.Dragging:
                    if (!_wall && _f == null) { EndDragVisuals(); _state = State.Idle; break; }
                    var kb = Keyboard.current;
                    var mouse = Mouse.current;
                    if ((kb != null && kb.rKey.wasPressedThisFrame) || (mouse != null && mouse.rightButton.wasPressedThisFrame))
                    {
                        if (_wall) SetWallSlot(WorldBuilder.ClampSlot(!_slot.left, _slot.index));
                        else _rot = (_rot + 1) & 3;
                        AudioManager.Play(Sfx.Tick);
                    }
                    if (!p.press.isPressed) { Drop(); break; }
                    if (_wall) UpdateWallDrag(pos); else UpdateDrag(pos);
                    break;
            }

            // 고른 가구는 살짝 반짝
            if (_state == State.Idle && _selected != null)
            {
                var sel = Furniture.Find(_selected);
                if (sel == null) Deselect();
                else
                {
                    float k = (Mathf.Sin(Time.time * 5f) + 1f) * 0.5f;
                    sel.SetTint(Color.Lerp(Color.white, new Color(1f, 0.93f, 0.75f), k * 0.6f));
                }
            }
        }

        static Vector2 ToWorld(Vector2 screen) => Camera.main.ScreenToWorldPoint(screen);

        /// <summary>UI(버튼·창) 위이거나 주인공 위면 가구 옮기기를 시작하지 않습니다 (주인공 들기가 먼저).</summary>
        static bool OverUiOrHero(Vector2 screen)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            var ped = new PointerEventData(es) { position = screen };
            var hits = new List<RaycastResult>();
            es.RaycastAll(ped, hits);
            foreach (var h in hits)
            {
                if (h.module is GraphicRaycaster) return true;
                if (h.gameObject != null && h.gameObject.GetComponentInParent<CharacterWander>() != null) return true;
            }
            return false;
        }

        void BeginDrag(Vector2 screen)
        {
            if (_selected != null && _selected != _item) Deselect();
            _selected = null;
            GameUI.I?.HideFurnitureTools();

            if (_item == WorldBuilder.WindowItem)
            {
                _wall = true;
                _fromSlot = _slot = WorldBuilder.Window;
                _wallGrab = ToWorld(screen) - WorldBuilder.WindowCenter(_slot);
                TintWindow(WallLifted);
                _state = State.Dragging;
                AudioManager.Play(Sfx.Open, 0.8f);
                return;
            }

            _wall = false;
            _f = Furniture.Find(_item);
            if (_f == null || !WorldBuilder.TryGetPlacement(_item, out _from)) { _state = State.Idle; return; }

            // 주인공이 이 가구를 쓰고 있었다면 그만두게
            var hero = FindFirstObjectByType<CharacterWander>();
            if (hero != null && hero.IsUsing(_item)) { hero.PrepareForRebuild(); hero.ResumeAfterRebuild(); }

            _c = _from.c0; _r = _from.r0; _rot = _from.rot;
            _grab = WorldBuilder.Room.WorldToCell(ToWorld(screen)) - new Vector2Int(_c, _r);

            _renderers.Clear();
            foreach (var sr in _f.GetComponentsInChildren<SpriteRenderer>(true)) _renderers.Add((sr, sr.sortingOrder));
            int lift = 30000 - _f.sr.sortingOrder; // 끄는 동안은 모든 것 위에
            foreach (var (sr, order) in _renderers) sr.sortingOrder = order + lift;

            // 의자를 들면 책상 앞 자리를 알려 줌
            _hasDesk = _item == "chair" && WorldBuilder.TryGetDeskSeatCells(_seatCells, out _seatRot);
            if (!_hasDesk) _seatCells.Clear();

            ShowGrid();
            _state = State.Dragging;
            AudioManager.Play(Sfx.Open, 0.8f);
        }

        void UpdateDrag(Vector2 screen)
        {
            var cell = WorldBuilder.Room.WorldToCell(ToWorld(screen)) - _grab;
            _c = cell.x; _r = cell.y;
            // 의자를 책상 앞 자리에 대면 책상을 보도록 저절로 돌림
            if (_hasDesk && _seatCells.Contains(new Vector2Int(_c, _r))) _rot = _seatRot;
            _valid = WorldBuilder.CanPlace(_item, _c, _r, _rot);

            var pos = WorldBuilder.PreviewPosition(_item, _c, _r, _rot, out _);
            _f.transform.position = pos + new Vector2(0f, 3f / Art.PPU); // 살짝 들어 올림
            ShowRot(_rot);
            var tint = _valid ? Lifted : Invalid;
            foreach (var (sr, _) in _renderers) if (sr != null) sr.color = tint;

            UpdateGrid();
        }

        /// <summary>끄는 가구를 그 방향으로 보여 줌: 뒤집힘은 좌우 반전, 뒷모습은 그림을 바꿈.</summary>
        void ShowRot(int rot)
        {
            _f.transform.localScale = new Vector3(WorldBuilder.RotFlip(rot) ? -1f : 1f, 1f, 1f);
            var s = WorldBuilder.PropSprite(_item, rot);
            if (s != null && _f.sr != null) _f.sr.sprite = s;
        }

        void UpdateWallDrag(Vector2 screen)
        {
            var s = WorldBuilder.NearestWindowSlot(ToWorld(screen) - _wallGrab);
            if (s != _slot)
            {
                SetWallSlot(s);
                AudioManager.Play(Sfx.Tick, 0.6f);
            }
        }

        void SetWallSlot(WorldBuilder.WallSlot s)
        {
            _slot = s;
            WorldBuilder.PreviewWindow(s); // 벽을 다시 그려서 창문이 그 자리에
            TintWindow(WallLifted);
        }

        static void TintWindow(Color c) => Furniture.Find(WorldBuilder.WindowItem)?.SetTint(c);

        void Drop()
        {
            _state = State.Idle;
            if (_wall)
            {
                _wall = false;
                TintWindow(Color.white);
                if (_slot != _fromSlot)
                {
                    AudioManager.Play(Sfx.Toggle);
                    WorldBuilder.WindowToPlacement(_slot, out int wc, out int wr, out bool wf);
                    GameManager.I?.SetPlacement(WorldBuilder.WindowItem, wc, wr, wf); // 방을 다시 만듭니다
                }
                else WorldBuilder.PreviewWindow(null);
                Select(_item);
                return;
            }

            EndDragVisuals();
            bool changed = _c != _from.c0 || _r != _from.r0 || _rot != _from.rot;
            foreach (var (sr, order) in _renderers)
                if (sr != null) { sr.sortingOrder = order; sr.color = Color.white; }

            if (_valid && changed)
            {
                AudioManager.Play(Sfx.Toggle);
                GameManager.I?.SetPlacement(_item, _c, _r, WorldBuilder.RotFlip(_rot), WorldBuilder.RotBack(_rot)); // 방을 다시 만듭니다
            }
            else
            {
                if (!_valid) AudioManager.Play(Sfx.Error);
                // 원래 자리로
                _f.transform.position = WorldBuilder.PreviewPosition(_item, _from.c0, _from.r0, _from.rot, out _);
                ShowRot(_from.rot);
            }
            _renderers.Clear();
            _f = null;
            Select(_item);
        }

        void Select(string item)
        {
            _selected = item;
            GameUI.I?.ShowFurnitureTools(item, () => Rotate(item), Deselect);
        }

        void Deselect()
        {
            if (_selected != null) Furniture.Find(_selected)?.SetTint(Color.white);
            _selected = null;
            GameUI.I?.HideFurnitureTools();
        }

        /// <summary>제자리에서 90도 돌립니다. 그 자리가 막히면 가장 가까운 빈 자리로. 창문은 다른 쪽 벽으로.</summary>
        void Rotate(string item)
        {
            if (item == WorldBuilder.WindowItem)
            {
                var cur = WorldBuilder.Window;
                WorldBuilder.WindowToPlacement(WorldBuilder.ClampSlot(!cur.left, cur.index), out int wc, out int wr, out bool wf);
                AudioManager.Play(Sfx.Toggle);
                GameManager.I?.SetPlacement(item, wc, wr, wf);
                return;
            }
            if (!WorldBuilder.TryGetPlacement(item, out var pl)) return;
            int rot = (pl.rot + 1) & 3; // 90도씩: 앞면 SW → SE → NE → NW
            if (WorldBuilder.FindFreeSpot(item, pl.c0, pl.r0, rot, out int c, out int r, out int f) && f == rot)
            {
                var hero = FindFirstObjectByType<CharacterWander>();
                if (hero != null && hero.IsUsing(item)) { hero.PrepareForRebuild(); hero.ResumeAfterRebuild(); }
                AudioManager.Play(Sfx.Toggle);
                GameManager.I?.SetPlacement(item, c, r, WorldBuilder.RotFlip(rot), WorldBuilder.RotBack(rot));
            }
            else AudioManager.Play(Sfx.Error); // 돌려 놓을 자리가 없음
        }

        // ───────── 바닥 격자 ─────────

        void ShowGrid()
        {
            var room = WorldBuilder.Room;
            if (_grid == null)
            {
                _grid = new GameObject("MoveGrid").transform;
                _grid.SetParent(transform, false);
            }
            _grid.gameObject.SetActive(true);

            int n = room.width * room.height;
            while (_gridCells.Count < n) _gridCells.Add(NewCell("Line", CellLine, GridOrder));
            for (int i = 0; i < _gridCells.Count; i++)
            {
                var sr = _gridCells[i];
                bool on = i < n;
                sr.gameObject.SetActive(on);
                if (!on) continue;
                sr.transform.position = room.CellToWorld(i % room.width, i / room.width);
                sr.color = GridLine;
            }

            while (_seatMarks.Count < _seatCells.Count) _seatMarks.Add(NewCell("Seat", CellFill, GridOrder + 1));
            for (int i = 0; i < _seatMarks.Count; i++)
            {
                bool on = i < _seatCells.Count;
                _seatMarks[i].gameObject.SetActive(on);
                if (on) _seatMarks[i].transform.position = room.CellToWorld(_seatCells[i]);
            }
            UpdateGrid();
        }

        void UpdateGrid()
        {
            if (_grid == null) return;
            var room = WorldBuilder.Room;
            int used = 0;
            if (WorldBuilder.TryMakePlacement(_item, _c, _r, _rot, out var pl))
            {
                var color = _valid ? FillOk : FillBad;
                for (int c = pl.c0; c < pl.c0 + pl.cols; c++)
                    for (int r = pl.r0; r < pl.r0 + pl.rows; r++)
                    {
                        if (used == _fills.Count) _fills.Add(NewCell("Fill", CellFill, GridOrder + 2));
                        var sr = _fills[used++];
                        sr.gameObject.SetActive(true);
                        sr.transform.position = room.CellToWorld(c, r);
                        sr.color = color;
                    }
            }
            for (int i = used; i < _fills.Count; i++) _fills[i].gameObject.SetActive(false);

            // 책상 앞 자리: 노랗게 두근두근
            float k = (Mathf.Sin(Time.time * 6f) + 1f) * 0.5f;
            var mark = SeatMark;
            mark.a = Mathf.Lerp(0.45f, 0.9f, k);
            foreach (var sr in _seatMarks) if (sr.gameObject.activeSelf) sr.color = mark;
        }

        void EndDragVisuals()
        {
            if (_grid != null) _grid.gameObject.SetActive(false);
            _seatCells.Clear();
            _hasDesk = false;
        }

        SpriteRenderer NewCell(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_grid, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        static Sprite _cellLine, _cellFill;
        static Sprite CellLine => _cellLine != null ? _cellLine : (_cellLine = Diamond(false));
        static Sprite CellFill => _cellFill != null ? _cellFill : (_cellFill = Diamond(true));

        /// <summary>바닥 칸 하나 크기(32x16)의 마름모. 이웃 칸과 붙지 않게 살짝 안쪽으로 그립니다.</summary>
        static Sprite Diamond(bool fill)
        {
            const int w = 32, h = 16;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            bool Inside(int x, int y) =>
                x >= 0 && y >= 0 && x < w && y < h &&
                Mathf.Abs(x + 0.5f - w / 2f) / (w / 2f) + Mathf.Abs(y + 0.5f - h / 2f) / (h / 2f) <= 0.9f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!Inside(x, y)) continue;
                    bool edge = !Inside(x - 1, y) || !Inside(x + 1, y) || !Inside(x, y - 1) || !Inside(x, y + 1);
                    if (fill) px[y * w + x] = new Color32(255, 255, 255, (byte)(edge ? 255 : 150));
                    else if (edge) px[y * w + x] = new Color32(255, 255, 255, 255);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), Art.PPU, 0, SpriteMeshType.FullRect);
        }
    }
}
