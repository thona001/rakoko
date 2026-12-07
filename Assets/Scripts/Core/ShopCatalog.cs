using System.Collections.Generic;
using UnityEngine;

namespace PhotoIdle
{
    public enum ShopKind { Furniture, Wallpaper, Floor, Room }

    /// <summary>상점 물건 하나. 가구는 정해진 자리에 놓이고, 벽지·바닥은 방 색을 바꿉니다.</summary>
    public class ShopItem
    {
        public string id, name, desc;
        public ShopKind kind;
        public int price;
        /// <summary>벽지: 밝은 면(오른쪽 뒷벽) 색. 바닥: 바닥 색.</summary>
        public Color32 colorA;
        /// <summary>벽지: 그늘진 면(왼쪽 뒷벽) 색.</summary>
        public Color32 colorB;
        /// <summary>방: 칸 수 (c 방향 w, r 방향 h).</summary>
        public int w, h;

        public bool Free => price <= 0;
    }

    public static class ShopCatalog
    {
        public const string DefaultWallpaper = "wall_gray";
        public const string DefaultFloor = "floor_gray";
        public const string DefaultRoom = "room_s";
        /// <summary>예전 저장(방 크기가 없던 때)에 주는 방 = 원래 방 크기.</summary>
        public const string LegacyRoom = "room_l";

        static Color32 C(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        static ShopItem F(string id, string name, int price, string desc) =>
            new ShopItem { id = id, name = name, kind = ShopKind.Furniture, price = price, desc = desc };
        static ShopItem W(string id, string name, int price, int lit, int shade) =>
            new ShopItem { id = id, name = name, kind = ShopKind.Wallpaper, price = price, colorA = C(lit), colorB = C(shade) };
        static ShopItem Fl(string id, string name, int price, int color) =>
            new ShopItem { id = id, name = name, kind = ShopKind.Floor, price = price, colorA = C(color) };
        static ShopItem R(string id, string name, int price, int w, int h) =>
            new ShopItem { id = id, name = name, kind = ShopKind.Room, price = price, w = w, h = h, desc = $"{w} x {h} 칸" };

        /// <summary>가구 id 는 WorldBuilder 의 놓을 자리와 맞아야 합니다.</summary>
        public static readonly List<ShopItem> All = new List<ShopItem>
        {
            F("plant",        "화분",          200,  "창가에 두는 작은 화분"),
            F("plant_flower", "꽃 화분",       350,  "분홍 꽃이 핀 화분"),
            F("chair",        "의자",          600,  "푹신한 민트 방석 의자"),
            F("rug",          "러그",          900,  "방 가운데 까는 파란 러그"),
            F("lamp",         "버섯 스탠드",   1500, "침대 머리맡 협탁과 은은한 조명"),
            F("window",       "창문",          2000, "벽 어디든 옮겨 달 수 있는 큰 창문"),
            F("bookshelf",    "책장",          3000, "왼쪽 벽에 붙이는 책장"),
            F("desk",         "컴퓨터 책상",   3500, "레트로 모니터가 놓인 책상"),
            F("bed",          "침대",          6000, "이제 신문지 말고 침대에서 자요"),

            W(DefaultWallpaper, "회색 벽",    0,    0xBDBBB8, 0x9C9996),
            W("wall_cream",     "크림 벽지",  1200, 0xE7E1CF, 0xC0AAA6),
            W("wall_mint",      "민트 벽지",  1500, 0xD5E7DA, 0xA6C4B7),
            W("wall_sky",       "하늘 벽지",  1500, 0xD8E5EE, 0xA5B9CC),
            W("wall_pink",      "분홍 벽지",  1500, 0xF3DEDC, 0xD2ADB0),
            W("wall_lilac",     "라일락 벽지", 1800, 0xE3DBEC, 0xB6A6C8),
            W("wall_butter",    "버터 벽지",  1800, 0xF3EACA, 0xD2C39B),

            Fl(DefaultFloor,   "시멘트 바닥", 0,    0xB2B0AC),
            Fl("floor_cream",  "크림 마루",   1200, 0xFEFBEC),
            Fl("floor_wood",   "원목 마루",   1500, 0xDCAC8E),
            Fl("floor_mint",   "민트 마루",   1500, 0xE1EEE6),
            Fl("floor_sky",    "하늘 카펫",   1500, 0xD7E3ED),
            Fl("floor_pink",   "분홍 카펫",   1800, 0xF6E4E1),

            R(DefaultRoom, "작은 방",  0,     7, 6),
            R("room_m",    "보통 방",  4000,  8, 7),
            R(LegacyRoom,  "넓은 방",  10000, 10, 8),
        };

        static Dictionary<string, ShopItem> _byId;

        public static ShopItem Get(string id)
        {
            if (_byId == null)
            {
                _byId = new Dictionary<string, ShopItem>();
                foreach (var it in All) _byId[it.id] = it;
            }
            return id != null && _byId.TryGetValue(id, out var item) ? item : null;
        }

        public static IEnumerable<ShopItem> OfKind(ShopKind kind)
        {
            foreach (var it in All) if (it.kind == kind) yield return it;
        }
    }
}
