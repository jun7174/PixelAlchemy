using System.Runtime.CompilerServices;

namespace PixelAlchemy
{
    /// <summary>
    /// 시드 기반의 결정론적 난수 생성기(xorshift32)이다.
    /// 같은 시드로 시작해 같은 순서로 호출하면 항상 같은 숫자열을 만든다.
    /// struct이므로 값으로 넘기면 복사본의 상태만 바뀐다. 다른 함수에 넘길 때는 ref로 넘긴다.
    /// </summary>
    public struct Xorshift32
    {
        private uint _state; // 현재 내부 상태 (0이 되면 이후 계속 0만 나오므로 0이 되지 않게 유지)

        public uint State => _state; // 현재 상태 (디버그, 저장용)

        /// <summary>
        /// 시드로 생성기를 초기화한다.
        /// xorshift는 시드가 비슷하면(1, 2, 3 등) 처음 몇 개의 출력도 비슷하게 나오므로,
        /// 시드를 해시 함수(MurmurHash3의 마무리 단계 fmix32)로 한 번 섞어 비슷한 시드도 완전히 다른 상태에서 시작하게 한다. (시드 스크램블링)
        /// 섞은 결과가 0이면 상태가 0에 갇히므로 기본값으로 보정한다.
        /// </summary>
        /// <param name="seed">시작 시드</param>
        public Xorshift32(uint seed)
        {
            uint h = seed;
            h ^= h >> 16;
            h *= 0x85EBCA6Bu;
            h ^= h >> 13;
            h *= 0xC2B2AE35u;
            h ^= h >> 16;
            _state = h != 0 ? h : 0x9E3779B9u;
        }

        /// <summary>
        /// 다음 32비트 난수를 만든다.
        /// </summary>
        /// <returns>0 ~ uint.MaxValue 사이의 값</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        /// <summary>
        /// [0, 1) 범위의 float을 만든다. float의 유효 비트(24비트)에 맞춰 상위 24비트만 사용해 정밀도 손실을 막는다.
        /// </summary>
        /// <returns>0 이상 1 미만의 값</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float NextFloat01()
        {
            return (NextUInt() >> 8) * (1.0f / 16777216.0f);
        }

        /// <summary>
        /// [min, max) 범위의 float을 만든다.
        /// </summary>
        /// <param name="min">최솟값 (포함)</param>
        /// <param name="max">최댓값 (제외)</param>
        /// <returns>min 이상 max 미만의 값. max가 min 이하면 min</returns>
        public float Range(float min, float max)
        {
            if (max <= min) return min;
            return min + (max - min) * NextFloat01();
        }

        /// <summary>
        /// [min, max) 범위의 int를 만든다.
        /// </summary>
        /// <param name="min">최솟값 (포함)</param>
        /// <param name="max">최댓값 (제외)</param>
        /// <returns>min 이상 max 미만의 값. max가 min 이하면 min</returns>
        public int Range(int min, int max)
        {
            if (max <= min) return min;
            uint span = (uint)(max - min);
            return min + (int)(NextUInt() % span);
        }
    }
}
