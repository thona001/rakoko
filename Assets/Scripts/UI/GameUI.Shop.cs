using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PhotoIdle
{
    /// <summary>상점 창: 가구 / 벽지 / 바닥 / 방(크기) 탭. 방치 보상(코인)으로 사서 방을 꾸밉니다. 음식은 '배달시키기' 창 (GameUI.Delivery.cs).</summary>
    public partial class GameUI
    {
        class ShopCard
        {
            public ShopItem item;
            public Button buy, apply;
            public Text buyLabel, status;
        }

        static readonly string[] ShopTabNames = { "가구", "벽지", "바닥", "방" }; // ShopKind 순서 (음식은 배달시키기 창)

        ShopKind _shopTab = ShopKind.Furniture;
        readonly Button[] _shopTabs = new Button[4];
        RectTransform _shopGrid;
        ScrollRect _shopScroll;
        Text _shopInfo;
        readonly List<ShopCard> _shopCards = new List<ShopCard>();

        void BuildShopPanel()
        {
            _shopPanel = CreateModal("ShopPanel", new Vector2(1500, 930), "상점", out var win);

            for (int i = 0; i < _shopTabs.Length; i++)
            {
                var kind = (ShopKind)i;
                _shopTabs[i] = AddButton(win, ShopTabNames[i], 34, () => ShowShopTab(kind), out _, sfx: Sfx.Tick);
                Place((RectTransform)_shopTabs[i].transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2((i - (_shopTabs.Length - 1) / 2f) * 250, -76), new Vector2(230, 92));
            }

            BuildCardArea(win, out _shopGrid, out _shopScroll);

            _shopInfo = AddText(win, "Info", "", 26, TextAnchor.MiddleCenter, TextSoft);
            Place(_shopInfo.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(1400, 44));
        }

        /// <summary>창 안에 카드 칸 (5열, 넘치면 위아래로 굴림 + 오른쪽 스크롤바). 상점·배달 창이 같이 씁니다.</summary>
        void BuildCardArea(RectTransform win, out RectTransform grid, out ScrollRect scroll)
        {
            var bg = NewRect("GridBg", win);
            Place(bg, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -184), new Vector2(1420, 640));
            UISkin.Sliced(bg.gameObject, "slot");

            // 두 줄이 넘으면 위아래로 굴려 봅니다
            var view = NewRect("View", win);
            Place(view, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -194), new Vector2(1400, 620));
            view.gameObject.AddComponent<RectMask2D>();
            var viewHit = view.gameObject.AddComponent<Image>();   // 빈 곳에서도 휠·끌기가 되게 (보이지 않음)
            viewHit.color = new Color(0, 0, 0, 0);
            grid = NewRect("Grid", view);
            Place(grid, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(1380, 600));
            var fit = grid.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = grid;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 60f;
            // 오른쪽 스크롤바 (줄이 넘칠 때만 보임): 파인 홈 + 파란 손잡이
            var bar = NewRect("Scrollbar", win);
            Place(bar, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(722, -204), new Vector2(28, 600));
            UISkin.Sliced(bar.gameObject, "slider_track");
            var slide = NewRect("Sliding", bar);
            Inset(slide, UISkin.PixelScale, UISkin.PixelScale, UISkin.PixelScale, UISkin.PixelScale);
            var handle = NewRect("Handle", slide);
            Stretch(handle);
            var handleImg = UISkin.Sliced(handle.gameObject, "slider_fill");
            var sb = bar.gameObject.AddComponent<Scrollbar>();
            sb.handleRect = handle;
            sb.targetGraphic = handleImg;
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.transition = Selectable.Transition.None;
            sb.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = sb;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(256, 290);
            layout.spacing = new Vector2(24, 20);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 5;
            layout.childAlignment = TextAnchor.UpperCenter;
        }

        void ShowShopTab(ShopKind kind)
        {
            _shopTab = kind;
            for (int i = 0; i < _shopTabs.Length; i++) SetButtonPeach(_shopTabs[i], i == (int)kind); // 고른 탭은 복숭아색

            foreach (Transform child in _shopGrid) Destroy(child.gameObject);
            _shopCards.Clear();
            foreach (var item in ShopCatalog.OfKind(kind)) _shopCards.Add(CreateShopCard(item, _shopGrid));
            _shopGrid.anchoredPosition = new Vector2(0, -10);   // 탭을 바꾸면 맨 위부터
            if (_shopScroll != null) _shopScroll.velocity = Vector2.zero;

            _shopInfo.text = kind == ShopKind.Furniture ? "가구를 길게 누르면 옮기거나 돌릴 수 있어요. 창문은 벽을 따라 옮겨져요!"
                           : kind == ShopKind.Room ? "방이 넓어지면 가구를 더 넉넉하게 놓을 수 있어요. 산 방은 언제든 다시 '적용'할 수 있어요."
                           : "산 색은 언제든 다시 '적용'해서 바꿀 수 있어요.";
            RefreshShop();
        }

        ShopCard CreateShopCard(ShopItem item, RectTransform parent)
        {
            var card = new ShopCard { item = item };
            var rt = NewRect("Shop_" + item.id, parent);
            UISkin.Sliced(rt.gameObject, "card", new Color32(0xF6, 0xF1, 0xDF, 0xFF));

            // 그림: 정수 배율로 키워서 도트가 고르게
            var thumbArea = NewRect("Thumb", rt);
            thumbArea.anchorMin = new Vector2(0, 0.45f); thumbArea.anchorMax = new Vector2(1, 1);
            thumbArea.offsetMin = new Vector2(14, 0); thumbArea.offsetMax = new Vector2(-14, -12);
            var sprite = CropToContent(ShopPreview(item, out float baseScale));
            float maxH = 148f;
            bool topAlign = false;
            if (item.kind == ShopKind.Food)
            {
                // 음식: 채워 주는 양. 그림이 없으면 가운데 크게, 있으면 그림 아래에 작게
                string fx = (item.hunger > 0 ? $"<color=#C9783A>배고픔 +{item.hunger}</color>" : "")
                          + (item.hunger > 0 && item.thirst > 0 ? "\n" : "")
                          + (item.thirst > 0 ? $"<color=#4C8CC2>목마름 +{item.thirst}</color>" : "");
                var fxText = AddText(thumbArea, "Effect", fx, sprite != null ? 24 : 32, sprite != null ? TextAnchor.LowerCenter : TextAnchor.MiddleCenter, TextDark);
                if (sprite != null)
                {
                    fxText.rectTransform.offsetMin = new Vector2(0, -4);
                    // 그림은 위쪽에, 채우는 양(한두 줄)은 그 아래에 겹치지 않게
                    maxH = item.hunger > 0 && item.thirst > 0 ? 80f : 104f;
                    topAlign = true;
                }
            }
            if (sprite != null)
            {
                var img = NewRect("Image", thumbArea);
                img.anchorMin = img.anchorMax = new Vector2(0.5f, topAlign ? 1f : 0.5f);
                if (topAlign) { img.pivot = new Vector2(0.5f, 1f); img.anchoredPosition = new Vector2(0, -2); }
                var im = img.gameObject.AddComponent<Image>();
                im.sprite = sprite;
                im.raycastTarget = false;
                Vector2 size = sprite.rect.size * baseScale;
                float scale = Mathf.Clamp(Mathf.Floor(Mathf.Min(228f / size.x, maxH / size.y)), 1, 6);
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
            if (item.kind == ShopKind.Food) return FoodSprite(item);
            if (item.id.StartsWith("window")) return UISkin.Get("icon_window");
            return WorldBuilder.PreviewSprite(item.id);
        }

        static readonly Dictionary<string, Sprite> _foodSprites = new Dictionary<string, Sprite>();

        /// <summary>음식 그림: Resources/Art/Food/{id}.png 가 있으면 (아직 없으면 null → 채우는 양만 글자로).</summary>
        static Sprite FoodSprite(ShopItem item)
        {
            if (_foodSprites.TryGetValue(item.id, out var s)) return s;
            var tex = Resources.Load<Texture2D>("Art/Food/" + item.id);
            if (tex != null)
            {
                tex.filterMode = FilterMode.Point;
                s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), Art.PPU, 0, SpriteMeshType.FullRect);
                s.name = "food_" + item.id;
            }
            _foodSprites[item.id] = s;
            return s;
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

        void RefreshShop() => RefreshCards(_shopCards);

        void RefreshCards(List<ShopCard> cards)
        {
            if (GM == null) return;
            foreach (var c in cards)
            {
                bool owned = GM.Owns(c.item), applied = GM.IsApplied(c.item);
                bool isStyle = c.item.kind != ShopKind.Furniture && !c.item.Consumable;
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
            AudioManager.Play(item.Consumable ? Sfx.Pay : Sfx.Coins);   // 배달 음식은 계산대 소리
            if (item.Consumable) CharacterWander.Hero?.Fed(item);   // 배달 시켰다~ (봉투가 방에 놓임)
            RefreshShop();
            RefreshDelivery();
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
