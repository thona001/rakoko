using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;

namespace PhotoIdle
{
    /// <summary>
    /// 주인공 들어 옮기기 + 가구 쓰기.
    /// 길게 누르거나 끌면 집어 들고, 가구 위에 내려놓으면 그 가구를 씁니다 (침대: 자기, 컴퓨터: 앉아서 하기, 화분: 물 주기 …).
    /// 가만히 두어도 가끔 스스로 가구를 씁니다.
    /// </summary>
    public partial class CharacterWander : IPointerDownHandler, IPointerUpHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        const float HoldToLift = 0.35f;   // 이만큼 누르고 있으면 집어 듦
        const float LiftHeight = 0.45f;   // 들었을 때 발이 바닥에서 뜬 높이 (유닛)

        bool _pressing, _held, _suppressClick;
        float _pressTime;
        Vector2 _pointerScreen;
        float _swing;
        Vector3 _lastHeldPos;
        SpriteRenderer _shadow;
        Furniture _hover;

        // 가구를 쓰는 중인 상태
        Furniture _seat;                       // 앉아 있는 의자/책상
        Light2D _screenLight;                  // 켜 둔 모니터 불빛
        SpriteRenderer _can;                   // 물뿌리개
        readonly List<(Transform t, Vector2 v)> _drops = new List<(Transform, Vector2)>();
        Transform _bouncing;                   // 물 준 뒤 통통 튀는 화분

        static readonly string[] ComputerLines = { "방송 준비 중!", "타닥타닥…", "댓글 확인해야지~", "편집 중…", "오늘 썸네일 뭐로 하지?" };
        static readonly string[] ReadLines = { "어떤 책을 읽을까~", "음… 재밌다!", "한 장만 더…" };

        // ───────── 집어 들기 ─────────

        public void OnPointerDown(PointerEventData e)
        {
            _pressing = true;
            _suppressClick = false;
            _pressTime = Time.unscaledTime;
            _pointerScreen = e.position;
        }

        public void OnBeginDrag(PointerEventData e)
        {
            _pointerScreen = e.position;
            if (!_held) Lift();
        }

        public void OnDrag(PointerEventData e) => _pointerScreen = e.position;

        public void OnPointerUp(PointerEventData e)
        {
            _pressing = false;
            if (_held) Drop();
        }

        public void OnEndDrag(PointerEventData e)
        {
            _pressing = false;
            if (_held) Drop();
        }

        void Update()
        {
            if (_pressing && !_held && Time.unscaledTime - _pressTime >= HoldToLift) Lift();
        }

        void Lift()
        {
            if (_held) return;
            StopAllCoroutines();
            EndActivity();
            WakeUp();
            _held = true;
            _suppressClick = true;
            _busyReacting = false;
            _walking = false;
            _dozing = false;
            _breathRate = 1f;
            body.color = Color.white;
            visual.localPosition = Vector3.zero;
            visual.localScale = new Vector3(Mathf.Sign(visual.localScale.x), 1f, 1f);
            if (sprites != null) _dir = HeroSpriteSet.FrontDir;

            if (_shadow == null)
            {
                _shadow = new GameObject("Shadow").AddComponent<SpriteRenderer>();
                _shadow.transform.SetParent(transform, false);
                _shadow.sprite = Art.Shadow();
                _shadow.sortingOrder = -31000; // 바닥·러그 위, 가구 아래
            }
            _shadow.transform.localPosition = new Vector3(0f, -LiftHeight, 0f);
            _shadow.enabled = true;
            _lastHeldPos = transform.position;

            GameUI.I?.ShowBubble(transform, "으앗!", 1f);
            AudioManager.Play(Sfx.Open, 0.8f);
        }

        Vector2 PointerWorld()
        {
            var cam = Camera.main;
            return cam != null ? (Vector2)cam.ScreenToWorldPoint(_pointerScreen) : (Vector2)transform.position;
        }

        /// <summary>들고 있는 동안: 커서에 머리 쪽이 매달려 따라오고, 움직이는 만큼 살짝 흔들립니다.</summary>
        void UpdateHeld()
        {
            Vector2 p = PointerWorld();
            transform.position = p - Vector2.up * (HeadHeight * 0.8f);

            float vx = (transform.position.x - _lastHeldPos.x) / Mathf.Max(Time.deltaTime, 0.001f);
            _lastHeldPos = transform.position;
            _swing = Mathf.Lerp(_swing, Mathf.Clamp(-vx * 3f, -12f, 12f), Time.deltaTime * 10f);
            visual.localRotation = Quaternion.Euler(0f, 0f, Mathf.Round(_swing / 3f) * 3f);

            _breathTime += Time.deltaTime * 2f; // 버둥버둥 (숨쉬기 빠르게)
            body.sortingOrder = 32000;
            if (sprites != null) body.sprite = sprites.Breathing(HeroSpriteSet.FrontDir, _breathTime);

            // 커서 아래 가구: 따뜻하게 깜빡이고 무엇을 할지 말풍선으로 알려줌
            var f = Furniture.At(p);
            if (f != _hover) SetHover(f);
            if (_hover != null)
            {
                float k = (Mathf.Sin(Time.time * 8f) + 1f) * 0.5f;
                _hover.sr.color = Color.Lerp(Color.white, new Color(1f, 0.9f, 0.65f), k);
            }
        }

        void SetHover(Furniture f)
        {
            bool had = _hover != null;
            if (_hover != null && _hover.sr != null) _hover.sr.color = Color.white;
            _hover = f;
            if (f == null)
            {
                if (had && _held) GameUI.I?.HideBubble(transform);
                return;
            }

            // 무엇을 할지는 주인공 머리 위에 (가구 위에 띄우면 뒷벽 가구는 화면 위 HUD 에 가려짐)
            GameUI.I?.ShowBubble(transform, f.ActionLabel + "?", 30f);
            AudioManager.Play(Sfx.Tick, 0.6f);
        }

        void Drop()
        {
            _held = false;
            _pressing = false;
            visual.localRotation = Quaternion.identity;
            _swing = 0f;
            if (_shadow != null) _shadow.enabled = false;

            var target = _hover;
            SetHover(null);
            GameUI.I?.HideBubble(transform);

            if (target != null)
            {
                transform.position = room.CellToWorld(target.standCell);
                _brain = StartCoroutine(UseThenLive(target, false));
            }
            else
            {
                var ground = (Vector2)transform.position - Vector2.up * LiftHeight;
                transform.position = room.CellToWorld(room.NearestWalkable(room.WorldToCell(ground)));
                _brain = StartCoroutine(LandThenLive());
            }
        }

        /// <summary>방을 다시 만들 때: 들고 있던 걸 조용히 내려놓습니다 (가구가 곧 사라짐).</summary>
        void CancelHold()
        {
            _pressing = false;
            SetHover(null);
            if (!_held) return;
            _held = false;
            visual.localRotation = Quaternion.identity;
            _swing = 0f;
            if (_shadow != null) _shadow.enabled = false;
            var ground = (Vector2)transform.position - Vector2.up * LiftHeight;
            transform.position = room.CellToWorld(room.NearestWalkable(room.WorldToCell(ground)));
        }

        IEnumerator LandThenLive()
        {
            AudioManager.Play(Sfx.Tick);
            yield return Hop(6f, 0.2f);
            GameUI.I?.ShowBubble(transform, "휴~ 내려왔다", 1.2f);
            yield return new WaitForSeconds(1f);
            yield return Brain();
        }

        IEnumerator Hop(float px, float time)
        {
            for (float t = 0; t < time; t += Time.deltaTime)
            {
                visual.localPosition = new Vector3(0f, Mathf.Round(Mathf.Sin(t / time * Mathf.PI) * px) / Art.PPU, 0f);
                yield return null;
            }
            visual.localPosition = Vector3.zero;
        }

        /// <summary>가구를 쓰고 나서 평소처럼 돌아다닙니다 (React 가 _brain 을 멈추면 같이 멈춤).</summary>
        IEnumerator UseThenLive(Furniture f, bool walk)
        {
            yield return UseFurniture(f, walk);
            EndActivity();
            yield return new WaitForSeconds(0.6f);
            yield return Brain();
        }

        // ───────── 가구 쓰기 ─────────

        /// <summary>가구 하나를 골라 스스로 씁니다 (Brain 에서 가끔).</summary>
        IEnumerator UseRandomFurniture()
        {
            var options = new List<Furniture>();
            foreach (var f in Furniture.All)
                if (f.use == FurnitureUse.Computer || f.use == FurnitureUse.Sit || f.use == FurnitureUse.Water || f.use == FurnitureUse.Read)
                    options.Add(f);
            if (options.Count == 0) { yield return Talk(); yield break; }
            yield return UseFurniture(options[Random.Range(0, options.Count)], true);
            EndActivity();
        }

        IEnumerator UseFurniture(Furniture f, bool walk)
        {
            if (f == null) yield break;
            if (walk)
            {
                yield return WalkTo(f.standCell);
                if (f == null || room.WorldToCell(transform.position) != f.standCell) yield break; // 못 감
            }
            else
            {
                AudioManager.Play(Sfx.Tick);
                yield return Hop(4f, 0.15f);
            }

            switch (f.use)
            {
                case FurnitureUse.Sleep:
                    if (bed != null && sprites != null && sprites.Sleeping(0f) != null) yield return SleepInBed();
                    break;
                case FurnitureUse.Nap:
                    yield return Doze();
                    break;
                case FurnitureUse.Computer:
                case FurnitureUse.Sit:
                    yield return SitAndUse(f);
                    break;
                case FurnitureUse.Water:
                    yield return WaterPlant(f);
                    break;
                case FurnitureUse.Lamp:
                    yield return ToggleLamp(f);
                    break;
                case FurnitureUse.Read:
                    yield return Read(f);
                    break;
            }
        }

        IEnumerator SitAndUse(Furniture f)
        {
            bool computer = f.use == FurnitureUse.Computer;
            _dir = f.faceDir;
            if (f.hasSeat)
            {
                _seat = f;
                transform.position = f.seatPos - Vector2.up * SeatDrop;
                if (f.seatFront != null) f.seatFront.enabled = true;
                AudioManager.Play(Sfx.Tick, 0.6f); // 털썩
            }

            if (computer)
            {
                _screenLight = f.glow;
                if (_screenLight == null)
                    foreach (var o in Furniture.All) if (o.item == "desk") _screenLight = o.glow;
                if (_screenLight != null) _screenLight.enabled = true;
            }

            float until = Time.time + (computer ? Random.Range(10f, 14f) : Random.Range(5f, 7f));
            GameUI.I?.ShowBubble(transform, computer ? "컴퓨터 하자~" : "의자 편하다~", 1.6f);
            float nextLine = Time.time + 2.5f;
            while (Time.time < until)
            {
                if (_screenLight != null) _screenLight.intensity = 0.25f + Mathf.PerlinNoise(Time.time * 3f, 0f) * 0.15f; // 화면 깜빡임
                if (computer && Time.time >= nextLine)
                {
                    GameUI.I?.ShowBubble(transform, ComputerLines[Random.Range(0, ComputerLines.Length)], 2f);
                    if (Random.value < 0.5f) AudioManager.Play(Sfx.Tick, 0.5f);
                    nextLine = Time.time + Random.Range(3f, 4.5f);
                }
                yield return null;
            }
            EndActivity();
            _dir = HeroSpriteSet.FrontDir;
            GameUI.I?.ShowBubble(transform, computer ? "오늘은 여기까지!" : "영차", 1.2f);
            yield return new WaitForSeconds(1f);
        }

        IEnumerator WaterPlant(Furniture f)
        {
            _dir = f.faceDir;
            GameUI.I?.ShowBubble(transform, "물 줄게~", 1.2f);

            _can = new GameObject("WateringCan").AddComponent<SpriteRenderer>();
            _can.sprite = Art.WateringCan();
            _can.transform.SetParent(transform, false);
            // 기울였을 때 물 나오는 끝이 화분 한가운데 조금 위에 오도록 물뿌리개 자리를 정합니다
            var plantRect = f.VisibleRect;
            const float Tilt = -24f;
            Vector2 spoutOff = (Art.WateringCanSpoutPx - _can.sprite.pivot) / Art.PPU;
            Vector2 tilted = Quaternion.Euler(0f, 0f, Tilt) * spoutOff;
            Vector2 wantSpout = new Vector2(plantRect.center.x, plantRect.yMax + 0.22f);
            Vector2 canLocal = wantSpout - tilted - (Vector2)transform.position;
            canLocal.x = Mathf.Clamp(canLocal.x, 0.08f, 0.45f);
            canLocal.y = Mathf.Clamp(canLocal.y, 0.55f, HeadHeight * 1.1f);
            _can.transform.localPosition = new Vector3(Mathf.Round(canLocal.x * Art.PPU) / Art.PPU, Mathf.Round(canLocal.y * Art.PPU) / Art.PPU, 0f);
            _can.sortingOrder = body.sortingOrder + 1; // 머리 옆으로 들어 올림 (잘 보이게 앞에)
            var spout = new GameObject("Spout").transform;
            spout.SetParent(_can.transform, false);
            spout.localPosition = (Art.WateringCanSpoutPx - _can.sprite.pivot) / Art.PPU;
            AudioManager.Play(Sfx.Toggle, 0.7f);
            yield return new WaitForSeconds(0.5f);

            // 기울여서 물 붓기
            _can.transform.localRotation = Quaternion.Euler(0f, 0f, Tilt);
            float targetY = plantRect.yMax - 0.12f; // 잎 위에 떨어지면 사라짐
            int dropOrder = body.sortingOrder + 2;
            float end = Time.time + 2.6f, nextDrop = 0f;
            while (Time.time < end || _drops.Count > 0)
            {
                _can.sortingOrder = body.sortingOrder + 1;
                if (Time.time < end && Time.time >= nextDrop)
                {
                    nextDrop = Time.time + 0.07f;
                    var d = new GameObject("Drop").AddComponent<SpriteRenderer>();
                    d.sprite = Art.WaterDrop();
                    d.sortingOrder = dropOrder;
                    d.transform.position = spout.position;
                    _drops.Add((d.transform, new Vector2(Random.Range(0.05f, 0.2f), Random.Range(-0.3f, 0f))));
                }
                for (int i = _drops.Count - 1; i >= 0; i--)
                {
                    var (t, v) = _drops[i];
                    v.y -= 7f * Time.deltaTime;
                    t.position += (Vector3)(v * Time.deltaTime);
                    _drops[i] = (t, v);
                    if (t.position.y < targetY) { Destroy(t.gameObject); _drops.RemoveAt(i); }
                }
                if (Time.time >= end) _can.transform.localRotation = Quaternion.identity;
                yield return null;
            }
            Destroy(_can.gameObject);
            _can = null;

            // 화분이 기뻐서 통통
            _bouncing = f.transform;
            AudioManager.Play(Sfx.Rare, 0.35f);
            GameUI.I?.ShowBubble(transform, f.item == "plant_flower" ? "꽃이 활짝 폈다!" : "쑥쑥 자라라~", 1.8f);
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                float k = Mathf.Sin(t / 0.5f * Mathf.PI * 2f) * Mathf.Exp(-t * 4f);
                f.transform.localScale = new Vector3(1f - k * 0.08f, 1f + k * 0.12f, 1f);
                yield return null;
            }
            f.transform.localScale = Vector3.one;
            _bouncing = null;
            _dir = HeroSpriteSet.FrontDir;
            yield return new WaitForSeconds(1.2f);
        }

        IEnumerator ToggleLamp(Furniture f)
        {
            _dir = f.faceDir;
            yield return new WaitForSeconds(0.4f);
            if (f.glow != null)
            {
                f.glow.enabled = !f.glow.enabled;
                GameUI.I?.ShowBubble(transform, f.glow.enabled ? "불 켜야지~" : "불 꺼야지", 1.4f);
            }
            AudioManager.Play(Sfx.Toggle);
            yield return new WaitForSeconds(1.2f);
            _dir = HeroSpriteSet.FrontDir;
        }

        IEnumerator Read(Furniture f)
        {
            _dir = f.faceDir;
            float until = Time.time + Random.Range(7f, 9f);
            int line = 0;
            while (Time.time < until)
            {
                GameUI.I?.ShowBubble(transform, ReadLines[line++ % ReadLines.Length], 2.2f);
                AudioManager.Play(Sfx.Reveal, 0.4f); // 책장 넘기는 소리
                yield return new WaitForSeconds(2.8f);
            }
            _dir = HeroSpriteSet.FrontDir;
        }

        /// <summary>하던 가구 쓰기를 깔끔하게 끝냅니다 (일어나기, 불 끄기, 물뿌리개 치우기).</summary>
        void EndActivity()
        {
            if (_seat != null)
            {
                if (_seat.seatFront != null) _seat.seatFront.enabled = false;
                transform.position = room.CellToWorld(_seat.standCell);
                _seat = null;
            }
            if (_screenLight != null) { _screenLight.enabled = false; _screenLight = null; }
            if (_can != null) { Destroy(_can.gameObject); _can = null; }
            foreach (var (t, _) in _drops) if (t != null) Destroy(t.gameObject);
            _drops.Clear();
            if (_bouncing != null) { _bouncing.localScale = Vector3.one; _bouncing = null; }
        }

        /// <summary>앉았을 때 그림 아래에서 잘라낼 줄 수 (치마 아래 다리 — 책상 밑으로 뻗어 안 보임). 주인공 그림 픽셀 단위.</summary>
        public static int SeatCutPx = 17;
        /// <summary>앉았을 때 서 있을 때보다 내려가는 높이 (유닛).</summary>
        public static float SeatDrop = 0.1875f; // 6px: 방석에 폭 앉음

        static readonly Dictionary<Sprite, Sprite> _seated = new Dictionary<Sprite, Sprite>();

        /// <summary>다리를 잘라낸 앉은 그림. 남은 부분은 서 있을 때와 같은 자리에 그려지도록 피벗을 맞춥니다.</summary>
        static Sprite Seated(Sprite s)
        {
            if (s == null || SeatCutPx <= 0) return s;
            if (_seated.TryGetValue(s, out var c) && c != null) return c;
            var r = s.rect;
            int cut = Mathf.Min(SeatCutPx, (int)r.height - 1);
            var pivotPx = new Vector2(s.pivot.x, s.pivot.y - cut);
            c = Sprite.Create(s.texture, new Rect(r.x, r.y + cut, r.width, r.height - cut),
                new Vector2(pivotPx.x / r.width, pivotPx.y / (r.height - cut)), s.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            c.name = s.name + "_seated";
            _seated[s] = c;
            return c;
        }

        /// <summary>LateUpdate 에서 먼저 처리하는 특별한 자세. true 면 평소 그림 갱신을 건너뜁니다.</summary>
        bool UpdateSpecialPose()
        {
            if (_held) { UpdateHeld(); return true; }
            if (_seat != null && sprites != null)
            {
                _breathTime += Time.deltaTime;
                body.sortingOrder = _seat.seatOrder; // 방석 위, 등받이 뒤
                body.sprite = Seated(sprites.Breathing(_seat.faceDir, _breathTime));
                return true;
            }
            return false;
        }
    }
}
