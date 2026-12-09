using System.Collections;
using UnityEngine;

namespace PhotoIdle
{
    /// <summary>
    /// 요일마다 다른 라코코 (게임 첫날 = 월요일, <see cref="GameClock.Weekday"/>).
    ///  - 화요일: ADHD 완화를 위해 마운자로 주사를 맞는 날 (하루 한 번, 깨어 있는 낮에)
    ///  - 화 ~ 금: 평소
    ///  - 토 · 일: 집중력이 살짝 떨어짐 (딴생각 대사가 가끔, 말이 조금 많아짐)
    ///  - 월요일: 집중력이 떨어져 정신없음 (딴생각 대사가 자주, 돌아다니고 말하는 일이 많아짐)
    /// </summary>
    public partial class CharacterWander
    {
        enum Mood { Normal, Slight, Scattered }

        static Mood TodayMood()
        {
            int w = GameClock.Weekday(GameClock.Now);
            return w == GameClock.Monday ? Mood.Scattered
                 : w == GameClock.Saturday || w == GameClock.Sunday ? Mood.Slight
                 : Mood.Normal;
        }

        // Brain 의 할 일 고르기 (0 ~ 99, 누적): 걷기 / 가구 쓰기 / 혼잣말 / 쉬기 / 서서 핸드폰 / 나머지 = 졸기 (졸기의 25%는 누워서 핸드폰)
        static readonly int[] NormalOdds = { 40, 55, 70, 83, 88 };
        static readonly int[] SlightOdds = { 40, 52, 70, 80, 86 };      // 가구는 덜, 혼잣말은 더
        static readonly int[] ScatteredOdds = { 46, 54, 78, 83, 90 };   // 가만히 못 있고 돌아다니며 말이 많음
        static int[] ActivityOdds() => TodayMood() == Mood.Scattered ? ScatteredOdds : TodayMood() == Mood.Slight ? SlightOdds : NormalOdds;

        static readonly string[] ScatteredLines =
        {
            "어… 내가 뭐 하려고 했더라?", "아 맞다! …아 아니다", "잠깐, 핸드폰 어디 뒀지?", "월요일은 정신이 하나도 없어…",
            "머리가 뱅글뱅글~", "할 거 너무 많아! 뭐부터 하지?", "어? 방금 뭐 하고 있었지…", "집중… 집중… 아 저거 귀엽다",
            "물 마시려다 까먹었다…", "오늘 일정 뭐였지?? 아 몰라~", "왜 왔지 여기…?", "으아 정신없어~",
        };
        static readonly string[] SlightLines =
        {
            "주말이라 그런가 멍하다~", "음… 뭐 하던 중이었지?", "살짝 집중 안 되네…", "조금만 딴짓하고 하자~",
            "주말엔 느긋하게~", "아 맞다, 그거… 나중에 하자!",
        };
        static readonly string[] ScatteredTapLines = { "응? 왜? …아 뭐였지", "앗 깜짝이야! 정신없어~", "어어? 나 불렀어?" };

        static readonly string[] ShotStartLines = { "오늘 화요일! 마운자로 맞는 날이다~", "마운자로 맞을 시간~", "화요일엔 마운자로!" };
        static readonly string[] ShotDoneLines = { "다 맞았다! 이번 주도 화이팅~", "마운자로 맞았으니 집중 잘 되겠지?", "주사 끝! 잘 참았다 나~" };
        static readonly string[] AfterShotLines = { "마운자로 맞으니까 정신이 맑다~", "오늘은 집중 잘 된다!" };

        /// <summary>혼잣말: 요일 기분에 맞는 대사 (없으면 null → 평소 대사).</summary>
        string MoodLine()
        {
            var gm = GameManager.I;
            switch (TodayMood())
            {
                case Mood.Scattered: return Random.value < 0.6f ? Pick(ScatteredLines) : null;
                case Mood.Slight: return Random.value < 0.25f ? Pick(SlightLines) : null;
            }
            bool shotToday = gm != null && gm.Data.shotDay == GameClock.Day(GameClock.Now);
            return shotToday && Random.value < 0.2f ? Pick(AfterShotLines) : null;
        }

        /// <summary>눌렀을 때: 월요일엔 가끔 정신없는 반응.</summary>
        string TapLine() => TodayMood() == Mood.Scattered && Random.value < 0.4f ? Pick(ScatteredTapLines) : Pick(TapLines);

        // ───────── 화요일 마운자로 ─────────

        bool _injecting;
        int _shotLift;   // 펜 든 두 손 높이 (HeroArms.Hold lift, 음수 = 아래로: 배에 댐). 팔꿈치보다 내려가면 아래팔이 처져 보이니 -2 까지만

        /// <summary>화요일 낮(8 ~ 22시)이고 오늘 아직 안 맞았으면.</summary>
        static bool WantsShot()
        {
            var gm = GameManager.I;
            if (gm == null || gm.Data == null) return false;
            double now = GameClock.Now;
            int hour = GameClock.MinuteOfDay(now) / 60;
            return GameClock.Weekday(now) == GameClock.Tuesday && gm.Data.shotDay != GameClock.Day(now) && hour >= 8 && hour < 22;
        }

        /// <summary>제자리에서 화면을 보고 두 손으로 펜을 들어 배에 대고 꾹 눌러 10초 세고 뗍니다.</summary>
        IEnumerator InjectShot()
        {
            if (sprites != null) _dir = HeroSpriteSet.FrontDir;
            GameUI.I?.ShowBubble(transform, Pick(ShotStartLines), 1.8f);
            yield return new WaitForSeconds(1.6f);

            _injecting = true;
            _shotLift = 0;                          // 가슴 앞에 펜
            yield return new WaitForSeconds(0.9f);
            _shotLift = -1;                         // 배로 내림
            yield return new WaitForSeconds(0.5f);
            _shotLift = -2;                         // 꾹
            AudioManager.Play(Sfx.Tick, 0.7f);
            GameUI.I?.ShowBubble(transform, "따끔…!", 1.2f);
            yield return new WaitForSeconds(1.3f);
            GameUI.I?.ShowBubble(transform, "하나, 둘, 셋… 열!", 2.4f);
            yield return new WaitForSeconds(2.6f);
            AudioManager.Play(Sfx.Tick, 0.5f);
            _shotLift = 0;                          // 뗌
            yield return new WaitForSeconds(0.5f);
            _injecting = false;

            var gm = GameManager.I;
            if (gm != null) gm.Data.shotDay = GameClock.Day(GameClock.Now);
            GameUI.I?.ShowBubble(transform, Pick(ShotDoneLines), 2f);
            yield return new WaitForSeconds(2f);
        }
    }
}
