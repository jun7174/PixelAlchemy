using UnityEngine;

namespace PixelSandbox
{
    // 원소 종류.
    // byte 기반이라 셀 배열 메모리가 작고, (int)로 바꿔서 테이블 인덱스로 바로 쓸 수 있다.
    // 숫자키 1~9가 Stone~Lava에 그대로 대응되도록 순서를 맞춰 두었다.
    public enum ElementType : byte
    {
        Empty = 0,
        Stone,
        Sand,
        Water,
        Oil,
        Wood,
        Fire,
        Smoke,
        Steam,
        Lava,
        Count
    }

    // 원소의 기본 이동 방식
    public enum MoveKind : byte
    {
        None,    // 빈 칸
        Static,  // 움직이지 않음 (돌, 나무)
        Powder,  // 가루: 아래, 대각선 아래로 떨어짐 (모래)
        Liquid,  // 액체: 가루 규칙 + 옆으로 퍼짐 (물, 기름, 용암)
        Gas,     // 기체: 액체 규칙을 위아래 뒤집은 것 (연기, 수증기)
        Fire     // 불: 제자리에서 타다가 수명이 끝나면 사라짐
    }

    // 원소 하나의 정적 데이터
    public struct ElementInfo
    {
        public MoveKind Move;

        // 클수록 무겁다. 무거운 원소는 자기보다 가벼운 액체/기체와 자리를 바꾼다.
        public int Density;

        // 액체/기체가 한 틱에 옆으로 이동할 수 있는 최대 칸 수 (점성 표현)
        public int Dispersion;

        // 생성 시 수명 범위. MaxLife가 0이면 수명이 없는 원소다.
        public byte MinLife;
        public byte MaxLife;

        public Color32 BaseColor;

        // 픽셀마다 색을 이 범위 안에서 흔들어 질감을 만든다
        public int ColorJitter;
    }

    // 원소 A가 이웃 B를 만났을 때의 반응
    public struct Reaction
    {
        public bool Valid;
        public ElementType SelfResult;   // A가 바뀔 원소 (A와 같으면 그대로 유지)
        public ElementType OtherResult;  // B가 바뀔 원소 (B와 같으면 그대로 유지)
        public float Chance;             // 한 틱에 반응이 일어날 확률 (0~1)
    }

    // 모든 원소 데이터와 반응표를 가진 정적 테이블.
    // 원소 추가는 enum에 항목을 넣고 Define, 반응 추가는 AddReaction 한 줄이면 된다.
    public static class ElementDatabase
    {
        public const int Count = (int)ElementType.Count;

        public static readonly ElementInfo[] Infos = new ElementInfo[Count];

        // Reactions[자신, 이웃] 형태의 2차원 반응표
        public static readonly Reaction[,] Reactions = new Reaction[Count, Count];

        // 반응이 하나라도 등록된 원소인지. 반응 없는 원소는 이웃 검사를 건너뛰기 위해 사용
        public static readonly bool[] HasReaction = new bool[Count];

        static ElementDatabase()
        {
            //     원소                 이동 방식          밀도  퍼짐 수명최소 수명최대 색상                              색흔들림
            Define(ElementType.Empty, MoveKind.None,      0,    0,   0,   0,   new Color32(0, 0, 0, 0),          0);
            Define(ElementType.Stone, MoveKind.Static,    1000, 0,   0,   0,   new Color32(120, 120, 125, 255),  15);
            Define(ElementType.Sand,  MoveKind.Powder,    100,  0,   0,   0,   new Color32(220, 190, 110, 255),  20);
            Define(ElementType.Water, MoveKind.Liquid,    50,   5,   0,   0,   new Color32(40, 110, 220, 255),   10);
            Define(ElementType.Oil,   MoveKind.Liquid,    40,   4,   0,   0,   new Color32(90, 60, 30, 255),     10);
            Define(ElementType.Wood,  MoveKind.Static,    1000, 0,   0,   0,   new Color32(110, 70, 35, 255),    15);
            Define(ElementType.Fire,  MoveKind.Fire,      3,    0,   20,  60,  new Color32(255, 120, 20, 255),   40);
            Define(ElementType.Smoke, MoveKind.Gas,       1,    2,   40,  120, new Color32(70, 70, 70, 255),     10);
            Define(ElementType.Steam, MoveKind.Gas,       2,    3,   60,  160, new Color32(200, 210, 225, 255),  10);
            Define(ElementType.Lava,  MoveKind.Liquid,    80,   1,   0,   0,   new Color32(230, 70, 20, 255),    25);

            // 반응 등록. AddReaction은 반대 방향(B가 A를 만난 경우)도 자동으로 채운다.
            //          자신               이웃               자신 결과          이웃 결과          확률
            AddReaction(ElementType.Fire,  ElementType.Wood,  ElementType.Fire,  ElementType.Fire,  0.03f);
            AddReaction(ElementType.Fire,  ElementType.Oil,   ElementType.Fire,  ElementType.Fire,  0.15f);
            AddReaction(ElementType.Fire,  ElementType.Water, ElementType.Empty, ElementType.Steam, 0.5f);
            AddReaction(ElementType.Lava,  ElementType.Water, ElementType.Stone, ElementType.Steam, 0.5f);
            AddReaction(ElementType.Lava,  ElementType.Wood,  ElementType.Lava,  ElementType.Fire,  0.05f);
            AddReaction(ElementType.Lava,  ElementType.Oil,   ElementType.Lava,  ElementType.Fire,  0.2f);
            AddReaction(ElementType.Lava,  ElementType.Sand,  ElementType.Lava,  ElementType.Lava,  0.002f);
        }

        private static void Define(ElementType type, MoveKind move, int density, int dispersion,
            byte minLife, byte maxLife, Color32 color, int colorJitter)
        {
            Infos[(int)type] = new ElementInfo
            {
                Move = move,
                Density = density,
                Dispersion = dispersion,
                MinLife = minLife,
                MaxLife = maxLife,
                BaseColor = color,
                ColorJitter = colorJitter
            };
        }

        private static void AddReaction(ElementType a, ElementType b,
            ElementType aResult, ElementType bResult, float chance)
        {
            Reactions[(int)a, (int)b] = new Reaction
            {
                Valid = true,
                SelfResult = aResult,
                OtherResult = bResult,
                Chance = chance
            };

            // 반대 방향: B 입장에서 A를 만났을 때
            Reactions[(int)b, (int)a] = new Reaction
            {
                Valid = true,
                SelfResult = bResult,
                OtherResult = aResult,
                Chance = chance
            };

            HasReaction[(int)a] = true;
            HasReaction[(int)b] = true;
        }
    }
}
