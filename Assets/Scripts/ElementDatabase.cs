using UnityEngine;
using System;

namespace PixelAlchemy
{
    /// <summary>
    /// 원소의 종류를 나열한 열거형이다.
    /// </summary>
    public enum ElementType : byte
    {
        Empty,       // 공허
        Steam,       // 수증기
        Gas,             // 가스
        Water,        // 물
        Lava,           // 용암
        Oil,              // 기름
        Sand,          // 모래
        Stone,        // 돌
        Snow,         // 눈
        Wood,        // 나무
        Ice,             // 얼음
        Glass,         // 유리
        Fire,            // 불
        Wall            // 벽
    }

    /// <summary>
    /// 원소의 상태를 나열한 열거형이다.
    /// </summary>
    public enum ElementState : byte
    {
        Wall,         // 벽
        Vehicle,   // 기체
        Liquid,      // 액체
        Solid,        // 고체
        Powder,   // 가루
        Fire           // 불
    }

    /// <summary>
    /// 원소의 정보를 담는 구조체이다.
    /// </summary>
    public struct ElementInfo
    {
        public ElementType Type;         // 원소 종류
        public ElementState State;        // 원소 상태 (이동종류 결정)

        public int Density;                        // 밀도 (클수록 무겁다.)
        public int Dispersion;                  // 흩어짐 (한틱에 좌우 이동가능한 정도)
        public int MinLife;                        // 생성시 사라지는 최소시간
        public int MaxLife;                       // 생성시 사라지는 최소시간

        public Color32 Color;                  // 원소픽셀 색상
    }

    /// <summary>
    /// 원소 A와 원소 B가 접촉했을때 반응을 담는 구조체이다.
    /// </summary>
    public struct Reaction
    {
        public bool Valid;                                            // 접촉시 반응여부
        public float Change;                                       // 접촉시 반응확률
        public ElementType SelfResult;                 // 원소A의 반응후 결과 원소
        public ElementType OtherResult;             // 원소B의 반응후 결과 원소
    }

    public static class ElementDatabase
    {
        public static readonly int Count = System.Enum.GetValues(typeof(ElementType)).Length;
        public static readonly ElementInfo[] Infos = new ElementInfo[Count];
        public static readonly Reaction[,] Reactions = new Reaction[Count, Count];

        static ElementDatabase()
        {
            Define(ElementType.Empty, ElementState.Wall, 0, 0, 0, 0, new Color32(0, 0, 0, 0));

            Define(ElementType.Steam, ElementState.Vehicle, 3, 5, 0, 0, new Color32(220, 230, 240, 180));
            Define(ElementType.Gas, ElementState.Vehicle, 2, 5, 0, 0, new Color32(150, 210, 110, 160));

            Define(ElementType.Water, ElementState.Liquid, 3, 3, 0, 0, new Color32(40, 130, 240, 210));
            Define(ElementType.Lava, ElementState.Liquid, 4, 3, 0, 0, new Color32(255, 65, 15, 255));
            Define(ElementType.Oil, ElementState.Liquid, 1, 2, 0, 0, new Color32(65, 50, 40, 235));

            Define(ElementType.Sand, ElementState.Powder, 5, 1, 0, 0, new Color32(235, 200, 115, 255));
            Define(ElementType.Stone, ElementState.Powder, 6, 1, 0, 0, new Color32(125, 130, 135, 255));
            Define(ElementType.Snow, ElementState.Powder, 2, 1, 0, 0, new Color32(245, 250, 255, 255));

            Define(ElementType.Wood, ElementState.Solid, 0, 0, 0, 0, new Color32(135, 85, 45, 255));
            Define(ElementType.Ice, ElementState.Solid, 0, 0, 0, 0, new Color32(150, 225, 250, 225));
            Define(ElementType.Glass, ElementState.Solid, 0, 0, 0, 0, new Color32(200, 240, 250, 110));

            Define(ElementType.Fire, ElementState.Fire, 0, 3, 60, 120, new Color32(255, 175, 25, 255));
            Define(ElementType.Wall, ElementState.Wall, 0, 0, 0, 0, new Color32(65, 70, 75, 255));


            AddReaction(ElementType.Fire, ElementType.Gas, ElementType.Fire, ElementType.Fire, 0.8f);
            AddReaction(ElementType.Fire, ElementType.Water, ElementType.Fire, ElementType.Steam, 0.2f);
            AddReaction(ElementType.Fire, ElementType.Oil, ElementType.Fire, ElementType.Fire, 0.8f);
            AddReaction(ElementType.Fire, ElementType.Snow, ElementType.Fire, ElementType.Water, 0.6f);
            AddReaction(ElementType.Fire, ElementType.Wood, ElementType.Fire, ElementType.Gas, 0.4f);
            AddReaction(ElementType.Fire, ElementType.Ice, ElementType.Fire, ElementType.Water, 0.4f);

            AddReaction(ElementType.Lava, ElementType.Gas, ElementType.Lava, ElementType.Fire, 0.9f);
            AddReaction(ElementType.Lava, ElementType.Water, ElementType.Stone, ElementType.Steam, 0.8f);
            AddReaction(ElementType.Lava, ElementType.Oil, ElementType.Lava, ElementType.Fire, 0.9f);
            AddReaction(ElementType.Lava, ElementType.Sand, ElementType.Lava, ElementType.Glass, 0.2f);
            AddReaction(ElementType.Lava, ElementType.Stone, ElementType.Lava, ElementType.Lava, 0.05f);
            AddReaction(ElementType.Lava, ElementType.Snow, ElementType.Stone, ElementType.Steam, 0.9f);
            AddReaction(ElementType.Lava, ElementType.Wood, ElementType.Lava, ElementType.Fire, 0.9f);
            AddReaction(ElementType.Lava, ElementType.Ice, ElementType.Stone, ElementType.Steam, 0.9f);

        }

        /// <summary>
        /// 원소의 정의를 정의한다.
        /// </summary>
        /// <param name="type">원소의 종류</param>
        /// <param name="state">원소의 상태</param>
        /// <param name="density">원소의 밀도</param>
        /// <param name="dispersion">원소의 흩어짐</param>
        /// <param name="minLife">최소 수명시간</param>
        /// <param name="maxLife">최대 수명시간</param>
        private static void Define(ElementType type, ElementState state, int density, int dispersion, int minLife, int maxLife,Color32 color)
        {
            Infos[(int)type] = new ElementInfo
            {
                Type = type,
                State = state,
                Density = density,
                Dispersion = dispersion,
                MinLife = minLife,
                MaxLife = maxLife,
                Color = color
            };
        }

        /// <summary>
        /// 원소들의 접촉반응을 정의한다.
        /// </summary>
        /// <param name="a">주체 원소</param>
        /// <param name="b">대상 원소</param>
        /// <param name="aResult">반응후 주체의 결과원소</param>
        /// <param name="bResult">반응후 대상의 결과원소</param>
        /// <param name="change">접촉시 반응 확률</param>
        private static void AddReaction(ElementType a, ElementType b, ElementType aResult, ElementType bResult, float change)
        {
            Reactions[(int)a, (int)b] = new Reaction
            {
                Valid = true,
                Change = change,
                SelfResult = aResult,
                OtherResult = bResult
            };

            Reactions[(int)b, (int)a] = new Reaction
            {
                Valid = true,
                Change = change,
                SelfResult = bResult,
                OtherResult = aResult
            };
        }
    }
}