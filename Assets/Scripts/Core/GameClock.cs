namespace PhotoIdle
{
    /// <summary>
    /// 게임 안 시간. 0년 0일 0시 0분에 시작하고, 현실 1초 = 게임 1분 (현실 1분 = 게임 1시간).
    /// 값은 저장 파일의 <see cref="SaveData.gameMinutes"/> (GameManager 가 흘려 보냄).
    /// </summary>
    public static class GameClock
    {
        /// <summary>현실 1초에 흐르는 게임 분.</summary>
        public const double MinutesPerSecond = 1.0;
        public const int MinutesPerDay = 24 * 60;
        public const int DaysPerYear = 365;

        /// <summary>지금 게임 시각 (0년 0일 0시 0분부터 흐른 분).</summary>
        public static double Now => GameManager.I != null && GameManager.I.Data != null ? GameManager.I.Data.gameMinutes : 0.0;

        public static int Day(double minutes) => (int)(minutes / MinutesPerDay);
        public static int MinuteOfDay(double minutes) => (int)(minutes - Day(minutes) * (double)MinutesPerDay);

        /// <summary>"오후 2:05" (쌍점은 colon 으로 바꿀 수 있음: 깜빡이게)</summary>
        public static string TimeText(double minutes, string colon = ":")
        {
            int m = MinuteOfDay(minutes), h = m / 60;
            int h12 = h % 12 == 0 ? 12 : h % 12;
            return $"{(h < 12 ? "오전" : "오후")} {h12}{colon}{m % 60:00}";
        }

        /// <summary>요일 (0 = 월 … 6 = 일). 게임 첫날(0일)이 월요일.</summary>
        public static int Weekday(double minutes) => Day(minutes) % 7;
        public const int Monday = 0, Tuesday = 1, Saturday = 5, Sunday = 6;
        const string WeekdayNames = "월화수목금토일";

        /// <summary>"0년 12일 (토)"</summary>
        public static string DateText(double minutes)
        {
            int d = Day(minutes);
            return $"{d / DaysPerYear}년 {d % DaysPerYear}일 ({WeekdayNames[d % 7]})";
        }
    }
}
