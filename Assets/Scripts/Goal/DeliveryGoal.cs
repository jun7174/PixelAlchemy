using UnityEngine;
using TMPro;
namespace PixelAlchemy
{
    /// <summary>
    /// 첫 번째 목표 -> 납품구에 N개 모으기 , 납품구와 납품구 개수만 읽는다.
    /// </summary>
    public class DeliveryGoal : StageGoal
    {
        private int collectedCount;                     // 현재 수집 개수
        private int targetCollectCount;              // 목표 수집 개수
        [SerializeField]
        private Collector collector;                     // 납품구
        private ElementType targetElement; // 목표 원소

        private void Start()
        {
            InitStageGoal();
            StartGoalHud();
        }

        private void Update()
        {
            UpdateCollector();
            UpdateGoalHud();
            CheckCompleted();
        }

        public void UpdateCollector()
        {
            collectedCount = collector.CollectedCount;
        }
        public override void InitStageGoal()
        {
            // TODO : 목표값 SO에서 받아오기 targetCollectCount = SO.Data.
            // 임시로 목표값 하드코딩
            currentGoalStatus = StageGoalStatus.Active;
            targetCollectCount = 100;
            targetElement = collector.TargetElement; // 납품기(구조물전반) 도 추후 SO데이터로 교체.

        }
        public override void StartGoalHud()
        {
            hudText = "납품구에 " + targetElement + " " + targetCollectCount + "개 모으기";

        }
        public override void UpdateGoalHud()
        {
            hudText = "납품구에 " + targetElement + " " + targetCollectCount + "개 모으기  (" + collectedCount + "/" + targetCollectCount + ")";
        }
        public override void CheckCompleted()
        {
            if (collectedCount >= targetCollectCount)
            {
                currentGoalStatus = StageGoalStatus.Completed;
            }
        }
        public override void CheckFailed()
        {
            // TODO : 실패조건
            if (false)
            {
                // 실패로변경
            }
        }
        public override void ResetGoal()
        {
            collector.ResetState();
            collectedCount = 0;
            currentGoalStatus = StageGoalStatus.Active;
        }
    }
}