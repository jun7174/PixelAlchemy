namespace PixelAlchemy
{
    /// <summary>
    /// 그리드 한 칸의 데이터이다. (플라이웨이트의 개별 데이터)
    /// 원소 종류마다 같은 값(밀도, 색상, 가속도 등)은 저장하지 않고, 칸마다 달라지는 값만 저장한다.
    /// 필드 합계가 정확히 6바이트라 패딩이 없다. (FallRemainder는 원래 정렬 때문에 비어 있던 1바이트 자리를 쓴다)
    /// default(Cell)은 Type이 Empty(0)이고 나머지가 모두 0이므로 그대로 빈 칸이 된다.
    /// </summary>
    public struct Cell
    {
        public ElementType Type;   // 원소 종류 (ElementDatabase 조회 키)
        public bool Updated;       // 이번 틱에 이미 처리되었는지 여부 (한 틱에 두 번 이동하는 것 방지)
        public ushort Life;        // 남은 수명 (틱, 0이면 수명 없음)
        public byte FallSpeed;     // 현재 낙하 속도 (고정소수점, 1/ElementDatabase.FallSpeedScale 칸/틱 단위, 0이면 정지 상태)
        public byte FallRemainder; // 아직 이동하지 못한 1칸 미만의 낙하량 (0 ~ FallSpeedScale - 1, 다음 틱 이동량에 더해진다)
    }
}
