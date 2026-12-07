using UnityEngine;

namespace PhotoIdle
{
    /// <summary>
    /// 씬에 이 컴포넌트 하나만 두면 게임 매니저, 방, 주인공, UI를 순서대로 만듭니다.
    /// </summary>
    public class Bootstrap : MonoBehaviour
    {
        void Awake()
        {
            if (GameManager.I == null)
                new GameObject("GameManager").AddComponent<GameManager>();

            WorldBuilder.Build();

            AudioManager.Ensure();
            new GameObject("GameUI").AddComponent<GameUI>();
        }
    }
}
