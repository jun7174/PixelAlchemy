using UnityEngine;

namespace PixelAlchemy
{
    public abstract class Structure : MonoBehaviour
    {
        [SerializeField, Tooltip("구조물의 좌하단")]
        private Vector2Int cell;

        [SerializeField, Tooltip("구조물이 차지하는 칸")]
        private Vector2Int size;

        public SandboxGrid Grid;

        public Vector2Int Cell => cell;
        public Vector2Int Size => size;

        /// <summary>
        /// 그리드에 연결하고, 구조물이 차지하는 칸을 모두 구조물 칸으로 채운다.
        /// 이미 원소가 있거나 그리드 밖이라 채우지 못한 칸이 있으면, 칸마다 찍지 않고 개수를 세어 경고를 한 번만 남긴다.
        /// </summary>
        /// <param name="grid">연결할 그리드</param>
        public void Bind(SandboxGrid grid)
        {
            Grid = grid;

            int failedCount = 0;
            for (int i = cell.x; i < cell.x + size.x; i++)
            {
                for (int j = cell.y; j < cell.y + size.y; j++)
                {
                    if (!grid.TrySetStructure(i, j, true))
                    {
                        failedCount++;
                    }
                }
            }

            if (failedCount > 0)
            {
                Debug.LogWarning($"[{name}] 구조물 칸 {failedCount}개를 채우지 못했습니다. 위치 {cell}, 크기 {size}에 원소가 있거나 그리드 밖인지 확인하세요.", this);
            }
        }

        public abstract void SimulationTick();         // 틱 진행
        public abstract void SaveState();                    // 상태 저장
        public abstract void RestoreState();              // 상태 복구

        protected bool IsInside()
        {

            return true;
        }

    }
}