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
        // (모니터 화면은 아래 "타자 치기" 의 _screen)
        SpriteRenderer _can;                   // 물뿌리개
        readonly List<(Transform t, Vector2 v)> _drops = new List<(Transform, Vector2)>();
        Transform _bouncing;                   // 물 준 뒤 통통 튀는 화분
        Vector3 _bounceBase = Vector3.one;

        static readonly string[] ComputerLines =
        {
            "타닥타닥…", "유튜브 댓글 확인해야지~", "다음 썸네일 뭐로 하지?", "팬아트 너무 귀엽다!", 
            "카페 구경 중~", "키몽이들 팬아트 보는 중!", "다시보기 올려야지", "다음 컨텐츠는 이거야!",
            "그림 연습 조금만…", "카페 공지 올려야지", "모캡 움직임 체크!", "새 컴퓨터 빠르다~",
        };
        static readonly string[] ReadLines = { "어떤 책을 읽을까~", "음… 재미없어!", "지루해…" };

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
                _hover.SetTint(Color.Lerp(Color.white, new Color(1f, 0.9f, 0.65f), k));
            }
        }

        void SetHover(Furniture f)
        {
            bool had = _hover != null;
            if (_hover != null) _hover.SetTint(Color.white);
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
            _using = f;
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
            _using = null;
        }

        IEnumerator SitAndUse(Furniture f)
        {
            bool computer = f.use == FurnitureUse.Computer;
            _dir = f.faceDir;
            if (f.hasSeat) yield return SitDown(f);

            if (computer)
            {
                _screen = f.screen;
                Furniture desk = f.item == "desk" ? f : null;
                foreach (var o in Furniture.All) if (o.item == "desk" && desk == null) desk = o;
                if (_screen == null && desk != null) _screen = desk.screen;
                ResetHands(desk != null ? desk.sr : null);
                _screen?.SetModes(); // 평소엔 모든 화면
                _screen?.SetOn(true);
                _typing = true;
                _keyVariant = 0;
                _nextKey = Time.time + 0.4f;
            }

            // 방송 일정 중이면 일정대로 (준비 / 방송 / 방종 뒤 작업), 아니면 잠깐 컴퓨터
            bool session = computer && StreamSchedule.Now() != StreamPhase.Free;
            float until = session ? 0f : Time.time + (computer ? Random.Range(12f, 16f) : Random.Range(5f, 7f));
            if (!session) GameUI.I?.ShowBubble(transform, computer ? "컴퓨터 하자~" : "의자 편하다~", 1.6f);
            float nextLine = Time.time + 2.5f;
            while (Time.time < until)
            {
                if (DeliveryBag.Pending != null) break; // 배달 왔다
                if (StreamSchedule.Now() != StreamPhase.Free && Desk != null)
                {
                    if (computer) session = true; // 방송 준비할 시간: 그대로 앉아서 시작
                    break;
                }
                if (computer) TypeTick();
                if (computer && Time.time >= nextLine)
                {
                    GameUI.I?.ShowBubble(transform, ComputerLines[Random.Range(0, ComputerLines.Length)], 2f);
                    nextLine = Time.time + Random.Range(3f, 4.5f);
                }
                yield return null;
            }
            if (session) yield return StreamSeated();
            // 컴퓨터를 끄고 의자에서 일어나 내려옴
            if (_screen != null) { _screen.SetOn(false); _screen = null; }
            _typing = false;
            _keyVariant = 0;
            if (!session) GameUI.I?.ShowBubble(transform, computer ? "오늘은 여기까지!" : "영차", 1.2f);
            if (_seat != null) yield return StandUp();
            EndActivity();
            _dir = HeroSpriteSet.FrontDir;
            yield return new WaitForSeconds(0.8f);
        }

        // ───────── 의자에 앉기 / 일어나기 ─────────

        const float SitHopTime = 0.26f, SitDownTime = 0.2f, SitPlopTime = 0.14f, StandUpTime = 0.16f;

        static Vector2 SnapPx(Vector2 p) => new Vector2(Mathf.Round(p.x * Art.PPU) / Art.PPU, Mathf.Round(p.y * Art.PPU) / Art.PPU);

        /// <summary>의자 쪽으로 폴짝 올라가서, 다리를 접으며 방석 위로 털썩 앉습니다.</summary>
        IEnumerator SitDown(Furniture f)
        {
            _seat = f;
            _seatK = 0f;
            _seatHop = true;   // 올라가는 동안은 의자 등받이 덮개 없이
            _dir = f.faceDir;
            Vector2 from = transform.position, to = f.seatPos;
            for (float t = 0f; t < SitHopTime; t += Time.deltaTime)
            {
                float u = t / SitHopTime;
                transform.position = SnapPx(Vector2.Lerp(from, to, u) + Vector2.up * (Mathf.Sin(u * Mathf.PI) * 5f / Art.PPU));
                yield return null;
            }
            transform.position = to;
            _seatHop = false;
            if (f.seatFront != null) f.seatFront.enabled = true;

            // 무릎을 접으며 내려앉음: 다리가 방석 아래로 접혀 들어가고 몸이 내려감
            for (float t = 0f; t < SitDownTime; t += Time.deltaTime)
            {
                float u = t / SitDownTime;
                _seatK = u * u;
                transform.position = SnapPx(to - Vector2.up * (SeatDrop * _seatK));
                yield return null;
            }
            _seatK = 1f;
            transform.position = to - Vector2.up * SeatDrop;
            AudioManager.Play(Sfx.Tick, 0.6f); // 털썩

            // 방석에 앉는 순간 살짝 눌렸다가 펴짐
            float sx = Mathf.Sign(visual.localScale.x);
            for (float t = 0f; t < SitPlopTime; t += Time.deltaTime)
            {
                float u = t / SitPlopTime;
                visual.localScale = new Vector3(sx * (1f + 0.04f * Mathf.Sin(u * Mathf.PI)), 1f - 0.07f * Mathf.Sin(u * Mathf.PI), 1f);
                yield return null;
            }
            visual.localScale = new Vector3(sx, 1f, 1f);
        }

        /// <summary>다리를 펴며 일어나서 의자 옆 칸으로 폴짝 내려옵니다.</summary>
        IEnumerator StandUp()
        {
            var f = _seat;
            if (f == null) yield break;
            Vector2 seat = f.seatPos;
            for (float t = 0f; t < StandUpTime; t += Time.deltaTime)
            {
                float u = t / StandUpTime;
                _seatK = 1f - u;
                transform.position = SnapPx(seat - Vector2.up * (SeatDrop * _seatK));
                yield return null;
            }
            _seatK = 0f;
            if (f.seatFront != null) f.seatFront.enabled = false;
            _seatHop = true;
            Vector2 to = room.CellToWorld(f.standCell);
            for (float t = 0f; t < SitHopTime; t += Time.deltaTime)
            {
                float u = t / SitHopTime;
                transform.position = SnapPx(Vector2.Lerp(seat, to, u) + Vector2.up * (Mathf.Sin(u * Mathf.PI) * 5f / Art.PPU));
                yield return null;
            }
            transform.position = to;
            _seat = null;
            _seatHop = false;
            _seatK = 1f;
        }

        IEnumerator WaterPlant(Furniture f)
        {
            _dir = f.faceDir;
            GameUI.I?.ShowBubble(transform, "물 줄게~", 1.2f);

            _can = new GameObject("WateringCan").AddComponent<SpriteRenderer>();
            _can.sprite = Art.WateringCan();
            _can.transform.SetParent(transform, false);
            var plantRect = f.VisibleRect;
            float tilt = -24f;

            if (WaterHandLocal(_dir, out var hand, out int dirX))
            {
                // 팔을 화분 쪽으로 뻗어 손잡이를 잡음. 왼쪽을 보면 물뿌리개도 좌우로 뒤집고 반대로 기울임
                _watering = true;
                _can.transform.localPosition = new Vector3(Mathf.Round(hand.x * Art.PPU) / Art.PPU, Mathf.Round(hand.y * Art.PPU) / Art.PPU, 0f);
                _can.transform.localScale = new Vector3(dirX, 1f, 1f);
                tilt *= dirX;
                _can.sortingOrder = body.sortingOrder - 1; // 손이 손잡이 위에 보이게
            }
            else
            {
                // 화면 쪽을 보고 있으면 팔 그림이 없어서 머리 옆에 들어 올림
                Vector2 spoutOff = (Art.WateringCanSpoutPx - _can.sprite.pivot) / Art.PPU;
                Vector2 tilted = Quaternion.Euler(0f, 0f, tilt) * spoutOff;
                Vector2 canLocal = new Vector2(plantRect.center.x, plantRect.yMax + 0.22f) - tilted - (Vector2)transform.position;
                canLocal.x = Mathf.Clamp(canLocal.x, 0.08f, 0.45f);
                canLocal.y = Mathf.Clamp(canLocal.y, 0.55f, HeadHeight * 1.1f);
                _can.transform.localPosition = new Vector3(Mathf.Round(canLocal.x * Art.PPU) / Art.PPU, Mathf.Round(canLocal.y * Art.PPU) / Art.PPU, 0f);
                _can.sortingOrder = body.sortingOrder + 1;
                dirX = 1;
            }
            var spout = new GameObject("Spout").transform;
            spout.SetParent(_can.transform, false);
            spout.localPosition = (Art.WateringCanSpoutPx - _can.sprite.pivot) / Art.PPU;
            AudioManager.Play(Sfx.Toggle, 0.7f);
            yield return new WaitForSeconds(0.5f);

            // 기울여서 물 붓기: 물방울은 화분 잎·흙 쪽으로 떨어지다 사라짐
            _can.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            yield return null;
            float targetY = Mathf.Min(plantRect.yMax - 0.12f, spout.position.y - 0.22f);
            targetY = Mathf.Max(targetY, plantRect.yMin + 0.12f);
            int dropOrder = body.sortingOrder + 2;
            float end = Time.time + 2.6f, nextDrop = 0f;
            while (Time.time < end || _drops.Count > 0)
            {
                _can.sortingOrder = _watering ? body.sortingOrder - 1 : body.sortingOrder + 1;
                if (Time.time < end && Time.time >= nextDrop)
                {
                    nextDrop = Time.time + 0.07f;
                    var d = new GameObject("Drop").AddComponent<SpriteRenderer>();
                    d.sprite = Art.WaterDrop();
                    d.sortingOrder = dropOrder;
                    d.transform.position = spout.position;
                    _drops.Add((d.transform, new Vector2(Random.Range(0.05f, 0.2f) * dirX, Random.Range(-0.3f, 0f))));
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
            _watering = false;

            // 화분이 기뻐서 통통 (돌려 놓은 화분은 뒤집힌 크기를 지킴)
            _bouncing = f.transform;
            _bounceBase = f.transform.localScale;
            AudioManager.Play(Sfx.Rare, 0.35f);
            GameUI.I?.ShowBubble(transform, f.item == "plant_flower" ? "꽃이 활짝 폈다!" : "쑥쑥 자라라~", 1.8f);
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                float k = Mathf.Sin(t / 0.5f * Mathf.PI * 2f) * Mathf.Exp(-t * 4f);
                f.transform.localScale = new Vector3(_bounceBase.x * (1f - k * 0.08f), _bounceBase.y * (1f + k * 0.12f), 1f);
                yield return null;
            }
            f.transform.localScale = _bounceBase;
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
            _seatK = 1f;
            _seatHop = false;
            if (visual != null) visual.localScale = new Vector3(Mathf.Sign(visual.localScale.x), 1f, 1f);
            if (_screen != null) { _screen.SetOn(false); _screen = null; }
            _typing = false;
            _keyVariant = 0;
            if (_can != null) { Destroy(_can.gameObject); _can = null; }
            foreach (var (t, _) in _drops) if (t != null) Destroy(t.gameObject);
            _drops.Clear();
            if (_bouncing != null) { _bouncing.localScale = _bounceBase; _bouncing = null; }
            _watering = false;
            _using = null;
            _inSession = false;
            _phoneHold = false;
            _injecting = false;
            if (_food != null) { Destroy(_food.gameObject); _food = null; }
            if (_eating != null) { GameManager.I?.EatDelivery(_eating); _eating = null; } // 먹던 건 다 먹은 걸로
        }

        /// <summary>앉았을 때 그림 아래에서 잘라낼 줄 수 (치마 아래 다리 — 책상 밑으로 뻗어 안 보임). 주인공 그림 픽셀 단위.</summary>
        public static int SeatCutPx = 17;
        /// <summary>앉았을 때 서 있을 때보다 내려가는 높이 (유닛).</summary>
        public static float SeatDrop = 0.1875f; // 6px: 방석에 폭 앉음

        static readonly Dictionary<(Sprite, int), Sprite> _seated = new Dictionary<(Sprite, int), Sprite>();

        /// <summary>앉는 정도 (0 = 서 있음, 1 = 다 앉음). 앉고 일어나는 동안 다리를 조금씩 접습니다.</summary>
        float _seatK = 1f;
        /// <summary>의자로 폴짝 올라가거나 내려오는 중 (아직 방석 위가 아님).</summary>
        bool _seatHop;

        /// <summary>
        /// 다리를 아래에서 cutPx 줄만큼 잘라낸 앉은 그림 (다리가 방석 아래로 접힘).
        /// 남은 부분은 서 있을 때와 같은 자리에 그려지도록 피벗을 맞춥니다.
        /// </summary>
        static Sprite Seated(Sprite s, int cutPx)
        {
            if (s == null || cutPx <= 0) return s;
            if (_seated.TryGetValue((s, cutPx), out var c) && c != null) return c;
            var r = s.rect;
            int cut = Mathf.Min(cutPx, (int)r.height - 1);
            var pivotPx = new Vector2(s.pivot.x, s.pivot.y - cut);
            c = Sprite.Create(s.texture, new Rect(r.x, r.y + cut, r.width, r.height - cut),
                new Vector2(pivotPx.x / r.width, pivotPx.y / (r.height - cut)), s.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            c.name = s.name + "_seated" + cut;
            _seated[(s, cutPx)] = c;
            return c;
        }

        /// <summary>가구를 쓰거나 조는 동안: 숨쉬기 프레임을 멈추고 가만히 있습니다.</summary>
        bool StandStill => _using != null || _seat != null || _dozing || _typing || _watering;

        /// <summary>LateUpdate 에서 먼저 처리하는 특별한 자세. true 면 평소 그림 갱신을 건너뜁니다.</summary>
        bool UpdateSpecialPose()
        {
            Sprite hands = null;
            Vector2? phone = null;
            bool special = SpecialPose(ref hands, ref phone);
            SetHands(hands);
            SetHandPhone(phone);
            SetBedPhone(_sleeping && _bedPhone && bed != null);
            return special;
        }

        bool SpecialPose(ref Sprite hands, ref Vector2? phone)
        {
            if (_held) { UpdateHeld(); return true; }
            if ((_phoneHold || _injecting || _eating != null) && sprites != null && _seat == null)
            {
                body.sortingOrder = IsoRoom.SortOrder(transform.position.y);
                // 서서 핸드폰 볼 때는 숨쉬기 (주사·먹기는 가만히)
                if (_phoneHold) _breathTime += Time.deltaTime * _breathRate;
                var s = sprites.Breathing(_dir, _phoneHold ? _breathTime : 0f, Blinking());
                body.sprite = HoldFrame(s, _dir, _eating != null ? _biteLift : _injecting ? _shotLift : 0, out var grip, _injecting && _shotLift >= 0, _phoneHold, _eating != null);   // 주사: 펜을 가슴 앞으로 모아 들면 가슴이 눌려 올라감
                if (_phoneHold || _injecting) phone = grip;
                else if (_food != null && grip.HasValue)
                {
                    _food.transform.position = body.transform.TransformPoint(grip.Value - Vector2.up * (3f / s.pixelsPerUnit));
                    _food.sortingOrder = body.sortingOrder + 1;
                }
                return true;
            }
            if (_seat != null && sprites != null)
            {
                // 방석 위, 등받이 뒤. 폴짝 오르내리는 동안은 서 있는 자리 기준 (의자 앞에 있으면 앞에)
                body.sortingOrder = _seatHop ? Mathf.Max(_seat.seatOrder, IsoRoom.SortOrder(transform.position.y)) : _seat.seatOrder;
                // 다 앉았으면 앉은 그림 (치마가 방석에 퍼지고 종아리를 앞으로 늘어뜨림), 앉는 중에는 다리를 조금씩 접은 그림
                bool closed = Blinking();
                var sit = _seatK >= 1f ? sprites.Sitting(_seat.faceDir, closed) : null;
                var s = sit != null ? sit : sprites.Breathing(_seat.faceDir, 0f, closed);
                if (_typing && sit != null)
                {
                    hands = HandsFrame(s, _seat.faceDir, _keyVariant);
                    s = ArmFrame(s, _seat.faceDir, HeroArms.Pose.Type, _keyVariant);
                }
                body.sprite = sit != null ? s : Seated(s, Mathf.RoundToInt(SeatCutPx * _seatK));
                return true;
            }
            if ((_typing || _watering) && sprites != null) // 의자 없이 서서 컴퓨터 / 물 주기
            {
                body.sortingOrder = IsoRoom.SortOrder(transform.position.y);
                var s = sprites.Breathing(_dir, 0f, Blinking()); // 가만히 서서
                if (_typing) hands = HandsFrame(s, _dir, _keyVariant);
                body.sprite = _typing ? ArmFrame(s, _dir, HeroArms.Pose.Type, _keyVariant)
                                      : ArmFrame(s, _dir, HeroArms.Pose.Water, 1);
                return true;
            }
            return false;
        }

        // ───────── 타자 치기 ─────────

        bool _typing, _watering;
        int _keyVariant;   // 0·1: 손을 키보드에 올림, 2·3: 손을 번갈아 살짝 들었다 누름
        float _nextKey;
        MonitorScreen _screen;
        SpriteRenderer _desk; // 쓰는 책상 (앞모습에서 손을 책상 앞에 그릴 때 기준)

        /// <summary>컴퓨터 쓰는 동안 매 프레임: 화면이 타자 장면이면 손을 키보드로 뻗어 두드리고, 가끔 쉽니다.</summary>
        void TypeTick()
        {
            if (_screen != null && !_screen.WantsTyping) { _keyVariant = 1; return; } // 방송 보는 중: 손은 키보드 위에 가만히
            if (Time.time < _nextKey) return;
            if (Random.value < 0.08f)
            {
                _keyVariant = 1; // 잠깐 생각
                _nextKey = Time.time + Random.Range(0.6f, 1.3f);
                return;
            }
            _keyVariant = _keyVariant == 2 ? 3 : 2;
            _screen?.Keystroke();
            if (Random.value < 0.35f) AudioManager.Play(Sfx.Tick, 0.18f); // 타닥
            _nextKey = Time.time + Random.Range(0.1f, 0.22f);
        }

        // ───────── 핸드폰 (서서 / 침대에서) ─────────

        static readonly Dictionary<(Sprite, int, bool, bool, bool), (Sprite s, Vector2 phone, bool visible)> _holdFrames = new Dictionary<(Sprite, int, bool, bool, bool), (Sprite, Vector2, bool)>();
        SpriteRenderer _handPhone, _bedPhoneArm;

        /// <summary>두 손을 가슴 앞으로 모아 (주사 펜·음식) 또는 화면 쪽 한 손으로 (oneHand: 핸드폰), 두 팔로 가슴 앞에서 (food: 먹기) 든 몸 그림. phone = 든 물건 자리 (몸 로컬, 유닛), 뒷모습이면 null (몸에 가려짐).</summary>
        static Sprite HoldFrame(Sprite s, string dir, int lift, out Vector2? phone, bool squeeze = false, bool oneHand = false, bool food = false)
        {
            phone = null;
            if (s == null || !TryRig(dir, HeroArms.Pose.Type, out var rig)) return s;
            if (!_holdFrames.TryGetValue((s, lift, squeeze, oneHand, food), out var f) || f.s == null)
            {
                var px = ReadPixels(s);
                if (px == null) return s;
                float x, y; bool visible;
                var drawn = oneHand ? HeroArms.HoldPhone(px, rig, out x, out y, out visible)
                          : food ? HeroArms.HoldFood(px, rig, lift, out x, out y, out visible)
                                    : HeroArms.Hold(px, rig, lift, out x, out y, out visible, squeeze);
                // 위에서 센 픽셀 → 스프라이트 피벗 기준 로컬 (1px 단위로)
                var local = new Vector2(Mathf.Round(x - s.pivot.x), Mathf.Round(HeroArms.H - y - s.pivot.y)) / s.pixelsPerUnit;
                f = (MakeSprite(drawn, s, "_phone"), local, visible);
                _holdFrames[(s, lift, squeeze, oneHand, food)] = f;
            }
            if (f.visible) phone = f.phone;
            return f.s;
        }

        void SetHandPhone(Vector2? local)
        {
            if (local == null || sprites == null || sprites.HandPhone == null)
            {
                if (_handPhone != null) _handPhone.enabled = false;
                return;
            }
            if (_handPhone == null)
            {
                _handPhone = new GameObject("HandPhone").AddComponent<SpriteRenderer>();
                _handPhone.transform.SetParent(body.transform, false);
            }
            _handPhone.sprite = _injecting && sprites.HandPen != null ? sprites.HandPen : sprites.HandPhone;
            _handPhone.transform.localPosition = local.Value;
            _handPhone.sharedMaterial = body.sharedMaterial;
            _handPhone.color = body.color;
            _handPhone.sortingOrder = body.sortingOrder + 1;
            _handPhone.enabled = true;
        }

        /// <summary>침대에서 이불 밖으로 꺼낸 팔 + 핸드폰 (이불보다 앞, 뒷모습 침대는 머리판 뒤).</summary>
        void SetBedPhone(bool on)
        {
            var s = on && sprites != null ? sprites.BedPhoneArm(bed.back, bed.flip) : null;
            if (s == null)
            {
                if (_bedPhoneArm != null) _bedPhoneArm.enabled = false;
                return;
            }
            if (_bedPhoneArm == null)
            {
                _bedPhoneArm = new GameObject("BedPhoneArm").AddComponent<SpriteRenderer>();
                _bedPhoneArm.transform.SetParent(body.transform, false);
            }
            _bedPhoneArm.sprite = s;
            _bedPhoneArm.sharedMaterial = body.sharedMaterial;
            _bedPhoneArm.color = body.color;
            _bedPhoneArm.sortingOrder = bed.sortingOrder + 3;
            _bedPhoneArm.enabled = true;
        }

        // ───────── 팔 자세 (HeroArms) ─────────

        /// <summary>물 주기 손 위치: 팔꿈치에서 (앞쪽, 위쪽) 픽셀.</summary>
        const int WaterHandDX = 11, WaterHandDY = -9;

        /// <summary>방향별 팔 정보. 물 주기는 뒷모습만, 타자는 앞모습(책상 앞에 손을 올림)도.</summary>
        static bool TryRig(string dir, HeroArms.Pose pose, out HeroArms.Rig rig)
        {
            if (dir == "north-east") { rig = HeroArms.NorthEast; return true; }
            if (dir == "north-west") { rig = HeroArms.NorthWest; return true; }
            if (pose == HeroArms.Pose.Type && dir == "south-east") { rig = HeroArms.SouthEast; return true; }
            if (pose == HeroArms.Pose.Type && dir == "south-west") { rig = HeroArms.SouthWest; return true; }
            rig = default;
            return false;
        }

        static readonly Dictionary<(Sprite, int), Sprite> _armFrames = new Dictionary<(Sprite, int), Sprite>();
        static readonly Dictionary<(Sprite, int), int[]> _armOver = new Dictionary<(Sprite, int), int[]>(); // 앞모습: 책상 앞에 그릴 팔 (가리기 전)

        /// <summary>팔 자세를 그린 몸 그림 (뒷모습: 앞으로 뻗은 팔, 앞모습: 책상으로 뻗은 팔). 팔 정보가 없는 방향은 그대로.</summary>
        static Sprite ArmFrame(Sprite s, string dir, HeroArms.Pose pose, int variant)
        {
            if (s == null || !TryRig(dir, pose, out var rig)) return s;
            int key = (int)pose * 10 + variant;
            if (_armFrames.TryGetValue((s, key), out var c) && c != null) return c;
            var px = ReadPixels(s);
            if (px == null) return s;

            int[] over = null;
            int[] drawn = pose == HeroArms.Pose.Type
                ? HeroArms.Type(px, rig, variant, out over)
                : HeroArms.Draw(px, rig, pose, WaterHandDX, WaterHandDY);
            c = MakeSprite(drawn, s, "_arm" + key);
            _armFrames[(s, key)] = c;
            _armOver[(s, key)] = over;
            return c;
        }

        /// <summary>주인공 그림 → ARGB int (위에서 센 줄). 크기가 다르거나 읽을 수 없으면 null.</summary>
        static int[] ReadPixels(Sprite s)
        {
            var r = s.rect;
            if ((int)r.width != HeroArms.W || (int)r.height != HeroArms.H || !s.texture.isReadable) return null;
            var src = s.texture.GetPixels32();
            int tw = s.texture.width;
            var px = new int[HeroArms.W * HeroArms.H];
            for (int y = 0; y < HeroArms.H; y++)
                for (int x = 0; x < HeroArms.W; x++)
                {
                    var p = src[((int)r.y + HeroArms.H - 1 - y) * tw + (int)r.x + x];
                    px[y * HeroArms.W + x] = (p.a << 24) | (p.r << 16) | (p.g << 8) | p.b;
                }
            return px;
        }

        /// <summary>ARGB int (위에서 센 줄) → 원래 그림과 같은 피벗의 스프라이트.</summary>
        static Sprite MakeSprite(int[] px, Sprite like, string suffix)
        {
            var outPx = new Color32[HeroArms.W * HeroArms.H];
            for (int y = 0; y < HeroArms.H; y++)
                for (int x = 0; x < HeroArms.W; x++)
                {
                    int v = px[y * HeroArms.W + x];
                    outPx[(HeroArms.H - 1 - y) * HeroArms.W + x] = new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, (byte)(v >> 24));
                }
            var tex = new Texture2D(HeroArms.W, HeroArms.H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(outPx);
            tex.Apply(false, true);
            var c = Sprite.Create(tex, new Rect(0, 0, HeroArms.W, HeroArms.H), new Vector2(like.pivot.x / HeroArms.W, like.pivot.y / HeroArms.H), like.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            c.name = like.name + suffix;
            return c;
        }

        // ───────── 앞모습 타자: 책상 앞에 겹쳐 그리는 손 ─────────
        // 앞모습(남동·남서)에서는 책상이 주인공보다 앞(카메라 쪽)이라 몸 그림에 그린 손이 책상에 가려집니다.
        // 그래서 책상 위로 올린 아래팔과 손만 따로 책상보다 앞에 그립니다. 모니터 뒷면·화분 뒤로 가는 곳은 빼고.

        SpriteRenderer _hands;
        readonly Dictionary<(Sprite, int), Sprite> _handFrames = new Dictionary<(Sprite, int), Sprite>(); // 이번 책상 자리 기준
        bool[] _handHidden; // 손을 그리지 않을 주인공 픽셀 (위에서 센 줄)

        /// <summary>책상 뒷모습 그림(desk_back.png, 위에서 센 픽셀)에서 모니터 뒷면과 화분 = 손이 가려지는 곳.</summary>
        static bool DeskBackHides(float x, float y) => x >= 10f && x <= 46f && y <= 36f + Mathf.Max(0f, x - 22f) * 0.25f;

        /// <summary>새로 책상에 앉을 때: 손 그림을 이 책상 자리에 맞춰 다시 만들게 합니다.</summary>
        void ResetHands(SpriteRenderer desk)
        {
            _desk = desk;
            _handFrames.Clear();
            _handHidden = null;
        }

        Sprite HandsFrame(Sprite s, string dir, int variant)
        {
            if (s == null || _desk == null) return null;
            int key = (int)HeroArms.Pose.Type * 10 + variant;
            if (_handFrames.TryGetValue((s, key), out var c)) return c;
            ArmFrame(s, dir, HeroArms.Pose.Type, variant); // 팔 그림과 함께 만들어 둔 원본
            if (!_armOver.TryGetValue((s, key), out var over) || over == null) { _handFrames[(s, key)] = null; return null; }

            if (_handHidden == null) _handHidden = HandHiddenMask(s);
            var px = (int[])over.Clone();
            for (int i = 0; i < px.Length; i++) if (_handHidden[i]) px[i] = 0;
            c = MakeSprite(px, s, "_hands" + variant);
            _handFrames[(s, key)] = c;
            return c;
        }

        /// <summary>주인공 픽셀마다 책상 그림의 어느 픽셀 위에 놓이는지 보고, 모니터·화분 뒤면 가립니다.</summary>
        bool[] HandHiddenMask(Sprite s)
        {
            var mask = new bool[HeroArms.W * HeroArms.H];
            var ds = _desk.sprite;
            if (ds == null || !ds.texture.name.EndsWith("_back")) return mask;
            for (int y = 0; y < HeroArms.H; y++)
                for (int x = 0; x < HeroArms.W; x++)
                {
                    var w = body.transform.TransformPoint(new Vector3((x + 0.5f - s.pivot.x) / s.pixelsPerUnit, (HeroArms.H - 1 - y + 0.5f - s.pivot.y) / s.pixelsPerUnit, 0f));
                    var l = _desk.transform.InverseTransformPoint(w);
                    float dx = l.x * ds.pixelsPerUnit + ds.pivot.x;
                    float dy = ds.rect.height - (l.y * ds.pixelsPerUnit + ds.pivot.y); // 위에서 센
                    mask[y * HeroArms.W + x] = DeskBackHides(dx, dy);
                }
            return mask;
        }

        void SetHands(Sprite s)
        {
            if (s == null)
            {
                if (_hands != null) _hands.enabled = false;
                return;
            }
            if (_hands == null)
            {
                _hands = new GameObject("Hands").AddComponent<SpriteRenderer>();
                _hands.transform.SetParent(body.transform, false);
            }
            _hands.sprite = s;
            _hands.sharedMaterial = body.sharedMaterial; // 방 조명도 몸과 똑같이
            _hands.color = body.color;
            _hands.sortingLayerID = body.sortingLayerID;
            _hands.flipX = body.flipX;
            _hands.sortingOrder = Mathf.Max(body.sortingOrder, _desk != null ? _desk.sortingOrder + 2 : 0) + 1; // 책상·모니터 화면보다 앞
            _hands.enabled = true;
        }

        /// <summary>물 주는 자세에서 손의 위치 (주인공 발 기준 로컬, 유닛). 북동·북서가 아니면 false.</summary>
        bool WaterHandLocal(string dir, out Vector2 local, out int dirX)
        {
            local = Vector2.zero; dirX = 1;
            if (sprites == null || !TryRig(dir, HeroArms.Pose.Water, out var rig)) return false;
            var s = sprites.Breathing(dir, 0f);
            if (s == null || (int)s.rect.width != HeroArms.W || (int)s.rect.height != HeroArms.H) return false;
            HeroArms.Hand(rig, WaterHandDX, WaterHandDY, out float hx, out float hy);
            local = new Vector2(hx - s.pivot.x, (HeroArms.H - hy) - s.pivot.y) / s.pixelsPerUnit;
            dirX = rig.dirX;
            return true;
        }

        /// <summary>주인공이 이 가구를 쓰는 중인지 (가구를 옮길 때 그만두게).</summary>
        public bool IsUsing(string item) => (_using != null && _using.item == item) || (_seat != null && _seat.item == item) || (_sleeping && item == "bed");
        Furniture _using;
    }
}
