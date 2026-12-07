using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PhotoIdle
{
    /// <summary>상점 창: 가구 / 벽지 / 바닥 / 방(크기) 탭. 방치 보상(코인)으로 사서 방을 꾸밉니다.</summary>
    public partial class GameUI
    {
        class ShopCard
        {
            public ShopItem item;
            public Button buy, apply;
            public Text buyLabel, status;
        }

        static readonly string[] ShopTabNames = { "가구", "벽지", "바닥", "방" }; // ShopKind 순서

        ShopKind _shopTab = ShopKind.Furniture;
        readonly Button[] _shopTabs = new Button[4];
        RectTransform _shopGrid;
        Text _shopInfo;
        readonly List<ShopCard> _shopCards = new List<ShopCard>();

        void BuildShopPanel()
        {
            _shopPanel = CreateModal("ShopPanel", new Vector2(1500, 930), "상점", out var win);

            for (int i = 0; i < _shopTabs.Length; i++)
            {
                var kind = (ShopKind)i;
                _shopTabs[i] = AddButton(win, ShopTabNames[i], 34, () => ShowShopTab(kind), out _, sfx: Sfx.Tick);
                Place((RectTransform)_shopTabs[i].transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2((i - 1.5f) * 250, -76), new Vector2(230, 92));
            }

            var bg = NewRect("GridBg", win);
            Place(bg, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -184), new Vector2(1420, 640));
            UISkin.Sliced(bg.gameObject, "slot");

            _shopGrid = NewRect("Grid", win);
            Place(_shopGrid, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -204), new Vector2(1380, 600));
            var grid = _shopGrid.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(256, 290);
            grid.spacing = new Vector2(24, 20);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            grid.childAlignment = TextAnchor.UpperCenter;

            _shopInfo = AddText(win, "Info", "", 26, TextAnchor.MiddleCenter, TextSoft);
            Place(_shopInfo.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(1400, 44));
        }

        void ShowShopTab(ShopKind kind)
        {
            _shopTab = kind;
            for (int i = 0; i < _shopTabs.Length; i++) SetButtonPeach(_shopTabs[i], i == (int)kind); // 고른 탭은 복숭아색

            foreach (Transform child in _shopGrid) Destroy(child.gameObject);
            _shopCards.Clear();
            foreach (var item in ShopCatalog.OfKind(kind)) _shopCards.Add(CreateShopCard(item));

            _shopInfo.text = kind == ShopKind.Furniture ? "가구를 길게 누르면 옮기거나 돌릴 수 있어요. 창문은 벽을 따라 옮겨져요!"
                           : kind == ShopKind.Room ? "방이 넓어지면 가구를 더 넉넉하게 놓을 수 있어요. 산 방은 언제든 다시 '적용'할 수 있어요."
                           : "산 색은 언제든 다시 '적용'해서 바꿀 수 있어요.";
            RefreshShop();
        }

        ShopCard CreateShopCard(ShopItem item)
        {
            var card = new ShopCard { item = item };
            var rt = NewRect("Shop_" + item.id, _shopGrid);
            UISkin.Sliced(rt.gameObject, "card", new Color32(0xF6, 0xF1, 0xDF, 0xFF));

            // 그림: 정수 배율로 키워서 도트가 고르게
            var thumbArea = NewRect("Thumb", rt);
            thumbArea.anchorMin = new Vector2(0, 0.45f); thumbArea.anchorMax = new Vector2(1, 1);
            thumbArea.offsetMin = new Vector2(14, 0); thumbArea.offsetMax = new Vector2(-14, -12);
            var sprite = CropToContent(ShopPreview(item, out float baseScale));
            if (sprite != null)
            {
                var img = NewRect("Image", thumbArea);
                img.anchorMin = img.anchorMax = new Vector2(0.5f, 0.5f);
                var im = img.gameObject.AddComponent<Image>();
                im.sprite = sprite;
                im.raycastTarget = false;
                Vector2 size = sprite.rect.size * baseScale;
                float scale = Mathf.Clamp(Mathf.Floor(Mathf.Min(228f / size.x, 148f / size.y)), 1, 6);
                img.sizeDelta = size * scale;
            }

            var name = AddText(rt, "Name", item.kind == ShopKind.Room ? $"{item.name} {item.w}x{item.h}" : item.name, 28, TextAnchor.MiddleCenter, TextDark);
            name.rectTransform.anchorMin = new Vector2(0, 0.33f); name.rectTransform.anchorMax = new Vector2(1, 0.45f);

            card.buy = AddButton(rt, FormatNum(item.price), 30, () => BuyItem(item), out card.buyLabel, icon: "coin", sfx: null);
            Place((RectTransform)card.buy.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(214, 80));

            card.apply = AddButton(rt, "적용", 30, () => ApplyItem(item), out _, peach: true, sfx: Sfx.Toggle);
            Place((RectTransform)card.apply.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(214, 80));

            card.status = AddText(rt, "Status", "", 26, TextAnchor.MiddleCenter, TextSoft);
            Place(card.status.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(230, 64));
            return card;
        }

        /// <summary>상점 카드 그림. baseScale: 방 그림(Art, 32 PPU)은 UI 1단위 = 1픽셀, UI 아이콘은 그대로.</summary>
        static Sprite ShopPreview(ShopItem item, out float baseScale)
        {
            baseScale = 1f;
            switch (item.kind)
            {
                case ShopKind.Wallpaper: return WorldBuilder.WallSprite(item);
                case ShopKind.Floor: return WorldBuilder.FloorSprite(item);
                case ShopKind.Room:
                    int maxW = 0, maxH = 0;
                    foreach (var r in ShopCatalog.OfKind(ShopKind.Room)) { maxW = Mathf.Max(maxW, r.w); maxH = Mathf.Max(maxH, r.h); }
                    return Art.RoomPreview(item.w, item.h, maxW, maxH);
            }
            if (item.id.StartsWith("window")) return UISkin.Get("icon_window");
            return WorldBuilder.PreviewSprite(item.id);
        }

        static readonly Dictionary<Sprite, Sprite> _cropped = new Dictionary<Sprite, Sprite>();

        /// <summary>가구 그림은 바닥 맞춤용 여백이 커서, 상점에서는 보이는 픽셀만 잘라 크게 보여줍니다.</summary>
        static Sprite CropToContent(Sprite s)
        {
            if (s == null || !s.texture.isReadable) return s;
            if (_cropped.TryGetValue(s, out var c) && c != null) return c;
            var tex = s.texture;
            var r = s.rect;
            var px = tex.GetPixels32();
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1;
            for (int y = (int)r.y; y < (int)r.yMax; y++)
                for (int x = (int)r.x; x < (int)r.xMax; x++)
                    if (px[y * tex.width + x].a > 0) { x0 = Mathf.Min(x0, x); y0 = Mathf.Min(y0, y); x1 = Mathf.Max(x1, x); y1 = Mathf.Max(y1, y); }
            if (x1 < 0) return s;
            c = Sprite.Create(tex, new Rect(x0, y0, x1 - x0 + 1, y1 - y0 + 1), new Vector2(0.5f, 0.5f), s.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            _cropped[s] = c;
            return c;
        }

        void RefreshShop()
        {
            if (GM == null) return;
            foreach (var c in _shopCards)
            {
                bool owned = GM.Owns(c.item), applied = GM.IsApplied(c.item);
                bool isStyle = c.item.kind != ShopKind.Furniture;
                c.buy.gameObject.SetActive(!owned);
                c.apply.gameObject.SetActive(owned && isStyle && !applied);
                c.status.text = !owned ? "" : isStyle ? (applied ? "사용 중" : "") : "방에 놓았어요";
                if (!owned)
                {
                    c.buy.interactable = GM.CanBuy(c.item);
                    c.buyLabel.color = c.buy.interactable ? TextLight : TextOff;
                }
            }
        }

        void BuyItem(ShopItem item)
        {
            if (!GM.Buy(item)) { AudioManager.Play(Sfx.Error); return; }
            AudioManager.Play(Sfx.Coins);
            RefreshShop();
        }

        void ApplyItem(ShopItem item)
        {
            GM.ApplyStyle(item);
            RefreshShop();
        }

        /// <summary>버튼을 파랑 ↔ 복숭아로 바꿉니다 (탭 표시).</summary>
        static void SetButtonPeach(Button b, bool peach)
        {
            string skin = peach ? "button_peach" : "button";
            ((Image)b.targetGraphic).sprite = UISkin.Get(skin);
            var st = b.spriteState;
            st.pressedSprite = UISkin.Get(skin + "_pressed");
            b.spriteState = st;
            foreach (var sh in b.GetComponentsInChildren<Shadow>())
                sh.effectColor = peach ? new Color32(0xB5, 0x7E, 0x69, 0xFF) : new Color32(0x3A, 0x52, 0x67, 0xFF);
        }
    }
}
