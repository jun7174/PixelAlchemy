using UnityEngine;

namespace PixelAlchemy
{
    /// <summary>
    /// 스테이지 목표의 현 상태를 나열한 열거형이다.
    /// </summary>
    public enum StageGoalStatus
    {
        Active,                  // 진행중
        Completed,        // 성공
        Failed                   // 실패
    }

    /// <summary>
    /// 모든 목표의 공통틀을 포함하는 추상클래스이다.
    /// 현 상태와 HUD에 표시할 문구를 저장한다.
    /// 상속받는 목표들은 추후 SO로 관리 예정
    /// </summary>
    public abstract class StageGoal : MonoBehaviour
    {
        protected StageGoalStatus currentGoalStatus;
        protected string hudText;
        public string HudText => hudText;
        public StageGoalStatus CurrentGoalStatus => currentGoalStatus;

        public abstract void InitStageGoal(); // 초기 목표값 설정
        public abstract void StartGoalHud(); // 시작 화면 HUD 텍스트 갱신
        public abstract void UpdateGoalHud(); // 진행 화면 HUD 텍스트 갱신
        public abstract void CheckCompleted(); // 스테이지 목표 클리어 여부 체크
        public abstract void CheckFailed(); // 스테이지 목표 실패 여부 체크

        public abstract void ResetGoal(); // 스테이지 목표 초기화
    }
}