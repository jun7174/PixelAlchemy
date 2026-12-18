using UnityEngine;

namespace PixelAlchemy
{
    /// <summary>
    /// 목표들을 모아 클리어인지 판단하고, 클리어 틱 기록
    /// 클리어시 즉시 일시정지, 스페이스바 입력해도 진행불가능, R키 입력시 재시작
    /// 목표가 여러개면 모두 만족시 클리어 or 일정 개수 만족시 클리어 or 메인목표 만족, 서브 목표 추가점수
    /// </summary>
    public class GoalManager : MonoBehaviour
    {
        [SerializeField, Tooltip("스테이지 목표 (이 순서대로 처리한다)")] // TODO : 추후 자동 할당기능 (자동으로 찾을 때는 반드시 좌표순으로 정렬)
        private StageGoal[] stageGoal;

        [SerializeField]
        private SimulationClock clock;
        private void Start()
        {
            if (stageGoal == null) return;

            foreach (StageGoal item in stageGoal)
            {
                // TODO : 잘못된 목표가 있나 검사
            }

        }

        private void Update()
        {
            CheckGoals();
        }

        private void CheckGoals()
        {
            foreach (StageGoal item in stageGoal)
            {
                if (item.CurrentGoalStatus == StageGoalStatus.Active) return;
            }
            Debug.Log("모든 목표 달성. 클리어!"); // TODO 디버그용 삭제
            clock.Pause();
            foreach (StageGoal item in stageGoal)
            {
                item.ResetGoal();// 임시로 여기서 초기화중  TODO : 리셋할때 초기화하는게 더 좋을것같다.
                // 그리고 초기화를 안하더라도 한번클리어시 CheckGoals()무시해야함 계속멈추기때문에 이어서 진행 불가능.
            }
        }

        private void OnGUI()
        {
            string extraText = "";
            foreach(StageGoal item in stageGoal)
            {
                extraText += item.HudText + "\n";
            }

            GUI.Box(new Rect(10, 100, 460, 60), GUIContent.none);
            GUI.Label(new Rect(18, 104, 450, 56), extraText);
        }
    }
}