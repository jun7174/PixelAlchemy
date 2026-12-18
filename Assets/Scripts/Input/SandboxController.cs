using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelAlchemy
{
    /// <summary>
    /// 플레이어 입력을 받아 그리드와 시뮬레이션 시계에 전달한다.
    /// 마우스로 원소를 그리고, 키보드로 실행, 정지, 한 틱 진행, 리셋, 배속, 브러시 원소를 조작한다.
    /// 같은 프레임에서 시뮬레이션 틱보다 먼저 입력이 처리되도록 실행 순서를 앞당긴다.
    ///
    /// 단축키: Space 실행/정지, N 한 틱 진행(정지 중), R 리셋, 1~4 배속,
    ///         Q/E 이전/다음 원소, 마우스 휠 브러시 반지름
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class SandboxController : MonoBehaviour
    {
        // 브러시 반지름 범위 (인스펙터 슬라이더와 마우스 휠이 같은 범위를 쓴다)
        private const int MinBrushRadius = 1;
        private const int MaxBrushRadius = 20;

        [Header("연결 대상")]
        [SerializeField, Tooltip("원소를 그릴 그리드 (비어 있으면 씬에서 자동으로 찾는다)")]
        private SandboxGrid grid;
        [SerializeField, Tooltip("실행, 정지, 배속을 조작할 시계 (비어 있으면 씬에서 자동으로 찾는다)")]
        private SimulationClock clock;

        [Header("브러시 설정")]
        [SerializeField, Tooltip("좌클릭으로 그릴 원소")]
        private ElementType selectedElement = ElementType.Sand;
        [SerializeField, Range(MinBrushRadius, MaxBrushRadius), Tooltip("브러시 반지름 (칸, 플레이 중에는 마우스 휠로 조절)")]
        private int brushRadius = 5;

        [Header("배속 설정")]
        [SerializeField, Tooltip("숫자 키 1부터 차례로 대응하는 배속 (최대 9개)")]
        private float[] speedPresets = { 1f, 2f, 4f, 8f };

        [Header("디버그")]
        [SerializeField, Tooltip("화면 왼쪽 위에 시뮬레이션 상태를 표시한다")]
        private bool showDebugHud = true;

        /// <summary>
        /// 인스펙터에서 연결되지 않은 대상을 씬에서 찾아 연결한다.
        /// </summary>
        private void Awake()
        {
            if (grid == null)
            {
                grid = FindFirstObjectByType<SandboxGrid>();
            }
            if (clock == null)
            {
                clock = FindFirstObjectByType<SimulationClock>();
            }
        }

        /// <summary>
        /// 매 프레임 키보드와 마우스 입력을 처리한다. 원소 데이터가 초기화되지 않았으면 아무것도 하지 않는다.
        /// </summary>
        private void Update()
        {
            if (!ElementDatabase.IsInitialized || grid == null) return;

            HandleKeyboard();
            HandleBrushSettings();
            HandlePaint();
        }

        /// <summary>
        /// 브러시 설정 입력을 처리한다. Q/E로 그릴 원소를 바꾸고, 마우스 휠로 반지름을 조절한다.
        /// 그리기(HandlePaint)보다 먼저 호출해, 같은 프레임에 바꾼 설정으로 바로 그려지게 한다.
        /// </summary>
        private void HandleBrushSettings()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.qKey.wasPressedThisFrame)
                {
                    CycleSelectedElement(-1);
                }
                if (keyboard.eKey.wasPressedThisFrame)
                {
                    CycleSelectedElement(1);
                }
            }

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                // 휠 한 칸의 값은 플랫폼마다 다르므로(예: 120 또는 1) 크기가 아니라 방향만 쓴다
                float scrollY = mouse.scroll.ReadValue().y;
                if (scrollY > 0f)
                {
                    brushRadius = Mathf.Min(brushRadius + 1, MaxBrushRadius);
                }
                else if (scrollY < 0f)
                {
                    brushRadius = Mathf.Max(brushRadius - 1, MinBrushRadius);
                }
            }
        }

        /// <summary>
        /// 그릴 원소를 ElementType 순서에서 한 칸 앞(-1) 또는 뒤(+1)로 바꾼다.
        /// 끝에 닿으면 반대쪽 끝으로 돌아가고(순환), 브러시로 그릴 수 없는 원소는 건너뛴다.
        /// </summary>
        /// <param name="direction">-1이면 이전 원소, +1이면 다음 원소</param>
        private void CycleSelectedElement(int direction)
        {
            int count = ElementDatabase.Count;
            if (count <= 2) return;

            int index = (int)selectedElement;
            do
            {
                // 음수가 되지 않도록 count를 더한 뒤 나머지를 구한다
                index = (index + direction + count) % count;
            }
            while (!IsPaintable((ElementType)index));

            selectedElement = (ElementType)index;
        }

        /// <summary>
        /// 브러시로 그릴 수 있는 원소인지 확인한다.
        /// Empty는 지우기(우클릭)가 담당하고, Structure는 구조물(Structure 컴포넌트)만 만들 수 있으므로 제외한다.
        /// </summary>
        /// <param name="type">확인할 원소</param>
        /// <returns>브러시로 그릴 수 있으면 true</returns>
        private static bool IsPaintable(ElementType type)
        {
            return type != ElementType.Empty && type != ElementType.Structure;
        }

        /// <summary>
        /// 키보드 입력으로 시뮬레이션 시계를 조작한다.
        /// </summary>
        private void HandleKeyboard()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || clock == null) return;

            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                clock.TogglePlay();
            }
            if (keyboard.nKey.wasPressedThisFrame)
            {
                clock.StepOnce();
            }
            if (keyboard.rKey.wasPressedThisFrame)
            {
                clock.ResetToSnapshot();
            }

            // 숫자 키 1~9를 배속 목록에 차례로 대응시킨다
            int presetCount = Mathf.Min(speedPresets.Length, 9);
            for (int i = 0; i < presetCount; i++)
            {
                Key key = (Key)((int)Key.Digit1 + i);
                if (keyboard[key].wasPressedThisFrame)
                {
                    clock.SetSpeed(speedPresets[i]);
                }
            }
        }

        /// <summary>
        /// 마우스 입력으로 원소를 그린다. 좌클릭이면 선택한 원소를, 우클릭이면 Empty(지우기)를 그린다.
        /// </summary>
        private void HandlePaint()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            bool isLeftPressed = mouse.leftButton.isPressed;
            bool isRightPressed = mouse.rightButton.isPressed;
            if (!isLeftPressed && !isRightPressed) return;

            Vector2 screenPos = mouse.position.ReadValue();
            if (!TryScreenToGrid(screenPos, out int centerX, out int centerY)) return;

            ElementType paintType = isRightPressed ? ElementType.Empty : selectedElement;
            grid.Paint(centerX, centerY, brushRadius, paintType);
        }

        /// <summary>
        /// 화면 좌표를 그리드 좌표로 변환한다.
        /// 화면 좌표 -> 월드 좌표 -> 스프라이트 로컬 좌표 -> 0~1 정규화 -> 칸 좌표 순서로 변환한다.
        /// </summary>
        /// <param name="screenPos">마우스의 화면 좌표</param>
        /// <param name="gridX">변환된 가로 칸 좌표 (범위 밖일 수 있음)</param>
        /// <param name="gridY">변환된 세로 칸 좌표 (범위 밖일 수 있음)</param>
        /// <returns>카메라와 스프라이트가 준비되어 변환에 성공하면 true</returns>
        private bool TryScreenToGrid(Vector2 screenPos, out int gridX, out int gridY)
        {
            gridX = 0;
            gridY = 0;

            Camera cam = Camera.main;
            SpriteRenderer targetRenderer = grid.TargetRenderer;
            if (cam == null || targetRenderer == null || targetRenderer.sprite == null) return false;

            Vector3 worldPos = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, 0f));
            Vector3 localPos = targetRenderer.transform.InverseTransformPoint(worldPos);
            Bounds bounds = targetRenderer.sprite.bounds;

            float normX = (localPos.x - bounds.min.x) / bounds.size.x;
            float normY = (localPos.y - bounds.min.y) / bounds.size.y;

            gridX = Mathf.FloorToInt(normX * grid.Width);
            gridY = Mathf.FloorToInt(normY * grid.Height);
            return true;
        }

        /// <summary>
        /// 화면 왼쪽 위에 시뮬레이션 상태와 단축키를 표시한다. 디버그용 IMGUI이며 실제 UI는 퍼즐 단계에서 만든다.
        /// </summary>
        private void OnGUI()
        {
            if (!showDebugHud || clock == null) return;

            string state = clock.IsRunning ? "실행 중" : "정지";
            string text =
                $"상태: {state}  (Space 실행/정지, N 한 틱, R 리셋)\n" +
                $"배속: x{clock.SimulationSpeed}  (숫자 키 1~{Mathf.Min(speedPresets.Length, 9)})\n" +
                $"틱: {clock.TickCount}  (직전 프레임 {clock.TicksLastFrame}틱, 초당 {clock.TicksPerSecond}틱)\n" +
                $"브러시: {selectedElement}, 반지름 {brushRadius}  (Q/E 원소, 휠 반지름, 우클릭 지우기)";

            GUI.Box(new Rect(10, 10, 460, 80), GUIContent.none);
            GUI.Label(new Rect(18, 14, 450, 76), text);
        }
    }
}
