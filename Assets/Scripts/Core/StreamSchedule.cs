using System;

namespace PhotoIdle
{
    /// <summary>방송 하루 일정의 단계: 자유 → 방송 준비(30분) → 방송 → 방송 끝나고 컴퓨터 작업 → 자유.</summary>
    public enum StreamPhase { Free, Prep, Live, After }

    /// <summary>방송 끝나고 하는 일: 못다 한 작업 / 라동부(직원들)와 유튜브 영상 컨펌 / 팬카페 보기 (컴퓨터나 핸드폰으로).</summary>
    public enum AfterWork { Work, Confirm, Cafe }

    /// <summary>하루 방송 일정 (게임 분, 0년 0일 0시 0분부터).</summary>
    public struct StreamPlan
    {
        public int day;
        public double prep, start, end, afterEnd;
        public AfterWork after;
        /// <summary>카페 보기를 핸드폰으로 (침대에 누워서, 침대가 없으면 서서). 아니면 컴퓨터로.</summary>
        public bool cafePhone;
    }

    /// <summary>
    /// 라코코의 방송 일정 (게임 시간).
    ///  - 매일 오후 2시 ~ 오후 5시 사이에 방송을 켭니다. 오후 2시에 가까울수록 자주, 늦어도 오후 5시까지.
    ///  - 켜기 30분 전부터 방송 준비.
    ///  - 방송은 6 ~ 10시간 하고 방종. 방종하고는 1 ~ 2시간 반 동안 못다 한 작업 / 라동부와 영상 컨펌 / 카페 보기.
    /// 날마다 정해진 씨앗으로 뽑아서 언제 다시 물어봐도 같은 일정 (게임을 껐다 켜도 그대로).
    /// </summary>
    public static class StreamSchedule
    {
        public const int EarliestStart = 14 * 60, LatestStart = 17 * 60;
        public const int PrepMinutes = 30;
        public const int MinLive = 6 * 60, MaxLive = 10 * 60;
        public const int MinAfter = 60, MaxAfter = 150;

        static int Seed => GameManager.I != null && GameManager.I.Data != null ? GameManager.I.Data.streamSeed : 1;

        public static StreamPlan Plan(int day)
        {
            var rng = new Random(unchecked(Seed * 31 + day * 7919 + 17));
            // 시작: 오후 2시 + 3시간 × u^2.5 → 절반쯤은 2시 반 전, 85% 는 4시 전, 늦어도 5시 (5분 단위)
            double u = rng.NextDouble();
            int start = EarliestStart + (int)Math.Round((LatestStart - EarliestStart) * Math.Pow(u, 2.5) / 5.0) * 5;
            int live = MinLive + rng.Next(0, (MaxLive - MinLive) / 10 + 1) * 10;       // 6 ~ 10시간 (10분 단위)
            int after = MinAfter + rng.Next(0, (MaxAfter - MinAfter) / 10 + 1) * 10;   // 1 ~ 2.5시간
            double dayStart = day * (double)GameClock.MinutesPerDay;
            var p = new StreamPlan { day = day };
            p.start = dayStart + start;
            p.prep = p.start - PrepMinutes;
            p.end = p.start + live;
            p.afterEnd = p.end + after;
            double a = rng.NextDouble();
            p.after = a < 0.45 ? AfterWork.Work : a < 0.85 ? AfterWork.Confirm : AfterWork.Cafe; // 카페 보기는 가끔 (15%)
            p.cafePhone = rng.NextDouble() < 0.5;
            return p;
        }

        /// <summary>그 시각의 단계와 일정 (방송이 자정을 넘기면 전날 일정).</summary>
        public static StreamPhase PhaseAt(double minutes, out StreamPlan plan)
        {
            int day = GameClock.Day(minutes);
            for (int d = day; d >= day - 1 && d >= 0; d--)
            {
                var p = Plan(d);
                if (minutes >= p.prep && minutes < p.afterEnd)
                {
                    plan = p;
                    return minutes < p.start ? StreamPhase.Prep : minutes < p.end ? StreamPhase.Live : StreamPhase.After;
                }
            }
            plan = Plan(day);
            return StreamPhase.Free;
        }

        public static StreamPhase Now(out StreamPlan plan) => PhaseAt(GameClock.Now, out plan);
        public static StreamPhase Now() => PhaseAt(GameClock.Now, out _);
    }
}
