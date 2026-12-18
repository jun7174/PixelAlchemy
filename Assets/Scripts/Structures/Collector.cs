using UnityEngine;

namespace PixelAlchemy
{
    /// <summary>
    /// 납품구. 몸통에 맞닿은 칸(위, 아래, 왼쪽, 오른쪽 둘레)에 목표 원소가 있으면 빨아들여 개수를 센다.
    /// 목표가 아닌 원소는 그대로 두므로, 다른 원소가 입구를 막으면 납품이 멈춘다(퍼즐 요소).
    /// 몇 개를 모아야 클리어인지는 납품구가 아니라 목표(DeliveryGoal)가 판단한다. 납품구는 세기만 한다.
    /// </summary>
    public class Collector : Structure
    {
        [SerializeField, Tooltip("빨아들일 원소")]
        private ElementType targetElement = ElementType.Glass;
        [SerializeField, Tooltip("작동 여부")]
        private bool isActive = true;
        [SerializeField, Tooltip("지금까지 납품한 개수 (실행 중 확인용, 직접 바꾸지 않는다)")]
        private int collectedCount;

        private int savedCollectedCount; // 스냅샷에 저장한 납품 개수

        public ElementType TargetElement => targetElement; // 빨아들이는 원소 (목표 표시용)
        public int CollectedCount => collectedCount;       // 지금까지 납품한 개수 (목표 판정용)

        /// <summary>
        /// 작동 중이면 몸통 둘레의 칸을 정해진 순서로 확인해 목표 원소를 빨아들인다.
        /// </summary>
        public override void SimulationTick()
        {
            if (!isActive) return;
            CollectElement();
        }

        /// <summary>
        /// 몸통 둘레(바로 바깥 한 줄)의 칸을 위쪽 줄, 아래쪽 줄, 왼쪽 열, 오른쪽 열 순서로,
        /// 각 줄 안에서는 좌표가 작은 쪽부터 확인한다. 순서가 항상 같아야 결정론이 지켜진다.
        /// 그리드 밖의 칸은 TryRemove가 실패하므로 따로 확인하지 않아도 된다.
        /// </summary>
        private void CollectElement()
        {
            int left = Cell.x;
            int right = Cell.x + Size.x - 1;
            int bottom = Cell.y;
            int top = Cell.y + Size.y - 1;

            for (int x = left; x <= right; x++)
            {
                TryCollect(x, top + 1);
            }
            for (int x = left; x <= right; x++)
            {
                TryCollect(x, bottom - 1);
            }
            for (int y = bottom; y <= top; y++)
            {
                TryCollect(left - 1, y);
            }
            for (int y = bottom; y <= top; y++)
            {
                TryCollect(right + 1, y);
            }
        }

        /// <summary>
        /// 칸에 목표 원소가 있으면 지우고 개수를 1 늘린다.
        /// 목표가 아닌 원소는 지우지 않는다. 지운 뒤에 종류를 확인하면 이미 지워진 뒤이므로, 먼저 확인하고 지운다.
        /// </summary>
        /// <param name="x">가로 좌표</param>
        /// <param name="y">세로 좌표</param>
        private void TryCollect(int x, int y)
        {
            if (!Grid.IsInBounds(x, y)) return;
            if (Grid.GetCell(x, y).Type != targetElement) return;

            if (Grid.TryRemove(x, y, out _))
            {
                collectedCount++;
            }
        }

        /// <summary>
        /// 실행 직전의 납품 개수를 저장한다.
        /// </summary>
        public override void SaveState()
        {
            savedCollectedCount = collectedCount;
        }

        /// <summary>
        /// 저장해 둔 납품 개수로 되돌린다. 리셋하면 실행 직전 상태(보통 0)로 돌아간다.
        /// </summary>
        public override void RestoreState()
        {
            collectedCount = savedCollectedCount;
        }

        public void ResetState()
        {
            collectedCount = 0;
        }
    }
}
