using System.Collections;
using UnityEngine;

namespace PhotoIdle
{
    /// <summary>
    /// 방송 일정 (게임 시간, <see cref="StreamSchedule"/>) 과 배달 봉투.
    ///  - 방송 30분 전: 컴퓨터에 앉아 방송 준비 → 오후 2~5시 방송 시작 → 6~10시간 뒤 방종
    ///  - 방종 뒤: 못다 한 작업 / 라동부(직원들)와 유튜브 영상 컨펌
    ///  - 바닥에 배달 봉투가 있으면 가서 열고 먹음 (방송 중이면 잠깐 다녀옴)
    /// 말투는 치지직 방송 (치즈·구독·팔로우, 팬 이름 '키몽이').
    /// </summary>
    public partial class CharacterWander
    {
        static readonly string[] PrepLines =
        {
            "방송 준비하자~", "오늘 방송 제목 뭐로 하지…", "썸네일 만들어야지!", "마이크 테스트, 하나 둘~",
            "모델 트래킹 확인!", "방송 공지 올려야지~ 키몽이들 기다리겠다", "오늘 컨텐츠 준비 완료!",
            "장면 전환 체크~", "오늘 띠별 운세 준비했지롱", "목 풀자~ 아아아~",
        };
        static readonly string[] LiveStartLines =
        {
            "키몽이들 안녕~! 라코코 방송 시작!", "다들 어서 와~ 오늘도 와줘서 고마워!", "방송 켰다~! 오늘도 재밌게 놀자!",
        };
        static readonly string[] LiveLines =
        {
            "치즈 감사합니다~!", "천원 펀치 고마워!", "구독 감사합니다! 어서 와 키몽쿤~", "팔로우 고마워~ 어서 와!",
            "채팅 읽어볼게~", "무사고 0일차…", "오늘 방송 망했네…", "그런 채팅은 잉짜야!", "띠별 운세 볼 사람~?",
            "마법의 소라고동님께 물어보자!", "라교수님의 강의 시간입니다~", "타로 한 장 뽑아볼게!",
            "아 맞다, 그거 말하려 했는데… 뭐였지?", "갈 길을 잃은 불쌍한 영혼이여…", "클립 따 줘~",
            "나 영원한 19살이라니까?", "음메에에~", "키몽이들 오늘 뭐 먹었어?", "치즈 펀치 맞았다! 고마워~",
        };
        static readonly string[] LiveEndLines =
        {
            "오늘 방송은 여기까지! 키몽이들 잘 자~", "방종뽀뽀? 안 돼~ 헤헤, 다음에 봐!", "다음 방송에서 만나~ 안녕!",
        };
        static readonly string[] WorkStartLines = { "방종했다~ 못다 한 작업 마저 하자!", "이제 밀린 작업 해야지…" };
        static readonly string[] WorkLines =
        {
            "편집 조금만 더…", "다시보기 정리 중~", "팬카페 공지 써야지", "다음 방송 컨텐츠 준비!",
            "코코팜에 다시보기 올려야지", "타닥타닥…", "팬아트 저장해야지~",
        };
        static readonly string[] ConfirmStartLines = { "라동부~ 영상 컨펌하자!", "라동부 다들 모여~ 유튜브 영상 보자!" };
        static readonly string[] ConfirmLines =
        {
            "여기 자막 조금만 고쳐 줘~", "썸네일 좋다! 라동부 최고~", "이 장면은 컷 해 주세요…",
            "업로드는 내일 저녁으로 하자!", "효과음 하나만 넣어 줘~", "이거 재밌다 ㅋㅋ 살리자!",
        };
        static readonly string[] DayDoneLines = { "오늘 일 끝! 수고했다 나 자신~", "라동부도 오늘 고생했어~ 이제 쉬자!" };
        static readonly string[] StreamTapLines =
        {
            "앗, 지금 방송 중이야~ 쉿!", "치즈 고마워~!", "헤헤, 키몽이 왔어?", "방송 중엔 조용히~",
        };
        static readonly string[] PrepTapLines = { "지금 방송 준비 중이야~", "조금 있다 방송 켤게!", "헤헤, 기다려 줘~" };
        static readonly string[] AfterTapLines = { "지금 작업 중이야~", "조금만 더 하고 쉴게!", "헤헤, 응원해 줘~" };

        /// <summary>앉아서 일정 중일 때 눌렀을 때 할 말.</summary>
        static string SessionTapLine()
        {
            var phase = StreamSchedule.Now();
            return Pick(phase == StreamPhase.Live ? StreamTapLines : phase == StreamPhase.Prep ? PrepTapLines : AfterTapLines);
        }

        /// <summary>방송 일정으로 컴퓨터에 앉아 있는 중 (누르면 코인만 주고 일어나지 않음).</summary>
        bool _inSession;
        /// <summary>책상에 못 갔으면 잠깐 뒤에 다시 가 봄.</summary>
        float _deskRetry;
        // 잠깐 자리를 비웠다 돌아오면 인사 대신 "다녀왔어"
        int _sessionDay = -1;
        StreamPhase _sessionPhase;
        SpriteRenderer _food;
        /// <summary>봉투에서 꺼내 먹는 중인 배달 (먹다가 들려도 먹은 걸로 칩니다).</summary>
        Delivery _eating;

        static Furniture Desk => Furniture.Find("desk");

        /// <summary>지금 방송 일정 때문에 컴퓨터로 가야 하는지.</summary>
        bool WantsDesk() => StreamSchedule.Now() != StreamPhase.Free && Desk != null && Time.time >= _deskRetry;

        /// <summary>하던 일(자기·쉬기)을 멈추고 갈 일이 생겼는지: 방송 시간이거나 배달이 왔음.</summary>
        string Interrupt()
        {
            if (DeliveryBag.Pending != null) return "앗, 배달 왔다!";
            if (WantsDesk()) return StreamSchedule.Now() == StreamPhase.Prep ? "앗, 방송 준비할 시간이다!" : "앗, 방송 시간이다!";
            return null;
        }

        /// <summary>일정 때문에 책상으로 감 (못 가면 다른 일 하다가 다시 시도).</summary>
        IEnumerator GoToDesk()
        {
            _deskRetry = Time.time + 8f;
            yield return UseFurniture(Desk, true);
            EndActivity();
        }

        /// <summary>컴퓨터에 앉은 채로 일정대로 방송 준비 / 방송 / 방종 뒤 작업을 합니다. 일정이 끝나거나 배달이 오면 돌아갑니다.</summary>
        IEnumerator StreamSeated()
        {
            _inSession = true;
            bool first = true;
            StreamPhase shown = StreamPhase.Free;
            float nextLine = 0f;
            while (true)
            {
                var phase = StreamSchedule.Now(out var plan);
                if (phase == StreamPhase.Free)
                {
                    GameUI.I?.ShowBubble(transform, Pick(DayDoneLines), 2.2f);
                    yield return new WaitForSeconds(2.2f);
                    break;
                }
                if (DeliveryBag.Pending != null && !first)
                {
                    GameUI.I?.ShowBubble(transform, phase == StreamPhase.Live ? "잠깐! 배달 왔다~ 금방 올게!" : "배달 왔다! 받아 와야지~", 2f);
                    yield return new WaitForSeconds(1.6f);
                    break;
                }

                if (phase != shown)
                {
                    bool resumed = first && plan.day == _sessionDay && phase == _sessionPhase;
                    SetScreenFor(phase, plan.after);
                    string line;
                    if (resumed) line = phase == StreamPhase.Live ? "다녀왔어~ 계속 하자!" : "다녀왔다~ 마저 하자!";
                    else if (phase == StreamPhase.Prep) line = "방송 30분 전! 준비하자~";
                    else if (phase == StreamPhase.Live) line = Pick(LiveStartLines);
                    else line = Pick(plan.after == AfterWork.Work ? WorkStartLines : ConfirmStartLines);
                    if (!resumed && phase == StreamPhase.After && shown == StreamPhase.Live)
                    {
                        // 방종 인사 먼저, 그다음 작업 시작
                        GameUI.I?.ShowBubble(transform, Pick(LiveEndLines), 2.4f);
                        AudioManager.Play(Sfx.Rare, 0.35f);
                        yield return new WaitForSeconds(2.6f);
                        line = Pick(plan.after == AfterWork.Work ? WorkStartLines : ConfirmStartLines);
                    }
                    else if (!resumed && phase == StreamPhase.Live) AudioManager.Play(Sfx.Rare, 0.4f);
                    GameUI.I?.ShowBubble(transform, line, 2.4f);
                    shown = phase;
                    _sessionDay = plan.day;
                    _sessionPhase = phase;
                    nextLine = Time.time + Random.Range(3.5f, 5f);
                }
                else if (Time.time >= nextLine)
                {
                    string[] lines = phase == StreamPhase.Prep ? PrepLines
                                   : phase == StreamPhase.Live ? LiveLines
                                   : plan.after == AfterWork.Work ? WorkLines : ConfirmLines;
                    GameUI.I?.ShowBubble(transform, Pick(lines), 2.2f);
                    nextLine = Time.time + Random.Range(4f, 6.5f);
                }
                first = false;
                TypeTick();
                yield return null;
            }
            _inSession = false;
        }

        /// <summary>단계에 맞는 모니터 화면: 준비 = 채팅·작업, 방송 = 방송 화면·채팅, 작업 = 코딩, 컨펌 = 영상·채팅(라동부 메신저).</summary>
        void SetScreenFor(StreamPhase phase, AfterWork after)
        {
            if (_screen == null) return;
            switch (phase)
            {
                case StreamPhase.Prep: _screen.SetModes(MonitorScreen.Mode.Chat, MonitorScreen.Mode.Code); break;
                case StreamPhase.Live: _screen.SetModes(MonitorScreen.Mode.Stream, MonitorScreen.Mode.Stream, MonitorScreen.Mode.Chat); break;
                case StreamPhase.After:
                    if (after == AfterWork.Work) _screen.SetModes(MonitorScreen.Mode.Code);
                    else _screen.SetModes(MonitorScreen.Mode.Stream, MonitorScreen.Mode.Chat);
                    break;
                default: _screen.SetModes(); break;
            }
        }

        // ───────── 배달 봉투 ─────────

        /// <summary>봉투 옆으로 걸어가서 열고, 나온 음식을 먹습니다.</summary>
        IEnumerator FetchDelivery(DeliveryBag bag)
        {
            if (bag == null) yield break;
            bag.retryAt = Time.time + 10f; // 못 가면 잠깐 뒤에 다시

            // 봉투 옆 칸 중 가장 가까운 곳
            var here = room.WorldToCell(transform.position);
            Vector2Int best = here;
            int bestLen = int.MaxValue;
            foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                var c = bag.cell + d;
                if (!room.IsWalkable(c)) continue;
                int len = c == here ? 0 : room.FindPath(here, c).Count;
                if (len == 0 && c != here) continue;
                if (len < bestLen) { bestLen = len; best = c; }
            }
            if (bestLen == int.MaxValue) yield break;

            GameUI.I?.ShowBubble(transform, "배달 왔다~!", 1.4f);
            yield return WalkTo(best);
            if (bag == null || room.WorldToCell(transform.position) != best) yield break;

            Face((Vector2)bag.transform.position - (Vector2)transform.position);
            var food = bag.Food;
            yield return new WaitForSeconds(0.3f);

            // 봉투를 열면 음식이 쏙
            bag.Open();
            AudioManager.Play(Sfx.Open, 0.8f);
            GameUI.I?.ShowBubble(transform, food != null ? food.name + "!" : "뭐가 왔을까~", 1.4f);
            _food = new GameObject("Food").AddComponent<SpriteRenderer>();
            _food.sprite = food != null ? DeliveryBag.FoodSprite(food.id) : null;
            _food.sortingOrder = Mathf.Max(bag.sr.sortingOrder, body.sortingOrder) + 1;
            Vector2 from = bag.transform.position + Vector3.up * 0.12f;
            Vector2 up = from + Vector2.up * 0.42f;
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                float u = t / 0.35f;
                _food.transform.position = SnapPx(Vector2.Lerp(from, up, 1f - (1f - u) * (1f - u)));
                yield return null;
            }
            yield return new WaitForSeconds(0.35f);

            // 손으로 가져옴 (가슴 앞)
            Vector2 hand = (Vector2)transform.position + new Vector2(0f, HeadHeight * 0.45f);
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                _food.transform.position = SnapPx(Vector2.Lerp(up, hand, t / 0.3f));
                _food.sortingOrder = body.sortingOrder + 1;
                yield return null;
            }
            _food.transform.position = SnapPx(hand);
            _eating = bag.data;
            bag.Remove(); // 빈 봉투는 치움
            _dir = HeroSpriteSet.FrontDir;

            // 냠냠 / 꿀꺽: 한 입마다 조금씩 작아짐
            bool drink = food != null && food.IsDrink;
            for (int bite = 0; bite < 3; bite++)
            {
                GameUI.I?.ShowBubble(transform, drink ? "꿀꺽~" : "냠냠~", 0.9f);
                AudioManager.Play(Sfx.Tick, 0.5f);
                yield return Hop(2f, 0.16f);
                float s = 1f - (bite + 1) * 0.25f;
                if (_food != null) _food.transform.localScale = new Vector3(s, s, 1f);
                yield return new WaitForSeconds(0.55f);
            }
            if (_food != null) { Destroy(_food.gameObject); _food = null; }
            GameManager.I?.EatDelivery(_eating);
            _eating = null;
            AudioManager.Play(Sfx.Coin, 0.4f);
            GameUI.I?.ShowBubble(transform, Pick(drink ? DrinkLines : EatLines), 1.8f);
            yield return new WaitForSeconds(1.6f);
        }
    }
}
