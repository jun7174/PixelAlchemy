using System.Collections.Generic;
using UnityEngine;

namespace PixelAlchemy
{
    /// <summary>
    /// 씬이 시작될 때 원소 SO들을 ElementDatabase에 넘겨 런타임 배열을 만든다.
    /// 다른 스크립트가 원소 데이터를 읽기 전에 실행되도록 실행 순서를 앞당긴다.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class ElementDatabaseInitializer : MonoBehaviour
    {
        [SerializeField, Tooltip("Empty를 제외한 모든 원소 정의 (원소마다 하나씩)")]
        private List<ElementDefinition> elementDefinitions = new List<ElementDefinition>();
        [SerializeField, Tooltip("원소 간 반응 표")]
        private ReactionTable reactionTable;

        /// <summary>
        /// 다른 컴포넌트의 Awake보다 먼저 호출되어 ElementDatabase를 초기화한다.
        /// 실패하면 ElementDatabase.IsInitialized가 false로 남아 시뮬레이션이 실행되지 않는다.
        /// </summary>
        private void Awake()
        {
            bool isSuccess = ElementDatabase.Initialize(elementDefinitions, reactionTable);
            if (!isSuccess)
            {
                Debug.LogError("[ElementDatabaseInitializer] 원소 데이터 초기화에 실패했습니다. 위의 에러 로그를 확인하세요.");
            }
        }
    }
}
