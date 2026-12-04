namespace PixelAlchemy
{
    /// <summary>
    /// 그리드 한 칸의 데이터이다. (플라이웨이트의 개별 데이터)
    /// 원소 종류마다 같은 값(밀도, 색상 등)은 저장하지 않고, 칸마다 달라지는 값만 저장한다.
    /// 필드를 1바이트, 1바이트, 2바이트 순서로 두어 패딩 없이 4바이트가 된다.
    /// default(Cell)은 Type이 Empty(0)이므로 그대로 빈 칸이 된다.
    /// </summary>
    public struct Cell
    {
        public ElementType Type; // 원소 종류 (ElementDatabase 조회 키)
        public bool Updated;     // 이번 틱에 이미 처리되었는지 여부 (한 틱에 두 번 이동하는 것 방지)
        public ushort Life;      // 남은 수명 (틱, 0이면 수명 없음)
    }
}
