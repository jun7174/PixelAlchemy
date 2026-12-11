using UnityEngine;

namespace PixelAlchemy
{
    public class Collector : Structure
    {
        [SerializeField]
        ElementType targetElement;          // 목표로 하는 원소
        [SerializeField]
        int targetAmount = 100;         // 목표 획득량
        [SerializeField]
        int collectedCount;             // 현재 획득한 개수
        [SerializeField]
        bool isActive;
        public override void SimulationTick()
        {
            if (!isActive) return;
            CollectElement();
        }

        void CollectElement()
        {
            /// 1. Check Grid[x,y] 인접 위, 아래, 왼, 오 인접체크
            /// 배열 인덱스 초과인지 확인후 목표 원소인지 체크
            /// 목표원소라면 흡수 후 카운트++
        }
        public override void SaveState()
        {
            throw new System.NotImplementedException();
        }
        public override void RestoreState()
        {
            throw new System.NotImplementedException();
        }
    }
}