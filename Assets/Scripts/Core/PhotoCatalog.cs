using System.Collections.Generic;
using System.Linq;

namespace PhotoIdle
{
    /// <summary>
    /// 사진 목록과 밸런스 수치. 사진을 추가하려면 All 목록에 한 줄 추가하면 됩니다.
    /// </summary>
    public static class PhotoCatalog
    {
        // 등급별 뽑기 확률 (N, R, SR, SSR) — 합계 1.0
        public static readonly float[] RarityRates = { 0.60f, 0.28f, 0.09f, 0.03f };

        public const int MaxLevel = 5;              // 중복으로 올릴 수 있는 최대 레벨
        public const float LevelScale = 0.5f;       // 레벨당 효과 +50%
        public const float AlbumCompleteBonus = 10f; // 앨범 완성 시 초당 코인 +10%

        public static readonly List<PhotoDef> All = new List<PhotoDef>
        {
            // 일상 앨범
            new PhotoDef("daily_01", "아침 기지개",     Rarity.N,   "일상", EffectType.CoinPerSecPercent, 3f),
            new PhotoDef("daily_02", "커피 한 잔",      Rarity.N,   "일상", EffectType.TapBonusPercent,   10f),
            new PhotoDef("daily_03", "낮잠 시간",       Rarity.R,   "일상", EffectType.OfflineHours,      0.5f),
            new PhotoDef("daily_04", "방송 준비 중",    Rarity.SR,  "일상", EffectType.CoinPerSecPercent, 12f),

            // 외출 앨범
            new PhotoDef("out_01",   "산책길",          Rarity.N,   "외출", EffectType.CoinPerSecPercent, 3f),
            new PhotoDef("out_02",   "카페 창가",       Rarity.N,   "외출", EffectType.TapBonusPercent,   10f),
            new PhotoDef("out_03",   "쇼핑 데이",       Rarity.R,   "외출", EffectType.DrawDiscountPercent, 2f),
            new PhotoDef("out_04",   "노을 지는 바다",  Rarity.R,   "외출", EffectType.CoinPerSecPercent, 6f),

            // 특별한 날 앨범
            new PhotoDef("sp_01",    "생일 케이크",     Rarity.N,   "특별한 날", EffectType.CoinPerSecPercent, 3f),
            new PhotoDef("sp_02",    "불꽃놀이",        Rarity.R,   "특별한 날", EffectType.OfflineHours,      0.5f),
            new PhotoDef("sp_03",    "무대 위에서",     Rarity.SR,  "특별한 날", EffectType.OfflineHours,      1f),
            new PhotoDef("sp_04",    "기념일의 미소",   Rarity.SSR, "특별한 날", EffectType.CoinPerSecPercent, 25f),
        };

        static Dictionary<string, PhotoDef> _byId;
        public static PhotoDef Get(string id)
        {
            if (_byId == null) _byId = All.ToDictionary(p => p.id);
            _byId.TryGetValue(id, out var def);
            return def;
        }

        public static IEnumerable<string> Albums => All.Select(p => p.album).Distinct();

        public static List<PhotoDef> OfRarity(Rarity r) => All.Where(p => p.rarity == r).ToList();

        public static string RarityName(Rarity r) => r.ToString();

        public static string EffectText(EffectType t, float v)
        {
            switch (t)
            {
                case EffectType.CoinPerSecPercent:   return $"초당 코인 +{v:0.#}%";
                case EffectType.OfflineHours:        return $"오프라인 보상 +{v:0.#}시간";
                case EffectType.DrawDiscountPercent: return $"뽑기 비용 -{v:0.#}%";
                case EffectType.TapBonusPercent:     return $"탭 보상 +{v:0.#}%";
            }
            return "";
        }
    }
}
