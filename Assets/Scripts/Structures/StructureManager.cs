using UnityEngine;

namespace PixelAlchemy
{
    /// <summary>
    /// 씬의 구조물들을 그리드에 연결하고, 시뮬레이션 틱과 스냅샷을 구조물 전체에 전달한다.
    /// 구조물은 목록에 들어 있는 순서대로 처리한다. 순서가 항상 같아야 결정론이 지켜진다.
    /// </summary>
    public class StructureManager : MonoBehaviour
    {
        [SerializeField, Tooltip("구조물 목록 (이 순서대로 처리한다)")] // TODO : 추후 자동 할당기능 (자동으로 찾을 때는 반드시 좌표순으로 정렬)
        private Structure[] structure;

        [SerializeField, Tooltip("구조물을 연결할 그리드 (비어 있으면 씬에서 자동으로 찾는다)")]
        private SandboxGrid grid;

        /// <summary>
        /// 인스펙터에서 그리드가 연결되지 않았으면 씬에서 찾아 연결한다.
        /// </summary>
        private void Awake()
        {
            if (grid == null)
            {
                grid = FindFirstObjectByType<SandboxGrid>();
            }
        }

        /// <summary>
        /// 구조물을 그리드에 연결해 몸통 칸을 채운다.
        /// SandboxGrid.Awake에서 그리드 배열이 만들어진 뒤라 안전하고, 실행(첫 스냅샷)보다 먼저 일어나므로
        /// 구조물 칸이 스냅샷에 포함되어 리셋한 뒤에도 남는다.
        /// </summary>
        private void Start()
        {
            if (structure == null) return;
            if (grid == null)
            {
                Debug.LogError("[StructureManager] SandboxGrid를 찾을 수 없어 구조물을 연결하지 못했습니다.", this);
                return;
            }

            foreach (Structure item in structure)
            {
                if (item != null)
                {
                    item.Bind(grid);
                }
            }
        }

        /// <summary>
        /// 모든 구조물을 목록 순서대로 한 틱 진행한다. SimulationClock이 그리드보다 먼저 호출한다.
        /// </summary>
        public void Tick()
        {
            if (structure == null) return;
            foreach (Structure item in structure)
            {
                if (item != null)
                {
                    item.SimulationTick();
                }
            }
        }

        /// <summary>
        /// 모든 구조물의 실행 상태를 저장한다. 실행을 시작할 때 그리드 스냅샷과 함께 호출된다.
        /// </summary>
        public void SaveState()
        {
            if (structure == null) return;
            foreach (Structure item in structure)
            {
                if (item != null)
                {
                    item.SaveState();
                }
            }
        }

        /// <summary>
        /// 모든 구조물의 실행 상태를 저장해 둔 값으로 되돌린다. 리셋할 때 그리드 복원과 함께 호출된다.
        /// </summary>
        public void RestoreState()
        {
            if (structure == null) return;
            foreach (Structure item in structure)
            {
                if (item != null)
                {
                    item.RestoreState();
                }
            }
        }
    }
}
