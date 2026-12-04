using UnityEngine;

namespace PixelAlchemy
{
    /// <summary>
    /// 원소 하나의 정적 데이터를 인스펙터에서 작성하기 위한 ScriptableObject이다.
    /// 런타임에는 직접 쓰지 않고, ElementDatabase.Initialize에서 ElementInfo 구조체로 변환된다.
    /// </summary>
    [CreateAssetMenu(menuName = "PixelAlchemy/Element Definition", fileName = "Element_")]
    public class ElementDefinition : ScriptableObject
    {
        [SerializeField, Tooltip("이 에셋이 정의하는 원소 종류")]
        private ElementType type;
        [SerializeField, Tooltip("원소 상태 (이동 규칙 결정)")]
        private ElementState state;
        [SerializeField, Min(0), Tooltip("밀도 (클수록 무겁다)")]
        private int density;
        [SerializeField, Min(0), Tooltip("한 틱에 좌우로 이동할 수 있는 최대 칸 수")]
        private int dispersion;
        [SerializeField, Min(0), Tooltip("수명 최솟값 (틱, 0이면 수명 없음)")]
        private int minLife;
        [SerializeField, Min(0), Tooltip("수명 최댓값 (틱, 0이면 수명 없음, 최솟값보다 작으면 자동 보정)")]
        private int maxLife;
        [SerializeField, Tooltip("픽셀 색상")]
        private Color32 color = new Color32(255, 255, 255, 255);

        public ElementType Type => type; // 중복 및 누락 검사에 쓰는 원소 종류

        /// <summary>
        /// 인스펙터에 입력된 값을 런타임용 ElementInfo 구조체로 변환한다.
        /// </summary>
        /// <returns>이 에셋의 값을 복사한 ElementInfo</returns>
        public ElementInfo ToInfo()
        {
            return new ElementInfo
            {
                Type = type,
                State = state,
                Density = density,
                Dispersion = dispersion,
                MinLife = minLife,
                MaxLife = maxLife,
                Color = color
            };
        }

        /// <summary>
        /// 인스펙터에서 값이 바뀔 때 호출된다. 수명 최댓값이 최솟값보다 작아지지 않도록 보정한다.
        /// </summary>
        private void OnValidate()
        {
            if (maxLife < minLife)
            {
                maxLife = minLife;
            }
        }
    }
}
