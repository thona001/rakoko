using System;
using System.Collections.Generic;

namespace PhotoIdle
{
    public enum Rarity { N, R, SR, SSR }

    public enum EffectType
    {
        CoinPerSecPercent,   // 초당 코인 +%
        OfflineHours,        // 오프라인 보상 최대 시간 +h
        DrawDiscountPercent, // 뽑기 비용 -%
        TapBonusPercent      // 캐릭터 탭 보상 +%
    }

    /// <summary>사진 한 장의 정의. 실제 그림은 Resources/Photos/{id} 스프라이트로 넣으면 자동으로 표시됩니다.</summary>
    [Serializable]
    public class PhotoDef
    {
        public string id;
        public string title;
        public Rarity rarity;
        public string album;
        public EffectType effect;
        public float baseValue;

        public PhotoDef(string id, string title, Rarity rarity, string album, EffectType effect, float baseValue)
        {
            this.id = id;
            this.title = title;
            this.rarity = rarity;
            this.album = album;
            this.effect = effect;
            this.baseValue = baseValue;
        }
    }

    [Serializable]
    public class OwnedPhoto
    {
        public string id;
        public int count;
    }

    [Serializable]
    public class SaveData
    {
        public double coins;
        public int pity;            // 마지막 SSR 이후 뽑은 횟수
        public int totalDraws;
        public long lastSaveUtcTicks;
        public List<OwnedPhoto> owned = new List<OwnedPhoto>();

        // 방 꾸미기 (상점)
        public List<string> shopItems = new List<string>();   // 산 가구·벽지·바닥 id
        public string wallpaper = ShopCatalog.DefaultWallpaper;
        public string floor = ShopCatalog.DefaultFloor;
        public string room = "";   // 방 크기 (상점 '방' 탭). 비어 있으면 예전 저장
        public List<FurniturePlacement> placements = new List<FurniturePlacement>(); // 옮긴 가구 자리

        // 라코코의 배고픔·목마름 (0 = 텅 빔, 100 = 가득). 시간이 지나면 줄고, 상점의 음식·음료로 채웁니다
        public float hunger = 100f, thirst = 100f;
        public bool hasNeeds;   // 예전 저장(배고픔이 없던 때)이면 false → 처음 읽을 때 가득 채워 줌

        // 게임 안 시간 (분). 0년 0일 0시 0분부터 흐르고, 현실 1초 = 게임 1분 (현실 1분 = 게임 1시간). 꺼져 있던 동안에도 흐름
        public double gameMinutes;
        // 방송 일정을 정하는 씨앗 (저장마다 다른 일정). 0 이면 처음 읽을 때 정함
        public int streamSeed;
        // 마지막으로 마운자로를 맞은 게임 날 (화요일마다 한 번)
        public int shotDay = -1;
        // 배달시킨 음식: 방 바닥에 놓인 흰 봉투 (라코코가 가서 열어 먹으면 없어짐)
        public List<Delivery> deliveries = new List<Delivery>();
    }

    /// <summary>배달 봉투 하나: 음식 id 와 놓인 칸. 칸이 정해지지 않았으면 c = -1 (방을 만들 때 빈 바닥에 놓음).</summary>
    [Serializable]
    public class Delivery
    {
        public string id;
        public int c = -1, r = -1;
    }

    /// <summary>
    /// 옮기거나 돌린 가구 한 개의 자리: 뒤쪽 칸 (c, r) 과 좌우 뒤집힘 (90도 돌림).
    /// 창문은 벽 자리: 오른쪽 뒷벽이면 (c, -1), 왼쪽 뒷벽이면 (-1, r) 이고 flip = 왼쪽 벽.
    /// </summary>
    [Serializable]
    public class FurniturePlacement
    {
        public string id;
        public int c, r;
        public bool flip;
        /// <summary>180도 돌린 뒷모습 (flip 과 합쳐 4방향).</summary>
        public bool back;
    }

    public struct DrawResult
    {
        public PhotoDef def;
        public bool isNew;
        public int level;
    }
}
