using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelAlchemy
{
    /// <summary>
    /// 픽셀 원소 그리드를 보관하고, 입력에 따라 원소를 생성하며, 매 틱 셀을 순회해 시뮬레이션을 진행한다.
    /// </summary>
    public class SandboxGrid : MonoBehaviour
    {
        [SerializeField, Tooltip("난수 시드")]
        private uint worldSeed = 1000;
        private Xorshift32 _gridRng;
        private Xorshift32 _createRng;
        private Xorshift32 _reactionRng;

        [Header("그리드 설정")]
        [SerializeField, Min(1), Tooltip("가로 칸 수")]
        private int width = 200;
        [SerializeField, Min(1), Tooltip("세로 칸 수")]
        private int height = 150;
        [SerializeField, Tooltip("그리드를 그릴 스프라이트 렌더러")]
        private SpriteRenderer targetRenderer;

        [Header("브러시 설정")]
        [SerializeField, Tooltip("좌클릭으로 생성할 원소")]
        private ElementType selectedElement = ElementType.Sand;
        [SerializeField, Range(1, 20), Tooltip("브러시 반지름 (칸)")]
        private int brushRadius = 5;

        private Cell[,] grid;                // 셀 데이터 [x, y], y = 0이 맨 아래
        private bool scanLeftToRight = true; // 이번 틱의 가로 순회 방향 (틱마다 번갈아 바뀜)

        public int Width => width;                               // 가로 칸 수 (읽기 전용)
        public int Height => height;                             // 세로 칸 수 (읽기 전용)
        public SpriteRenderer TargetRenderer => targetRenderer;  // 그리드를 그릴 렌더러 (읽기 전용)



        /// <summary>
        /// 그리드 배열을 생성한다. 다른 컴포넌트의 Start보다 먼저 호출되므로 View가 Start에서 안전하게 참조할 수 있다.
        /// default(Cell)이 빈 칸이므로 배열을 만들기만 하면 전체가 Empty로 채워진다.
        /// </summary>
        private void Awake()
        {
            grid = new Cell[width, height];
            _gridRng = new Xorshift32(worldSeed);
            _createRng = new Xorshift32(worldSeed);
            _reactionRng = new Xorshift32(worldSeed);
        }

        private void Start()
        {

        }


        /// <summary>
        /// 매 프레임 입력을 처리하고 시뮬레이션을 한 틱 진행한다.
        /// 원소 데이터가 초기화되지 않았으면 아무것도 하지 않는다.
        /// </summary>
        private void Update()
        {
            if (!ElementDatabase.IsInitialized) return;

            HandleInput();
            UpdateCells();
        }

        /// <summary>
        /// 지정한 칸의 셀 데이터를 복사해서 반환한다. 외부에서 그리드를 수정하지 못하도록 값으로 돌려준다.
        /// </summary>
        /// <param name="x">가로 좌표 (0 ~ Width - 1)</param>
        /// <param name="y">세로 좌표 (0 ~ Height - 1, 0이 맨 아래)</param>
        /// <returns>해당 칸의 셀 데이터 복사본</returns>
        public Cell GetCell(int x, int y)
        {
            return grid[x, y];
        }

        /// <summary>
        /// 좌표가 그리드 범위 안에 있는지 확인한다.
        /// </summary>
        /// <param name="x">가로 좌표</param>
        /// <param name="y">세로 좌표</param>
        /// <returns>범위 안이면 true</returns>
        public bool IsInBounds(int x, int y)
        {
            return x >= 0 && x < width && y >= 0 && y < height;
        }

        /// <summary>
        /// 마우스 입력을 읽어 좌클릭이면 선택한 원소를, 우클릭이면 Empty를 원형으로 생성한다.
        /// </summary>
        private void HandleInput()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            bool isLeftPressed = mouse.leftButton.isPressed;
            bool isRightPressed = mouse.rightButton.isPressed;
            if (!isLeftPressed && !isRightPressed) return;

            Vector2 screenPos = mouse.position.ReadValue();
            if (!TryScreenToGrid(screenPos, out int centerX, out int centerY)) return;

            ElementType spawnType = isRightPressed ? ElementType.Empty : selectedElement;
            SpawnCircle(centerX, centerY, brushRadius, spawnType);
        }

        /// <summary>
        /// 화면 좌표를 그리드 좌표로 변환한다.
        /// 화면 좌표 -> 월드 좌표 -> 스프라이트 로컬 좌표 -> 0~1 정규화 -> 칸 좌표 순서로 변환한다.
        /// </summary>
        /// <param name="screenPos">마우스의 화면 좌표</param>
        /// <param name="gridX">변환된 가로 칸 좌표 (범위 밖일 수 있음)</param>
        /// <param name="gridY">변환된 세로 칸 좌표 (범위 밖일 수 있음)</param>
        /// <returns>카메라와 스프라이트가 준비되어 변환에 성공하면 true</returns>
        private bool TryScreenToGrid(Vector2 screenPos, out int gridX, out int gridY)
        {
            gridX = 0;
            gridY = 0;

            Camera cam = Camera.main;
            if (cam == null || targetRenderer == null || targetRenderer.sprite == null) return false;

            Vector3 worldPos = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, 0f));
            Vector3 localPos = targetRenderer.transform.InverseTransformPoint(worldPos);
            Bounds bounds = targetRenderer.sprite.bounds;

            float normX = (localPos.x - bounds.min.x) / bounds.size.x;
            float normY = (localPos.y - bounds.min.y) / bounds.size.y;

            gridX = Mathf.FloorToInt(normX * width);
            gridY = Mathf.FloorToInt(normY * height);
            return true;
        }

        /// <summary>
        /// 중심 좌표에서 반지름 r 안의 칸에 원소를 생성한다.
        /// 이미 원소가 있는 칸은 덮어쓰지 않고, Empty(지우개)일 때만 모든 칸을 비운다.
        /// </summary>
        /// <param name="cx">중심 가로 좌표</param>
        /// <param name="cy">중심 세로 좌표</param>
        /// <param name="r">반지름 (칸)</param>
        /// <param name="type">생성할 원소 (Empty면 지우기)</param>
        private void SpawnCircle(int cx, int cy, int r, ElementType type)
        {
            int rSq = r * r;
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    // 제곱 거리로 비교해 제곱근 계산을 피한다
                    if (dx * dx + dy * dy > rSq) continue;

                    int x = cx + dx;
                    int y = cy + dy;
                    if (!IsInBounds(x, y)) continue;

                    if (type == ElementType.Empty || grid[x, y].Type == ElementType.Empty)
                    {
                        grid[x, y] = CreateCell(type);
                    }
                }
            }
        }

        /// <summary>
        /// 원소 종류에 맞는 새 셀을 만든다. 수명이 있는 원소는 MinLife ~ MaxLife 사이에서 남은 수명을 정한다.
        /// </summary>
        /// <param name="type">생성할 원소 종류</param>
        /// <returns>초기화된 셀 데이터</returns>
        private Cell CreateCell(ElementType type)
        {
            if (type == ElementType.Empty) return default;

            ref readonly ElementInfo info = ref ElementDatabase.GetInfo(type);

            ushort life = 0;
            if (info.MaxLife > 0)
            {
                int rolled = _createRng.Range(info.MinLife, info.MaxLife + 1);
                life = (ushort)Mathf.Clamp(rolled, 1, ushort.MaxValue);
            }

            return new Cell { Type = type, Life = life };
        }

        /// <summary>
        /// 시뮬레이션을 한 틱 진행한다.
        /// 처리 플래그를 초기화한 뒤 그리드 전체 범위를 순회하고, 다음 틱을 위해 가로 순회 방향을 뒤집는다.
        /// </summary>
        private void UpdateCells()
        {
            ResetUpdatedFlags(0, 0, width, height);
            UpdateRegion(0, 0, width, height);
            scanLeftToRight = !scanLeftToRight;
        }

        /// <summary>
        /// 사각형 범위 안의 모든 셀의 처리 플래그를 false로 되돌린다.
        /// </summary>
        /// <param name="xMin">가로 시작 좌표 (포함)</param>
        /// <param name="yMin">세로 시작 좌표 (포함)</param>
        /// <param name="xMax">가로 끝 좌표 (제외)</param>
        /// <param name="yMax">세로 끝 좌표 (제외)</param>
        private void ResetUpdatedFlags(int xMin, int yMin, int xMax, int yMax)
        {
            for (int y = yMin; y < yMax; y++)
            {
                for (int x = xMin; x < xMax; x++)
                {
                    grid[x, y].Updated = false;
                }
            }
        }

        /// <summary>
        /// 사각형 범위 안의 셀을 정해진 순서로 순회하며 처리한다.
        /// 세로는 아래에서 위로, 가로는 scanLeftToRight에 따라 방향을 정한다.
        /// 이후 청크 최적화에서는 변화가 있는 범위만 넘긴다.
        /// </summary>
        /// <param name="xMin">가로 시작 좌표 (포함)</param>
        /// <param name="yMin">세로 시작 좌표 (포함)</param>
        /// <param name="xMax">가로 끝 좌표 (제외)</param>
        /// <param name="yMax">세로 끝 좌표 (제외)</param>
        private void UpdateRegion(int xMin, int yMin, int xMax, int yMax)
        {
            for (int y = yMin; y < yMax; y++)
            {
                if (scanLeftToRight)
                {
                    for (int x = xMin; x < xMax; x++)
                    {
                        ReactionCellAt(x, y);
                        UpdateCellAt(x, y);
                    }
                }
                else
                {
                    for (int x = xMax - 1; x >= xMin; x--)
                    {
                        ReactionCellAt(x, y);
                        UpdateCellAt(x, y);
                    }
                }
            }
        }

        // TODO : 중복 코드 줄여야함
        // cell 타입변경이아니라 새로 생성해야함. cell 의 life를 위해서.
        private void ReactionCellAt(int x, int y)
        {
            ref Cell cell = ref grid[x, y]; // cell은 고쳐야해서 ref
            if (cell.Type == ElementType.Empty || cell.Updated) return;
            ref readonly ElementInfo info = ref ElementDatabase.GetInfo(cell.Type); // 원소 정보는 고치면 안되지만 복사를 피하려 ref readonly

            if (x < width-1)
            {
                ref Cell cell2 = ref grid[x + 1, y]; // cell은 고쳐야해서 ref
                if (cell2.Type != ElementType.Empty && !cell2.Updated)
                {
                    ref readonly ElementInfo info2 = ref ElementDatabase.GetInfo(cell2.Type); // 원소 정보는 고치면 안되지만 복사를 피하려 ref readonly
                    Reaction reaction = ElementDatabase.GetReaction(info.Type, info2.Type);
                    if (reaction.Valid == true)
                    {
                        if (_reactionRng.Range(0f, 1f) < reaction.Chance)
                        {
                            cell.Type = reaction.SelfResult;
                            cell2.Type = reaction.OtherResult;
                            cell.Updated = true;
                            cell2.Updated = true;
                        }
                    }
                }
            }

            if (y < height - 1)
            {
                ref Cell cell2 = ref grid[x, y + 1];
                if (cell2.Type != ElementType.Empty && !cell2.Updated)
                {
                    ref readonly ElementInfo info2 = ref ElementDatabase.GetInfo(cell2.Type);
                    Reaction reaction = ElementDatabase.GetReaction(info.Type, info2.Type);
                    if (reaction.Valid == true)
                    {
                        if (_reactionRng.Range(0f, 1f) < reaction.Chance)
                        {
                            cell.Type = reaction.SelfResult;
                            cell2.Type = reaction.OtherResult;
                            cell.Updated = true;
                            cell2.Updated = true;
                        }
                    }
                }
            }




        }

        /// <summary>
        /// 셀 하나를 처리한다. 빈 칸이거나 이번 틱에 이미 처리된 칸은 건너뛰고,
        /// 원소의 State에 따라 해당 이동 규칙 함수로 분기한다.
        /// </summary>
        /// <param name="x">가로 좌표</param>
        /// <param name="y">세로 좌표</param>
        private void UpdateCellAt(int x, int y)
        {
            ref Cell cell = ref grid[x, y]; // cell은 고쳐야해서 ref
            if (cell.Type == ElementType.Empty || cell.Updated) return;

            ref readonly ElementInfo info = ref ElementDatabase.GetInfo(cell.Type); // 원소 정보는 고치면 안되지만 복사를 피하려 ref readonly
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
        /// TODO : 이동 규칙들 매개변수에 info 값 필요없으면 추후 제거

        /// <summary>
        /// 가루의 이동 규칙을 적용한다. TODO : 함수 중복코드 깔끔하게 정리필요
        /// </summary>
        /// <param name="x">가로 좌표</param>
        /// <param name="y">세로 좌표</param>
        /// <param name="info">이 셀 원소의 정적 데이터</param>
        private void UpdatePowder(int x, int y, in ElementInfo info)
        {
            if (CanMoveTo(x, y, x, y - 1))
            {
                SwapCells(x, y, x, y - 1);
                return;
            }
            if (scanLeftToRight)
            {
                if (CanMoveTo(x, y, x - 1, y - 1))
                {
                    SwapCells(x, y, x - 1, y - 1);
                    return;
                }
                if (CanMoveTo(x, y, x + 1, y - 1))
                {
                    SwapCells(x, y, x + 1, y - 1);
                    return;
                }
            }
            else
            {
                if (CanMoveTo(x, y, x + 1, y - 1))
                {
                    SwapCells(x, y, x + 1, y - 1);
                    return;
                }
                if (CanMoveTo(x, y, x - 1, y - 1))
                {
                    SwapCells(x, y, x - 1, y - 1);
                    return;
                }
            }

        }

        // 한 방향으로 막히기 직전까지 이동 가능한 최대 거리 반환
        private int GetMaxHorizontalDistance(int x, int y, int dir, int dispersion)
        {
            int dist = 0;
            for (int i = 1; i <= dispersion; i++)
            {
                if (CanMoveTo(x, y, x + dir * i, y))
                    dist = i;
                else
                    break; // 중간에 다른 입자나 벽이 있으면 즉시 중단
            }
            return dist;
        }


        /// <summary>
        /// 액체의 이동 규칙을 적용한다.
        /// 아래로 떨어지고, 못 떨어지면 좌우로 최대 info.Dispersion 칸까지 퍼진다
        /// </summary>
        /// <param name="x">가로 좌표</param>
        /// <param name="y">세로 좌표</param>
        /// <param name="info">이 셀 원소의 정적 데이터</param>
        private void UpdateLiquid(int x, int y, in ElementInfo info)
        {
            if (CanMoveTo(x, y, x, y - 1))
            {
                SwapCells(x, y, x, y - 1);
                return;
            }

            if (scanLeftToRight)
            {
                if (CanMoveTo(x, y, x - 1, y - 1))
                {
                    SwapCells(x, y, x - 1, y - 1);
                    return;
                }
                if (CanMoveTo(x, y, x + 1, y - 1))
                {
                    SwapCells(x, y, x + 1, y - 1);
                    return;
                }
            }
            else
            {
                if (CanMoveTo(x, y, x + 1, y - 1))
                {
                    SwapCells(x, y, x + 1, y - 1);
                    return;
                }
                if (CanMoveTo(x, y, x - 1, y - 1))
                {
                    SwapCells(x, y, x - 1, y - 1);
                    return;
                }
            }

            if (_gridRng.Range(0,2)==0)
            {
                for (int i = 1; i <= info.Dispersion; i++)
                {
                    if (CanMoveTo(x, y, x - i, y))
                    {
                        SwapCells(x, y, x - i, y);
                        return;
                    }
                    if (CanMoveTo(x, y, x + i, y))
                    {
                        SwapCells(x, y, x + i, y);
                        return;
                    }
                }
            }
            else
            {
                for (int i = 1; i <= info.Dispersion; i++)
                {
                    if (CanMoveTo(x, y, x + i, y))
                    {
                        SwapCells(x, y, x + i, y);
                        return;
                    }
                    if (CanMoveTo(x, y, x - i, y))
                    {
                        SwapCells(x, y, x - i, y);
                        return;
                    }
                }
            }


        }

        /// <summary>
        /// 기체의 이동 규칙을 적용한다.
        /// </summary>
        /// <param name="x">가로 좌표</param>
        /// <param name="y">세로 좌표</param>
        /// <param name="info">이 셀 원소의 정적 데이터</param>
        private void UpdateGas(int x, int y, in ElementInfo info)
        {
            // TODO: 위로 떠오르고, 못 오르면 좌우로 최대 info.Dispersion 칸까지 퍼진다
            if (CanMoveTo(x, y, x, y + 1))
            {
                SwapCells(x, y, x, y + 1);
                return;
            }
            if (scanLeftToRight)
            {
                if (CanMoveTo(x, y, x - 1, y + 1))
                {
                    SwapCells(x, y, x - 1, y + 1);
                    return;
                }
                if (CanMoveTo(x, y, x + 1, y + 1))
                {
                    SwapCells(x, y, x + 1, y + 1);
                    return;
                }
            }
            else
            {
                if (CanMoveTo(x, y, x + 1, y + 1))
                {
                    SwapCells(x, y, x + 1, y + 1);
                    return;
                }
                if (CanMoveTo(x, y, x - 1, y + 1))
                {
                    SwapCells(x, y, x - 1, y + 1);
                    return;
                }
            }

            if (_gridRng.Range(0, 2) == 0)
            {
                for (int i = 1; i <= info.Dispersion; i++)
                {
                    if (CanMoveTo(x, y, x - i, y))
                    {
                        SwapCells(x, y, x - i, y);
                        return;
                    }
                    if (CanMoveTo(x, y, x + i, y))
                    {
                        SwapCells(x, y, x + i, y);
                        return;
                    }
                }
            }
            else
            {
                for (int i = 1; i <= info.Dispersion; i++)
                {
                    if (CanMoveTo(x, y, x + i, y))
                    {
                        SwapCells(x, y, x + i, y);
                        return;
                    }
                    if (CanMoveTo(x, y, x - i, y))
                    {
                        SwapCells(x, y, x - i, y);
                        return;
                    }
                }
            }
        }

        /// <summary>
        /// 불의 규칙을 적용한다.
        /// </summary>
        /// <param name="x">가로   좌표</param>
        /// <param name="y">세로 좌표</param>
        /// <param name="info">이 셀 원소의 정적 데이터</param>
        private void UpdateFire(int x, int y, in ElementInfo info)
        {
            // TODO: 수명을 줄이고 0이 되면 사라진다, 위쪽으로 일렁이며 이동한다
            // ref Cell cell = ref grid[x,y]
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
        /// 목표칸 으로 이동이 가능한지 판단한다.
        /// 대상의 상태가 empty면 가능
        /// 대상의 상태가 Liquid,gas면 밀도비교
        /// 대상의 상태가 solid, wall, powder면 이동하지않는다.
        /// </summary>
        /// <param name="x1">첫 번째 칸의 가로 좌표</param>
        /// <param name="y1">첫 번째 칸의 세로 좌표</param>
        /// <param name="x2">두 번째 칸의 가로 좌표</param>
        /// <param name="y2">두 번째 칸의 세로 좌표</param>
        private bool CanMoveTo(int x1, int y1, int x2, int y2)
        {
            //TODO : 대상의 상태와 밀도 비교해서 이동가능 여부확인. 범위밖이면 false
            // 기체는 비교를 역으로 해야한다.
            if (x2 < 0 || x2 >= width || y2 < 0 || y2 >= height) return false;
            ElementType type1 = GetCell(x1, y1).Type;
            ElementState state1 = ElementDatabase.GetInfo(type1).State;
            ElementType type2 = GetCell(x2, y2).Type;
            ElementState state2 = ElementDatabase.GetInfo(type2).State;
            bool isGas = (state1 == ElementState.Gas);

            switch (state2)
            {
                case ElementState.None:
                    return true;
                case ElementState.Liquid:
                case ElementState.Gas:
                    if (state1 == ElementState.Gas && ElementDatabase.GetInfo(type1).Density < ElementDatabase.GetInfo(type2).Density)
                        return true;
                    if (state1 != ElementState.Gas && ElementDatabase.GetInfo(type1).Density > ElementDatabase.GetInfo(type2).Density)
                        return true;
                    break;
                default:
                    break;
            }

            return false;
        }
    }
}
