using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelAlchemy
{
    /// <summary>
    /// 원소 간 반응 목록을 인스펙터에서 작성하기 위한 ScriptableObject이다.
    /// 한 항목은 한 방향만 적으면 되고, ElementDatabase가 반대 방향을 자동으로 등록한다.
    /// </summary>
    [CreateAssetMenu(menuName = "PixelAlchemy/Reaction Table", fileName = "ReactionTable")]
    public class ReactionTable : ScriptableObject
    {
        /// <summary>
        /// 반응 한 건을 나타내는 항목이다. A와 B가 닿으면 Chance 확률로 각각 AResult, BResult로 바뀐다.
        /// </summary>
        [Serializable]
        public struct Entry
        {
            [Tooltip("주체 원소")]
            public ElementType A;
            [Tooltip("대상 원소")]
            public ElementType B;
            [Tooltip("반응 후 A가 바뀌는 원소")]
            public ElementType AResult;
            [Tooltip("반응 후 B가 바뀌는 원소")]
            public ElementType BResult;
            [Range(0f, 1f), Tooltip("접촉 1회당 반응 확률")]
            public float Chance;
        }

        [SerializeField, Tooltip("반응 목록 (한 방향만 적으면 반대 방향은 자동으로 등록된다)")]
        private List<Entry> entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => entries; // 외부에서는 읽기만 가능하도록 노출
    }
}
