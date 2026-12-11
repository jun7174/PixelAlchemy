using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelAlchemy
{
    /// <summary>
    /// 원소의 종류를 나열한 열거형이다.
    /// 값이 ElementDatabase 배열의 인덱스로 쓰이므로 0부터 빈틈없이 이어져야 한다.
    /// </summary>
    public enum ElementType : byte
    {
        Empty,  // 빈 공간 (반드시 0이어야 default(Cell)이 빈 칸이 된다)
        Steam,  // 수증기
        Gas,    // 가스
        Water,  // 물
        Lava,   // 용암
        Oil,    // 기름
        Sand,   // 모래
        Stone,  // 돌
        Snow,   // 눈
        Wood,   // 나무
        Ice,    // 얼음
        Glass,  // 유리
        Fire,   // 불
        Wall,   // 벽
        Structure   //구조물
    }

    /// <summary>
    /// 원소의 상태를 나열한 열거형이다.
    /// 상태가 이동 규칙(알고리즘)을 결정하고, 같은 상태 안의 차이는 ElementInfo의 수치로 표현한다.
    /// </summary>
    public enum ElementState : byte
    {
        None,   // 빈 공간 전용
        Wall,   // 벽 (움직이지 않고 반응하지 않음)
        Gas,    // 기체 (위로 떠오르며 퍼짐)
        Liquid, // 액체 (아래로 떨어지고 좌우로 퍼짐)
        Solid,  // 고체 (움직이지 않지만 반응은 함)
        Powder, // 가루 (아래와 대각선 아래로 떨어짐)
        Fire    // 불 (수명이 있고 위로 일렁임)
    }

    /// <summary>
    /// 원소 종류마다 하나씩만 존재하는 정적 데이터이다. (플라이웨이트의 공유 데이터)
    /// 셀에는 저장하지 않고, 셀의 Type을 인덱스로 ElementDatabase에서 조회한다.
    /// </summary>
    public struct ElementInfo
    {
        public ElementType Type;    // 원소 종류
        public ElementState State;  // 원소 상태 (이동 규칙 결정)
        public int Density;         // 밀도 (클수록 무거워 아래로 가라앉는다)
        public int Dispersion;      // 흩어짐 (한 틱에 좌우로 이동할 수 있는 최대 칸 수)
        public int MinLife;         // 생성 시 부여되는 수명의 최솟값 (틱 단위, 0이면 수명 없음)
        public int MaxLife;         // 생성 시 부여되는 수명의 최댓값 (틱 단위, 0이면 수명 없음)
        public int Gravity;         // 낙하 가속도 (고정소수점, 매 틱 낙하 속도에 더해지는 값, 1/FallSpeedScale 칸/틱 단위)
        public int MaxFallSpeed;    // 최대 낙하 속도 (고정소수점, 1/FallSpeedScale 칸/틱 단위, Cell.FallSpeed에 들어가므로 0~255)
        public Color32 Color;       // 픽셀 색상
    }

    /// <summary>
    /// 원소 A(주체)가 원소 B(대상)와 접촉했을 때의 반응이다. Reactions[A, B]에 저장된다.
    /// </summary>
    public struct Reaction
    {
        public bool Valid;              // 반응이 정의되어 있는지 여부
        public float Chance;            // 접촉 1회당 반응 확률 (0~1)
        public ElementType SelfResult;  // 반응 후 A가 바뀌는 원소
        public ElementType OtherResult; // 반응 후 B가 바뀌는 원소
    }

    /// <summary>
    /// 시뮬레이션이 런타임에 읽는 원소 데이터 저장소이다.
    /// 데이터 작성은 ScriptableObject로 하고, 게임 시작 시 Initialize에서 struct 배열로 변환한다.
    /// 시뮬레이션 코드는 SO를 직접 참조하지 않고 이 배열만 읽는다.
    /// </summary>
    public static class ElementDatabase
    {
        // 낙하 속도의 고정소수점 단위. 16이면 1칸/틱 = 16이고, 1/16칸 단위까지 표현한다.
        // float 대신 정수를 써서 플랫폼과 상관없이 같은 결과를 낸다(결정론). Cell.FallSpeed가 byte라 최대 255/16 = 약 15.9칸/틱.
        public const int FallSpeedScale = 16;

        public static readonly int Count = Enum.GetValues(typeof(ElementType)).Length; // 원소 종류 수
        public static readonly ElementInfo[] Infos = new ElementInfo[Count];              // 원소별 정적 데이터 (인덱스 = ElementType)
        public static readonly Reaction[,] Reactions = new Reaction[Count, Count];        // 반응 표 [주체, 대상]

        public static bool IsInitialized { get; private set; } // 초기화 성공 여부 (실패 시 시뮬레이션을 돌리지 않는다)

        /// <summary>
        /// SO로 작성된 원소 정의와 반응 표를 struct 배열로 변환해 저장한다.
        /// 누락되거나 중복된 원소가 있으면 에러 로그를 남기고 실패를 반환한다.
        /// </summary>
        /// <param name="definitions">원소 정의 SO 목록 (Empty를 제외한 모든 원소가 하나씩 있어야 한다)</param>
        /// <param name="reactionTable">반응 표 SO (없으면 반응 없이 진행한다)</param>
        /// <returns>모든 원소가 올바르게 정의되었으면 true</returns>
        public static bool Initialize(IReadOnlyList<ElementDefinition> definitions, ReactionTable reactionTable)
        {
            // 도메인 리로드를 끈 환경에서는 정적 데이터가 이전 플레이의 값을 유지하므로 먼저 비운다
            Clear();

            bool isValid = true;
            bool[] isDefined = new bool[Count];

            DefineEmpty();
            isDefined[(int)ElementType.Empty] = true;
            DefineStructure();
            isDefined[(int)ElementType.Structure] = true;

            if (definitions == null)
            {
                Debug.LogError("[ElementDatabase] 원소 정의 목록이 비어 있습니다.");
                return false;
            }

            for (int i = 0; i < definitions.Count; i++)
            {
                ElementDefinition definition = definitions[i];
                if (definition == null)
                {
                    Debug.LogError($"[ElementDatabase] 원소 정의 목록의 {i}번 항목이 비어 있습니다.");
                    isValid = false;
                    continue;
                }

                if (definition.Type == ElementType.Empty)
                {
                    Debug.LogWarning($"[ElementDatabase] Empty는 코드에서 자동으로 정의되므로 '{definition.name}'은(는) 무시합니다.");
                    continue;
                }

                int index = (int)definition.Type;
                if (isDefined[index])
                {
                    Debug.LogError($"[ElementDatabase] {definition.Type}이(가) 중복 정의되었습니다. ('{definition.name}')");
                    isValid = false;
                    continue;
                }

                Infos[index] = definition.ToInfo();
                isDefined[index] = true;
            }

            for (int i = 0; i < Count; i++)
            {
                if (!isDefined[i])
                {
                    Debug.LogError($"[ElementDatabase] {(ElementType)i}의 정의가 없습니다.");
                    isValid = false;
                }
            }

            if (reactionTable != null)
            {
                IReadOnlyList<ReactionTable.Entry> entries = reactionTable.Entries;
                for (int i = 0; i < entries.Count; i++)
                {
                    ReactionTable.Entry entry = entries[i];
                    AddReaction(entry.A, entry.B, entry.AResult, entry.BResult, entry.Chance);
                }
            }
            else
            {
                Debug.LogWarning("[ElementDatabase] 반응 표가 없습니다. 원소 간 반응이 일어나지 않습니다.");
            }

            IsInitialized = isValid;
            return isValid;
        }

        /// <summary>
        /// 원소 종류의 정적 데이터를 복사 없이 읽기 전용 참조로 반환한다.
        /// </summary>
        /// <param name="type">조회할 원소 종류</param>
        /// <returns>Infos 배열 원소에 대한 읽기 전용 참조</returns>
        public static ref readonly ElementInfo GetInfo(ElementType type)
        {
            return ref Infos[(int)type];
        }

        /// <summary>
        /// 주체 원소가 대상 원소와 닿았을 때의 반응을 복사 없이 읽기 전용 참조로 반환한다.
        /// </summary>
        /// <param name="self">주체 원소</param>
        /// <param name="other">대상 원소</param>
        /// <returns>Reactions 표 원소에 대한 읽기 전용 참조 (Valid가 false면 반응 없음)</returns>
        public static ref readonly Reaction GetReaction(ElementType self, ElementType other)
        {
            return ref Reactions[(int)self, (int)other];
        }

        /// <summary>
        /// 원소 데이터와 반응 표를 모두 기본값으로 비우고 초기화 상태를 해제한다.
        /// </summary>
        private static void Clear()
        {
            Array.Clear(Infos, 0, Infos.Length);
            Array.Clear(Reactions, 0, Reactions.Length);
            IsInitialized = false;
        }

        /// <summary>
        /// 빈 공간(Empty)의 정적 데이터를 코드에서 직접 정의한다.
        /// Empty는 조절할 수치가 없으므로 SO 없이 항상 같은 값을 쓴다.
        /// </summary>
        private static void DefineEmpty()
        {
            Infos[(int)ElementType.Empty] = new ElementInfo
            {
                Type = ElementType.Empty,
                State = ElementState.None,
                Color = new Color32(0, 0, 0, 0)
            };
        }

        private static void DefineStructure()
        {
            Infos[(int)ElementType.Structure] = new ElementInfo
            {
                Type = ElementType.Structure,
                State = ElementState.Wall,
                Color = new Color32(130, 225, 160, 255)
            };
        }

        /// <summary>
        /// 두 원소의 반응을 양방향으로 등록한다.
        /// [A, B]에는 A 기준 결과를, [B, A]에는 B 기준으로 뒤집은 결과를 저장해 어느 쪽에서 조회해도 같은 반응이 된다.
        /// </summary>
        /// <param name="a">주체 원소</param>
        /// <param name="b">대상 원소</param>
        /// <param name="aResult">반응 후 주체가 바뀌는 원소</param>
        /// <param name="bResult">반응 후 대상이 바뀌는 원소</param>
        /// <param name="chance">접촉 1회당 반응 확률 (0~1)</param>
        private static void AddReaction(ElementType a, ElementType b, ElementType aResult, ElementType bResult, float chance)
        {
            if (Reactions[(int)a, (int)b].Valid)
            {
                Debug.LogWarning($"[ElementDatabase] {a}-{b} 반응이 중복 정의되어 나중 항목으로 덮어씁니다.");
            }

            Reactions[(int)a, (int)b] = new Reaction
            {
                Valid = true,
                Chance = chance,
                SelfResult = aResult,
                OtherResult = bResult
            };

            // 같은 원소끼리의 반응은 표에서 칸이 하나뿐이므로 뒤집어서 다시 쓰지 않는다
            if (a == b) return;

            Reactions[(int)b, (int)a] = new Reaction
            {
                Valid = true,
                Chance = chance,
                SelfResult = bResult,
                OtherResult = aResult
            };
        }
    }
}
