using System;

namespace PixelAlchemy
{
    /// <summary>
    /// SandboxGrid의 이동 규칙(가루, 액체, 기체, 불) 부분이다. (partial class)
    /// </summary>
    public partial class SandboxGrid
    {
        // 불이 한 틱 동안 제자리에 머물 확률의 분모 (4면 1/4 확률로 머문다)
        private const int FireStayOneIn = 4;

        /// <summary>
        /// 셀 하나의 이동을 처리한다. 빈 칸이거나 이번 틱에 이미 처리된 칸은 건너뛰고,
        /// 원소의 State에 따라 해당 이동 규칙 함수로 분기한다.
        /// </summary>
        /// <param name="x">가로 좌표</param>
        /// <param name="y">세로 좌표</param>
        private void UpdateCellAt(int x, int y)
        {
            ref Cell cell = ref grid[x, y]; // 상태 확인만 하지만 복사를 피하려 ref
            if (cell.Type == ElementType.Empty || cell.Updated) return;

            ref readonly ElementInfo info = ref ElementDatabase.GetInfo(cell.Type); // 원소 정보는 고치면 안 되지만 복사를 피하려 ref readonly
            switch (info.State)
            {
                case ElementState.Powder:
                    UpdatePowder(x, y, in info);
                    break;
                case ElementState.Liquid:
                    UpdateLiquid(x, y, in info);
                    break;
                case ElementState.Gas:
                    UpdateGas(x, y, in info);
                    break;
                case ElementState.Fire:
                    UpdateFire(x, y, in info);
                    break;
                case ElementState.Solid:
                case ElementState.Wall:
                case ElementState.None:
                default:
                    // 스스로 움직이지 않는 상태
                    break;
            }
        }

        // 이동 규칙 함수들은 모두 (x, y, in info) 같은 형태로 맞춰 둔다.

        /// <summary>
        /// 가루의 이동 규칙을 적용한다. 가속하며 아래로 떨어지고(TryFall), 못 떨어지면 대각선 아래로 미끄러진다.
        /// </summary>
        /// <param name="x">가로 좌표</param>
        /// <param name="y">세로 좌표</param>
        /// <param name="info">이 셀 원소의 정적 데이터</param>
        private void UpdatePowder(int x, int y, in ElementInfo info)
        {
            if (TryFall(x, y, in info)) return;
            TryMoveDiagonal(x, y, -1);
        }

        /// <summary>
        /// 액체의 이동 규칙을 적용한다.
        /// 가속하며 아래로 떨어지고(TryFall), 못 떨어지면 대각선 아래로, 그것도 안 되면 좌우로 최대 info.Dispersion 칸까지 퍼진다.
        /// </summary>
        /// <param name="x">가로 좌표</param>
        /// <param name="y">세로 좌표</param>
        /// <param name="info">이 셀 원소의 정적 데이터</param>
        private void UpdateLiquid(int x, int y, in ElementInfo info)
        {
            if (TryFall(x, y, in info)) return;
            if (TryMoveDiagonal(x, y, -1)) return;
            TrySpreadHorizontal(x, y, info.Dispersion);
        }

        /// <summary>
        /// 가루와 액체가 가속하며 바로 아래로 떨어진다. (등가속 낙하)
        /// 1. 이번 틱 속도 = 현재 속도 + 가속도  가속도가 0이면 등속이다.
        /// 2. 이번 틱 이동량 = 지난 틱에 남은 소수부 + 속도 (1/FallSpeedScale 칸 단위, 서브픽셀 누적).
        /// 3. 액체 칸으로 들어가면 저항으로 이번 틱 이동을 끝내고 속도를 1칸/틱으로 제한한다.
        /// </summary>
        /// <param name="x">가로 좌표</param>
        /// <param name="y">세로 좌표</param>
        /// <param name="info">이 셀 원소의 정적 데이터</param>
        /// <returns>떨어지는 중이면 true (이번 틱 이동량이 1칸 미만이라 제자리인 경우 포함). 이때는 대각선 이동을 시도하지 않는다</returns>
        private bool TryFall(int x, int y, in ElementInfo info)
        {
            int scale = ElementDatabase.FallSpeedScale;

            int speed;
            if (info.Gravity <= 0)
            {
                speed = scale; // 가속 없음: 1칸/틱 등속
            }
            else
            {
                // 최대 속도가 1칸/틱보다 작게 설정되어도 최소 1칸/틱까지는 빨라진다 (인스펙터 툴팁과 같은 규칙)
                int maxSpeed = Math.Max(info.MaxFallSpeed, scale);
                speed = grid[x, y].FallSpeed + info.Gravity;
                if (speed > maxSpeed) speed = maxSpeed;
            }

            int total = grid[x, y].FallRemainder + speed;
            int steps = total / scale;     // 이번 틱에 이동할 칸 수 (정수 부분)
            int remainder = total % scale; // 다음 틱으로 넘길 1칸 미만의 나머지

            int cy = y;                 // 떨어지는 셀의 현재 세로 좌표
            int moved = 0;              // 이번 틱에 실제로 이동한 칸 수
            bool enteredLiquid = false; // 액체 칸으로 들어갔는지 여부

            while (moved < steps)
            {
                int ny = cy - 1;
                if (!CanMoveTo(x, cy, x, ny)) break;

                bool targetIsLiquid = ElementDatabase.GetInfo(grid[x, ny].Type).State == ElementState.Liquid;

                SwapCells(x, cy, x, ny);

                // 밀려 올라간 셀은 속도와 소수부를 잃는다
                grid[x, cy].FallSpeed = 0;
                grid[x, cy].FallRemainder = 0;

                cy = ny;
                moved++;

                if (targetIsLiquid)
                {
                    enteredLiquid = true;
                    break;
                }
            }

            // 이동이 끝난 위치의 셀을 새로 가져온다.
            ref Cell faller = ref grid[x, cy];

            if (enteredLiquid)
            {
                // (액체) 1칸/틱을 넘지 않는다. 남은 이동량은 저항으로 사라진다.
                faller.FallSpeed = (byte)Math.Min(speed, scale);
                faller.FallRemainder = 0;
            }
            else if (moved == steps && CanMoveTo(x, cy, x, cy - 1))
            {
                // (공중). 속도와 소수부를 유지한다.
                faller.FallSpeed = (byte)speed;
                faller.FallRemainder = (byte)remainder;
            }
            else
            {
                // (착지)아래 셀이 떨어지는 중이면 그 셀과 박자를 맞추고, 멈춰 있으면 속도와 소수부를 잃는다.
                FollowCellBelow(ref faller, x, cy);
            }

            return moved > 0 || faller.FallSpeed > 0;
        }

        /// <summary>
        /// 막힌 셀의 낙하 상태를 바로 아래 셀에 맞춘다.
        /// 아래 셀이 떨어지는 중이면 속도와 소수부를 그대로 물려받아 다음 틱부터 같은 박자로 움직이고,
        /// 아래 셀이 멈춰 있거나 바닥이면 속도와 소수부를 0으로 만든다(착지).
        /// </summary>
        /// <param name="faller">상태를 바꿀 셀 (그리드의 칸을 직접 가리키는 참조)</param>
        /// <param name="x">셀의 가로 좌표</param>
        /// <param name="y">셀의 세로 좌표 (이 칸의 바로 아래를 본다)</param>
        private void FollowCellBelow(ref Cell faller, int x, int y)
        {
            if (y - 1 >= 0 && grid[x, y - 1].FallSpeed > 0)
            {
                ref Cell below = ref grid[x, y - 1];
                faller.FallSpeed = below.FallSpeed;
                faller.FallRemainder = below.FallRemainder;
            }
            else
            {
                faller.FallSpeed = 0;
                faller.FallRemainder = 0;
            }
        }

        /// <summary>
        /// 기체의 이동 규칙을 적용한다.
        /// 위로 떠오르고, 못 오르면 대각선 위로, 그것도 안 되면 좌우로 최대 info.Dispersion 칸까지 퍼진다.
        /// </summary>
        /// <param name="x">가로 좌표</param>
        /// <param name="y">세로 좌표</param>
        /// <param name="info">이 셀 원소의 정적 데이터</param>
        private void UpdateGas(int x, int y, in ElementInfo info)
        {
            if (TryMove(x, y, x, y + 1)) return;
            if (TryMoveDiagonal(x, y, +1)) return;
            TrySpreadHorizontal(x, y, info.Dispersion);
        }

        /// <summary>
        /// 불의 규칙을 적용한다.
        /// 1. 수명을 1 줄이고, 0이 되면 빈 칸으로 사라진다.
        /// 2. 일정 확률(1 / FireStayOneIn)로 제자리에 머무른다.
        /// 3. 왼쪽 위, 위, 오른쪽 위 중 무작위로 고른 방향을 먼저 시도하고, 막히면 위, 대각선 위 순서로 시도한다.
        /// 4. 위쪽이 모두 막히면(천장 아래) 좌우로 최대 info.Dispersion 칸까지 번진다.
        /// 5. 연료와 맞닿아 계속 타는 동안에는 수명이 줄지 않는다.
        /// </summary>
        /// <param name="x">가로 좌표</param>
        /// <param name="y">세로 좌표</param>
        /// <param name="info">이 셀 원소의 정적 데이터</param>
        private void UpdateFire(int x, int y, in ElementInfo info)
        {
            ref Cell cell = ref grid[x, y]; // 수명을 고쳐야 해서 ref

            // 수명은 반드시 이동 전에 줄인다.
            if (cell.Life > 0)
            {
                cell.Life--;
                if (cell.Life == 0)
                {
                    cell = default; // 빈 칸으로 바꾼다
                    return;
                }
            }

            // 일정 확률로 제자리에 머문다
            if (_moveRng.Range(0, FireStayOneIn) == 0) return;

            // -1: 왼쪽 위, 0: 위, +1: 오른쪽 위
            int dx = _moveRng.Range(-1, 2);
            if (TryMove(x, y, x + dx, y + 1)) return;
            if (dx != 0 && TryMove(x, y, x, y + 1)) return;
            if (TryMoveDiagonal(x, y, +1)) return;

            TrySpreadHorizontal(x, y, info.Dispersion);
        }

        /// <summary>
        /// 목표 칸으로 이동할 수 있으면 두 칸을 맞바꾼다.
        /// </summary>
        /// <param name="x">현재 가로 좌표</param>
        /// <param name="y">현재 세로 좌표</param>
        /// <param name="tx">목표 가로 좌표</param>
        /// <param name="ty">목표 세로 좌표</param>
        /// <returns>이동했으면 true</returns>
        private bool TryMove(int x, int y, int tx, int ty)
        {
            if (!CanMoveTo(x, y, tx, ty)) return false;
            SwapCells(x, y, tx, ty);
            return true;
        }

        /// <summary>
        /// 대각선 두 방향 중 하나로 이동을 시도한다.
        /// 항상 같은 쪽부터 시도하면 더미가 한쪽으로 기울어지므로, 틱마다 바뀌는 순회 방향으로 먼저 시도할 쪽을 정한다.
        /// </summary>
        /// <param name="x">현재 가로 좌표</param>
        /// <param name="y">현재 세로 좌표</param>
        /// <param name="dy">세로 방향 (-1이면 대각선 아래, +1이면 대각선 위)</param>
        /// <returns>이동했으면 true</returns>
        private bool TryMoveDiagonal(int x, int y, int dy)
        {
            int first = scanLeftToRight ? -1 : 1;
            if (TryMove(x, y, x + first, y + dy)) return true;
            return TryMove(x, y, x - first, y + dy);
        }

        /// <summary>
        /// 좌우로 퍼지는 이동을 시도한다.
        /// 양쪽으로 막히기 직전까지의 거리를 구한 뒤, 정한 방향의 가장 먼 칸으로 한 번에 이동한다.
        /// 중간 칸을 모두 확인하므로 벽을 뚫고 지나가지 않는다.
        /// 양쪽 모두 갈 수 있을 때만 난수로 방향을 고른다.
        /// </summary>
        /// <param name="x">현재 가로 좌표</param>
        /// <param name="y">현재 세로 좌표</param>
        /// <param name="dispersion">한 틱에 이동할 수 있는 최대 칸 수</param>
        /// <returns>이동했으면 true</returns>
        private bool TrySpreadHorizontal(int x, int y, int dispersion)
        {
            if (dispersion <= 0) return false;

            int leftDist = GetMaxHorizontalDistance(x, y, -1, dispersion);
            int rightDist = GetMaxHorizontalDistance(x, y, 1, dispersion);
            if (leftDist == 0 && rightDist == 0) return false;

            int dir;
            if (leftDist == 0) dir = 1;
            else if (rightDist == 0) dir = -1;
            else dir = _moveRng.Range(0, 2) == 0 ? -1 : 1;

            int dist = dir < 0 ? leftDist : rightDist;
            SwapCells(x, y, x + dir * dist, y);
            return true;
        }

        /// <summary>
        /// 한 방향으로 막히기 직전까지 이동할 수 있는 최대 거리를 구한다.
        /// 1칸부터 차례로 확인하다가 이동할 수 없는 칸을 만나면 즉시 멈춘다.
        /// </summary>
        /// <param name="x">현재 가로 좌표</param>
        /// <param name="y">현재 세로 좌표</param>
        /// <param name="dir">방향 (-1이면 왼쪽, +1이면 오른쪽)</param>
        /// <param name="dispersion">확인할 최대 칸 수</param>
        /// <returns>이동할 수 있는 최대 칸 수 (0이면 이동 불가)</returns>
        private int GetMaxHorizontalDistance(int x, int y, int dir, int dispersion)
        {
            int dist = 0;
            for (int i = 1; i <= dispersion; i++)
            {
                if (!CanMoveTo(x, y, x + dir * i, y)) break; // 중간에 다른 입자나 벽이 있으면 즉시 중단
                dist = i;
            }
            return dist;
        }

        /// <summary>
        /// 두 칸의 셀을 맞바꾸고 둘 다 이번 틱에 처리된 것으로 표시한다.
        /// 이동한 셀이 같은 틱에 다시 처리되어 여러 칸을 순간이동하는 것을 막는다.
        /// </summary>
        /// <param name="x1">첫 번째 칸의 가로 좌표</param>
        /// <param name="y1">첫 번째 칸의 세로 좌표</param>
        /// <param name="x2">두 번째 칸의 가로 좌표</param>
        /// <param name="y2">두 번째 칸의 세로 좌표</param>
        private void SwapCells(int x1, int y1, int x2, int y2)
        {
            Cell temp = grid[x1, y1];
            grid[x1, y1] = grid[x2, y2];
            grid[x2, y2] = temp;

            grid[x1, y1].Updated = true;
            grid[x2, y2].Updated = true;
        }

        /// <summary>
        /// 목표 칸으로 이동할 수 있는지 판단한다.
        /// 대상이 빈 칸이면 이동할 수 있다.
        /// 대상이 액체나 기체면 밀도를 비교한다. 기체는 위로 뜨므로 비교 방향이 반대다(내가 더 가벼우면 이동).
        /// 대상이 고체, 벽, 가루, 불이면 이동할 수 없다.
        /// </summary>
        /// <param name="x1">현재 가로 좌표</param>
        /// <param name="y1">현재 세로 좌표</param>
        /// <param name="x2">목표 가로 좌표</param>
        /// <param name="y2">목표 세로 좌표</param>
        /// <returns>이동할 수 있으면 true</returns>
        private bool CanMoveTo(int x1, int y1, int x2, int y2)
        {
            if (!IsInBounds(x2, y2)) return false;

            // 원소 정보를 한 번씩만 조회한다
            ref readonly ElementInfo mover = ref ElementDatabase.GetInfo(grid[x1, y1].Type);
            ref readonly ElementInfo target = ref ElementDatabase.GetInfo(grid[x2, y2].Type);

            switch (target.State)
            {
                case ElementState.None:
                    return true;
                case ElementState.Liquid:
                case ElementState.Gas:
                    return mover.State == ElementState.Gas
                        ? mover.Density < target.Density
                        : mover.Density > target.Density;
                default:
                    return false;
            }
        }
    }
}
