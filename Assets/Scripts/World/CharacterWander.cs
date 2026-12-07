using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PhotoIdle
{
    /// <summary>주인공의 자유행동: 걷기, 멈춰서 혼잣말, 쉬기, 졸기. 클릭하면 반응하고 코인을 줍니다.</summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class CharacterWander : MonoBehaviour, IPointerClickHandler
    {
        public IsoRoom room;
        public float walkSpeed = 1.1f;

        /// <summary>말풍선이 뜨는 높이 (발 기준, 유닛). 주인공 그림 크기에 맞춰 정해집니다.</summary>
        public static float HeadHeight = 1.15f;

        public Transform visual;
        public SpriteRenderer body;

        /// <summary>8방향 그림. null 이면 임시 도트를 좌우 반전으로 씁니다.</summary>
        public HeroSpriteSet sprites;

        static readonly string[] IdleLines =
        {
            "오늘 뭐 하지~", "방송 각 나왔다!", "배고파…", "조금만 쉬자", "흥얼흥얼~", "다들 보고 있어?"
        };
        static readonly string[] TapLines =
        {
            "앗! 깜짝이야", "불렀어?", "헤헤", "간지러워~", "코인 줄게!"
        };

        Coroutine _brain;
        bool _busyReacting;
        bool _walking;
        float _walkTime;
        string _dir = HeroSpriteSet.FrontDir;
        float _breathTime;
        float _breathRate = 1f; // 졸 때는 숨을 천천히
        bool _dozing;           // 조는 동안은 눈을 계속 감음

        // 눈 깜빡임: 2~5초마다 0.12초 감기, 가끔 두 번 연달아
        const float BlinkLength = 0.12f;
        float _nextBlink = 2f;
        float _blinkEnd = -1f;
        float _secondBlink = -1f;

        bool Blinking()
        {
            float now = Time.time;
            if (now >= _nextBlink)
            {
                _blinkEnd = now + BlinkLength;
                _secondBlink = Random.value < 0.25f ? now + BlinkLength + 0.12f : -1f;
                _nextBlink = now + Random.Range(2f, 5f);
            }
            if (_secondBlink > 0f && now >= _secondBlink)
            {
                _blinkEnd = now + BlinkLength;
                _secondBlink = -1f;
            }
            return now < _blinkEnd;
        }

        void Start()
        {
            HeadHeight = sprites != null ? sprites.Height * 0.8f : 1.15f;
            _brain = StartCoroutine(Brain());
        }

        void LateUpdate()
        {
            // 아래에 있을수록 앞에 그려지도록 (아이소메트릭 정렬의 기본)
            if (body == null) return;
            body.sortingOrder = IsoRoom.SortOrder(transform.position.y);

            if (sprites != null)
            {
                if (_walking) _walkTime += Time.deltaTime;
                if (!_walking) _breathTime += Time.deltaTime * _breathRate;
                body.sprite = _walking ? sprites.Walk(_dir, _walkTime) : sprites.Breathing(_dir, _breathTime, _dozing || Blinking());
            }
        }

        IEnumerator Brain()
        {
            yield return new WaitForSeconds(0.5f);
            while (true)
            {
                int r = Random.Range(0, 100);
                if (r < 50) yield return WalkTo(room.RandomWalkableCell());
                else if (r < 72) yield return Talk();
                else if (r < 88) yield return Rest();
                else yield return Doze();

                yield return new WaitForSeconds(Random.Range(0.3f, 1.2f));
            }
        }

        IEnumerator WalkTo(Vector2Int targetCell)
        {
            var path = room.FindPath(room.WorldToCell(transform.position), targetCell);
            _walking = path.Count > 0;
            _walkTime = 0f;
            float t = 0f;
            foreach (var cell in path)
            {
                Vector2 target = room.CellToWorld(cell);
                while (((Vector2)transform.position - target).sqrMagnitude > 0.0001f)
                {
                    Vector2 pos = Vector2.MoveTowards(transform.position, target, walkSpeed * Time.deltaTime);
                    Face(pos - (Vector2)transform.position);
                    transform.position = pos;

                    if (sprites == null || !sprites.HasWalk)
                    {
                        // 걷기 그림이 없으면 통통 튀며 걷기 (1px 단위로 끊어서 도트가 흔들리지 않게)
                        t += Time.deltaTime * 10f;
                        float bob = Mathf.Round(Mathf.Abs(Mathf.Sin(t)) * 3f) / Art.PPU;
                        visual.localPosition = new Vector3(0f, bob, 0f);
                    }
                    yield return null;
                }
            }
            _walking = false;
            visual.localPosition = Vector3.zero;
        }

        IEnumerator Talk()
        {
            if (sprites != null) _dir = HeroSpriteSet.FrontDir; // 말할 때는 화면 쪽을 봅니다
            GameUI.I?.ShowBubble(transform, IdleLines[Random.Range(0, IdleLines.Length)], 2.2f);
            yield return new WaitForSeconds(2.4f);
        }

        IEnumerator Rest()
        {
            GameUI.I?.ShowBubble(transform, "휴~", 1.2f);
            if (sprites == null) visual.localScale = new Vector3(visual.localScale.x, 0.85f, 1f); // 임시 도트: 앉은 느낌
            yield return new WaitForSeconds(Random.Range(2f, 3.5f));
            visual.localScale = new Vector3(visual.localScale.x, 1f, 1f);
        }

        IEnumerator Doze()
        {
            Color baseColor = body.color;
            body.color = new Color(0.8f, 0.8f, 0.95f);
            _breathRate = 0.5f;
            _dozing = true;
            GameUI.I?.ShowBubble(transform, "Zzz…", 3.5f);
            yield return new WaitForSeconds(3.8f);
            _breathRate = 1f;
            _dozing = false;
            body.color = baseColor;
        }

        void Face(Vector2 delta)
        {
            if (delta.sqrMagnitude < 1e-8f) return;
            if (sprites != null)
            {
                _dir = HeroSpriteSet.DirFromDelta(delta);
                return;
            }
            var s = visual.localScale;
            s.x = delta.x < 0 ? -Mathf.Abs(s.x) : Mathf.Abs(s.x);
            visual.localScale = s;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (GameManager.I == null) return;
            double reward = GameManager.I.Tap();
            GameUI.I?.ShowFloatingText(transform.position + Vector3.up * HeadHeight, "+" + GameUI.FormatNum(reward));
            if (!_busyReacting) StartCoroutine(React());
        }

        IEnumerator React()
        {
            _busyReacting = true;
            StopCoroutine(_brain);
            _walking = false;
            if (sprites != null) _dir = HeroSpriteSet.FrontDir;
            body.color = Color.white;
            _breathRate = 1f; // 졸다가 눌렸을 때
            _dozing = false;
            visual.localScale = new Vector3(Mathf.Sign(visual.localScale.x), 1f, 1f);
            GameUI.I?.ShowBubble(transform, TapLines[Random.Range(0, TapLines.Length)], 1.2f);

            for (float t = 0; t < 0.3f; t += Time.deltaTime) // 깡충 (1px 단위)
            {
                float hop = Mathf.Round(Mathf.Sin(t / 0.3f * Mathf.PI) * 10f) / Art.PPU;
                visual.localPosition = new Vector3(0f, hop, 0f);
                yield return null;
            }
            visual.localPosition = Vector3.zero;
            yield return new WaitForSeconds(0.6f);

            _brain = StartCoroutine(Brain());
            _busyReacting = false;
        }
    }
}
