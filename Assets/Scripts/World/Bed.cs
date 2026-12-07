using UnityEngine;

namespace PhotoIdle
{
    /// <summary>
    /// 주인공이 잘 수 있는 침대. 잘 때는 주인공 머리를 베개 위(headPos)에 놓고,
    /// 이불 부분만 잘라낸 그림(blanket)을 머리 위에 덮어서 이불 속에 누운 것처럼 보이게 합니다.
    /// </summary>
    public class Bed : MonoBehaviour
    {
        /// <summary>잘 때 주인공 턱이 놓일 위치 (월드).</summary>
        public Vector2 headPos;
        /// <summary>침대 그림의 정렬 순서. 머리는 +1, 이불은 +2.</summary>
        public int sortingOrder;
        /// <summary>이불 덮개 (평소에는 꺼져 있음).</summary>
        public SpriteRenderer blanket;
        /// <summary>침대에 들어가기 전에 서는 칸 (침대 옆).</summary>
        public Vector2Int sideCell;
        /// <summary>침대가 좌우로 뒤집혀(돌려) 있음: 잘 때 머리 그림도 뒤집습니다.</summary>
        public bool flip;

        public void SetOccupied(bool occupied)
        {
            if (blanket != null) blanket.enabled = occupied;
        }
    }
}
