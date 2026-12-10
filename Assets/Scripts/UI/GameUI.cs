using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace PhotoIdle
{
    /// <summary>
    /// 프로토타입용 UI 전체(HUD, 뽑기, 앨범, 오프라인 보상, 말풍선)를 코드로 만듭니다.
    /// </summary>
    public partial class GameUI : MonoBehaviour
    {
        public static GameUI I { get; private set; }

        // ─── 스타일 ───
        // 판·버튼은 도트 그림(UISkin): 크림 종이 판 + 파랑 버튼 + 복숭아 리본 (CatRoomFree 색)
        static readonly Color TextLight   = new Color32(0xFE, 0xFB, 0xEC, 0xFF); // 파랑 버튼 위 글자
        static readonly Color TextDark    = new Color32(0x3A, 0x52, 0x67, 0xFF); // 크림 판 위 글자
        static readonly Color TextSoft    = new Color32(0x83, 0x70, 0x6D, 0xFF); // 보조 글자 (모브)
        static readonly Color TextAccent  = new Color32(0x9C, 0x6A, 0x57, 0xFF); // 강조 (진한 복숭아)
        static readonly Color TextTitle   = new Color32(0x75, 0x4F, 0x41, 0xFF); // 리본 위 제목
        static readonly Color TextOff     = new Color32(0x98, 0x95, 0x8C, 0xFF); // 꺼진 버튼 글자
        static readonly Color DimColor    = new Color32(0x3A, 0x52, 0x67, 0x99);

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

        Canvas _canvas;
        RectTransform _bubbleLayer, _hudLayer, _popupLayer;
        Text _coinText, _cpsText, _pityText;
        Text _clockText, _dateText;

        GameObject _gachaPanel, _albumPanel, _offlinePopup, _shopPanel;
        Button _draw1Btn, _draw10Btn;
        Text _draw1Label, _draw10Label, _gachaInfo, _gachaPity;
        RectTransform _resultGrid;
        Coroutine _revealCo;

        readonly List<Card> _albumCards = new List<Card>();
        Text _albumSummary, _albumDetail;

        Text _offlineText;
        float _refreshTimer;

        // 설정 창: 배경음악 / 효과음 줄
        GameObject _settingsPanel;
        class VolumeRow { public Slider slider; public Text value; public Image muteIcon; public CanvasGroup group; }
        VolumeRow _bgmRow, _sfxRow;
        float _lastSfxPreview;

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

            var canvas = _canvas = gameObject.AddComponent<Canvas>();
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
            BuildShopPanel();
            BuildDeliveryPanel();
            BuildOfflinePopup();
            BuildSettingsPanel(); // 마지막에 만들어 다른 창보다 위에 뜹니다
        }

        void Start()
        {
            GM.CollectionChanged += RefreshAlbum;
            RefreshAlbum();
            RefreshHud();

            if (GM.PendingOfflineReward > 0)
            {
                _offlineText.text =
                    $"자리를 비운 {FormatDuration(GM.OfflineSeconds)} 동안\n코인 {FormatNum(GM.PendingOfflineReward)}개를 모았어요!" +
                    (GM.OfflineSeconds > GM.OfflineHoursMax * 3600.0 ? $"\n(최대 {GM.OfflineHoursMax:0.#}시간까지 쌓여요)" : "");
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
            Place(coinPanel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -28), new Vector2(500, 148));
            AddPanel(coinPanel);
            UISkin.Icon(coinPanel, "coin", new Vector2(0, 1), new Vector2(62, -54));
            _coinText = AddText(coinPanel, "Coins", "", 52, TextAnchor.MiddleLeft, TextDark);
            Place(_coinText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -16), new Vector2(370, 76));
            _cpsText = AddText(coinPanel, "Cps", "", 26, TextAnchor.MiddleLeft, TextSoft);
            Place(_cpsText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -92), new Vector2(450, 36));

            // 우상단: 설정 버튼 (톱니)
            var settingsBtn = AddButton(_hudLayer, "", 1, ToggleSettings, out _, icon: "gear", sfx: null); // 소리는 ToggleSettings 가 냅니다
            settingsBtn.name = "Button_Settings";
            Place((RectTransform)settingsBtn.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -28), new Vector2(92, 96));

            // 설정 버튼 왼쪽: 천장
            var pityPanel = NewRect("PityPanel", _hudLayer);
            Place(pityPanel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-136, -28), new Vector2(440, 96));
            AddPanel(pityPanel);
            UISkin.Icon(pityPanel, "star", new Vector2(0, 0.5f), new Vector2(54, 4));
            _pityText = AddText(pityPanel, "Pity", "", 30, TextAnchor.MiddleCenter, TextDark);
            Inset(_pityText.rectTransform, 92, 0, 20, 8);

            // 상단 가운데: 게임 시계 (GameClock). 시계 아이콘은 모서리에 붙인 스티커처럼
            var clockPanel = NewRect("ClockPanel", _hudLayer);
            Place(clockPanel, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(340, 136));
            AddPanel(clockPanel);
            _clockText = AddText(clockPanel, "Time", "", 50, TextAnchor.UpperCenter, TextDark);
            Inset(_clockText.rectTransform, 10, 14, 10, 0);
            _dateText = AddText(clockPanel, "Date", "", 26, TextAnchor.LowerCenter, TextSoft);
            Inset(_dateText.rectTransform, 10, 0, 10, 26);
            UISkin.Icon(clockPanel, "clock", new Vector2(0, 1), new Vector2(10, -14));

            // 하단 버튼 (왼쪽부터 상점 · 배달시키기 · 룰렛 · 코코와의 추억). 왼쪽 아래 게이지 오른쪽 빈 곳의 가운데에 나란히
            var shopBtn = AddButton(_hudLayer, "상점", 36, () => OpenPanel(_shopPanel), out _, icon: "shop", sfx: Sfx.Menu);
            Place((RectTransform)shopBtn.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-425, 32), new Vector2(350, 116));
            var deliveryBtn = AddButton(_hudLayer, "배달시키기", 36, () => OpenPanel(_deliveryPanel), out _, icon: "delivery", sfx: Sfx.Menu);
            Place((RectTransform)deliveryBtn.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-59, 32), new Vector2(350, 116));
            var gachaBtn = AddButton(_hudLayer, "룰렛", 36, () => OpenPanel(_gachaPanel), out _, icon: "camera", sfx: Sfx.Menu);
            Place((RectTransform)gachaBtn.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(307, 32), new Vector2(350, 116));
            var albumBtn = AddButton(_hudLayer, "코코와의 추억", 36, () => OpenPanel(_albumPanel), out _, icon: "book", sfx: Sfx.Menu);
            Place((RectTransform)albumBtn.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(673, 32), new Vector2(350, 116));

            // 왼쪽 아래: 배고픔·목마름 게이지 (GameUI.Needs.cs), 그 위에 안내 문구
            BuildNeedsGauges();
            var tip = AddText(_hudLayer, "Tip", "캐릭터를 눌러보세요!", 26, TextAnchor.LowerLeft, new Color(TextDark.r, TextDark.g, TextDark.b, 0.8f));
            Place(tip.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(30, 194), new Vector2(500, 50));
        }

        void BuildGachaPanel()
        {
            _gachaPanel = CreateModal("GachaPanel", new Vector2(1240, 900), "룰렛", out var win);

            var rates = AddText(win, "Rates",
                $"N 60% · R 28% · SR 9% · SSR 3%    |    {GM.pityLimit}회 안에 SSR 확정", 28, TextAnchor.UpperCenter, TextDark);
            Place(rates.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -84), new Vector2(1100, 44));

            _gachaPity = AddText(win, "Pity", "", 26, TextAnchor.UpperCenter, TextAccent);
            Place(_gachaPity.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -128), new Vector2(1100, 40));

            var resultsBg = NewRect("ResultsBg", win);
            Place(resultsBg, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -176), new Vector2(1180, 540));
            UISkin.Sliced(resultsBg.gameObject, "slot");

            _resultGrid = NewRect("Results", win);
            Place(_resultGrid, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -196), new Vector2(1160, 520));
            var grid = _resultGrid.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(200, 250);
            grid.spacing = new Vector2(16, 16);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            grid.childAlignment = TextAnchor.UpperCenter;

            _gachaInfo = AddText(win, "Info", "버튼을 눌러 사진을 뽑아보세요!", 30, TextAnchor.MiddleCenter, TextDark);
            Place(_gachaInfo.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 142), new Vector2(1100, 50));

            _draw1Btn = AddButton(win, "1회 뽑기", 34, () => DoDraw(1), out _draw1Label);
            Place((RectTransform)_draw1Btn.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-220, 32), new Vector2(400, 112));
            _draw10Btn = AddButton(win, "10회 뽑기", 34, () => DoDraw(10), out _draw10Label, peach: true);
            Place((RectTransform)_draw10Btn.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(220, 32), new Vector2(400, 112));
        }

        void BuildAlbumPanel()
        {
            _albumPanel = CreateModal("AlbumPanel", new Vector2(1560, 960), "코코와의 추억", out var win);

            var gridBg = NewRect("GridBg", win);
            Place(gridBg, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -84), new Vector2(1500, 576));
            UISkin.Sliced(gridBg.gameObject, "slot");

            var gridRt = NewRect("Grid", win);
            Place(gridRt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -102), new Vector2(1480, 540));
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
                btn.onClick.AddListener(() => { AudioManager.Play(Sfx.Click); ShowDetail(d); });
                _albumCards.Add(card);
            }

            // 아래: 보유 효과 합계(왼쪽) · 고른 사진 설명(오른쪽), 각각 파인 칸 안에
            var sumBox = NewRect("SummaryBox", win);
            Place(sumBox, new Vector2(0, 0), new Vector2(0, 0), new Vector2(30, 36), new Vector2(740, 256));
            UISkin.Sliced(sumBox.gameObject, "slot");
            _albumSummary = AddText(sumBox, "Summary", "", 26, TextAnchor.UpperLeft, TextDark);
            Inset(_albumSummary.rectTransform, 24, 20, 20, 16);

            var detailBox = NewRect("DetailBox", win);
            Place(detailBox, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-30, 36), new Vector2(740, 256));
            UISkin.Sliced(detailBox.gameObject, "slot");
            _albumDetail = AddText(detailBox, "Detail", "사진을 눌러 효과를 확인하세요.", 26, TextAnchor.UpperLeft, TextAccent);
            Inset(_albumDetail.rectTransform, 24, 20, 20, 16);
        }

        void BuildOfflinePopup()
        {
            _offlinePopup = CreateModal("OfflinePopup", new Vector2(900, 480), "다녀오셨어요!", out var win, showClose: false);
            UISkin.Icon(win, "coin", new Vector2(0.5f, 1), new Vector2(0, -104));
            _offlineText = AddText(win, "Text", "", 34, TextAnchor.MiddleCenter, TextDark);
            Inset(_offlineText.rectTransform, 40, 140, 40, 160);
            var claim = AddButton(win, "받기", 38, () =>
            {
                AudioManager.Play(Sfx.Coins);
                GM.ClaimOfflineReward();
                _offlinePopup.SetActive(false);
            }, out _, peach: true, sfx: null);
            Place((RectTransform)claim.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(320, 112));
        }

        void BuildSettingsPanel()
        {
            _settingsPanel = CreateModal("SettingsPanel", new Vector2(1000, 520), "설정", out var win);

            var box = NewRect("Box", win);
            Place(box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -84), new Vector2(920, 300));
            UISkin.Sliced(box.gameObject, "slot");

            var audio = AudioManager.I;
            _bgmRow = AddVolumeRow(box, "배경음악", "music", -32,
                v => { audio?.SetBgmVolume(v); if (audio != null && audio.BgmMuted && v > 0f) audio.SetBgmMuted(false); RefreshSettings(); },
                () => { audio?.SetBgmMuted(!audio.BgmMuted); RefreshSettings(); });
            _sfxRow = AddVolumeRow(box, "효과음", "bell", -162,
                v =>
                {
                    audio?.SetSfxVolume(v);
                    if (audio != null && audio.SfxMuted && v > 0f) audio.SetSfxMuted(false);
                    if (Time.unscaledTime - _lastSfxPreview > 0.15f) { _lastSfxPreview = Time.unscaledTime; AudioManager.Play(Sfx.Tick); } // 들어보기
                    RefreshSettings();
                },
                () => { audio?.SetSfxMuted(!audio.SfxMuted); RefreshSettings(); });

            var hint = AddText(win, "Hint", "ESC 키로도 설정 창을 열고 닫을 수 있어요", 24, TextAnchor.MiddleCenter, TextSoft);
            Place(hint.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 52), new Vector2(900, 40));
        }

        /// <summary>설정 창 한 줄: 아이콘 · 이름 · 조절바 · 퍼센트 · 음소거 버튼.</summary>
        VolumeRow AddVolumeRow(RectTransform parent, string label, string icon, float y, UnityAction<float> onChange, UnityAction onMute)
        {
            var row = new VolumeRow();
            var rt = NewRect("Row_" + label, parent);
            Place(rt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, y), new Vector2(920, 110));

            UISkin.Icon(rt, icon, new Vector2(0, 0.5f), new Vector2(64, 0));
            var name = AddText(rt, "Label", label, 34, TextAnchor.MiddleLeft, TextDark);
            Place(name.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(112, 0), new Vector2(180, 60));

            // 음소거하면 조절바·퍼센트를 흐리게
            var dimPart = NewRect("Volume", rt);
            Place(dimPart, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(290, 0), new Vector2(500, 60));
            row.group = dimPart.gameObject.AddComponent<CanvasGroup>();

            row.slider = AddSlider(dimPart, new Vector2(390, 56));
            row.slider.onValueChanged.AddListener(onChange);
            row.value = AddText(dimPart, "Value", "", 30, TextAnchor.MiddleRight, TextSoft);
            Place(row.value.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(392, 0), new Vector2(100, 50));

            var mute = AddButton(rt, "", 1, onMute, out _, icon: "sound", sfx: Sfx.Toggle);
            mute.name = "Button_Mute";
            Place((RectTransform)mute.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-34, 4), new Vector2(92, 96));
            foreach (var img in mute.GetComponentsInChildren<Image>())
                if (img.name.StartsWith("Icon_")) row.muteIcon = img;
            return row;
        }

        /// <summary>도트 조절바: 파인 홈 + 파랑 채움 + 크림 손잡이. 채움 끝이 손잡이 가운데에 오도록 맞춥니다.</summary>
        static Slider AddSlider(RectTransform parent, Vector2 size)
        {
            float px = UISkin.PixelScale;
            var knobSprite = UISkin.Get("slider_knob");
            Vector2 knob = knobSprite != null ? knobSprite.rect.size * px : new Vector2(48, 56);
            float half = knob.x / 2f, trackH = 10 * px;

            var rt = NewRect("Slider", parent);
            Place(rt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, size);

            var bg = NewRect("Track", rt);
            bg.anchorMin = new Vector2(0, 0.5f); bg.anchorMax = new Vector2(1, 0.5f);
            bg.sizeDelta = new Vector2(0, trackH);
            UISkin.Sliced(bg.gameObject, "slider_track");

            var fillArea = NewRect("Fill Area", rt);
            fillArea.anchorMin = new Vector2(0, 0.5f); fillArea.anchorMax = new Vector2(1, 0.5f);
            fillArea.offsetMin = new Vector2(0, -trackH / 2f); fillArea.offsetMax = new Vector2(-2 * half, trackH / 2f);
            var fill = NewRect("Fill", fillArea);
            fill.pivot = new Vector2(0, 0.5f);
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0, 1);
            fill.sizeDelta = new Vector2(half, 0);
            var fillImg = UISkin.Sliced(fill.gameObject, "slider_fill");
            fillImg.raycastTarget = false;

            var handleArea = NewRect("Handle Area", rt);
            Stretch(handleArea);
            handleArea.offsetMin = new Vector2(half, 0); handleArea.offsetMax = new Vector2(-half, 0);
            var handle = NewRect("Knob", handleArea);
            handle.anchorMin = new Vector2(0, 0.5f); handle.anchorMax = new Vector2(0, 0.5f);
            handle.sizeDelta = knob;
            var handleImg = handle.gameObject.AddComponent<Image>();
            handleImg.sprite = knobSprite;

            var slider = rt.gameObject.AddComponent<Slider>();
            slider.transition = Selectable.Transition.None;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f; slider.maxValue = 1f;
            return slider;
        }

        void RefreshSettings()
        {
            var a = AudioManager.I;
            if (a == null || _bgmRow == null) return;
            SetRow(_bgmRow, a.BgmVolume, a.BgmMuted);
            SetRow(_sfxRow, a.SfxVolume, a.SfxMuted);
        }

        static void SetRow(VolumeRow row, float volume, bool muted)
        {
            row.slider.SetValueWithoutNotify(volume);
            row.value.text = $"{Mathf.RoundToInt(volume * 100)}%";
            row.group.alpha = muted ? 0.45f : 1f;
            if (row.muteIcon != null) row.muteIcon.sprite = UISkin.Get(muted ? "icon_mute" : "icon_sound");
        }

        void ToggleSettings()
        {
            bool open = !_settingsPanel.activeSelf;
            _settingsPanel.SetActive(open);
            AudioManager.Play(open ? Sfx.Open : Sfx.Close);
            if (open) RefreshSettings();
        }

        static bool EscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        // ───────────────────────── 갱신 ─────────────────────────

        void Update()
        {
            if (EscapePressed())
            {
                ToggleSettings();
            }

            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer <= 0f)
            {
                _refreshTimer = 0.1f;
                RefreshHud();
                RefreshClock();
                if (_shopPanel != null && _shopPanel.activeSelf) RefreshShop();
                RefreshDelivery();
            }
        }

        /// <summary>게임 시계 (현실 1분 = 게임 1시간). 아래 줄은 몇 년 며칠째인지와 방송 상태.</summary>
        void RefreshClock()
        {
            double now = GameClock.Now;
            string colon = Time.unscaledTime % 1f < 0.5f ? ":" : "<color=#00000000>:</color>"; // 깜빡이는 쌍점
            _clockText.text = GameClock.TimeText(now, colon);
            var phase = StreamSchedule.PhaseAt(now, out var plan);
            string state = phase == StreamPhase.Live ? " <color=#E54B5B>방송 중</color>"
                         : phase == StreamPhase.Prep ? " <color=#C9783A>방송 준비</color>"
                         : phase == StreamPhase.After ? (plan.after == AfterWork.Work ? " <color=#4C8CC2>작업 중</color>"
                                                       : plan.after == AfterWork.Confirm ? " <color=#4C8CC2>영상 컨펌</color>" : " <color=#4C8CC2>카페 보기</color>") : "";
            _dateText.text = GameClock.DateText(now) + state;
        }

        void RefreshHud()
        {
            if (GM == null) return;
            _coinText.text = FormatNum(GM.Data.coins);
            RefreshNeeds();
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
            _draw1Label.color = _draw1Btn.interactable ? TextLight : TextOff;
            _draw10Label.color = _draw10Btn.interactable ? TextLight : TextOff;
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
            if (!GM.CanDraw(count)) { AudioManager.Play(Sfx.Error); _gachaInfo.text = "코인이 부족해요!"; return; }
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
                if (r.def.rarity >= Rarity.SR) AudioManager.Play(Sfx.Rare, r.def.rarity == Rarity.SSR ? 1f : 0.6f);
                else AudioManager.Play(Sfx.Reveal, 0.8f);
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

            _gachaInfo.text = $"{results.Count}장 획득 · 새 사진 {newCount}장" + (ssr > 0 ? " · <color=#C27C4E>SSR 등장!</color>" : "");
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
                var img = UISkin.Sliced(rt.gameObject, "bubble");
                img.raycastTarget = false;
                var layout = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
                layout.padding = new RectOffset(24, 24, 12, 14);

                // 아래로 뾰족한 꼬리: 맨 윗줄이 말풍선 아래 테두리를 덮어 이어지게 1픽셀(4단위) 겹칩니다
                var tail = NewRect("Tail", rt);
                tail.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                var tailImg = tail.gameObject.AddComponent<Image>();
                tailImg.sprite = UISkin.Get("bubble_tail");
                tailImg.raycastTarget = false;
                Place(tail, new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, UISkin.PixelScale),
                    tailImg.sprite != null ? tailImg.sprite.rect.size * UISkin.PixelScale : Vector2.zero);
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

        public void HideBubble(Transform target)
        {
            if (target != null && _bubbles.TryGetValue(target, out var b)) b.rt.gameObject.SetActive(false);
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
            PositionFurnitureTools();

            foreach (var b in _bubbles.Values)
            {
                if (!b.rt.gameObject.activeSelf) continue;
                if (b.target == null || Time.time > b.until) { b.rt.gameObject.SetActive(false); continue; }
                b.rt.position = cam.WorldToScreenPoint(b.target.position + Vector3.up * (CharacterWander.HeadHeight + 0.15f))
                                + Vector3.up * (20f * _canvas.scaleFactor); // 꼬리 길이만큼 위로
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
            card.frame = UISkin.Sliced(rt.gameObject, "card"); // 흰 틀에 등급 색을 곱해 물들임

            var photoRt = NewRect("Photo", rt);
            photoRt.anchorMin = new Vector2(0f, 0.33f);
            photoRt.anchorMax = new Vector2(1f, 1f);
            photoRt.offsetMin = new Vector2(16, 0);
            photoRt.offsetMax = new Vector2(-16, -16);
            card.photo = photoRt.gameObject.AddComponent<Image>();
            card.photo.raycastTarget = false;

            var miniRt = NewRect("Mini", photoRt);
            miniRt.anchorMin = new Vector2(0.15f, 0.08f);
            miniRt.anchorMax = new Vector2(0.85f, 0.92f);
            miniRt.offsetMin = miniRt.offsetMax = Vector2.zero;
            card.mini = miniRt.gameObject.AddComponent<Image>();
            card.mini.preserveAspect = true;
            card.mini.raycastTarget = false;

            card.title = AddText(rt, "Title", "", 24, TextAnchor.MiddleCenter, TextDark);
            card.title.rectTransform.anchorMin = new Vector2(0f, 0.17f);
            card.title.rectTransform.anchorMax = new Vector2(1f, 0.33f);
            card.title.horizontalOverflow = HorizontalWrapMode.Overflow;

            card.sub = AddText(rt, "Sub", "", 20, TextAnchor.MiddleCenter, TextSoft);
            card.sub.rectTransform.anchorMin = new Vector2(0f, 0.04f);
            card.sub.rectTransform.anchorMax = new Vector2(1f, 0.18f);

            card.badge = AddText(photoRt, "Badge", "", 26, TextAnchor.UpperLeft, TextLight);
            Inset(card.badge.rectTransform, 8, 4, 8, 4);
            var o = card.badge.gameObject.AddComponent<Outline>();
            o.effectColor = TextDark;
            o.effectDistance = new Vector2(3, -3);
            return card;
        }

        void SetCard(Card card, PhotoDef def, bool owned, int level, string badge)
        {
            card.badge.text = badge;
            if (!owned)
            {
                card.frame.color = new Color32(0xC3, 0xBE, 0xAE, 0xFF);
                card.photo.sprite = null;
                card.photo.color = new Color32(0xD6, 0xD0, 0xBF, 0xFF);
                card.mini.sprite = PixelSprites.Hero;
                card.mini.color = new Color(0.23f, 0.25f, 0.3f, 0.5f); // 실루엣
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
                // 흰 카드 틀에 곱하는 색 (CatRoomFree 계열 파스텔)
                case Rarity.R:   return new Color32(0xA8, 0xCC, 0xE6, 0xFF); // 하늘
                case Rarity.SR:  return new Color32(0xCF, 0xB6, 0xE0, 0xFF); // 라일락
                case Rarity.SSR: return new Color32(0xF6, 0xCC, 0x7E, 0xFF); // 금빛 복숭아
                default:         return new Color32(0xEF, 0xEB, 0xDA, 0xFF); // 크림
            }
        }

        static Color PlaceholderColor(PhotoDef def)
        {
            int h = 0;
            foreach (char c in def.id) h = h * 31 + c;
            return Color.HSVToRGB(Mathf.Abs(h % 360) / 360f, 0.16f, 0.96f);
        }

        // ───────────────────────── 헬퍼 ─────────────────────────

        void OpenPanel(GameObject panel)
        {
            _gachaPanel.SetActive(false);
            _albumPanel.SetActive(false);
            _shopPanel.SetActive(false);
            _deliveryPanel.SetActive(false);
            panel.SetActive(true);
            if (panel == _albumPanel) RefreshAlbum();
            if (panel == _shopPanel) ShowShopTab(_shopTab);
            if (panel == _deliveryPanel) ShowDeliveryTab(_deliveryDrinks);
        }

        GameObject CreateModal(string name, Vector2 size, string title, out RectTransform window, bool showClose = true)
        {
            var dim = NewRect(name, _popupLayer);
            Stretch(dim);
            dim.gameObject.AddComponent<Image>().color = DimColor; // 뒤쪽 클릭 차단

            window = NewRect("Window", dim);
            Place(window, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            AddPanel(window);

            // 제목: 창 위쪽 테두리에 걸친 복숭아 리본
            var ribbon = NewRect("Ribbon", window);
            Place(ribbon, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(Mathf.Max(360, title.Length * 52 + 120), 100));
            UISkin.Sliced(ribbon.gameObject, "ribbon");
            var t = AddText(ribbon, "Title", title, 46, TextAnchor.MiddleCenter, TextTitle);
            Inset(t.rectTransform, 20, 4, 20, 14);

            if (showClose)
            {
                // 닫기: 오른쪽 위 모서리에 걸친 작은 X 버튼
                var close = AddButton(window, "", 1, () => dim.gameObject.SetActive(false), out _, icon: "close", sfx: Sfx.Close);
                close.name = "Button_Close";
                Place((RectTransform)close.transform, new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-12, -12), new Vector2(92, 96));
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

        /// <summary>크림 종이 판 (남색 테두리, 아래 턱).</summary>
        static Image AddPanel(RectTransform rt) => UISkin.Sliced(rt.gameObject, "panel");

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

        /// <summary>
        /// 도트 버튼: 파랑(기본) 또는 복숭아(peach). 누르면 턱이 얇은 그림으로 바뀌고 글자·아이콘이 같이 내려갑니다.
        /// icon 이 있으면 글자 왼쪽에 (글자가 없으면 가운데에) 그립니다.
        /// </summary>
        static Button AddButton(Transform parent, string label, int fontSize, UnityAction onClick, out Text labelText,
                                string icon = null, bool peach = false, Sfx? sfx = Sfx.Click)
        {
            string skin = peach ? "button_peach" : "button";
            var rt = NewRect("Button_" + label, parent);
            var img = UISkin.Sliced(rt.gameObject, skin);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState
            {
                pressedSprite = UISkin.Get(skin + "_pressed"),
                disabledSprite = UISkin.Get("button_disabled"),
            };
            if (sfx.HasValue) btn.onClick.AddListener(() => AudioManager.Play(sfx.Value));
            btn.onClick.AddListener(onClick);

            // 버튼 윗면 (아래 턱 3픽셀 = 12단위를 뺀 곳)
            var face = NewRect("Face", rt);
            Inset(face, 0, 0, 0, 3 * UISkin.PixelScale);
            var shift = rt.gameObject.AddComponent<PressShift>();
            shift.content = face;
            shift.button = btn;

            bool hasLabel = !string.IsNullOrEmpty(label);
            if (icon != null)
                UISkin.Icon(face, icon, hasLabel ? new Vector2(0, 0.5f) : new Vector2(0.5f, 0.5f), hasLabel ? new Vector2(60, 0) : Vector2.zero);

            labelText = AddText(face, "Label", label, fontSize, TextAnchor.MiddleCenter, TextLight);
            if (icon != null && hasLabel) Inset(labelText.rectTransform, 96, 0, 20, 0);
            var shadow = labelText.gameObject.AddComponent<Shadow>(); // 글자 아래 진한 그림자 (도트 느낌)
            shadow.effectColor = peach ? new Color32(0xB5, 0x7E, 0x69, 0xFF) : new Color32(0x3A, 0x52, 0x67, 0xFF);
            shadow.effectDistance = new Vector2(0, -3);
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
