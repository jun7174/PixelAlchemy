using System;
using System.Runtime.CompilerServices;

namespace PixelAlchemy
{
    public struct Xorshift32
    {
        private uint _state;

        // 시드가 0이면 Xorshift 상태가 0에 갇히므로 기본값 보정
        public Xorshift32(uint seed)
        {
            _state = seed != 0 ? seed : 0x9E3779B9u;
        }

        public uint State => _state;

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

        // [0.0, 1.0) 범위의 float 반환
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float NextFloat01()
        {
            // 상위 24비트만 사용해 float 정밀도 손실 방지
            return (NextUInt() >> 8) * (1.0f / 16777216.0f);
        }

        // [min, max) 범위의 float 반환
        public float Range(float min, float max)
        {
            if (max <= min) return min;
            return min + (max - min) * NextFloat01();
        }

        // [min, max) 범위의 int 반환
        public int Range(int min, int max)
        {
            if (max <= min) return min;
            uint span = (uint)(max - min);
            return min + (int)(NextUInt() % span);
        }
    }
}