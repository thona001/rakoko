using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;

namespace PhotoIdle
{
    /// <summary>
    /// 임시 방(바닥, 벽, 가구)과 따뜻한 조명, 주인공을 만듭니다.
    /// 진짜 도트 배경이 생기면 이 부분을 씬에 직접 배치한 오브젝트로 교체하면 됩니다.
    /// </summary>
    public static class WorldBuilder
    {
        static readonly Color Wood = new Color(0.55f, 0.36f, 0.22f);
        static readonly Color WoodDark = new Color(0.42f, 0.26f, 0.16f);
        static readonly Color Wall = new Color(0.72f, 0.66f, 0.56f);

        public static CharacterWander Build()
        {
            var root = new GameObject("World").transform;

            SetupCamera();

            // 바닥 (체크무늬 나무판)
            var floor = new GameObject("Floor").transform;
            floor.SetParent(root);
            for (int x = -7; x < 7; x++)
                for (int y = -4; y < 2; y++)
                    Block(floor, $"Tile_{x}_{y}", new Vector2(x + 0.5f, y + 0.5f), Vector2.one,
                        (x + y) % 2 == 0 ? Wood : WoodDark, -1000);

            // 뒷벽과 창문
            Block(root, "Wall", new Vector2(0f, 3.5f), new Vector2(14f, 3f), Wall, -999);
            Block(root, "Baseboard", new Vector2(0f, 2.05f), new Vector2(14f, 0.15f), WoodDark, -998);
            for (int i = -1; i <= 1; i++)
                Block(root, $"Window_{i}", new Vector2(i * 4.2f, 3.7f), new Vector2(1.4f, 1.8f),
                    new Color(1f, 0.85f, 0.5f), -997);

            // 가구 (임시 블록)
            Block(root, "Bed",   new Vector2(-5.2f, 1.2f), new Vector2(2.4f, 1.3f), new Color(0.85f, 0.55f, 0.6f), -120);
            Block(root, "Desk",  new Vector2(4.8f, 1.4f),  new Vector2(2.2f, 0.9f), new Color(0.35f, 0.22f, 0.14f), -140);
            Block(root, "PC",    new Vector2(4.8f, 2.05f), new Vector2(1.1f, 0.6f), new Color(0.2f, 0.22f, 0.3f), -139);
            Block(root, "Rug",   new Vector2(0f, -1f),     new Vector2(4.5f, 2.2f), new Color(0.7f, 0.2f, 0.18f), -900);
            Block(root, "Plant", new Vector2(-6.4f, -3.4f), new Vector2(0.7f, 1.1f), new Color(0.3f, 0.55f, 0.3f), 340);

            SetupLights(root);

            return SpawnHero(root);
        }

        static void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
                cam.tag = "MainCamera";
            }
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.transform.position = new Vector3(0f, 0.6f, -10f);
            cam.backgroundColor = new Color(0.16f, 0.11f, 0.08f);
            cam.clearFlags = CameraClearFlags.SolidColor;

            // 캐릭터 클릭을 위해 2D 레이캐스터 추가
            if (cam.GetComponent<Physics2DRaycaster>() == null) cam.gameObject.AddComponent<Physics2DRaycaster>();
        }

        static void SetupLights(Transform root)
        {
            // 전체 조명은 조금 어둡고 따뜻하게
            foreach (var l in Object.FindObjectsByType<Light2D>(FindObjectsSortMode.None))
            {
                if (l.lightType == Light2D.LightType.Global)
                {
                    l.intensity = 0.55f;
                    l.color = new Color(1f, 0.85f, 0.7f);
                }
            }

            // 촛불 / 창문 느낌의 포인트 조명
            PointLight(root, new Vector2(-4.2f, 3.2f), new Color(1f, 0.7f, 0.35f), 4.5f, 0.9f);
            PointLight(root, new Vector2(4.2f, 3.2f),  new Color(1f, 0.7f, 0.35f), 4.5f, 0.9f);
            PointLight(root, new Vector2(0f, 0f),      new Color(1f, 0.8f, 0.55f), 6.5f, 0.6f);
        }

        static void PointLight(Transform root, Vector2 pos, Color color, float radius, float intensity)
        {
            var go = new GameObject("WarmLight");
            go.transform.SetParent(root);
            go.transform.position = pos;
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.pointLightOuterRadius = radius;
            light.pointLightInnerRadius = radius * 0.2f;
        }

        static CharacterWander SpawnHero(Transform root)
        {
            var hero = new GameObject("Hero");
            hero.transform.SetParent(root);
            hero.transform.position = new Vector3(0f, -1f, 0f);

            var visual = new GameObject("Visual").transform;
            visual.SetParent(hero.transform, false);
            var sr = visual.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = PixelSprites.Hero;
            visual.localScale = Vector3.one;
            hero.transform.localScale = Vector3.one * 2f; // 12×16px 스프라이트를 크게

            var col = hero.AddComponent<BoxCollider2D>();
            col.offset = new Vector2(0f, 0.5f);
            col.size = new Vector2(0.75f, 1f);

            var wander = hero.AddComponent<CharacterWander>();
            wander.visual = visual;
            wander.body = sr;
            return wander;
        }

        static SpriteRenderer Block(Transform parent, string name, Vector2 pos, Vector2 size, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelSprites.Solid;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }
    }
}
