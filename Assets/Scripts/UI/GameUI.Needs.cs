using UnityEngine;
using UnityEngine.UI;

namespace PhotoIdle
{
    /// <summary>왼쪽 아래: 라코코의 배고픔·목마름 게이지. 상점 '음식' 탭에서 사 먹으면 채워집니다.</summary>
    public partial class GameUI
    {
        class Gauge
        {
            public RectTransform fill;
            public Image fillImg, shine;
            public Text value;
            public Color color;
        }

        Gauge _hungerGauge, _thirstGauge;

        static readonly Color HungerColor = new Color32(0xF2, 0xA0, 0x5C, 0xFF);   // 주황 (밥)
        static readonly Color ThirstColor = new Color32(0x6F, 0xB4, 0xE8, 0xFF);   // 하늘 (물)
        static readonly Color LowColor = new Color32(0xE0, 0x6A, 0x6A, 0xFF);      // 얼마 안 남았을 때
        const float LowNeed = 25f;

        void BuildNeedsGauges()
        {
            var panel = NewRect("NeedsPanel", _hudLayer);
            Place(panel, new Vector2(0, 0), new Vector2(0, 0), new Vector2(28, 32), new Vector2(340, 156));
            AddPanel(panel);
            _hungerGauge = AddGauge(panel, "배고픔", -22, HungerColor);
            _thirstGauge = AddGauge(panel, "목마름", -82, ThirstColor);
        }

        /// <summary>이름 + 도트 막대(파인 홈 안에 색 채움) + 숫자.</summary>
        Gauge AddGauge(RectTransform parent, string label, float y, Color color)
        {
            var g = new Gauge { color = color };
            var name = AddText(parent, label, label, 28, TextAnchor.MiddleLeft, TextDark);
            Place(name.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, y), new Vector2(100, 52));

            float px = UISkin.PixelScale;
            var track = NewRect("Track", parent);
            Place(track, new Vector2(0, 1), new Vector2(0, 1), new Vector2(116, y - 8), new Vector2(150, 36));
            UISkin.Sliced(track.gameObject, "slider_track").raycastTarget = false;

            var area = NewRect("FillArea", track);
            Inset(area, px, px, px, px);
            g.fill = NewRect("Fill", area);
            g.fill.anchorMin = Vector2.zero; g.fill.anchorMax = Vector2.one;
            g.fill.offsetMin = g.fill.offsetMax = Vector2.zero;
            g.fillImg = g.fill.gameObject.AddComponent<Image>();
            g.fillImg.raycastTarget = false;
            // 윗줄 한 픽셀은 밝게 (도트 광택)
            var shine = NewRect("Shine", g.fill);
            shine.anchorMin = new Vector2(0, 1); shine.anchorMax = new Vector2(1, 1); shine.pivot = new Vector2(0.5f, 1);
            shine.sizeDelta = new Vector2(0, px);
            g.shine = shine.gameObject.AddComponent<Image>();
            g.shine.raycastTarget = false;

            g.value = AddText(parent, label + "Value", "", 26, TextAnchor.MiddleRight, TextSoft);
            Place(g.value.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(262, y), new Vector2(60, 52));
            return g;
        }

        void RefreshNeeds()
        {
            if (GM == null || _hungerGauge == null) return;
            SetGauge(_hungerGauge, GM.Hunger);
            SetGauge(_thirstGauge, GM.Thirst);
        }

        static void SetGauge(Gauge g, float v)
        {
            float k = Mathf.Clamp01(v / GameManager.NeedMax);
            // 막대 길이는 한 칸(도트 1픽셀 = UI 4) 단위로 끊어서 도트가 반쪽 나지 않게
            float width = ((RectTransform)g.fill.parent).rect.width;
            float steps = Mathf.Max(1f, Mathf.Floor(width / UISkin.PixelScale));
            k = Mathf.Ceil(k * steps) / steps;
            g.fill.anchorMax = new Vector2(k, 1);
            g.fill.gameObject.SetActive(k > 0f);
            var c = v < LowNeed ? LowColor : g.color;
            g.fillImg.color = c;
            g.shine.color = Color.Lerp(c, Color.white, 0.45f);
            g.value.text = Mathf.CeilToInt(v).ToString();
            g.value.color = v < LowNeed ? LowColor : TextSoft;
        }
    }
}
