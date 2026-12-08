using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PhotoIdle
{
    /// <summary>주인공의 자유행동: 걷기, 멈춰서 혼잣말, 쉬기, 졸기. 클릭하면 반응하고 코인을 줍니다.</summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public partial class CharacterWander : MonoBehaviour, IPointerClickHandler
    {
        public IsoRoom room;
        public float walkSpeed = 1.1f;

        /// <summary>말풍선이 뜨는 높이 (발 기준, 유닛). 주인공 그림 크기에 맞춰 정해집니다.</summary>
        public static float HeadHeight = 1.15f;

        public Transform visual;
        public SpriteRenderer body;

        /// <summary>8방향 그림. null 이면 임시 도트를 좌우 반전으로 씁니다.</summary>
        public HeroSpriteSet sprites;

        /// <summary>졸릴 때 가서 자는 침대. null 이면 신문지(napCell) 위에서, 그것도 없으면 제자리에서 졸기.</summary>
        public Bed bed;
        /// <summary>침대가 없을 때 졸러 가는 칸 (바닥에 깔린 신문지).</summary>
        public Vector2Int? napCell;

        public void SetRestSpots(Bed bed, Vector2Int? napCell)
        {
            this.bed = bed;
            this.napCell = napCell;
        }

        /// <summary>방을 다시 만들기 직전: 하던 일을 멈추고, 자고 있었다면 일어납니다 (침대가 곧 사라지니까).</summary>
        public void PrepareForRebuild()
        {
            StopAllCoroutines();
            EndActivity();
            CancelHold();
            WakeUp();
            _busyReacting = false;
            _walking = false;
            _dozing = false;
            _breathRate = 1f;
            body.color = Color.white;
            visual.localPosition = Vector3.zero;
            visual.localScale = new Vector3(Mathf.Sign(visual.localScale.x), 1f, 1f);
        }

        /// <summary>방을 다시 만든 뒤: 새 가구 자리에 서 있으면 가까운 빈 칸으로 옮기고 다시 움직입니다.</summary>
        public void ResumeAfterRebuild()
        {
            var cell = room.WorldToCell(transform.position);
            if (!room.IsWalkable(cell)) transform.position = room.CellToWorld(room.NearestWalkable(cell));
            _brain = StartCoroutine(Brain());
        }

        static readonly string[] IdleLines =
        {
            "오늘 뭐 하지~", "방송 각 나왔다!", "배고파…", "조금만 쉬자", "흥얼흥얼~", "다들 보고 있어?"
        };
        static readonly string[] TapLines =
        {
            "앗! 깜짝이야", "불렀어?", "헤헤", "간지러워~", "코인 줄게!"
        };

        Coroutine _brain;
        bool _busyReacting;
        bool _walking;
        float _walkTime;
        string _dir = HeroSpriteSet.FrontDir;
        float _breathTime;
        float _breathRate = 1f; // 졸 때는 숨을 천천히
        bool _dozing;           // 조는 동안은 눈을 계속 감음
        bool _sleeping;         // 침대에 누워 있음

        // 눈 깜빡임: 간격·감는 시간·연속 횟수를 매번 랜덤으로 정합니다
        float _nextBlink = 1.5f;   // 다음 깜빡임 시작 시각
        float _blinkEnd = -1f;     // 지금 깜빡임이 끝나는 시각
        int _blinksLeft;           // 연달아 남은 깜빡임 수

        bool Blinking()
        {
            float now = Time.time;
            if (now >= _nextBlink)
            {
                if (_blinksLeft <= 0)
                {
                    // 새 깜빡임 묶음: 대부분 1번, 가끔 2번, 드물게 3번
                    float r = Random.value;
                    _blinksLeft = r < 0.7f ? 1 : r < 0.93f ? 2 : 3;
                }
                _blinksLeft--;
                _blinkEnd = now + Random.Range(0.08f, 0.17f);
                // 묶음 안에서는 짧게 쉬고, 묶음이 끝나면 길게 (가끔은 아주 길게) 쉼
                _nextBlink = _blinkEnd + (_blinksLeft > 0
                    ? Random.Range(0.08f, 0.18f)
                    : Random.value < 0.15f ? Random.Range(6f, 9f) : Random.Range(1.2f, 5.5f));
            }
            return now < _blinkEnd;
        }

        void Start()
        {
            HeadHeight = sprites != null ? sprites.Height * 0.8f : 1.15f;
            _brain = StartCoroutine(Brain());
        }

        void LateUpdate()
        {
            // 아래에 있을수록 앞에 그려지도록 (아이소메트릭 정렬의 기본)
            if (body == null) return;
            // 돌려 놓은 침대: 따로 그린 누운 머리가 있으면 그것을 (사이드 포니테일 자리 유지), 없으면 좌우로 뒤집음
            body.flipX = _sleeping && bed != null && bed.flip && (sprites == null || sprites.SleepNeedsMirror(bed.back));
            if (UpdateSpecialPose()) return; // 들려 있음 / 의자에 앉아 있음
            body.sortingOrder = IsoRoom.SortOrder(transform.position.y);

            if (_sleeping && bed != null)
            {
                // 침대 그림과 이불 덮개 사이에 머리를 그립니다 (몸은 볼록한 이불 아래). 자는 동안은 가만히
                body.sortingOrder = bed.HeadOrder;
                var head = sprites?.Sleeping(0f, bed.back, bed.flip);
                if (head != null) body.sprite = head;
                return;
            }

            if (sprites != null)
            {
                if (_walking) _walkTime += Time.deltaTime;
                if (!_walking) _breathTime += Time.deltaTime * _breathRate;
                bool eyesClosed = Blinking() || (_dozing && !_walking); // 걸을 때도 같은 타이머로 깜빡임
                // 가구를 쓰거나 조는 동안은 숨쉬기로 들썩이지 않고 가만히 (눈만 깜빡임)
                body.sprite = _walking ? sprites.Walk(_dir, _walkTime, eyesClosed) : sprites.Breathing(_dir, StandStill ? 0f : _breathTime, eyesClosed);
            }
        }

        IEnumerator Brain()
        {
            yield return new WaitForSeconds(0.5f);
            while (true)
            {
                int r = Random.Range(0, 100);
                if (r < 42) yield return WalkTo(room.RandomWalkableCell());
                else if (r < 58) yield return UseRandomFurniture(); // 컴퓨터·화분·책장… 스스로 쓰기
                else if (r < 74) yield return Talk();
                else if (r < 88) yield return Rest();
                else yield return Doze();

                yield return new WaitForSeconds(Random.Range(0.3f, 1.2f));
            }
        }

        IEnumerator WalkTo(Vector2Int targetCell)
        {
            var path = room.FindPath(room.WorldToCell(transform.position), targetCell);
            _walking = path.Count > 0;
            _walkTime = 0f;
            float t = 0f;
            foreach (var cell in path)
            {
                Vector2 target = room.CellToWorld(cell);
                while (((Vector2)transform.position - target).sqrMagnitude > 0.0001f)
                {
                    Vector2 pos = Vector2.MoveTowards(transform.position, target, walkSpeed * Time.deltaTime);
                    Face(pos - (Vector2)transform.position);
                    transform.position = pos;

                    if (sprites == null || !sprites.HasWalk)
                    {
                        // 걷기 그림이 없으면 통통 튀며 걷기 (1px 단위로 끊어서 도트가 흔들리지 않게)
                        t += Time.deltaTime * 10f;
                        float bob = Mathf.Round(Mathf.Abs(Mathf.Sin(t)) * 3f) / Art.PPU;
                        visual.localPosition = new Vector3(0f, bob, 0f);
                    }
                    yield return null;
                }
            }
            _walking = false;
            visual.localPosition = Vector3.zero;
        }

        IEnumerator Talk()
        {
            if (sprites != null) _dir = HeroSpriteSet.FrontDir; // 말할 때는 화면 쪽을 봅니다
            GameUI.I?.ShowBubble(transform, IdleLines[Random.Range(0, IdleLines.Length)], 2.2f);
            yield return new WaitForSeconds(2.4f);
        }

        IEnumerator Rest()
        {
            GameUI.I?.ShowBubble(transform, "휴~", 1.2f);
            if (sprites == null) visual.localScale = new Vector3(visual.localScale.x, 0.85f, 1f); // 임시 도트: 앉은 느낌
            yield return new WaitForSeconds(Random.Range(2f, 3.5f));
            visual.localScale = new Vector3(visual.localScale.x, 1f, 1f);
        }

        IEnumerator Doze()
        {
            if (bed != null && sprites != null && sprites.Sleeping(0f) != null)
            {
                yield return SleepInBed();
                yield break;
            }

            // 침대가 없으면 신문지 위로 가서 꾸벅꾸벅
            float napTime = 3.8f;
            if (napCell.HasValue && room.IsWalkable(napCell.Value))
            {
                GameUI.I?.ShowBubble(transform, "졸려…", 1.2f);
                yield return WalkTo(napCell.Value);
                if (sprites != null) _dir = HeroSpriteSet.FrontDir;
                napTime = Random.Range(7f, 11f);
            }

            Color baseColor = body.color;
            body.color = new Color(0.8f, 0.8f, 0.95f);
            _breathRate = 0.5f;
            _dozing = true;
            float until = Time.time + napTime;
            while (Time.time < until)
            {
                GameUI.I?.ShowBubble(transform, "Zzz…", Mathf.Min(3.5f, until - Time.time));
                yield return new WaitForSeconds(Mathf.Min(3.8f, until - Time.time));
            }
            _breathRate = 1f;
            _dozing = false;
            body.color = baseColor;
        }

        /// <summary>침대 옆까지 걸어가서 누워 잡니다. 누르면 깨어나서 침대 옆에 섭니다.</summary>
        IEnumerator SleepInBed()
        {
            GameUI.I?.ShowBubble(transform, "졸려…", 1.2f);
            yield return WalkTo(bed.sideCell);
            if (room.WorldToCell(transform.position) != bed.sideCell) yield break; // 길이 막혀 못 감

            _sleeping = true;
            _dozing = true;
            _breathRate = 0.5f;
            transform.position = bed.headPos;
            bed.SetOccupied(true);

            float until = Time.time + Random.Range(10f, 16f);
            while (Time.time < until)
            {
                GameUI.I?.ShowBubble(transform, "Zzz…", 2.6f);
                yield return new WaitForSeconds(3.2f);
            }
            WakeUp();
            GameUI.I?.ShowBubble(transform, "잘 잤다~", 1.4f);
            yield return new WaitForSeconds(1.2f);
        }

        void WakeUp()
        {
            if (!_sleeping) return;
            _sleeping = false;
            _dozing = false;
            _breathRate = 1f;
            if (bed != null)
            {
                bed.SetOccupied(false);
                transform.position = room.CellToWorld(bed.sideCell);
            }
            _dir = HeroSpriteSet.FrontDir;
        }

        void Face(Vector2 delta)
        {
            if (delta.sqrMagnitude < 1e-8f) return;
            if (sprites != null)
            {
                _dir = HeroSpriteSet.DirFromDelta(delta);
                return;
            }
            var s = visual.localScale;
            s.x = delta.x < 0 ? -Mathf.Abs(s.x) : Mathf.Abs(s.x);
            visual.localScale = s;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_suppressClick || _held) { _suppressClick = false; return; } // 길게 눌러 들었다 놓은 것
            _pressing = false;
            if (GameManager.I == null) return;
            double reward = GameManager.I.Tap();
            AudioManager.Play(Sfx.Coin, 0.7f);
            GameUI.I?.ShowFloatingText(transform.position + Vector3.up * HeadHeight, "+" + GameUI.FormatNum(reward));
            if (!_busyReacting) StartCoroutine(React());
        }

        IEnumerator React()
        {
            _busyReacting = true;
            if (_brain != null) StopCoroutine(_brain);
            EndActivity(); // 컴퓨터·물 주기 하다가 눌렸으면 그만둡니다
            WakeUp(); // 자다가 눌렸으면 침대에서 나옵니다
            _walking = false;
            if (sprites != null) _dir = HeroSpriteSet.FrontDir;
            body.color = Color.white;
            _breathRate = 1f; // 졸다가 눌렸을 때
            _dozing = false;
            visual.localScale = new Vector3(Mathf.Sign(visual.localScale.x), 1f, 1f);
            GameUI.I?.ShowBubble(transform, TapLines[Random.Range(0, TapLines.Length)], 1.2f);

            for (float t = 0; t < 0.3f; t += Time.deltaTime) // 깡충 (1px 단위)
            {
                float hop = Mathf.Round(Mathf.Sin(t / 0.3f * Mathf.PI) * 10f) / Art.PPU;
                visual.localPosition = new Vector3(0f, hop, 0f);
                yield return null;
            }
            visual.localPosition = Vector3.zero;
            yield return new WaitForSeconds(0.6f);

            _brain = StartCoroutine(Brain());
            _busyReacting = false;
        }
    }
}
