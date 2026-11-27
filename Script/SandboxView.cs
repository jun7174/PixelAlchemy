using UnityEngine;

namespace PixelSandbox
{
    // SandboxGrid의 내용을 Texture2D 한 장에 그린다.
    // 셀 1개 = 텍스처 픽셀 1개.
    //
    // 기준 구현: 매번 전체 픽셀을 다시 계산하고 SetPixels32 + Apply로 GPU에 올린다.
    // 개선 포인트:
    // - 변한 영역만 갱신 (더티 청크와 연동)
    // - GetPixelData<Color32>()로 텍스처 메모리에 직접 쓰기 (복사 1회 감소)
    // - 원소 번호만 R8 텍스처로 올리고 색은 셰이더에서 팔레트로 계산
    public sealed class SandboxView
    {
        public Texture2D Texture { get; }

        private readonly SandboxGrid _grid;
        private readonly Color32[] _pixels;
        private readonly Color32 _background;

        // 불 색상: 수명이 많을수록 밝은 노랑, 적을수록 어두운 빨강
        private static readonly Color32 FireHot = new Color32(255, 210, 60, 255);
        private static readonly Color32 FireCold = new Color32(150, 30, 0, 255);

        public SandboxView(SandboxGrid grid, Color32 background)
        {
            _grid = grid;
            _background = background;
            _pixels = new Color32[grid.Width * grid.Height];

            Texture = new Texture2D(grid.Width, grid.Height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,       // 픽셀이 뭉개지지 않게
                wrapMode = TextureWrapMode.Clamp
            };
        }

        public void Redraw()
        {
            ElementType[] types = _grid.Types;
            byte[] shades = _grid.Shade;
            byte[] lives = _grid.Life;

            for (int i = 0; i < _pixels.Length; i++)
            {
                ElementType type = types[i];
                _pixels[i] = type == ElementType.Empty
                    ? _background
                    : ComputeColor(type, shades[i], lives[i]);
            }

            Texture.SetPixels32(_pixels);
            Texture.Apply(false);
        }

        private static Color32 ComputeColor(ElementType type, byte shade, byte life)
        {
            ElementInfo info = ElementDatabase.Infos[(int)type];

            int r;
            int g;
            int b;

            if (type == ElementType.Fire && info.MaxLife > 0)
            {
                float t = life / (float)info.MaxLife;
                r = (int)(FireCold.r + (FireHot.r - FireCold.r) * t);
                g = (int)(FireCold.g + (FireHot.g - FireCold.g) * t);
                b = (int)(FireCold.b + (FireHot.b - FireCold.b) * t);
            }
            else
            {
                r = info.BaseColor.r;
                g = info.BaseColor.g;
                b = info.BaseColor.b;
            }

            // shade(0~255)를 -jitter ~ +jitter 범위의 밝기 변화로 바꾼다
            int offset = (shade - 128) * info.ColorJitter / 128;

            return new Color32(
                ClampToByte(r + offset),
                ClampToByte(g + offset),
                ClampToByte(b + offset),
                255);
        }

        private static byte ClampToByte(int value)
        {
            if (value < 0)
            {
                return 0;
            }

            return value > 255 ? (byte)255 : (byte)value;
        }
    }
}
