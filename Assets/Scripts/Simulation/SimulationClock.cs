using UnityEngine;

namespace PixelAlchemy
{
    /// <summary>
    /// 시뮬레이션의 시간을 담당한다. 고정된 틱 간격(누적기 패턴)으로 SandboxGrid.Tick을 호출하고,
    /// 실행, 정지, 한 틱 진행, 배속, 리셋(실행 직전 상태로 되돌리기)을 제공한다.
    /// 프레임 시간이 들쭉날쭉해도 시뮬레이션은 항상 같은 간격으로 진행되므로 결정론과 배속의 기반이 된다.
    /// </summary>
    public class SimulationClock : MonoBehaviour
    {
        [Header("연결 대상")]
        [SerializeField, Tooltip("틱을 진행할 그리드 (비어 있으면 씬에서 자동으로 찾는다)")]
        private SandboxGrid grid;
        [SerializeField, Tooltip("틱을 진행할 구조물 관리자 (비어 있으면 씬에서 자동으로 찾고, 없으면 구조물 없이 진행한다)")]
        private StructureManager structureManager;

        [Header("틱 설정")]
        [SerializeField, Min(1), Tooltip("1초에 진행할 틱 수")]
        private int ticksPerSecond = 60;
        [SerializeField, Min(0f), Tooltip("배속 (1이면 정상 속도, 0이면 틱이 진행되지 않음)")]
        private float simulationSpeed = 1f;
        [SerializeField, Min(1), Tooltip("한 프레임에 진행할 수 있는 최대 틱 수 (넘치면 밀린 시간을 버린다)")]
        private int maxTicksPerFrame = 16;
        [SerializeField, Tooltip("시작하자마자 실행할지 여부 (끄면 정지 상태에서 배치부터 시작)")]
        private bool playOnStart = false;

        [Header("디버그")]
        [SerializeField, Min(0), Tooltip("이 틱에 도달하면 그리드 해시를 콘솔에 출력한다 (0이면 끔). 리셋 후 다시 실행해 해시를 비교하면 결정론을 확인할 수 있다")]
        private int hashLogTick = 300;

        private float accumulator; // 아직 틱으로 처리하지 않은 누적 시간 (초)

        public bool IsRunning { get; private set; }      // 실행 중인지 여부 (배속과 별개라 정지했다 다시 실행해도 배속이 유지된다)
        public int TickCount { get; private set; }       // 실행을 시작한 뒤 진행한 틱 수 (리셋하면 0)
        public int TicksLastFrame { get; private set; }  // 직전 프레임에 진행한 틱 수 (측정, 디버그용)
        public float SimulationSpeed => simulationSpeed; // 현재 배속
        public int TicksPerSecond => ticksPerSecond;     // 1초당 틱 수

        /// <summary>
        /// 인스펙터에서 그리드나 구조물 관리자가 연결되지 않았으면 씬에서 찾아 연결한다.
        /// 구조물 관리자는 없어도 되므로(구조물이 없는 샌드박스), 찾지 못해도 에러로 보지 않는다.
        /// </summary>
        private void Awake()
        {
            if (grid == null)
            {
                grid = FindFirstObjectByType<SandboxGrid>();
            }
            if (structureManager == null)
            {
                structureManager = FindFirstObjectByType<StructureManager>();
            }
        }

        /// <summary>
        /// playOnStart가 켜져 있으면 바로 실행한다.
        /// </summary>
        private void Start()
        {
            if (playOnStart)
            {
                Play();
            }
        }

        /// <summary>
        /// 실행 중이면 누적기 패턴으로 이번 프레임에 진행할 틱 수를 정해 그만큼 Tick을 호출한다.
        /// 누적 시간이 틱 간격만큼 쌓일 때마다 한 틱씩 진행하고, 남은 시간은 다음 프레임으로 넘긴다.
        /// 한 프레임 최대 틱 수에 도달하면 밀린 시간을 버린다. 버리지 않으면 느려진 만큼 틱을 더 돌리려다
        /// 더 느려지는 악순환(spiral of death)이 생긴다.
        /// </summary>
        private void Update()
        {
            TicksLastFrame = 0;
            if (!IsRunning || grid == null || !ElementDatabase.IsInitialized) return;

            float tickInterval = 1f / ticksPerSecond;
            accumulator += Time.deltaTime * simulationSpeed;

            int ticks = 0;
            while (accumulator >= tickInterval && ticks < maxTicksPerFrame)
            {
                DoTick();
                accumulator -= tickInterval;
                ticks++;
            }

            if (ticks >= maxTicksPerFrame)
            {
                accumulator = 0f;
            }

            TicksLastFrame = ticks;
        }

        /// <summary>
        /// 실행한다. 처음 실행하는 경우(TickCount가 0)에는 현재 배치를 스냅샷으로 저장하고 그리드의 실행 상태를 초기화한다.
        /// </summary>
        public void Play()
        {
            if (IsRunning || grid == null) return;

            BeginRunIfNeeded();
            IsRunning = true;
        }

        /// <summary>
        /// 정지한다. 누적된 시간도 버려서, 다시 실행했을 때 밀린 틱이 한꺼번에 돌지 않게 한다.
        /// </summary>
        public void Pause()
        {
            IsRunning = false;
            accumulator = 0f;
        }

        /// <summary>
        /// 실행 중이면 정지하고, 정지 중이면 실행한다.
        /// </summary>
        public void TogglePlay()
        {
            if (IsRunning) Pause();
            else Play();
        }

        /// <summary>
        /// 정지 상태에서 한 틱만 진행한다. 동작을 한 단계씩 확인할 때 쓴다.
        /// 실행 중에는 무시한다.
        /// </summary>
        public void StepOnce()
        {
            if (IsRunning || grid == null || !ElementDatabase.IsInitialized) return;

            BeginRunIfNeeded();
            DoTick();
        }

        /// <summary>
        /// 배속을 바꾼다. 음수는 0으로 보정한다.
        /// </summary>
        /// <param name="speed">새 배속 (1이면 정상 속도)</param>
        public void SetSpeed(float speed)
        {
            simulationSpeed = Mathf.Max(0f, speed);
        }

        /// <summary>
        /// 실행 직전 상태로 되돌린다.
        /// 정지한 뒤 그리드와 구조물을 스냅샷으로 복원하고, 난수와 순회 방향, 틱 수를 처음 상태로 되돌린다.
        /// 구조물 상태(공급기 쿨타임, 납품 개수 등)까지 되돌려야 다시 실행했을 때 처음 실행과 같은 결과가 나온다.
        /// </summary>
        public void ResetToSnapshot()
        {
            if (grid == null) return;

            Pause();
            if (grid.RestoreSnapshot())
            {
                if (structureManager != null)
                {
                    structureManager.RestoreState();
                }
                grid.ResetRunState();
            }
            TickCount = 0;
        }

        /// <summary>
        /// 아직 실행을 시작하지 않은 상태(TickCount가 0)면 실행 시작 준비를 한다.
        /// 현재 배치(그리드와 구조물 상태)를 스냅샷으로 저장하고, 난수와 순회 방향을 처음 상태로 되돌린다.
        /// 배치하면서 난수를 썼더라도(불의 수명 등) 실행은 항상 같은 난수 상태에서 시작된다.
        /// </summary>
        private void BeginRunIfNeeded()
        {
            if (TickCount != 0) return;

            grid.SaveSnapshot();
            if (structureManager != null)
            {
                structureManager.SaveState();
            }
            grid.ResetRunState();
        }

        /// <summary>
        /// 시뮬레이션을 한 틱 진행하고 틱 수를 센다. 지정한 틱에 도달하면 결정론 확인용 해시를 출력한다.
        /// 순서는 항상 구조물 → 그리드로 고정한다.
        /// 구조물이 먼저 원소를 만들거나 지워야, 공급기가 만든 원소가 같은 틱의 그리드 진행에서 바로 움직인다.
        /// (반대 순서면 새로 만든 원소가 한 틱 동안 공중에 멈춰 있다)
        /// </summary>
        private void DoTick()
        {
            if (structureManager != null)
            {
                structureManager.Tick();
            }
            grid.Tick();
            TickCount++;

            if (hashLogTick > 0 && TickCount == hashLogTick)
            {
                Debug.Log($"[SimulationClock] {TickCount}틱 그리드 해시: {grid.ComputeStateHash():X8}");
            }
        }
    }
}
