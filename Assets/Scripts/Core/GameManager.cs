using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PhotoIdle
{
    /// <summary>재화, 뽑기, 보유 효과, 오프라인 보상, 저장을 담당합니다.</summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        [Header("Balance")]
        public double baseCoinsPerSec = 2;
        public int singleDrawCost = 100;
        public float tenDrawMultiplier = 9f;   // 10회 뽑기 = 9회 가격
        public int pityLimit = 50;             // N회 안에 SSR이 없으면 SSR 확정
        public float baseOfflineHours = 8f;
        public float tapRewardSeconds = 3f;    // 탭 1회 = 초당 코인 × N초
        public float hungerPerHour = 50f;      // 배고픔이 한 시간에 줄어드는 양 (가득 → 텅 빔 2시간)
        public float thirstPerHour = 70f;      // 목마름은 조금 더 빨리

        public SaveData Data { get; private set; }
        public double PendingOfflineReward { get; private set; }
        public double OfflineSeconds { get; private set; }

        /// <summary>뽑기 등으로 보유 상태가 바뀌었을 때 호출됩니다. (코인 증가는 매 프레임이라 UI가 직접 읽습니다)</summary>
        public event Action CollectionChanged;

        float _saveTimer;
        Dictionary<string, OwnedPhoto> _owned;

        static string SavePath => Path.Combine(Application.persistentDataPath, "save.json");

        void Awake()
        {
            I = this;
            Load();
            ComputeOfflineReward();
        }

        void Update()
        {
            Data.coins += CoinsPerSec * Time.deltaTime;
            DecayNeeds(Time.deltaTime);
            Data.gameMinutes += Time.deltaTime * GameClock.MinutesPerSecond; // 현실 1초 = 게임 1분

            _saveTimer += Time.unscaledDeltaTime;
            if (_saveTimer >= 5f) { _saveTimer = 0f; Save(); }
        }

        void OnApplicationPause(bool paused) { if (paused) Save(); }
        void OnApplicationQuit() { Save(); }

        // ───────────── 보유 효과 ─────────────

        public int CountOf(string id) => _owned.TryGetValue(id, out var o) ? o.count : 0;
        public int LevelOf(string id) => Mathf.Min(CountOf(id), PhotoCatalog.MaxLevel);

        public float EffectValue(PhotoDef def, int level)
        {
            if (level <= 0) return 0f;
            return def.baseValue * (1f + PhotoCatalog.LevelScale * (level - 1));
        }

        public float EffectTotal(EffectType type)
        {
            float sum = 0f;
            foreach (var def in PhotoCatalog.All)
                if (def.effect == type) sum += EffectValue(def, LevelOf(def.id));
            return sum;
        }

        public int CompletedAlbums =>
            PhotoCatalog.Albums.Count(a => PhotoCatalog.All.Where(p => p.album == a).All(p => CountOf(p.id) > 0));

        public bool IsAlbumComplete(string album) =>
            PhotoCatalog.All.Where(p => p.album == album).All(p => CountOf(p.id) > 0);

        public float CoinPercentTotal =>
            EffectTotal(EffectType.CoinPerSecPercent) + CompletedAlbums * PhotoCatalog.AlbumCompleteBonus;

        public double CoinsPerSec => baseCoinsPerSec * (1.0 + CoinPercentTotal / 100.0);

        public float OfflineHoursMax => baseOfflineHours + EffectTotal(EffectType.OfflineHours);

        public float DrawDiscountPercent => Mathf.Min(EffectTotal(EffectType.DrawDiscountPercent), 50f);

        public int DrawCost(int count)
        {
            float units = count >= 10 ? tenDrawMultiplier * (count / 10f) : count;
            return Mathf.Max(1, Mathf.RoundToInt(singleDrawCost * units * (1f - DrawDiscountPercent / 100f)));
        }

        public double TapReward =>
            Math.Max(1.0, CoinsPerSec * tapRewardSeconds) * (1.0 + EffectTotal(EffectType.TapBonusPercent) / 100.0);

        // ───────────── 행동 ─────────────

        public double Tap()
        {
            double r = TapReward;
            Data.coins += r;
            return r;
        }

        public bool CanDraw(int count) => Data.coins >= DrawCost(count);

        public List<DrawResult> Draw(int count)
        {
            var results = new List<DrawResult>();
            int cost = DrawCost(count);
            if (Data.coins < cost) return results;
            Data.coins -= cost;

            for (int i = 0; i < count; i++)
            {
                Rarity rarity = RollRarity();
                var pool = PhotoCatalog.OfRarity(rarity);
                var def = pool[UnityEngine.Random.Range(0, pool.Count)];

                bool isNew = CountOf(def.id) == 0;
                AddPhoto(def.id);
                results.Add(new DrawResult { def = def, isNew = isNew, level = LevelOf(def.id) });
            }

            Save();
            CollectionChanged?.Invoke();
            return results;
        }

        Rarity RollRarity()
        {
            Data.totalDraws++;
            Data.pity++;

            Rarity r;
            if (Data.pity >= pityLimit)
            {
                r = Rarity.SSR;
            }
            else
            {
                float roll = UnityEngine.Random.value;
                float acc = 0f;
                r = Rarity.N;
                for (int i = 0; i < PhotoCatalog.RarityRates.Length; i++)
                {
                    acc += PhotoCatalog.RarityRates[i];
                    if (roll < acc) { r = (Rarity)i; break; }
                }
            }

            if (r == Rarity.SSR) Data.pity = 0;
            return r;
        }

        void AddPhoto(string id)
        {
            if (!_owned.TryGetValue(id, out var o))
            {
                o = new OwnedPhoto { id = id, count = 0 };
                _owned[id] = o;
                Data.owned.Add(o);
            }
            o.count++;
        }

        // ───────────── 상점 (방 꾸미기) ─────────────

        /// <summary>가구를 사거나 벽지·바닥을 바꿨을 때 호출됩니다 (방을 다시 만듭니다).</summary>
        public event Action RoomChanged;

        public bool Owns(ShopItem item) => item != null && !item.Consumable && (item.Free || Data.shopItems.Contains(item.id));
        public bool Owns(string id) => Owns(ShopCatalog.Get(id));
        public bool CanBuy(ShopItem item) =>
            item != null && Data.coins >= item.price && (item.Consumable ? !IsFull(item) && Data.deliveries.Count < MaxDeliveries : !Owns(item));

        public ShopItem Wallpaper => ShopCatalog.Get(Data.wallpaper) ?? ShopCatalog.Get(ShopCatalog.DefaultWallpaper);
        public ShopItem Floor => ShopCatalog.Get(Data.floor) ?? ShopCatalog.Get(ShopCatalog.DefaultFloor);
        public ShopItem RoomSize => ShopCatalog.Get(Data.room) ?? ShopCatalog.Get(ShopCatalog.DefaultRoom);

        public bool IsApplied(ShopItem item) =>
            item != null && (item.kind == ShopKind.Wallpaper ? Data.wallpaper == item.id
                           : item.kind == ShopKind.Floor ? Data.floor == item.id
                           : item.kind == ShopKind.Room ? RoomSize.id == item.id
                           : Owns(item));

        /// <summary>산 뒤 벽지·바닥은 바로 적용합니다. 음식은 <see cref="OrderDelivery"/> 로.</summary>
        public bool Buy(ShopItem item)
        {
            if (!CanBuy(item)) return false;
            if (item.Consumable) return OrderDelivery(item) != null;
            Data.coins -= item.price;
            Data.shopItems.Add(item.id);
            if (item.kind != ShopKind.Furniture) ApplyStyle(item, false);
            Save();
            RoomChanged?.Invoke();
            return true;
        }

        public void ApplyStyle(ShopItem item, bool notify = true)
        {
            if (item == null || !Owns(item)) return;
            if (item.kind == ShopKind.Wallpaper) Data.wallpaper = item.id;
            else if (item.kind == ShopKind.Floor) Data.floor = item.id;
            else if (item.kind == ShopKind.Room) Data.room = item.id;
            else return;
            if (notify) { Save(); RoomChanged?.Invoke(); }
        }

        /// <summary>옮긴 가구 자리 (없으면 null = 기본 자리).</summary>
        public FurniturePlacement GetPlacement(string id)
        {
            foreach (var p in Data.placements) if (p.id == id) return p;
            return null;
        }

        /// <summary>가구를 옮기거나 돌린 뒤 저장하고 방을 다시 만듭니다.</summary>
        public void SetPlacement(string id, int c, int r, bool flip, bool back = false)
        {
            var p = GetPlacement(id);
            if (p == null) Data.placements.Add(p = new FurniturePlacement { id = id });
            p.c = c; p.r = r; p.flip = flip; p.back = back;
            Save();
            RoomChanged?.Invoke();
        }

        // ───────────── 배고픔 · 목마름 ─────────────

        public const float NeedMax = 100f;
        public float Hunger => Data.hunger;
        public float Thirst => Data.thirst;

        void DecayNeeds(double seconds)
        {
            Data.hunger = Mathf.Max(0f, Data.hunger - (float)(hungerPerHour * seconds / 3600.0));
            Data.thirst = Mathf.Max(0f, Data.thirst - (float)(thirstPerHour * seconds / 3600.0));
        }

        /// <summary>이 음식이 채우는 게이지가 모두 가득이면 못 삼 (배불러요 / 목 안 말라요).</summary>
        public bool IsFull(ShopItem food) =>
            food != null && (food.hunger <= 0 || Data.hunger >= NeedMax - 0.5f) && (food.thirst <= 0 || Data.thirst >= NeedMax - 0.5f);

        // ───────────── 배달 ─────────────

        /// <summary>배달 봉투가 새로 생겼을 때 (방에 봉투를 놓습니다).</summary>
        public event Action<Delivery> DeliveryAdded;

        /// <summary>방바닥에 한 번에 놓일 수 있는 배달 봉투 수 (다 먹어야 더 시킬 수 있음).</summary>
        public const int MaxDeliveries = 5;

        /// <summary>'배달시키기': 코인을 내고 봉투 하나를 주문합니다. 봉투는 방 바닥 빈 곳에 놓이고, 라코코가 열어서 먹어야 게이지가 찹니다.</summary>
        public Delivery OrderDelivery(ShopItem food)
        {
            if (food == null || !food.Consumable || !CanBuy(food)) return null;
            Data.coins -= food.price;
            var d = new Delivery { id = food.id };
            Data.deliveries.Add(d);
            Save();
            DeliveryAdded?.Invoke(d);
            return d;
        }

        /// <summary>라코코가 봉투를 열어 다 먹었을 때: 배고픔·목마름을 채우고 봉투를 없앱니다.</summary>
        public void EatDelivery(Delivery d)
        {
            if (d == null || !Data.deliveries.Remove(d)) return;
            var food = ShopCatalog.Get(d.id);
            if (food != null)
            {
                Data.hunger = Mathf.Min(NeedMax, Data.hunger + food.hunger);
                Data.thirst = Mathf.Min(NeedMax, Data.thirst + food.thirst);
            }
            Save();
        }

        public void ClaimOfflineReward()
        {
            Data.coins += PendingOfflineReward;
            PendingOfflineReward = 0;
            OfflineSeconds = 0;
            Save();
        }

        // ───────────── 저장 ─────────────

        void ComputeOfflineReward()
        {
            if (Data.lastSaveUtcTicks <= 0) return;
            double elapsed = (DateTime.UtcNow - new DateTime(Data.lastSaveUtcTicks, DateTimeKind.Utc)).TotalSeconds;
            if (elapsed > 0) DecayNeeds(elapsed);   // 꺼져 있던 동안에도 배고파지고 목말라짐
            if (elapsed > 0) Data.gameMinutes += elapsed * GameClock.MinutesPerSecond; // 게임 시간도 흘러감
            if (elapsed < 60) return; // 1분 미만은 무시
            OfflineSeconds = elapsed; // 실제로 비운 시간 (보상만 최대 시간까지)
            PendingOfflineReward = Math.Min(elapsed, OfflineHoursMax * 3600.0) * CoinsPerSec;
        }

        void Load()
        {
            Data = null;
            try
            {
                if (File.Exists(SavePath))
                    Data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[PhotoIdle] 저장 파일을 읽지 못해 새로 시작합니다: {e.Message}");
            }

            bool fresh = Data == null;
            if (Data == null) Data = new SaveData { coins = 300, room = ShopCatalog.DefaultRoom, hasNeeds = true }; // 시작 코인: 바로 뽑기 체험 가능
            if (Data.owned == null) Data.owned = new List<OwnedPhoto>();
            if (Data.shopItems == null) Data.shopItems = new List<string>();
            MigrateSave(fresh);
            Data.shopItems.RemoveAll(id => ShopCatalog.Get(id) == null);
            if (ShopCatalog.Get(Data.wallpaper) == null) Data.wallpaper = ShopCatalog.DefaultWallpaper;
            if (ShopCatalog.Get(Data.floor) == null) Data.floor = ShopCatalog.DefaultFloor;
            if (!Owns(ShopCatalog.Get(Data.room))) Data.room = ShopCatalog.DefaultRoom;
            if (!Data.hasNeeds) { Data.hunger = Data.thirst = NeedMax; Data.hasNeeds = true; }   // 배고픔이 없던 예전 저장
            Data.hunger = Mathf.Clamp(Data.hunger, 0f, NeedMax);
            Data.thirst = Mathf.Clamp(Data.thirst, 0f, NeedMax);
            if (Data.placements == null) Data.placements = new List<FurniturePlacement>();
            Data.placements.RemoveAll(p => p == null || ShopCatalog.Get(p.id) == null);
            if (Data.deliveries == null) Data.deliveries = new List<Delivery>();
            Data.deliveries.RemoveAll(d => d == null || ShopCatalog.Get(d.id) == null);
            if (Data.streamSeed == 0) Data.streamSeed = UnityEngine.Random.Range(1, int.MaxValue);
            if (Data.gameMinutes < 0 || double.IsNaN(Data.gameMinutes)) Data.gameMinutes = 0;
            Data.owned.RemoveAll(o => PhotoCatalog.Get(o.id) == null);
            _owned = Data.owned.ToDictionary(o => o.id);
        }

        /// <summary>예전 저장 고치기: 왼쪽·오른쪽 창문 → 옮길 수 있는 창문 하나, 방 크기가 없던 저장 → 원래 크기 방.</summary>
        void MigrateSave(bool fresh)
        {
            if (Data.placements == null) Data.placements = new List<FurniturePlacement>();
            bool right = Data.shopItems.Contains("window_right"), left = Data.shopItems.Contains("window_left");
            if (right || left)
            {
                Data.shopItems.RemoveAll(id => id == "window_right" || id == "window_left");
                if (!Data.shopItems.Contains("window")) Data.shopItems.Add("window");
                if (right && left) Data.coins += 2000; // 둘 다 샀으면 하나 값은 돌려줌
                if (left && !right) Data.placements.Add(new FurniturePlacement { id = "window", c = -1, r = 5, flip = true });
            }
            if (string.IsNullOrEmpty(Data.room))
            {
                // 방 크기를 팔기 전의 저장은 원래(넓은) 방을 가진 것으로
                Data.room = fresh ? ShopCatalog.DefaultRoom : ShopCatalog.LegacyRoom;
                if (!fresh && !Data.shopItems.Contains(ShopCatalog.LegacyRoom)) Data.shopItems.Add(ShopCatalog.LegacyRoom);
            }
        }

        public void Save()
        {
            if (Data == null) return;
            Data.lastSaveUtcTicks = DateTime.UtcNow.Ticks;
            try { File.WriteAllText(SavePath, JsonUtility.ToJson(Data)); }
            catch (Exception e) { Debug.LogWarning($"[PhotoIdle] 저장 실패: {e.Message}"); }
        }

        [ContextMenu("Reset Save Data")]
        public void ResetSave()
        {
            Data = new SaveData { coins = 300, room = ShopCatalog.DefaultRoom, hasNeeds = true, streamSeed = UnityEngine.Random.Range(1, int.MaxValue) };
            _owned = new Dictionary<string, OwnedPhoto>();
            PendingOfflineReward = 0;
            Save();
            CollectionChanged?.Invoke();
            RoomChanged?.Invoke();
        }
    }
}
