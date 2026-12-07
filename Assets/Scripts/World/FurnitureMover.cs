using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PhotoIdle
{
    /// <summary>
    /// 가구 옮기기: 가구를 길게 누르면(또는 누른 채 끌면) 들어 올려 칸에 맞춰 따라오고, 놓으면 그 자리에 놓입니다.
    /// 끄는 동안 R 키·오른쪽 클릭으로 90도 돌리고, 놓은 뒤에는 가구 위에 [회전] [완료] 버튼이 뜹니다.
    /// 놓을 수 없는 자리(벽 밖, 다른 가구와 겹침)는 빨갛게 보이고, 거기서 놓으면 원래 자리로 돌아갑니다.
    /// </summary>
    public class FurnitureMover : MonoBehaviour
    {
        const float HoldToMove = 0.4f;
        const float DragStartPx = 24f;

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
        bool _flip, _valid;
        WorldBuilder.Placement _from;
        readonly List<(SpriteRenderer sr, int order)> _renderers = new List<(SpriteRenderer, int)>();

        static readonly Color Invalid = new Color(1f, 0.55f, 0.55f, 0.9f);
        static readonly Color Lifted = new Color(1f, 1f, 1f, 0.92f);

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
                    if (_f == null) { _state = State.Idle; break; }
                    var kb = Keyboard.current;
                    var mouse = Mouse.current;
                    if ((kb != null && kb.rKey.wasPressedThisFrame) || (mouse != null && mouse.rightButton.wasPressedThisFrame))
                    {
                        _flip = !_flip;
                        AudioManager.Play(Sfx.Tick);
                    }
                    if (!p.press.isPressed) { Drop(); break; }
                    UpdateDrag(pos);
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
                    sel.sr.color = Color.Lerp(Color.white, new Color(1f, 0.93f, 0.75f), k * 0.6f);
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
            _f = Furniture.Find(_item);
            if (_f == null || !WorldBuilder.TryGetPlacement(_item, out _from)) { _state = State.Idle; return; }
            if (_selected != null && _selected != _item) Deselect();
            _selected = null;
            GameUI.I?.HideFurnitureTools();

            // 주인공이 이 가구를 쓰고 있었다면 그만두게
            var hero = FindFirstObjectByType<CharacterWander>();
            if (hero != null && hero.IsUsing(_item)) { hero.PrepareForRebuild(); hero.ResumeAfterRebuild(); }

            _c = _from.c0; _r = _from.r0; _flip = _from.flip;
            _grab = WorldBuilder.Room.WorldToCell(ToWorld(screen)) - new Vector2Int(_c, _r);

            _renderers.Clear();
            foreach (var sr in _f.GetComponentsInChildren<SpriteRenderer>(true)) _renderers.Add((sr, sr.sortingOrder));
            int lift = 30000 - _f.sr.sortingOrder; // 끄는 동안은 모든 것 위에
            foreach (var (sr, order) in _renderers) sr.sortingOrder = order + lift;

            _state = State.Dragging;
            AudioManager.Play(Sfx.Open, 0.8f);
        }

        void UpdateDrag(Vector2 screen)
        {
            var cell = WorldBuilder.Room.WorldToCell(ToWorld(screen)) - _grab;
            _c = cell.x; _r = cell.y;
            _valid = WorldBuilder.CanPlace(_item, _c, _r, _flip);

            var pos = WorldBuilder.PreviewPosition(_item, _c, _r, _flip, out _);
            _f.transform.position = pos + new Vector2(0f, 3f / Art.PPU); // 살짝 들어 올림
            _f.transform.localScale = new Vector3(_flip ? -1f : 1f, 1f, 1f);
            var tint = _valid ? Lifted : Invalid;
            foreach (var (sr, _) in _renderers) if (sr != null) sr.color = tint;
        }

        void Drop()
        {
            _state = State.Idle;
            bool changed = _c != _from.c0 || _r != _from.r0 || _flip != _from.flip;
            foreach (var (sr, order) in _renderers)
                if (sr != null) { sr.sortingOrder = order; sr.color = Color.white; }

            if (_valid && changed)
            {
                AudioManager.Play(Sfx.Toggle);
                GameManager.I?.SetPlacement(_item, _c, _r, _flip); // 방을 다시 만듭니다
            }
            else
            {
                if (!_valid) AudioManager.Play(Sfx.Error);
                // 원래 자리로
                _f.transform.position = WorldBuilder.PreviewPosition(_item, _from.c0, _from.r0, _from.flip, out _);
                _f.transform.localScale = new Vector3(_from.flip ? -1f : 1f, 1f, 1f);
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
            if (_selected != null)
            {
                var sel = Furniture.Find(_selected);
                if (sel != null) sel.sr.color = Color.white;
            }
            _selected = null;
            GameUI.I?.HideFurnitureTools();
        }

        /// <summary>제자리에서 90도 돌립니다. 그 자리가 막히면 가장 가까운 빈 자리로.</summary>
        void Rotate(string item)
        {
            if (!WorldBuilder.TryGetPlacement(item, out var pl)) return;
            bool flip = !pl.flip;
            if (WorldBuilder.FindFreeSpot(item, pl.c0, pl.r0, flip, out int c, out int r, out bool f) && f == flip)
            {
                var hero = FindFirstObjectByType<CharacterWander>();
                if (hero != null && hero.IsUsing(item)) { hero.PrepareForRebuild(); hero.ResumeAfterRebuild(); }
                AudioManager.Play(Sfx.Toggle);
                GameManager.I?.SetPlacement(item, c, r, flip);
            }
            else AudioManager.Play(Sfx.Error); // 돌려 놓을 자리가 없음
        }
    }
}
