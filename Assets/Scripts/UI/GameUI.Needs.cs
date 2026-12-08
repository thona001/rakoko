using UnityEngine;
using UnityEngine.UI;

namespace PhotoIdle
{
    /// <summary>
    /// 왼쪽 아래: 라코코의 배고픔·목마름 게이지. 글자 없이 그림으로 — 주황 위장과 파란 물방울이 아래에서부터 얼마나 찼는지.
    /// 그림: Art/UI/need_stomach(_fill).png, need_drop(_fill).png (ArtSource/make_need_icons.ps1).
    /// 상점 '음식' 탭에서 사 먹으면 채워집니다.
    /// </summary>
    public partial class GameUI
    {
        class Gauge
        {
            public Image fill;
            public int height, innerTop, innerBottom;   // 채운 그림의 세로 픽셀 수와 속(채워지는 곳)의 위·아래 줄 (위에서 센)
        }

        Gauge _hungerGauge, _thirstGauge;

        void BuildNeedsGauges()
        {
            var panel = NewRect("NeedsPanel", _hudLayer);
            Place(panel, new Vector2(0, 0), new Vector2(0, 0), new Vector2(28, 32), new Vector2(248, 152));
            AddPanel(panel);
            _hungerGauge = AddGauge(panel, "need_stomach", new Vector2(70, 82));
            _thirstGauge = AddGauge(panel, "need_drop", new Vector2(176, 82));
        }

        /// <summary>빈 그릇 그림 위에 속을 채운 그림을 겹치고, 채운 그림은 아래에서부터 게이지만큼만 보여 줍니다.</summary>
        Gauge AddGauge(RectTransform parent, string name, Vector2 center)
        {
            var g = new Gauge();
            var empty = UISkin.Get(name);
            var full = UISkin.Get(name + "_fill");
            if (empty == null || full == null) return null;
            Vector2 size = empty.rect.size * UISkin.PixelScale;

            var bg = NewRect(name, parent);
            Place(bg, new Vector2(0, 0), new Vector2(0.5f, 0.5f), center, size);
            var bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.sprite = empty;
            bgImg.raycastTarget = false;

            var fill = NewRect(name + "_fill", bg);
            Stretch(fill);
            g.fill = fill.gameObject.AddComponent<Image>();
            g.fill.sprite = full;
            g.fill.raycastTarget = false;
            g.fill.type = Image.Type.Filled;
            g.fill.fillMethod = Image.FillMethod.Vertical;
            g.fill.fillOrigin = (int)Image.OriginVertical.Bottom;

            // 속이 있는 줄 (채운 그림에서 불투명한 줄)
            var tex = full.texture;
            g.height = tex.height;
            g.innerTop = tex.height; g.innerBottom = -1;
            if (tex.isReadable)
            {
                var px = tex.GetPixels32();
                for (int y = 0; y < tex.height; y++)
                    for (int x = 0; x < tex.width; x++)
                        if (px[y * tex.width + x].a > 0)
                        {
                            int fromTop = tex.height - 1 - y;
                            g.innerTop = Mathf.Min(g.innerTop, fromTop);
                            g.innerBottom = Mathf.Max(g.innerBottom, fromTop);
                        }
            }
            if (g.innerBottom < 0) { g.innerTop = 0; g.innerBottom = tex.height - 1; }
            return g;
        }

        void RefreshNeeds()
        {
            if (GM == null) return;
            SetGauge(_hungerGauge, GM.Hunger);
            SetGauge(_thirstGauge, GM.Thirst);
        }

        /// <summary>속을 한 줄(도트 1픽셀) 단위로 채웁니다: 조금이라도 남아 있으면 맨 아래 한 줄은 보이게.</summary>
        static void SetGauge(Gauge g, float v)
        {
            if (g == null) return;
            float k = Mathf.Clamp01(v / GameManager.NeedMax);
            int rows = g.innerBottom - g.innerTop + 1;
            int filled = Mathf.CeilToInt(k * rows);
            int below = g.height - 1 - g.innerBottom;   // 속 아래 (테두리) 줄
            g.fill.fillAmount = filled <= 0 ? 0f : (below + filled) / (float)g.height;
        }
    }
}
