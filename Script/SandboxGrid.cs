namespace PixelSandbox
{
    // 픽셀 시뮬레이션 본체. MonoBehaviour가 아닌 순수 C# 클래스라
    // 에디터 없이 단위 테스트나 벤치마크를 돌리기 쉽다.
    //
    // 기준(Baseline) 구현이다. 일부러 단순하게 작성했다.
    // - 매 틱 전체 격자를 처음부터 끝까지 순회한다
    // - 싱글 스레드
    // - 셀 데이터를 여러 배열로 나눠 저장한다 (SoA)
    // 측정 후 개선할 지점은 각 메서드 주석에 적어 두었다.
    public sealed class SandboxGrid
    {
        public readonly int Width;
        public readonly int Height;

        // 셀 데이터는 1차원 배열로 관리한다. index = x + y * Width, y = 0이 바닥이다.
        // 텍스처도 왼쪽 아래가 (0, 0)이라 그리기 쪽에서 좌표 변환이 필요 없다.
        public readonly ElementType[] Types;
        public readonly byte[] Life;   // 남은 수명 (불, 연기, 수증기)
        public readonly byte[] Shade;  // 픽셀별 색 변화값. 셀이 이동할 때 같이 이동해서 질감이 유지된다

        // 이번 틱에 이미 처리된 셀인지 표시한다.
        // 셀이 위로 이동한 뒤 같은 틱에 다시 처리되는 것(한 번에 여러 칸 순간이동)을 막는다.
        // bool 대신 틱 번호를 저장하면 매 틱 배열을 초기화할 필요가 없다.
        private readonly uint[] _updatedTick;
        private uint _tick;

        private uint _rngState;

        // 마지막 틱에서 비어 있지 않던 셀 수 (측정용)
        public int LastActiveCellCount { get; private set; }

        public uint Tick => _tick;

        // 이웃 4방향 오프셋 (위, 오른쪽, 아래, 왼쪽)
        private static readonly int[] NeighborDx = { 0, 1, 0, -1 };
        private static readonly int[] NeighborDy = { 1, 0, -1, 0 };

        public SandboxGrid(int width, int height, uint seed = 12345u)
        {
            Width = width;
            Height = height;

            int size = width * height;
            Types = new ElementType[size];
            Life = new byte[size];
            Shade = new byte[size];
            _updatedTick = new uint[size];

            // xorshift는 시드가 0이면 계속 0만 나오므로 막아 둔다
            _rngState = seed == 0 ? 1u : seed;
        }

        // ------------------------------------------------------------------
        // 외부 접근용
        // ------------------------------------------------------------------

        public int ToIndex(int x, int y) => x + y * Width;

        public bool InBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

        public ElementType GetCell(int x, int y)
        {
            return InBounds(x, y) ? Types[ToIndex(x, y)] : ElementType.Stone;
        }

        public void SetCell(int x, int y, ElementType type)
        {
            if (!InBounds(x, y))
            {
                return;
            }

            Spawn(ToIndex(x, y), type);
        }

        public void Clear()
        {
            System.Array.Clear(Types, 0, Types.Length);
            System.Array.Clear(Life, 0, Life.Length);
        }

        // 원형 브러시로 칠하기.
        // overwrite가 false면 이미 다른 원소가 있는 칸은 건드리지 않는다 (지우개는 항상 덮어씀).
        public void PaintCircle(int cx, int cy, int radius, ElementType type, bool overwrite)
        {
            int radiusSq = radius * radius;

            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (dx * dx + dy * dy > radiusSq)
                    {
                        continue;
                    }

                    int x = cx + dx;
                    int y = cy + dy;
                    if (!InBounds(x, y))
                    {
                        continue;
                    }

                    int i = ToIndex(x, y);
                    bool isErasing = type == ElementType.Empty;
                    if (!overwrite && !isErasing && Types[i] != ElementType.Empty)
                    {
                        continue;
                    }

                    // 가루와 액체는 꽉 채우면 덩어리처럼 보이므로 일부만 뿌린다
                    MoveKind move = ElementDatabase.Infos[(int)type].Move;
                    if ((move == MoveKind.Powder || move == MoveKind.Liquid) && Random01() > 0.5f)
                    {
                        continue;
                    }

                    Spawn(i, type);
                }
            }
        }

        // ------------------------------------------------------------------
        // 시뮬레이션
        // ------------------------------------------------------------------

        // 한 틱 진행.
        // 개선 포인트: 전체 격자 순회가 비용의 대부분이다.
        // 격자를 청크(예: 64x64)로 나누고 변화가 있던 청크만 순회하는 방식(더티 청크)이
        // 가장 효과가 크다. 먼저 이 상태로 셀 수 대비 ms를 측정해 두는 것을 권장한다.
        public void Step()
        {
            _tick++;
            int activeCount = 0;

            // 틱마다 좌우 순회 방향을 바꾼다.
            // 항상 왼쪽부터 처리하면 액체가 한쪽으로만 쏠리는 편향이 생긴다.
            bool leftToRight = (_tick & 1u) == 0u;

            // 아래에서 위로 순회한다.
            // 가루/액체는 아래로 떨어지므로, 아래 칸을 먼저 처리해야 빈자리가 생겨 자연스럽게 떨어진다.
            for (int y = 0; y < Height; y++)
            {
                for (int k = 0; k < Width; k++)
                {
                    int x = leftToRight ? k : Width - 1 - k;
                    int i = x + y * Width;

                    if (Types[i] == ElementType.Empty)
                    {
                        continue;
                    }

                    activeCount++;

                    if (_updatedTick[i] == _tick)
                    {
                        continue;
                    }

                    UpdateCell(x, y, i);
                }
            }

            LastActiveCellCount = activeCount;
        }

        private void UpdateCell(int x, int y, int i)
        {
            ElementType type = Types[i];

            // 개선 포인트: 구조체 복사가 셀마다 일어난다. ref readonly 접근이나
            // 자주 쓰는 값만 따로 배열로 빼는 방식과 비교 측정해 볼 수 있다.
            ElementInfo info = ElementDatabase.Infos[(int)type];

            // 1. 반응: 반응이 일어났으면 이번 틱 처리는 여기서 끝낸다
            if (ElementDatabase.HasReaction[(int)type] && TryReact(x, y, i, type))
            {
                return;
            }

            // 2. 수명: 수명이 있는 원소는 매 틱 줄이고, 0이 되면 다른 원소로 바뀐다
            if (info.MaxLife > 0)
            {
                if (Life[i] > 0)
                {
                    Life[i]--;
                }

                if (Life[i] == 0)
                {
                    OnLifeEnd(i, type);
                    return;
                }
            }

            // 3. 이동
            switch (info.Move)
            {
                case MoveKind.Powder:
                    UpdatePowder(x, y, i);
                    break;
                case MoveKind.Liquid:
                    UpdateLiquid(x, y, i, info.Dispersion);
                    break;
                case MoveKind.Gas:
                    UpdateGas(x, y, i, info.Dispersion);
                    break;
                case MoveKind.Fire:
                    UpdateFire(x, y);
                    break;
            }
        }

        // 가루: 바로 아래 -> 대각선 아래(좌우 무작위 순서)
        private void UpdatePowder(int x, int y, int i)
        {
            if (TryMove(i, x, y - 1))
            {
                return;
            }

            int dir = RandomDir();
            if (TryMove(i, x + dir, y - 1))
            {
                return;
            }

            TryMove(i, x - dir, y - 1);
        }

        // 액체: 가루 규칙 + 옆으로 퍼지기
        private void UpdateLiquid(int x, int y, int i, int dispersion)
        {
            if (TryMove(i, x, y - 1))
            {
                return;
            }

            int dir = RandomDir();
            if (TryMove(i, x + dir, y - 1))
            {
                return;
            }

            if (TryMove(i, x - dir, y - 1))
            {
                return;
            }

            if (TrySpread(i, x, y, dir, dispersion))
            {
                return;
            }

            TrySpread(i, x, y, -dir, dispersion);
        }

        // 기체: 액체 규칙을 위아래로 뒤집은 것
        private void UpdateGas(int x, int y, int i, int dispersion)
        {
            if (TryMove(i, x, y + 1))
            {
                return;
            }

            int dir = RandomDir();
            if (TryMove(i, x + dir, y + 1))
            {
                return;
            }

            if (TryMove(i, x - dir, y + 1))
            {
                return;
            }

            if (TrySpread(i, x, y, dir, dispersion))
            {
                return;
            }

            TrySpread(i, x, y, -dir, dispersion);
        }

        // 불: 제자리에서 타면서 가끔 위쪽 빈칸에 연기를 만든다.
        // 주변으로 번지는 것은 반응표(Fire + Wood 등)가 담당한다.
        private void UpdateFire(int x, int y)
        {
            if (Random01() > 0.1f)
            {
                return;
            }

            int ax = x;
            int ay = y + 1;
            if (!InBounds(ax, ay))
            {
                return;
            }

            int above = ToIndex(ax, ay);
            if (Types[above] == ElementType.Empty)
            {
                Spawn(above, ElementType.Smoke);
            }
        }

        // 수명이 끝난 원소의 다음 상태
        private void OnLifeEnd(int i, ElementType type)
        {
            switch (type)
            {
                case ElementType.Fire:
                    Spawn(i, Random01() < 0.3f ? ElementType.Smoke : ElementType.Empty);
                    break;
                case ElementType.Steam:
                    // 일부는 응결되어 물로 돌아온다
                    Spawn(i, Random01() < 0.2f ? ElementType.Water : ElementType.Empty);
                    break;
                default:
                    Spawn(i, ElementType.Empty);
                    break;
            }
        }

        // 이웃 4칸을 무작위 시작 방향으로 검사해서 반응표에 있으면 확률적으로 반응시킨다.
        // 한 틱에 반응은 한 번만 일어난다.
        // 참고: 반응표가 양방향으로 등록되어 있어 A와 B가 서로를 검사하므로,
        // 실제 체감 확률은 등록된 Chance보다 조금 높다.
        private bool TryReact(int x, int y, int i, ElementType self)
        {
            int start = (int)(NextUInt() & 3u);

            for (int k = 0; k < 4; k++)
            {
                int d = (start + k) & 3;
                int nx = x + NeighborDx[d];
                int ny = y + NeighborDy[d];
                if (!InBounds(nx, ny))
                {
                    continue;
                }

                int n = ToIndex(nx, ny);
                ElementType other = Types[n];
                Reaction reaction = ElementDatabase.Reactions[(int)self, (int)other];

                if (!reaction.Valid || Random01() >= reaction.Chance)
                {
                    continue;
                }

                if (reaction.SelfResult != self)
                {
                    Spawn(i, reaction.SelfResult);
                }

                if (reaction.OtherResult != other)
                {
                    Spawn(n, reaction.OtherResult);
                }

                _updatedTick[i] = _tick;
                _updatedTick[n] = _tick;
                return true;
            }

            return false;
        }

        // ------------------------------------------------------------------
        // 이동 유틸리티
        // ------------------------------------------------------------------

        // from 셀이 target 셀 자리로 들어갈 수 있는지.
        // 빈칸이면 항상 가능하고, 대상이 액체/기체이면서 나보다 가벼우면 자리를 바꾼다.
        // (모래가 물속으로 가라앉고, 물이 기름 아래로 들어가는 동작이 이 규칙 하나로 나온다)
        private static bool CanDisplace(ElementType from, ElementType target)
        {
            if (target == ElementType.Empty)
            {
                return true;
            }

            ElementInfo targetInfo = ElementDatabase.Infos[(int)target];
            if (targetInfo.Move != MoveKind.Liquid && targetInfo.Move != MoveKind.Gas)
            {
                return false;
            }

            return ElementDatabase.Infos[(int)from].Density > targetInfo.Density;
        }

        private bool TryMove(int from, int tx, int ty)
        {
            if (!InBounds(tx, ty))
            {
                return false;
            }

            int to = ToIndex(tx, ty);
            if (!CanDisplace(Types[from], Types[to]))
            {
                return false;
            }

            Swap(from, to);
            return true;
        }

        // dir 방향으로 최대 maxDistance칸까지 막히기 전의 가장 먼 칸으로 이동한다
        private bool TrySpread(int from, int x, int y, int dir, int maxDistance)
        {
            int targetX = x;
            ElementType self = Types[from];

            for (int step = 1; step <= maxDistance; step++)
            {
                int nx = x + dir * step;
                if (!InBounds(nx, y) || !CanDisplace(self, Types[ToIndex(nx, y)]))
                {
                    break;
                }

                targetX = nx;
            }

            if (targetX == x)
            {
                return false;
            }

            Swap(from, ToIndex(targetX, y));
            return true;
        }

        private void Swap(int a, int b)
        {
            ElementType tempType = Types[a];
            Types[a] = Types[b];
            Types[b] = tempType;

            byte tempLife = Life[a];
            Life[a] = Life[b];
            Life[b] = tempLife;

            byte tempShade = Shade[a];
            Shade[a] = Shade[b];
            Shade[b] = tempShade;

            _updatedTick[a] = _tick;
            _updatedTick[b] = _tick;
        }

        // 셀을 새 원소로 교체한다. 수명과 색 변화값을 새로 정한다.
        private void Spawn(int i, ElementType type)
        {
            ElementInfo info = ElementDatabase.Infos[(int)type];

            Types[i] = type;
            Life[i] = info.MaxLife > 0 ? (byte)RandomRange(info.MinLife, info.MaxLife + 1) : (byte)0;
            Shade[i] = (byte)(NextUInt() & 0xFFu);
            _updatedTick[i] = _tick;
        }

        // ------------------------------------------------------------------
        // 난수 (xorshift32)
        // UnityEngine.Random보다 가볍고, 시드를 고정하면 결과가 재현되어 측정 비교에 유리하다.
        // ------------------------------------------------------------------

        private uint NextUInt()
        {
            uint v = _rngState;
            v ^= v << 13;
            v ^= v >> 17;
            v ^= v << 5;
            _rngState = v;
            return v;
        }

        private float Random01()
        {
            return (NextUInt() & 0xFFFFFFu) / 16777216f;
        }

        private int RandomDir()
        {
            return (NextUInt() & 1u) == 0u ? -1 : 1;
        }

        private int RandomRange(int minInclusive, int maxExclusive)
        {
            return minInclusive + (int)(NextUInt() % (uint)(maxExclusive - minInclusive));
        }
    }
}
