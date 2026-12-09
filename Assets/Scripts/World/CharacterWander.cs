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

        // 라코코는 버튜버: 혼잣말·반응이 방송하는 사람 말투
        static readonly string[] IdleLines =
        {
            "오늘 방송 뭐 하지~", "조금만 쉬자", "다들 보고 있어?", 
            "라코코 등장~!", "오늘 방송 몇 시에 켜지?", "키몽이들은 뭐 하고 있을까~", "히히 키몽이들 보고싶다", 
            "오늘은 노래 방송 할까?", "게임 방송도 재밌겠다!", "썸네일 뭐로 하지…", 
            "새 의상 공개 언제 하지?", "목 풀어야지~ 아아아~", "팬아트 너무 좋아…!", 
            "구독자 이벤트 뭐 하지?", "오늘도 와줘서 고마워!", "코코 귀엽다고? 알지~", 
            "마이크 테스트, 하나 둘~","카페 구경 해야지~", "오늘 운세는 어떠려나~", "라동부한테 연락 왔나?", "아츄츄… 화장실 추워!",
        };
        static readonly string[] TapLines =
        {
            "앗! 깜짝이야", "불렀어?", "헤헤", "간지러워~", "코코 불렀어?", "키몽이 왔어?", "채팅 쳐줘서 고마워~", "헤헤, 들켰다", "나랑 놀고 싶어~?"
        };
        static readonly string[] WakeLines = { "잘 잤다~", "코코 일어났어!", "으음… 몇 시야?", "꿈에서 구독자 100만 됐어!" };
        // 배고픔·목마름이 낮을 때 (GameManager.Hunger / Thirst, 0~100)
        static readonly string[] HungryLines = { "배고파…", "꼬르륵… 방송 중에 들리면 안 되는데", "뭐 먹을 거 없나~", "쑥떡 먹고 싶다…", "뿌해장국 먹을까..?" };
        static readonly string[] ThirstyLines = { "목말라…", "물 마시고 방송해야지~", "목이 너무 건조해…", "시원한 거 마시고 싶다~" };
        static readonly string[] EatLines = { "냠냠! 맛있다~", "잘 먹겠습니다!", "나 먹방에 재능 있을지도…?!", "아 배불러~" };
        static readonly string[] DrinkLines = { "꿀꺽꿀꺽~", "캬~ 시원해!", "하…살았다…!" };

        /// <summary>방에 있는 주인공 (상점에서 먹을 것을 사면 반응합니다).</summary>
        public static CharacterWander Hero { get; private set; }

        static string Pick(string[] lines) => lines[Random.Range(0, lines.Length)];

        /// <summary>'배달시키기' 로 음식을 시켰을 때: 말풍선으로 반응 (봉투가 오면 가서 먹음. 자고 있으면 잠꼬대).</summary>
        public void Fed(ShopItem food)
        {
            if (food == null) return;
            if (_sleeping && !_bedPhone) { GameUI.I?.ShowBubble(transform, "음냐… 맛있겠다…", 1.6f); return; }
            if (_inSession) return; // 방송 중: 곧 "배달 왔다" 하고 받으러 감
            GameUI.I?.ShowBubble(transform, food.IsDrink ? "오, 왔다!" : "배달 왔다~! 배고파~", 1.6f);
        }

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
            Hero = this;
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
                var head = _bedPhone ? sprites?.PhoneHead(bed.back, bed.flip) : sprites?.Sleeping(0f, bed.back, bed.flip);
                if (head != null) body.sprite = head;
                bed.Breathe(Time.time);   // 숨쉴 때마다 이불이 들썩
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
                // 바닥에 배달 봉투가 있으면 먼저 먹고, 방송 일정이면 컴퓨터로
                var bag = DeliveryBag.Pending;
                if (bag != null) { yield return FetchDelivery(bag); EndActivity(); yield return new WaitForSeconds(0.4f); continue; }
                if (WantsDesk()) { yield return GoToDesk(); yield return new WaitForSeconds(0.5f); continue; }
                if (WantsPhoneCafe()) { yield return GoPhoneCafe(); EndActivity(); yield return new WaitForSeconds(0.5f); continue; }
                if (WantsShot()) { yield return InjectShot(); EndActivity(); yield return new WaitForSeconds(0.5f); continue; } // 화요일 마운자로

                // 요일마다 하는 일 비율이 다름 (월요일은 정신없이 돌아다니고 말이 많음)
                var odds = ActivityOdds();
                int r = Random.Range(0, 100);
                if (r < odds[0]) yield return WalkTo(room.RandomWalkableCell());
                else if (r < odds[1]) yield return UseRandomFurniture(); // 컴퓨터·화분·책장… 스스로 쓰기
                else if (r < odds[2]) yield return Talk();
                else if (r < odds[3]) yield return Rest();
                else if (r < odds[4]) { yield return PhoneStanding(false, null); EndActivity(); } // 가끔 서서 핸드폰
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
            // 배고프거나 목마르면 그 말을 더 자주 합니다
            var gm = GameManager.I;
            string line = gm != null && gm.Hunger < 30f && Random.value < 0.6f ? Pick(HungryLines)
                        : gm != null && gm.Thirst < 30f && Random.value < 0.6f ? Pick(ThirstyLines)
                        : MoodLine() ?? Pick(IdleLines);
            GameUI.I?.ShowBubble(transform, line, 2.2f);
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
                // 가끔은 자지 않고 누워서 핸드폰
                if (CanPhoneInBed && Random.value < 0.15f) yield return PhoneInBed(false);
                else yield return SleepInBed();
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
            float nextZ = 0f;
            string wake = null;
            while (Time.time < until)
            {
                if ((wake = Interrupt()) != null) break;
                if (Time.time >= nextZ)
                {
                    GameUI.I?.ShowBubble(transform, "Zzz…", Mathf.Min(3.5f, until - Time.time));
                    nextZ = Time.time + 3.8f;
                }
                yield return null;
            }
            if (wake != null) GameUI.I?.ShowBubble(transform, wake, 1.4f);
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
            float nextZ = 0f;
            string wake = null;
            while (Time.time < until)
            {
                if ((wake = Interrupt()) != null) break; // 방송 시간·배달이면 벌떡
                if (Time.time >= nextZ)
                {
                    GameUI.I?.ShowBubble(transform, "Zzz…", 2.6f);
                    nextZ = Time.time + 3.2f;
                }
                yield return null;
            }
            WakeUp();
            GameUI.I?.ShowBubble(transform, wake ?? Pick(WakeLines), 1.6f);
            yield return new WaitForSeconds(1.2f);
        }

        void WakeUp()
        {
            _bedPhone = false;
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
            if (_inSession)
            {
                // 방송·작업 중에는 자리에서 일어나지 않고 말로만 반응
                GameUI.I?.ShowBubble(transform, SessionTapLine(), 1.4f);
                return;
            }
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
            GameUI.I?.ShowBubble(transform, TapLine(), 1.2f);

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
