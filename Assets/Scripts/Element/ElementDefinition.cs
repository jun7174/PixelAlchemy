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

        [Header("낙하 (가루, 액체에만 적용)")]
        [SerializeField, Range(0, 16), Tooltip("낙하 속도가 1칸/틱 빨라지는 데 걸리는 틱 수 (작을수록 빨리 가속, 0이면 가속 없이 1칸/틱 등속). 1, 2, 4, 8, 16은 오차 없이 정확하고, 그 외 값은 가장 가까운 값으로 반올림된다")]
        private int accelTicks = 8;
        [SerializeField, Range(0, 15), Tooltip("최대 낙하 속도 (칸/틱). 0이나 1이면 1칸/틱까지만 빨라진다")]
        private int maxFallSpeed = 6;

        public ElementType Type => type; // 중복 및 누락 검사에 쓰는 원소 종류

        /// <summary>
        /// 인스펙터에 입력된 값을 런타임용 ElementInfo 구조체로 변환한다.
        /// 낙하 수치는 사람이 읽기 쉬운 정수(틱 수, 칸/틱)로 입력받고, 여기서 고정소수점 정수로 바꾼다.
        /// 변환도 정수 연산만 쓰므로 플랫폼과 상관없이 같은 값이 나온다(결정론).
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
                Gravity = AccelTicksToGravity(accelTicks),
                MaxFallSpeed = CellsPerTickToFixed(maxFallSpeed),
                Color = color
            };
        }

        /// <summary>
        /// "속도가 1칸/틱 빨라지는 데 걸리는 틱 수"를 고정소수점 가속도(매 틱 더할 값)로 바꾼다.
        /// 가속도 = FallSpeedScale / 틱 수 이고, 정수 나눗셈에 (틱 수 / 2)를 더해 반올림한다.
        /// 예: 8틱 → 16 / 8 = 2, 4틱 → 4, 16틱 → 1, 3틱 → (16 + 1) / 3 = 5 (실제로는 3.2틱)
        /// 반올림 결과가 0이 되면 가속이 사라지므로 최소 1로 올린다.
        /// </summary>
        /// <param name="ticks">1칸/틱 빨라지는 데 걸리는 틱 수 (0 이하면 가속 없음)</param>
        /// <returns>고정소수점 가속도 (0이면 가속 없음)</returns>
        private static int AccelTicksToGravity(int ticks)
        {
            if (ticks <= 0) return 0;

            int scale = ElementDatabase.FallSpeedScale;
            int gravity = (scale + ticks / 2) / ticks;
            return Mathf.Max(gravity, 1);
        }

        /// <summary>
        /// 칸/틱 단위의 정수 속도를 고정소수점 정수로 바꾼다.
        /// Cell.FallSpeed(byte)에 들어갈 수 있도록 255를 넘지 않게 자른다.
        /// </summary>
        /// <param name="cellsPerTick">칸/틱 단위의 속도</param>
        /// <returns>0 ~ 255 사이의 고정소수점 정수</returns>
        private static int CellsPerTickToFixed(int cellsPerTick)
        {
            if (cellsPerTick <= 0) return 0;
            return Mathf.Min(cellsPerTick * ElementDatabase.FallSpeedScale, byte.MaxValue);
        }

        /// <summary>
        /// 인스펙터에서 값이 바뀔 때 호출된다. 수명 최댓값이 최솟값보다 작아지지 않도록 보정한다.
        /// (낙하 수치의 범위는 Range 속성이 인스펙터에서 제한한다)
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
