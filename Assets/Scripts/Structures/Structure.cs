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

        public void Bind(SandboxGrid grid)
        {
            Grid = grid;
            for (int i = cell.x; i < cell.x + size.x; i++)
            {
                for (int j = cell.y; j < cell.y + size.y; j++)
                {
                    grid.TrySetStructure(i,j);
                }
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