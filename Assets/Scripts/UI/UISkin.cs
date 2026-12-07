using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PhotoIdle
{
    /// <summary>
    /// Resources/Art/UI 의 도트 UI 그림(ArtSource/make_ui.ps1 로 생성)을 9-slice 스프라이트로 불러옵니다.
    /// 그림 1픽셀 = UI 4단위 (1080p 에서 화면 4픽셀) 로 그려서 방 그림(4배 확대)과 도트 크기를 맞춥니다.
    /// </summary>
    public static class UISkin
    {
        public const float PixelScale = 4f;

        // 테두리: (왼쪽, 아래, 오른쪽, 위) 픽셀. 아래쪽 "턱"이 늘어나지 않게 아래를 두껍게 잡습니다
        static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
        {
            { "panel",                new Vector4(3, 5, 3, 3) },
            { "ribbon",               new Vector4(3, 5, 3, 3) },
            { "card",                 new Vector4(3, 5, 3, 3) },
            { "button",               new Vector4(3, 6, 3, 3) },
            { "button_disabled",      new Vector4(3, 6, 3, 3) },
            { "button_pressed",       new Vector4(3, 3, 3, 5) },
            { "button_peach",         new Vector4(3, 6, 3, 3) },
            { "button_peach_pressed", new Vector4(3, 3, 3, 5) },
            { "bubble",               new Vector4(3, 3, 3, 3) },
            { "slot",                 new Vector4(3, 3, 3, 3) },
            { "slider_track",         new Vector4(3, 3, 3, 3) },
            { "slider_fill",          new Vector4(3, 3, 3, 3) },
        };

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => Cache.Clear();

        public static Sprite Get(string name)
        {
            if (Cache.TryGetValue(name, out var s) && s != null) return s;
            var tex = Resources.Load<Texture2D>("Art/UI/" + name);
            if (tex == null)
            {
                Debug.LogWarning($"[PhotoIdle] Resources/Art/UI/{name}.png 이 없습니다.");
                return null;
            }
            tex.filterMode = FilterMode.Point;
            Borders.TryGetValue(name, out var border);
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            s.name = "ui_" + name;
            Cache[name] = s;
            return s;
        }

        /// <summary>9-slice 판 이미지를 붙입니다.</summary>
        public static Image Sliced(GameObject go, string name, Color? tint = null)
        {
            var img = go.AddComponent<Image>();
            img.sprite = Get(name);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f / PixelScale;
            img.color = tint ?? Color.white;
            return img;
        }

        /// <summary>아이콘 (16x16 그림 → 64x64).</summary>
        public static Image Icon(Transform parent, string name, Vector2 anchor, Vector2 pos, float scale = PixelScale)
        {
            var go = new GameObject("Icon_" + name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            var img = go.AddComponent<Image>();
            img.sprite = Get("icon_" + name);
            img.raycastTarget = false;
            if (img.sprite != null) rt.sizeDelta = img.sprite.rect.size * scale;
            return img;
        }
    }

    /// <summary>버튼을 누르는 동안 글자·아이콘을 버튼 면과 같이 아래로 내립니다 (눌린 그림은 턱이 얇아 면이 내려가 보임).</summary>
    public class PressShift : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public RectTransform content;
        public Selectable button;
        public float distance = 2 * UISkin.PixelScale;
        bool _down;

        public void OnPointerDown(PointerEventData e) { if (button == null || button.IsInteractable()) Set(true); }
        public void OnPointerUp(PointerEventData e) => Set(false);
        public void OnPointerExit(PointerEventData e) => Set(false);
        void OnDisable() => Set(false);

        void Set(bool down)
        {
            if (down == _down || content == null) return;
            _down = down;
            content.anchoredPosition += new Vector2(0, down ? -distance : distance);
        }
    }
}
