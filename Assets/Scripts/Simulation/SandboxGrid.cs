using System;
using UnityEngine;

namespace PixelAlchemy
{
    /// <summary>
    /// 픽셀 원소 그리드의 데이터와 규칙을 담당한다.
    /// 시간(언제 틱을 돌릴지)은 SimulationClock이, 입력(어디에 그릴지)은 SandboxController가 담당하고,
    /// 이 클래스는 한 틱 진행(Tick), 원소 그리기(Paint), 스냅샷 저장과 복원만 외부에 공개한다.
    ///
    /// partial class로 파일을 역할별로 나눈다. (클래스는 하나이므로 private 멤버를 서로 그대로 쓴다)
    ///   SandboxGrid.cs          : 데이터, 틱 진행, 그리기, 스냅샷, 해시
    ///   SandboxGrid.Movement.cs : 이동 규칙 (가루, 액체, 기체, 불)
    ///   SandboxGrid.Reaction.cs : 원소 간 반응
    /// MonoBehaviour는 파일 이름과 클래스 이름이 같은 이 파일에만 기반 클래스를 적어야 컴포넌트로 인식된다.
    /// </summary>
    public partial class SandboxGrid : MonoBehaviour
    {
        // 용도별 난수 시드를 서로 다르게 만들기 위한 상수 (같은 시드면 세 생성기가 같은 숫자열을 낸다)
        private const uint CreateSeedSalt = 0x68E31DA4u;
        private const uint ReactionSeedSalt = 0xB5297A4Du;

        [Header("난수 설정")]
        [SerializeField, Tooltip("월드 시드 (같은 시드와 같은 배치면 항상 같은 결과)")]
        private uint worldSeed = 1000;

        [Header("그리드 설정")]
        [SerializeField, Min(1), Tooltip("가로 칸 수")]
        private int width = 200;
        [SerializeField, Min(1), Tooltip("세로 칸 수")]
        private int height = 150;
        [SerializeField, Tooltip("그리드를 그릴 스프라이트 렌더러")]
        private SpriteRenderer targetRenderer;

        // 용도별 난수 생성기. 용도를 나눠 두면 한쪽에서 뽑는 횟수가 바뀌어도 다른 쪽 결과가 밀리지 않는다.
        // struct이므로 readonly로 선언하면 호출할 때마다 복사본만 바뀌어 같은 숫자가 반복된다. readonly를 붙이지 않는다.
        private Xorshift32 _moveRng;     // 이동 방향 선택용
        private Xorshift32 _createRng;   // 셀 생성 시 수명 결정용
        private Xorshift32 _reactionRng; // 반응 확률 판정용

        private Cell[,] grid;                // 셀 데이터 [x, y], y = 0이 맨 아래
        private Cell[,] snapshot;            // 실행 직전 상태의 복사본 (리셋할 때 되돌릴 상태)
        private bool scanLeftToRight = true; // 이번 틱의 가로 순회 방향 (틱마다 번갈아 바뀜)

        public int Width => width;                               // 가로 칸 수 (읽기 전용)
        public int Height => height;                             // 세로 칸 수 (읽기 전용)
        public SpriteRenderer TargetRenderer => targetRenderer;  // 그리드를 그릴 렌더러 (읽기 전용)
        public bool HasSnapshot => snapshot != null;             // 저장된 스냅샷이 있는지 여부

        /// <summary>
        /// 그리드 배열과 난수 생성기를 만든다. 다른 컴포넌트의 Start보다 먼저 호출되므로 View가 Start에서 안전하게 참조할 수 있다.
        /// default(Cell)이 빈 칸이므로 배열을 만들기만 하면 전체가 Empty로 채워진다.
        /// </summary>
        private void Awake()
        {
            grid = new Cell[width, height];
            ResetRunState();
        }

        /// <summary>
        /// 시뮬레이션을 한 틱 진행한다. SimulationClock이 고정된 시간 간격마다 호출한다.
        /// 처리 플래그를 초기화한 뒤 그리드 전체 범위를 순회하고, 다음 틱을 위해 가로 순회 방향을 뒤집는다.
        /// </summary>
        public void Tick()
        {
            ResetUpdatedFlags(0, 0, width, height);
            UpdateRegion(0, 0, width, height);
            scanLeftToRight = !scanLeftToRight;
        }

        /// <summary>
        /// 실행 결과에 영향을 주는 그리드 내부 상태(난수 생성기, 가로 순회 방향)를 처음 상태로 되돌린다.
        /// 실행을 시작할 때와 리셋할 때 호출해, 같은 배치가 항상 같은 결과를 내게 한다.
        /// </summary>
        public void ResetRunState()
        {
            ResetRandom();
            scanLeftToRight = true;
        }

        /// <summary>
        /// 현재 그리드 상태를 스냅샷으로 복사해 둔다. 실행을 시작하기 직전에 호출한다.
        /// 크기가 같으면 기존 배열을 재사용해 할당을 줄인다.
        /// </summary>
        public void SaveSnapshot()
        {
            if (snapshot == null || snapshot.Length != grid.Length)
            {
                snapshot = new Cell[width, height];
            }

            // 같은 차원의 다차원 배열은 Array.Copy로 한 번에 복사할 수 있다 (내부적으로 한 줄로 이어진 메모리)
            Array.Copy(grid, snapshot, grid.Length);
        }

        /// <summary>
        /// 저장해 둔 스냅샷으로 그리드를 되돌린다.
        /// 그리드 상태만 되돌리므로, 같은 결과를 다시 내려면 ResetRunState도 함께 호출해야 한다.
        /// </summary>
        /// <returns>스냅샷이 있어서 되돌렸으면 true</returns>
        public bool RestoreSnapshot()
        {
            if (snapshot == null) return false;

            Array.Copy(snapshot, grid, grid.Length);
            return true;
        }

        /// <summary>
        /// 그리드 전체의 원소 종류, 남은 수명, 낙하 속도, 낙하 소수부로 해시(FNV-1a)를 계산한다.
        /// 같은 배치를 같은 틱 수만큼 실행했을 때 해시가 같으면 결정론이 지켜진 것이다.
        /// </summary>
        /// <returns>32비트 해시 값</returns>
        public uint ComputeStateHash()
        {
            const uint offsetBasis = 2166136261u;
            const uint prime = 16777619u;

            uint hash = offsetBasis;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    ref Cell cell = ref grid[x, y];
                    hash = (hash ^ (byte)cell.Type) * prime;
                    hash = (hash ^ (byte)(cell.Life & 0xFF)) * prime;
                    hash = (hash ^ (byte)(cell.Life >> 8)) * prime;
                    hash = (hash ^ cell.FallSpeed) * prime;
                    hash = (hash ^ cell.FallRemainder) * prime;
                }
            }
            return hash;
        }

        /// <summary>
        /// 월드 시드로 용도별 난수 생성기를 다시 만든다.
        /// 세 생성기가 서로 다른 숫자열을 내도록 시드에 서로 다른 상수를 XOR한다.
        /// </summary>
        private void ResetRandom()
        {
            _moveRng = new Xorshift32(worldSeed);
            _createRng = new Xorshift32(worldSeed ^ CreateSeedSalt);
            _reactionRng = new Xorshift32(worldSeed ^ ReactionSeedSalt);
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
        /// 중심 좌표에서 반지름 r 안의 칸에 원소를 그린다. SandboxController가 입력을 받아 호출한다.
        /// 이미 원소가 있는 칸은 덮어쓰지 않고, Empty(지우개)일 때만 모든 칸을 비운다.
        /// 구조물 칸은 지우개를 포함해 어떤 원소로도 덮어쓰지 않는다. (구조물은 TrySetStructure로만 바꾼다)
        /// Structure를 그리는 것도 막는다. 브러시로 그린 구조물 칸은 어떤 구조물에도 속하지 않는 칸이 되기 때문이다.
        /// </summary>
        /// <param name="cx">중심 가로 좌표 (범위 밖이어도 됨, 범위 안의 칸만 그린다)</param>
        /// <param name="cy">중심 세로 좌표 (범위 밖이어도 됨, 범위 안의 칸만 그린다)</param>
        /// <param name="r">반지름 (칸)</param>
        /// <param name="type">그릴 원소 (Empty면 지우기, Structure면 아무것도 하지 않음)</param>
        public void Paint(int cx, int cy, int r, ElementType type)
        {
            if (type == ElementType.Structure) return;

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
                    if (grid[x, y].Type == ElementType.Structure) continue;

                    if (type == ElementType.Empty || grid[x, y].Type == ElementType.Empty)
                    {
                        grid[x, y] = CreateCell(type);
                    }
                }
            }
        }

        /// <summary>
        /// 원소 종류에 맞는 새 셀을 만든다. 수명이 있는 원소는 MinLife ~ MaxLife 사이에서 남은 수명을 정한다.
        /// 원소를 새로 만들거나 다른 원소로 바꿀 때는 반드시 이 함수를 거쳐야 수명이 올바르게 붙는다.
        /// </summary>
        /// <param name="type">생성할 원소 종류</param>
        /// <returns>초기화된 셀 데이터 (Updated는 false)</returns>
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
        /// 사각형 범위 안의 셀을 정해진 순서로 순회하며 반응과 이동을 처리한다.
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

        /// <summary>
        /// 빈 칸에 원소를 하나 만든다. 공급기, 점화기 같은 구조물이 호출한다.
        /// 이미 무언가 있는 칸에는 만들지 않는다(막힘 방식). 수명이 올바르게 붙도록 CreateCell을 거친다.
        /// 성공 여부를 돌려주므로, 호출한 쪽에서 실제로 만든 양(원료 사용량)을 셀 수 있다.
        /// </summary>
        /// <param name="x">가로 좌표 (범위 밖이면 실패)</param>
        /// <param name="y">세로 좌표 (범위 밖이면 실패)</param>
        /// <param name="type">만들 원소 (Empty와 Structure는 만들 수 없음)</param>
        /// <returns>원소를 만들었으면 true</returns>
        public bool TrySpawn(int x, int y, ElementType type)
        {
            if (!IsInBounds(x, y)) return false;
            if (type == ElementType.Empty || type == ElementType.Structure) return false;
            if (grid[x, y].Type != ElementType.Empty) return false;

            grid[x, y] = CreateCell(type);
            return true;
        }

        /// <summary>
        /// 칸의 원소를 지워 빈 칸으로 만들고, 지운 원소를 알려준다. 납품구, 배수구 같은 구조물이 호출한다.
        /// 빈 칸은 지울 것이 없고, 구조물 칸은 구조물만 바꿀 수 있으므로(TrySetStructure) 지우지 않는다.
        /// 지운 원소를 돌려주므로, 납품구는 목표 원소인지 판단하고 배수구는 무엇을 버렸는지 셀 수 있다.
        /// </summary>
        /// <param name="x">가로 좌표 (범위 밖이면 실패)</param>
        /// <param name="y">세로 좌표 (범위 밖이면 실패)</param>
        /// <param name="removed">지운 원소 (실패하면 Empty)</param>
        /// <returns>원소를 지웠으면 true</returns>
        public bool TryRemove(int x, int y, out ElementType removed)
        {
            removed = ElementType.Empty;
            if (!IsInBounds(x, y)) return false;

            ElementType type = grid[x, y].Type;
            if (type == ElementType.Empty || type == ElementType.Structure) return false;

            removed = type;
            grid[x, y] = default;
            return true;
        }

        /// <summary>
        /// 칸을 구조물 칸으로 만들거나, 구조물 칸을 빈 칸으로 되돌린다.
        /// 만들 때는 빈 칸에만 만든다. 원소가 있는 자리에 구조물을 놓으면 그 원소가 사라지기 때문이다.
        /// 되돌릴 때는 구조물 칸만 비운다. 문 열기, 구조물 철거에 쓴다.
        /// </summary>
        /// <param name="x">가로 좌표 (범위 밖이면 실패)</param>
        /// <param name="y">세로 좌표 (범위 밖이면 실패)</param>
        /// <param name="solid">true면 구조물 칸으로 만들고, false면 구조물 칸을 비운다</param>
        /// <returns>바꿨으면 true</returns>
        public bool TrySetStructure(int x, int y, bool solid)
        {
            if (!IsInBounds(x, y)) return false;

            if (solid)
            {
                if (grid[x, y].Type != ElementType.Empty) return false;
                grid[x, y] = CreateCell(ElementType.Structure);
                return true;
            }

            if (grid[x, y].Type != ElementType.Structure) return false;
            grid[x, y] = default;
            return true;
        }

    }
}
