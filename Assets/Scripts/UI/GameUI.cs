using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace PhotoIdle
{
    /// <summary>
    /// 프로토타입용 UI 전체(HUD, 뽑기, 앨범, 오프라인 보상, 말풍선)를 코드로 만듭니다.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        public static GameUI I { get; private set; }

        // ─── 스타일 ───
        // 방 그림(CatRoomFree 색)에 맞춘 먼지 낀 남색·파랑 + 복숭아빛 테두리
        static readonly Color PanelColor  = new Color32(0x49, 0x65, 0x7D, 0xF0);
        static readonly Color FrameColor  = new Color32(0xF3, 0xD5, 0xB9, 0xFF);
        static readonly Color ButtonColor = new Color32(0x67, 0x8B, 0xAA, 0xFF);
        static readonly Color TextLight   = new Color32(0xFE, 0xFB, 0xEC, 0xFF);
        static readonly Color TextDark    = new Color32(0x3A, 0x52, 0x67, 0xFF);

        static Font _font;
        public static Font UIFont
        {
            get
            {
                if (_font == null)
                    _font = Font.CreateDynamicFontFromOSFont(
                        new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Noto Sans KR", "Arial" }, 32);
                return _font;
            }
        }

        GameManager GM => GameManager.I;

        RectTransform _bubbleLayer, _hudLayer, _popupLayer;
        Text _coinText, _cpsText, _pityText;
        Text _clockText, _dateText;

        static readonly string[] DayNames = { "일", "월", "화", "수", "목", "금", "토" };

        GameObject _gachaPanel, _albumPanel, _offlinePopup;
        Button _draw1Btn, _draw10Btn;
        Text _draw1Label, _draw10Label, _gachaInfo, _gachaPity;
        RectTransform _resultGrid;
        Coroutine _revealCo;

        readonly List<Card> _albumCards = new List<Card>();
        Text _albumSummary, _albumDetail;

        Text _offlineText;
        float _refreshTimer;

        class Card
        {
            public GameObject go;
            public Image frame, photo, mini;
            public Text title, sub, badge;
        }

        class Bubble { public RectTransform rt; public Text text; public Transform target; public float until; }
        class Floater { public RectTransform rt; public Text text; public Vector3 world; public float t; }

        readonly Dictionary<Transform, Bubble> _bubbles = new Dictionary<Transform, Bubble>();
        readonly List<Floater> _floaters = new List<Floater>();

        // ───────────────────────── 생성 ─────────────────────────

        void Awake()
        {
            I = this;
            EnsureEventSystem();

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            _bubbleLayer = NewRect("Bubbles", transform); Stretch(_bubbleLayer);
            _hudLayer    = NewRect("HUD", transform);     Stretch(_hudLayer);
            _popupLayer  = NewRect("Popups", transform);  Stretch(_popupLayer);

            BuildHud();
            BuildGachaPanel();
            BuildAlbumPanel();
            BuildOfflinePopup();
        }

        void Start()
        {
            GM.CollectionChanged += RefreshAlbum;
            RefreshAlbum();
            RefreshHud();

            if (GM.PendingOfflineReward > 0)
            {
                _offlineText.text =
                    $"자리를 비운 {FormatDuration(GM.OfflineSeconds)} 동안\n코인 {FormatNum(GM.PendingOfflineReward)}개를 모았어요!";
                _offlinePopup.SetActive(true);
            }
        }

        void OnDestroy()
        {
            if (GameManager.I != null) GameManager.I.CollectionChanged -= RefreshAlbum;
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            var module = es.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        void BuildHud()
        {
            // 좌상단: 코인
            var coinPanel = NewRect("CoinPanel", _hudLayer);
            Place(coinPanel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -24), new Vector2(520, 140));
            AddFramedImage(coinPanel, PanelColor);
            _coinText = AddText(coinPanel, "Coins", "", 52, TextAnchor.UpperLeft, FrameColor);
            Inset(_coinText.rectTransform, 28, 14, 28, 0);
            _cpsText = AddText(coinPanel, "Cps", "", 30, TextAnchor.LowerLeft, TextLight);
            Inset(_cpsText.rectTransform, 28, 0, 28, 16);

            // 우상단: 천장
            var pityPanel = NewRect("PityPanel", _hudLayer);
            Place(pityPanel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(440, 80));
            AddFramedImage(pityPanel, PanelColor);
            _pityText = AddText(pityPanel, "Pity", "", 30, TextAnchor.MiddleCenter, TextLight);

            // 상단 가운데: 시계 (기기의 현재 시각)
            var clockPanel = NewRect("ClockPanel", _hudLayer);
            Place(clockPanel, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(340, 120));
            AddFramedImage(clockPanel, PanelColor);
            _clockText = AddText(clockPanel, "Time", "", 50, TextAnchor.UpperCenter, FrameColor);
            Inset(_clockText.rectTransform, 10, 10, 10, 0);
            _dateText = AddText(clockPanel, "Date", "", 26, TextAnchor.LowerCenter, TextLight);
            Inset(_dateText.rectTransform, 10, 0, 10, 14);

            // 하단 버튼
            var gachaBtn = AddButton(_hudLayer, "사진 뽑기", 40, () => OpenPanel(_gachaPanel), out _);
            Place((RectTransform)gachaBtn.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-190, 36), new Vector2(340, 110));
            var albumBtn = AddButton(_hudLayer, "앨범", 40, () => OpenPanel(_albumPanel), out _);
            Place((RectTransform)albumBtn.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(190, 36), new Vector2(340, 110));

            var tip = AddText(_hudLayer, "Tip", "캐릭터를 눌러보세요!", 26, TextAnchor.LowerLeft, new Color(TextDark.r, TextDark.g, TextDark.b, 0.8f));
            Place(tip.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(28, 24), new Vector2(500, 50));
        }

        void BuildGachaPanel()
        {
            _gachaPanel = CreateModal("GachaPanel", new Vector2(1240, 900), "사진 뽑기", out var win);

            var rates = AddText(win, "Rates",
                $"N 60% · R 28% · SR 9% · SSR 3%    |    {GM.pityLimit}회 안에 SSR 확정", 28, TextAnchor.UpperCenter, TextLight);
            Place(rates.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(1100, 44));

            _gachaPity = AddText(win, "Pity", "", 26, TextAnchor.UpperCenter, FrameColor);
            Place(_gachaPity.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -146), new Vector2(1100, 40));

            _resultGrid = NewRect("Results", win);
            Place(_resultGrid, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -200), new Vector2(1160, 520));
            var grid = _resultGrid.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(200, 250);
            grid.spacing = new Vector2(16, 16);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            grid.childAlignment = TextAnchor.UpperCenter;

            _gachaInfo = AddText(win, "Info", "버튼을 눌러 사진을 뽑아보세요!", 30, TextAnchor.MiddleCenter, TextLight);
            Place(_gachaInfo.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(1100, 50));

            _draw1Btn = AddButton(win, "1회 뽑기", 34, () => DoDraw(1), out _draw1Label);
            Place((RectTransform)_draw1Btn.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-220, 36), new Vector2(400, 100));
            _draw10Btn = AddButton(win, "10회 뽑기", 34, () => DoDraw(10), out _draw10Label);
            Place((RectTransform)_draw10Btn.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(220, 36), new Vector2(400, 100));
        }

        void BuildAlbumPanel()
        {
            _albumPanel = CreateModal("AlbumPanel", new Vector2(1560, 960), "앨범", out var win);

            var gridRt = NewRect("Grid", win);
            Place(gridRt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(1480, 540));
            var grid = gridRt.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(220, 260);
            grid.spacing = new Vector2(20, 20);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 6;
            grid.childAlignment = TextAnchor.UpperCenter;

            foreach (var def in PhotoCatalog.All)
            {
                var card = CreateCard(gridRt);
                var d = def;
                var btn = card.go.AddComponent<Button>();
                btn.targetGraphic = card.frame;
                btn.onClick.AddListener(() => ShowDetail(d));
                _albumCards.Add(card);
            }

            _albumSummary = AddText(win, "Summary", "", 28, TextAnchor.UpperLeft, TextLight);
            Place(_albumSummary.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(50, 30), new Vector2(700, 270));

            _albumDetail = AddText(win, "Detail", "사진을 눌러 효과를 확인하세요.", 28, TextAnchor.UpperLeft, FrameColor);
            Place(_albumDetail.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-50, 30), new Vector2(700, 270));
        }

        void BuildOfflinePopup()
        {
            _offlinePopup = CreateModal("OfflinePopup", new Vector2(900, 460), "다녀오셨어요!", out var win, showClose: false);
            _offlineText = AddText(win, "Text", "", 36, TextAnchor.MiddleCenter, TextLight);
            Inset(_offlineText.rectTransform, 40, 110, 40, 150);
            var claim = AddButton(win, "받기", 38, () =>
            {
                GM.ClaimOfflineReward();
                _offlinePopup.SetActive(false);
            }, out _);
            Place((RectTransform)claim.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(320, 100));
        }

        // ───────────────────────── 갱신 ─────────────────────────

        void Update()
        {
            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer <= 0f)
            {
                _refreshTimer = 0.1f;
                RefreshHud();
                RefreshClock();
            }
        }

        void RefreshClock()
        {
            var now = System.DateTime.Now;
            int h12 = now.Hour % 12 == 0 ? 12 : now.Hour % 12;
            string colon = now.Second % 2 == 0 ? ":" : "<color=#00000000>:</color>"; // 1초마다 깜빡이는 쌍점
            _clockText.text = $"{(now.Hour < 12 ? "오전" : "오후")} {h12}{colon}{now.Minute:00}";
            _dateText.text = $"{now.Month}월 {now.Day}일 {DayNames[(int)now.DayOfWeek]}요일";
        }

        void RefreshHud()
        {
            if (GM == null) return;
            _coinText.text = $"코인 {FormatNum(GM.Data.coins)}";
            _cpsText.text = $"초당 +{FormatRate(GM.CoinsPerSec)}   (탭 +{FormatNum(GM.TapReward)})";
            string pity = $"SSR 확정까지 {GM.pityLimit - GM.Data.pity}회";
            _pityText.text = pity;
            _gachaPity.text = pity;

            int c1 = GM.DrawCost(1), c10 = GM.DrawCost(10);
            _draw1Label.text = $"1회 뽑기\n<size=26>{FormatNum(c1)} 코인</size>";
            _draw10Label.text = $"10회 뽑기\n<size=26>{FormatNum(c10)} 코인</size>";
            bool revealing = _revealCo != null;
            _draw1Btn.interactable = !revealing && GM.CanDraw(1);
            _draw10Btn.interactable = !revealing && GM.CanDraw(10);
        }

        void RefreshAlbum()
        {
            for (int i = 0; i < PhotoCatalog.All.Count; i++)
            {
                var def = PhotoCatalog.All[i];
                int count = GM.CountOf(def.id);
                SetCard(_albumCards[i], def, count > 0, GM.LevelOf(def.id), count > 0 ? "" : "");
            }

            int ownedKinds = 0;
            foreach (var def in PhotoCatalog.All) if (GM.CountOf(def.id) > 0) ownedKinds++;

            var albums = new List<string>(PhotoCatalog.Albums);
            var albumLine = new List<string>();
            foreach (var a in albums) albumLine.Add(GM.IsAlbumComplete(a) ? $"{a}(완성)" : a);

            _albumSummary.text =
                "<b>보유 효과 합계</b>\n" +
                $"초당 코인 +{GM.CoinPercentTotal:0.#}%  (앨범 완성 보너스 포함)\n" +
                $"오프라인 보상 최대 {GM.OfflineHoursMax:0.#}시간\n" +
                $"뽑기 비용 -{GM.DrawDiscountPercent:0.#}%   ·   탭 보상 +{GM.EffectTotal(EffectType.TapBonusPercent):0.#}%\n" +
                $"수집 {ownedKinds}/{PhotoCatalog.All.Count}   ·   완성 앨범 {GM.CompletedAlbums}/{albums.Count} (각 +{PhotoCatalog.AlbumCompleteBonus:0}%)";
        }

        void ShowDetail(PhotoDef def)
        {
            int count = GM.CountOf(def.id);
            int level = GM.LevelOf(def.id);
            if (count == 0)
            {
                _albumDetail.text =
                    $"<b>???</b>  [{def.rarity}]  ·  {def.album}\n아직 얻지 못한 사진이에요.\n" +
                    $"효과: {PhotoCatalog.EffectText(def.effect, GM.EffectValue(def, 1))} (Lv.1)";
                return;
            }

            string next = level < PhotoCatalog.MaxLevel
                ? $"다음 레벨: {PhotoCatalog.EffectText(def.effect, GM.EffectValue(def, level + 1))} (중복 1장 더)"
                : "최대 레벨!";
            _albumDetail.text =
                $"<b>{def.title}</b>  [{def.rarity}]  ·  {def.album}\n" +
                $"Lv.{level}  (보유 {count}장)\n" +
                $"현재 효과: {PhotoCatalog.EffectText(def.effect, GM.EffectValue(def, level))}\n{next}";
        }

        // ───────────────────────── 뽑기 ─────────────────────────

        void DoDraw(int count)
        {
            if (_revealCo != null) return;
            if (!GM.CanDraw(count)) { _gachaInfo.text = "코인이 부족해요!"; return; }
            var results = GM.Draw(count);
            _revealCo = StartCoroutine(Reveal(results));
        }

        IEnumerator Reveal(List<DrawResult> results)
        {
            foreach (Transform child in _resultGrid) Destroy(child.gameObject);
            _gachaInfo.text = "";

            int newCount = 0, ssr = 0;
            foreach (var r in results)
            {
                var card = CreateCard(_resultGrid);
                SetCard(card, r.def, true, r.level, r.isNew ? "NEW!" : $"Lv.{r.level}");
                if (r.isNew) newCount++;
                if (r.def.rarity == Rarity.SSR) ssr++;

                var t = card.go.transform;
                for (float e = 0; e < 0.15f; e += Time.unscaledDeltaTime)
                {
                    t.localScale = Vector3.one * Mathf.SmoothStep(0.3f, 1f, e / 0.15f);
                    yield return null;
                }
                t.localScale = Vector3.one;
                yield return new WaitForSecondsRealtime(r.def.rarity >= Rarity.SR ? 0.35f : 0.06f);
            }

            _gachaInfo.text = $"{results.Count}장 획득 · 새 사진 {newCount}장" + (ssr > 0 ? " · <color=#FFD040>SSR 등장!</color>" : "");
            _revealCo = null;
            RefreshHud();
        }

        // ───────────────────────── 말풍선 / 떠오르는 숫자 ─────────────────────────

        public void ShowBubble(Transform target, string text, float duration)
        {
            if (!_bubbles.TryGetValue(target, out var b))
            {
                var rt = NewRect("Bubble", _bubbleLayer);
                rt.pivot = new Vector2(0.5f, 0f);
                var img = AddFramedImage(rt, new Color(1f, 0.98f, 0.93f, 0.96f), PanelColor);
                img.raycastTarget = false;
                var layout = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
                layout.padding = new RectOffset(22, 22, 10, 10);
                layout.childControlWidth = layout.childControlHeight = true;
                layout.childForceExpandWidth = layout.childForceExpandHeight = false;
                var fitter = rt.gameObject.AddComponent<ContentSizeFitter>();
                fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                var trt = NewRect("Text", rt);
                var t = trt.gameObject.AddComponent<Text>();
                t.font = UIFont;
                t.fontSize = 30;
                t.color = TextDark;
                t.alignment = TextAnchor.MiddleCenter;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.raycastTarget = false;

                b = new Bubble { rt = rt, text = t, target = target };
                _bubbles[target] = b;
            }

            b.text.text = text;
            b.until = Time.time + duration;
            b.rt.gameObject.SetActive(true);
        }

        public void ShowFloatingText(Vector3 world, string text)
        {
            var t = AddText(_bubbleLayer, "Float", text, 40, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.3f));
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = TextDark;
            o.effectDistance = new Vector2(2, -2);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.sizeDelta = new Vector2(300, 60);
            _floaters.Add(new Floater { rt = rt, text = t, world = world, t = 0f });
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;

            foreach (var b in _bubbles.Values)
            {
                if (!b.rt.gameObject.activeSelf) continue;
                if (b.target == null || Time.time > b.until) { b.rt.gameObject.SetActive(false); continue; }
                b.rt.position = cam.WorldToScreenPoint(b.target.position + Vector3.up * (CharacterWander.HeadHeight + 0.15f));
            }

            for (int i = _floaters.Count - 1; i >= 0; i--)
            {
                var f = _floaters[i];
                f.t += Time.deltaTime;
                Vector3 screen = cam.WorldToScreenPoint(f.world);
                f.rt.position = screen + Vector3.up * (f.t * 90f);
                var c = f.text.color; c.a = 1f - f.t; f.text.color = c;
                if (f.t >= 1f) { Destroy(f.rt.gameObject); _floaters.RemoveAt(i); }
            }
        }

        // ───────────────────────── 카드 ─────────────────────────

        Card CreateCard(Transform parent)
        {
            var rt = NewRect("Card", parent);
            var card = new Card { go = rt.gameObject };
            card.frame = rt.gameObject.AddComponent<Image>();

            var photoRt = NewRect("Photo", rt);
            photoRt.anchorMin = new Vector2(0f, 0.3f);
            photoRt.anchorMax = new Vector2(1f, 1f);
            photoRt.offsetMin = new Vector2(10, 0);
            photoRt.offsetMax = new Vector2(-10, -10);
            card.photo = photoRt.gameObject.AddComponent<Image>();
            card.photo.raycastTarget = false;

            var miniRt = NewRect("Mini", photoRt);
            miniRt.anchorMin = new Vector2(0.15f, 0.08f);
            miniRt.anchorMax = new Vector2(0.85f, 0.92f);
            miniRt.offsetMin = miniRt.offsetMax = Vector2.zero;
            card.mini = miniRt.gameObject.AddComponent<Image>();
            card.mini.preserveAspect = true;
            card.mini.raycastTarget = false;

            card.title = AddText(rt, "Title", "", 24, TextAnchor.MiddleCenter, Color.white);
            card.title.rectTransform.anchorMin = new Vector2(0f, 0.13f);
            card.title.rectTransform.anchorMax = new Vector2(1f, 0.3f);
            card.title.horizontalOverflow = HorizontalWrapMode.Overflow;

            card.sub = AddText(rt, "Sub", "", 20, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f));
            card.sub.rectTransform.anchorMin = new Vector2(0f, 0f);
            card.sub.rectTransform.anchorMax = new Vector2(1f, 0.14f);

            card.badge = AddText(photoRt, "Badge", "", 26, TextAnchor.UpperLeft, new Color(1f, 0.9f, 0.3f));
            Inset(card.badge.rectTransform, 8, 4, 8, 4);
            var o = card.badge.gameObject.AddComponent<Outline>();
            o.effectColor = Color.black;
            o.effectDistance = new Vector2(2, -2);
            return card;
        }

        void SetCard(Card card, PhotoDef def, bool owned, int level, string badge)
        {
            card.badge.text = badge;
            if (!owned)
            {
                card.frame.color = new Color32(0x3A, 0x52, 0x67, 0xFF);
                card.photo.sprite = null;
                card.photo.color = new Color32(0x2A, 0x3B, 0x4A, 0xFF);
                card.mini.sprite = PixelSprites.Hero;
                card.mini.color = new Color(0f, 0f, 0f, 0.85f); // 실루엣
                card.mini.enabled = true;
                card.title.text = "???";
                card.sub.text = def.rarity.ToString();
                return;
            }

            card.frame.color = RarityColor(def.rarity);
            var art = Resources.Load<Sprite>("Photos/" + def.id); // 실제 사진 그림이 있으면 사용
            if (art != null)
            {
                card.photo.sprite = art;
                card.photo.color = Color.white;
                card.mini.enabled = false;
            }
            else
            {
                card.photo.sprite = null;
                card.photo.color = PlaceholderColor(def);
                card.mini.sprite = PixelSprites.Hero;
                card.mini.color = Color.white;
                card.mini.enabled = true;
            }
            card.title.text = def.title;
            card.sub.text = $"{def.rarity}  ·  Lv.{level}";
        }

        static Color RarityColor(Rarity r)
        {
            switch (r)
            {
                case Rarity.R:   return new Color(0.35f, 0.6f, 1f);
                case Rarity.SR:  return new Color(0.72f, 0.45f, 1f);
                case Rarity.SSR: return new Color(1f, 0.78f, 0.25f);
                default:         return new Color(0.55f, 0.55f, 0.6f);
            }
        }

        static Color PlaceholderColor(PhotoDef def)
        {
            int h = 0;
            foreach (char c in def.id) h = h * 31 + c;
            return Color.HSVToRGB(Mathf.Abs(h % 360) / 360f, 0.3f, 0.95f);
        }

        // ───────────────────────── 헬퍼 ─────────────────────────

        void OpenPanel(GameObject panel)
        {
            _gachaPanel.SetActive(false);
            _albumPanel.SetActive(false);
            panel.SetActive(true);
            if (panel == _albumPanel) RefreshAlbum();
        }

        GameObject CreateModal(string name, Vector2 size, string title, out RectTransform window, bool showClose = true)
        {
            var dim = NewRect(name, _popupLayer);
            Stretch(dim);
            dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f); // 뒤쪽 클릭 차단

            window = NewRect("Window", dim);
            Place(window, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            AddFramedImage(window, PanelColor);

            var t = AddText(window, "Title", title, 48, TextAnchor.UpperCenter, FrameColor);
            Place(t.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(size.x - 300, 70));

            if (showClose)
            {
                var close = AddButton(window, "닫기", 32, () => dim.gameObject.SetActive(false), out _);
                Place((RectTransform)close.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -20), new Vector2(150, 70));
            }

            dim.gameObject.SetActive(false);
            return dim.gameObject;
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static void Inset(RectTransform rt, float left, float top, float right, float bottom)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        static Image AddFramedImage(RectTransform rt, Color fill, Color? frame = null)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = fill;
            var o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = frame ?? FrameColor;
            o.effectDistance = new Vector2(4, -4);
            return img;
        }

        static Text AddText(Transform parent, string name, string text, int size, TextAnchor align, Color color)
        {
            var rt = NewRect(name, parent);
            Stretch(rt);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = UIFont;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        static Button AddButton(Transform parent, string label, int fontSize, UnityAction onClick, out Text labelText)
        {
            var rt = NewRect("Button_" + label, parent);
            var img = AddFramedImage(rt, ButtonColor);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            btn.colors = colors;
            btn.onClick.AddListener(onClick);
            labelText = AddText(rt, "Label", label, fontSize, TextAnchor.MiddleCenter, TextLight);
            return btn;
        }

        // ───────────────────────── 숫자 표시 ─────────────────────────

        public static string FormatNum(double v)
        {
            if (v < 1000) return Math.Floor(v).ToString("N0");
            string[] units = { "K", "M", "B", "T" };
            int i = -1;
            while (v >= 1000 && i < units.Length - 1) { v /= 1000; i++; }
            return v.ToString(v < 100 ? "0.##" : "0.#") + units[i];
        }

        static string FormatRate(double v) => v < 1000 ? v.ToString("0.0") : FormatNum(v);

        static string FormatDuration(double seconds)
        {
            var ts = TimeSpan.FromSeconds(seconds);
            if (ts.TotalHours >= 1) return $"{(int)ts.TotalHours}시간 {ts.Minutes}분";
            return $"{ts.Minutes}분";
        }
    }
}
