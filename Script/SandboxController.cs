using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PixelSandbox
{
    // 씬에 배치하는 진입점.
    // 빈 게임오브젝트에 붙이고 플레이하면 SpriteRenderer에 시뮬레이션 화면이 그려진다.
    //
    // 조작
    // - 숫자 1~9 : 원소 선택 (1 돌, 2 모래, 3 물, 4 기름, 5 나무, 6 불, 7 연기, 8 수증기, 9 용암)
    // - 마우스 왼쪽 : 칠하기 / 오른쪽 : 지우기 / 휠 : 브러시 크기
    // - Space : 일시정지, 일시정지 중 N : 한 틱 진행
    // - C : 전체 지우기
    //
    // 카메라는 Orthographic, 위치 (0, 0, -10)을 기준으로 했다.
    // 기본값 256x144, PPU 16이면 월드 크기 16x9이므로 카메라 Size 4.5에 딱 맞는다.
    [RequireComponent(typeof(SpriteRenderer))]
    public class SandboxController : MonoBehaviour
    {
        [Header("월드 크기")]
        [SerializeField] private int width = 256;
        [SerializeField] private int height = 144;
        [SerializeField] private float pixelsPerUnit = 16f;

        [Header("시뮬레이션")]
        [Tooltip("초당 시뮬레이션 틱 수. 프레임레이트와 무관하게 일정한 속도를 유지한다")]
        [SerializeField] private int ticksPerSecond = 60;
        [Tooltip("한 프레임에 최대 몇 틱까지 따라잡을지. 렉이 걸렸을 때 계속 밀리는 현상을 막는다")]
        [SerializeField] private int maxTicksPerFrame = 4;
        [SerializeField] private uint randomSeed = 12345u;

        [Header("브러시")]
        [SerializeField] private ElementType selectedElement = ElementType.Sand;
        [SerializeField] private int brushRadius = 3;
        [SerializeField] private int maxBrushRadius = 20;

        [Header("표시")]
        [SerializeField] private Color32 backgroundColor = new Color32(20, 20, 28, 255);
        [SerializeField] private bool showDebugInfo = true;

        private SandboxGrid _grid;
        private SandboxView _view;
        private SpriteRenderer _spriteRenderer;
        private Sprite _sprite;
        private Camera _camera;

        private float _accumulator;
        private bool _paused;
        private bool _needsRedraw;

        // 빠르게 드래그해도 선이 끊기지 않도록 이전 프레임 칠한 위치를 기억한다
        private bool _hasLastPaintCell;
        private Vector2Int _lastPaintCell;

        // 측정값 (지수 이동 평균으로 흔들림을 줄인다)
        private readonly Stopwatch _stopwatch = new Stopwatch();
        private double _stepMsAverage;
        private double _drawMsAverage;
        private float _fpsAverage;

        public SandboxGrid Grid => _grid;

        private void Awake()
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
            _camera = Camera.main;

            _grid = new SandboxGrid(width, height, randomSeed);
            _view = new SandboxView(_grid, backgroundColor);

            _sprite = Sprite.Create(
                _view.Texture,
                new Rect(0f, 0f, width, height),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit);
            _spriteRenderer.sprite = _sprite;

            BuildTestScene();
            _view.Redraw();
        }

        private void OnDestroy()
        {
            if (_sprite != null)
            {
                Destroy(_sprite);
            }

            if (_view != null && _view.Texture != null)
            {
                Destroy(_view.Texture);
            }
        }

        private void Update()
        {
            HandleInput();

            int ticksThisFrame = 0;

            if (!_paused)
            {
                _accumulator += Time.deltaTime;
                float tickInterval = 1f / Mathf.Max(1, ticksPerSecond);

                while (_accumulator >= tickInterval && ticksThisFrame < maxTicksPerFrame)
                {
                    RunStepMeasured();
                    _accumulator -= tickInterval;
                    ticksThisFrame++;
                }

                // 최대 틱 수만큼 돌았는데도 시간이 남았다면 버린다 (따라잡기 포기)
                if (ticksThisFrame >= maxTicksPerFrame)
                {
                    _accumulator = 0f;
                }
            }

            if (ticksThisFrame > 0 || _needsRedraw)
            {
                _stopwatch.Restart();
                _view.Redraw();
                _stopwatch.Stop();
                _drawMsAverage = Smooth(_drawMsAverage, _stopwatch.Elapsed.TotalMilliseconds);
                _needsRedraw = false;
            }

            _fpsAverage = (float)Smooth(_fpsAverage, 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f));
        }

        private void RunStepMeasured()
        {
            _stopwatch.Restart();
            _grid.Step();
            _stopwatch.Stop();
            _stepMsAverage = Smooth(_stepMsAverage, _stopwatch.Elapsed.TotalMilliseconds);
        }

        private static double Smooth(double average, double sample)
        {
            return average * 0.9 + sample * 0.1;
        }

        // ------------------------------------------------------------------
        // 입력
        // ------------------------------------------------------------------

        private void HandleInput()
        {
            int number = GetPressedNumberKey();
            if (number >= 1 && number < ElementDatabase.Count)
            {
                selectedElement = (ElementType)number;
            }

            float scroll = GetScrollDelta();
            if (scroll != 0f)
            {
                brushRadius = Mathf.Clamp(brushRadius + (int)Mathf.Sign(scroll), 0, maxBrushRadius);
            }

            if (WasPausePressed())
            {
                _paused = !_paused;
            }

            if (_paused && WasStepPressed())
            {
                RunStepMeasured();
                _needsRedraw = true;
            }

            if (WasClearPressed())
            {
                _grid.Clear();
                _needsRedraw = true;
            }

            bool paint = IsPaintHeld();
            bool erase = IsEraseHeld();

            if (!paint && !erase)
            {
                _hasLastPaintCell = false;
                return;
            }

            if (!TryGetMouseCell(out Vector2Int cell))
            {
                _hasLastPaintCell = false;
                return;
            }

            ElementType element = erase ? ElementType.Empty : selectedElement;
            Vector2Int from = _hasLastPaintCell ? _lastPaintCell : cell;
            PaintLine(from, cell, element);

            _lastPaintCell = cell;
            _hasLastPaintCell = true;
            _needsRedraw = true;
        }

        // 두 칸 사이를 일정 간격으로 이어서 칠한다
        private void PaintLine(Vector2Int from, Vector2Int to, ElementType element)
        {
            int steps = Mathf.Max(Mathf.Abs(to.x - from.x), Mathf.Abs(to.y - from.y));
            bool overwrite = element == ElementType.Empty;

            for (int s = 0; s <= steps; s++)
            {
                float t = steps == 0 ? 0f : s / (float)steps;
                int x = Mathf.RoundToInt(Mathf.Lerp(from.x, to.x, t));
                int y = Mathf.RoundToInt(Mathf.Lerp(from.y, to.y, t));
                _grid.PaintCircle(x, y, brushRadius, element, overwrite);
            }
        }

        // 마우스 화면 좌표 -> 월드 좌표 -> 스프라이트 로컬 좌표 -> 격자 좌표
        private bool TryGetMouseCell(out Vector2Int cell)
        {
            cell = default;
            if (_camera == null)
            {
                return false;
            }

            Vector2 screen = GetPointerScreenPosition();
            Vector3 world = _camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
            Vector3 local = transform.InverseTransformPoint(world);

            // 스프라이트 피벗이 중앙이므로 절반만큼 더해 왼쪽 아래를 (0, 0)으로 맞춘다
            int x = Mathf.FloorToInt(local.x * pixelsPerUnit + width * 0.5f);
            int y = Mathf.FloorToInt(local.y * pixelsPerUnit + height * 0.5f);

            cell = new Vector2Int(x, y);
            return _grid.InBounds(x, y);
        }

#if ENABLE_INPUT_SYSTEM
        private static bool IsPaintHeld() => Mouse.current != null && Mouse.current.leftButton.isPressed;
        private static bool IsEraseHeld() => Mouse.current != null && Mouse.current.rightButton.isPressed;
        private static Vector2 GetPointerScreenPosition() => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        private static float GetScrollDelta() => Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
        private static bool WasPausePressed() => Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
        private static bool WasStepPressed() => Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame;
        private static bool WasClearPressed() => Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame;

        private static int GetPressedNumberKey()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return -1;
            }

            // Key.Digit1 ~ Key.Digit9는 enum 값이 연속되어 있다
            for (int n = 0; n < 9; n++)
            {
                if (keyboard[(Key)((int)Key.Digit1 + n)].wasPressedThisFrame)
                {
                    return n + 1;
                }
            }

            return -1;
        }
#else
        private static bool IsPaintHeld() => Input.GetMouseButton(0);
        private static bool IsEraseHeld() => Input.GetMouseButton(1);
        private static Vector2 GetPointerScreenPosition() => Input.mousePosition;
        private static float GetScrollDelta() => Input.mouseScrollDelta.y;
        private static bool WasPausePressed() => Input.GetKeyDown(KeyCode.Space);
        private static bool WasStepPressed() => Input.GetKeyDown(KeyCode.N);
        private static bool WasClearPressed() => Input.GetKeyDown(KeyCode.C);

        private static int GetPressedNumberKey()
        {
            for (int n = 0; n < 9; n++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + n))
                {
                    return n + 1;
                }
            }

            return -1;
        }
#endif

        // ------------------------------------------------------------------
        // 테스트용 초기 장면
        // ------------------------------------------------------------------

        // 반응을 바로 확인할 수 있도록 바닥, 물웅덩이, 나무 기둥, 기름을 깔아 둔다
        private void BuildTestScene()
        {
            // 바닥
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < 4; y++)
                {
                    _grid.SetCell(x, y, ElementType.Stone);
                }
            }

            // 왼쪽 물웅덩이 벽
            int poolLeft = width / 8;
            int poolRight = width / 3;
            for (int y = 4; y < 30; y++)
            {
                _grid.SetCell(poolLeft, y, ElementType.Stone);
                _grid.SetCell(poolRight, y, ElementType.Stone);
            }

            for (int x = poolLeft + 1; x < poolRight; x++)
            {
                for (int y = 4; y < 20; y++)
                {
                    _grid.SetCell(x, y, ElementType.Water);
                }
            }

            // 오른쪽 나무 기둥과 기름
            int woodX = width * 2 / 3;
            for (int x = woodX; x < woodX + 6; x++)
            {
                for (int y = 4; y < 50; y++)
                {
                    _grid.SetCell(x, y, ElementType.Wood);
                }
            }

            for (int x = woodX + 10; x < woodX + 40 && x < width; x++)
            {
                for (int y = 4; y < 8; y++)
                {
                    _grid.SetCell(x, y, ElementType.Oil);
                }
            }
        }

        // ------------------------------------------------------------------
        // 디버그 표시
        // ------------------------------------------------------------------

        private void OnGUI()
        {
            if (!showDebugInfo || _grid == null)
            {
                return;
            }

            string text =
                $"선택 원소 : {selectedElement} (브러시 {brushRadius})\n" +
                $"격자 : {width} x {height} ({width * height:N0} 셀)\n" +
                $"활성 셀 : {_grid.LastActiveCellCount:N0}\n" +
                $"Step : {_stepMsAverage:F3} ms\n" +
                $"Draw : {_drawMsAverage:F3} ms\n" +
                $"FPS : {_fpsAverage:F0}" +
                (_paused ? "\n[일시정지] N : 한 틱 진행" : string.Empty);

            GUI.Box(new Rect(10, 10, 260, _paused ? 125 : 110), text);
        }
    }
}
