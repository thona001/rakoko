using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PhotoIdle
{
    public enum FurnitureUse { None, Sleep, Computer, Sit, Water, Lamp, Read, Nap }

    /// <summary>
    /// 방에 놓인 가구 하나. 주인공을 들어서 가구 위에 내려놓거나, 주인공이 스스로 다가가서 쓸 수 있습니다.
    /// WorldBuilder 가 놓을 때 쓰는 법(use), 설 칸, 바라볼 방향 등을 채웁니다.
    /// </summary>
    public class Furniture : MonoBehaviour
    {
        public static readonly List<Furniture> All = new List<Furniture>();

        public string item;
        public FurnitureUse use;
        public SpriteRenderer sr;
        /// <summary>쓰기 전에 서는 칸.</summary>
        public Vector2Int standCell;
        /// <summary>쓰는 동안 바라보는 방향 (HeroSpriteSet 방향 이름).</summary>
        public string faceDir = HeroSpriteSet.FrontDir;

        // 컴퓨터·의자: 앉는 자리 (월드)와 그때의 정렬 순서 (의자 등받이 뒤에 그려서 다리가 가려지게)
        public bool hasSeat;
        public Vector2 seatPos;
        public int seatOrder;
        /// <summary>앉았을 때 주인공 앞에 덧그리는 등받이 (앉아 있을 때만 켬).</summary>
        public SpriteRenderer seatFront;
        /// <summary>책상 모니터 화면 (컴퓨터 쓸 때 켜짐).</summary>
        public MonitorScreen screen;
        /// <summary>길게 눌러 옮기거나 돌릴 수 있는 가구.</summary>
        public bool movable;
        /// <summary>그림이 여러 장인 가구 (창문 = 벽 블록 4개). 있으면 sr 대신 이것들로 누름·크기를 봅니다.</summary>
        public SpriteRenderer[] parts;

        /// <summary>스탠드 불빛, 모니터 불빛.</summary>
        public Light2D glow;
        /// <summary>침대 (use == Sleep).</summary>
        public Bed bed;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public string ActionLabel
        {
            get
            {
                switch (use)
                {
                    case FurnitureUse.Sleep: return "자기";
                    case FurnitureUse.Computer: return "컴퓨터 하기";
                    case FurnitureUse.Sit: return "앉기";
                    case FurnitureUse.Water: return "물 주기";
                    case FurnitureUse.Lamp: return glow != null && glow.enabled ? "불 끄기" : "불 켜기";
                    case FurnitureUse.Read: return "책 읽기";
                    case FurnitureUse.Nap: return "낮잠 자기";
                    default: return null;
                }
            }
        }

        /// <summary>월드 좌표가 이 가구 그림의 불투명한 픽셀 위인지.</summary>
        public bool HitTest(Vector2 world)
        {
            if (parts != null && parts.Length > 0)
            {
                foreach (var p in parts) if (HitSprite(p, world)) return true;
                return false;
            }
            return HitSprite(sr, world);
        }

        /// <summary>그림 색을 바꿉니다 (고름·들어 올림 표시).</summary>
        public void SetTint(Color c)
        {
            if (sr != null) sr.color = c;
            if (parts != null) foreach (var p in parts) if (p != null) p.color = c;
        }

        static bool HitSprite(SpriteRenderer sr, Vector2 world)
        {
            if (sr == null || sr.sprite == null || !sr.enabled) return false;
            var s = sr.sprite;
            Vector2 local = sr.transform.InverseTransformPoint(world);
            Vector2 px = local * s.pixelsPerUnit + s.pivot;
            var rect = s.textureRect;
            int x = Mathf.FloorToInt(px.x), y = Mathf.FloorToInt(px.y);
            if (x < 0 || y < 0 || x >= rect.width || y >= rect.height) return false;
            if (!s.texture.isReadable) return true;
            return s.texture.GetPixel((int)rect.x + x, (int)rect.y + y).a > 0.1f;
        }

        /// <summary>그림 위쪽 가운데 (보이는 픽셀 기준. 그림에는 바닥 맞춤용 여백이 있어서 bounds 를 쓰면 안 됨).</summary>
        public Vector2 TopCenter
        {
            get
            {
                var r = VisibleRect;
                return new Vector2(r.center.x, r.yMax);
            }
        }

        Rect? _visiblePx;

        /// <summary>보이는(불투명한) 픽셀을 감싸는 월드 사각형.</summary>
        public Rect VisibleRect
        {
            get
            {
                if (parts != null && parts.Length > 0)
                {
                    Bounds bb = parts[0].bounds;
                    foreach (var part in parts) if (part != null) bb.Encapsulate(part.bounds);
                    return Rect.MinMaxRect(bb.min.x, bb.min.y, bb.max.x, bb.max.y);
                }
                if (sr == null || sr.sprite == null) return new Rect(transform.position, Vector2.zero);
                var s = sr.sprite;
                if (_visiblePx == null)
                {
                    var tr = s.textureRect;
                    int x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1;
                    if (s.texture.isReadable)
                    {
                        var px = s.texture.GetPixels((int)tr.x, (int)tr.y, (int)tr.width, (int)tr.height);
                        int w = (int)tr.width;
                        for (int i = 0; i < px.Length; i++)
                        {
                            if (px[i].a <= 0.1f) continue;
                            int x = i % w, y = i / w;
                            x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x);
                            y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                        }
                    }
                    _visiblePx = x1 < 0 ? new Rect(0, 0, tr.width, tr.height) : Rect.MinMaxRect(x0, y0, x1 + 1, y1 + 1);
                }
                var p = _visiblePx.Value;
                Vector2 a = (Vector2)transform.position + (p.min - s.pivot) / s.pixelsPerUnit * (Vector2)transform.lossyScale;
                Vector2 b = (Vector2)transform.position + (p.max - s.pivot) / s.pixelsPerUnit * (Vector2)transform.lossyScale;
                return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y)); // 뒤집힌 가구는 x 가 거꾸로
            }
        }

        /// <summary>커서 아래에서 가장 앞에 그려진, 옮길 수 있는 가구.</summary>
        public static Furniture AtMovable(Vector2 world)
        {
            Furniture best = null;
            foreach (var f in All)
            {
                if (!f.movable || !f.HitTest(world)) continue;
                if (best == null || f.sr.sortingOrder > best.sr.sortingOrder) best = f;
            }
            return best;
        }

        public static Furniture Find(string item)
        {
            foreach (var f in All) if (f.item == item) return f;
            return null;
        }

        /// <summary>커서 아래에서 가장 앞에 그려진 (쓸 수 있는) 가구.</summary>
        public static Furniture At(Vector2 world)
        {
            Furniture best = null;
            foreach (var f in All)
            {
                if (f.use == FurnitureUse.None || !f.HitTest(world)) continue;
                if (best == null || f.sr.sortingOrder > best.sr.sortingOrder) best = f;
            }
            return best;
        }
    }
}
