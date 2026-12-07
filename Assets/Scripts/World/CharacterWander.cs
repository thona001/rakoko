using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PhotoIdle
{
    /// <summary>주인공의 자유행동: 걷기, 멈춰서 혼잣말, 앉아서 쉬기, 졸기. 클릭하면 반응하고 코인을 줍니다.</summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class CharacterWander : MonoBehaviour, IPointerClickHandler
    {
        public Rect walkArea = new Rect(-6f, -3.2f, 12f, 4.6f);
        public float walkSpeed = 1.3f;

        public Transform visual;
        public SpriteRenderer body;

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

        void Start()
        {
            _brain = StartCoroutine(Brain());
        }

        void LateUpdate()
        {
            // 아래에 있을수록 앞에 그려지도록 (아이소메트릭 정렬의 기본)
            if (body != null) body.sortingOrder = Mathf.RoundToInt(-transform.position.y * 100f);
        }

        IEnumerator Brain()
        {
            yield return new WaitForSeconds(0.5f);
            while (true)
            {
                int r = Random.Range(0, 100);
                if (r < 50) yield return Walk(RandomPoint());
                else if (r < 72) yield return Talk();
                else if (r < 88) yield return Rest();
                else yield return Doze();

                yield return new WaitForSeconds(Random.Range(0.3f, 1.2f));
            }
        }

        Vector2 RandomPoint() =>
            new Vector2(Random.Range(walkArea.xMin, walkArea.xMax), Random.Range(walkArea.yMin, walkArea.yMax));

        IEnumerator Walk(Vector2 target)
        {
            float t = 0f;
            while (((Vector2)transform.position - target).sqrMagnitude > 0.01f)
            {
                Vector2 pos = Vector2.MoveTowards(transform.position, target, walkSpeed * Time.deltaTime);
                Face(pos.x - transform.position.x);
                transform.position = pos;

                t += Time.deltaTime * 10f;
                visual.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(t)) * 0.12f, 0f); // 통통 걷기
                yield return null;
            }
            visual.localPosition = Vector3.zero;
        }

        IEnumerator Talk()
        {
            GameUI.I?.ShowBubble(transform, IdleLines[Random.Range(0, IdleLines.Length)], 2.2f);
            yield return new WaitForSeconds(2.4f);
        }

        IEnumerator Rest()
        {
            GameUI.I?.ShowBubble(transform, "휴~", 1.2f);
            visual.localScale = new Vector3(visual.localScale.x, 0.85f, 1f); // 앉은 느낌
            yield return new WaitForSeconds(Random.Range(2f, 3.5f));
            visual.localScale = new Vector3(visual.localScale.x, 1f, 1f);
        }

        IEnumerator Doze()
        {
            Color baseColor = body.color;
            body.color = new Color(0.8f, 0.8f, 0.95f);
            GameUI.I?.ShowBubble(transform, "Zzz…", 3.5f);
            yield return new WaitForSeconds(3.8f);
            body.color = baseColor;
        }

        void Face(float dx)
        {
            if (Mathf.Abs(dx) < 0.0001f) return;
            var s = visual.localScale;
            s.x = dx < 0 ? -Mathf.Abs(s.x) : Mathf.Abs(s.x);
            visual.localScale = s;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (GameManager.I == null) return;
            double reward = GameManager.I.Tap();
            GameUI.I?.ShowFloatingText(transform.position + Vector3.up * 1.6f, "+" + GameUI.FormatNum(reward));
            if (!_busyReacting) StartCoroutine(React());
        }

        IEnumerator React()
        {
            _busyReacting = true;
            StopCoroutine(_brain);
            body.color = Color.white;
            visual.localScale = new Vector3(Mathf.Sign(visual.localScale.x), 1f, 1f);
            GameUI.I?.ShowBubble(transform, TapLines[Random.Range(0, TapLines.Length)], 1.2f);

            for (float t = 0; t < 0.3f; t += Time.deltaTime) // 깡충
            {
                visual.localPosition = new Vector3(0f, Mathf.Sin(t / 0.3f * Mathf.PI) * 0.4f, 0f);
                yield return null;
            }
            visual.localPosition = Vector3.zero;
            yield return new WaitForSeconds(0.6f);

            _brain = StartCoroutine(Brain());
            _busyReacting = false;
        }
    }
}
