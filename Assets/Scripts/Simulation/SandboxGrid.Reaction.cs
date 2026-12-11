namespace PixelAlchemy
{
    /// <summary>
    /// SandboxGrid의 원소 간 반응 부분이다. (partial class)
    /// </summary>
    public partial class SandboxGrid
    {
        /// <summary>
        /// 셀 하나의 반응을 처리한다.
        /// 오른쪽과 위쪽 이웃만 검사해 인접한 모든 쌍을 한 틱에 정확히 한 번씩만 검사한다.
        /// (양쪽에서 모두 검사하면 같은 쌍에 확률을 두 번 굴려 실제 반응 확률이 거의 두 배가 된다)
        /// 한 틱에 한 번만 반응하므로, 오른쪽과 반응하면 위쪽은 검사하지 않는다.
        /// </summary>
        /// <param name="x">가로 좌표</param>
        /// <param name="y">세로 좌표</param>
        private void ReactionCellAt(int x, int y)
        {
            ref Cell cell = ref grid[x, y]; // 상태 확인만 하지만 복사를 피하려 ref
            if (cell.Updated) return;

            // 빈 칸과 벽은 반응이 없으므로 이웃 검사 전에 걸러낸다 (화면 대부분이 빈 칸이라 비용이 크게 준다)
            if (cell.Type == ElementType.Empty || cell.Type == ElementType.Wall) return;

            if (TryReactWith(x, y, x + 1, y)) return;
            TryReactWith(x, y, x, y + 1);
        }

        /// <summary>
        /// 셀과 이웃 셀 사이의 반응을 시도한다.
        /// 반응이 정의되어 있고 확률 판정에 성공하면 두 셀을 결과 원소로 바꾸고 처리됨으로 표시한다.
        /// </summary>
        /// <param name="x">주체 셀의 가로 좌표</param>
        /// <param name="y">주체 셀의 세로 좌표</param>
        /// <param name="nx">이웃 셀의 가로 좌표</param>
        /// <param name="ny">이웃 셀의 세로 좌표</param>
        /// <returns>반응이 일어났으면 true</returns>
        private bool TryReactWith(int x, int y, int nx, int ny)
        {
            if (!IsInBounds(nx, ny)) return false;

            ref Cell self = ref grid[x, y];
            ref Cell other = ref grid[nx, ny];
            if (other.Type == ElementType.Empty || other.Updated) return false;

            // 반응 표의 원소를 복사 없이 읽는다 (셀이 아니라 표를 가리키므로 아래에서 셀을 바꿔도 안전하다)
            ref readonly Reaction reaction = ref ElementDatabase.GetReaction(self.Type, other.Type);
            if (!reaction.Valid) return false;

            // 반응이 정의된 경우에만 난수를 뽑는다. 조건 자체가 결정론적이므로 뽑는 횟수도 항상 같다.
            if (_reactionRng.NextFloat01() >= reaction.Chance) return false;

            ApplyReactionResult(ref self, reaction.SelfResult);
            ApplyReactionResult(ref other, reaction.OtherResult);

            // 새로 생긴 원소가 같은 틱에 다시 반응해 한 틱 만에 끝까지 번지는 것을 막는다
            self.Updated = true;
            other.Updated = true;
            return true;
        }

        /// <summary>
        /// 반응 결과를 셀에 적용한다.
        /// 결과가 원래와 같은 원소면 셀을 그대로 두어 수명을 유지하고(불이 연료를 태워도 수명이 충전되지 않음),
        /// 다른 원소면 CreateCell로 새로 만들어 수명을 올바르게 붙인다.
        /// </summary>
        /// <param name="cell">바꿀 셀 (그리드의 칸을 직접 가리키는 참조)</param>
        /// <param name="result">반응 후 원소</param>
        private void ApplyReactionResult(ref Cell cell, ElementType result)
        {
            if (cell.Type == result) return;
            cell = CreateCell(result);
        }
    }
}
