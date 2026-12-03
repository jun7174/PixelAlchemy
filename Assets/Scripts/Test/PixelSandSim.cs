using UnityEngine;
using UnityEngine.InputSystem;

public class PixelSandSim : MonoBehaviour
{
    public enum ElementType : byte
    {
        Empty = 0,
        Sand = 1,
        Water = 2,
        Wall = 3
    }

    [Header("시뮬레이션 설정")]
    public int width = 200;
    public int height = 150;
    public SpriteRenderer targetRenderer;

    [Header("브러시 설정")]
    public ElementType selectedElement = ElementType.Sand;
    [Range(1, 20)] public int brushRadius = 5;

    private ElementType[] grid;
    private Color32[] colorBuffer;
    private Texture2D texture;

    // 원소별 색상 정의
    private readonly Color32 colorEmpty = new Color32(20, 20, 25, 255);
    private readonly Color32 colorSand = new Color32(235, 200, 110, 255);
    private readonly Color32 colorWater = new Color32(60, 150, 245, 255);
    private readonly Color32 colorWall = new Color32(120, 120, 130, 255);

    void Start()
    {
        grid = new ElementType[width * height];
        colorBuffer = new Color32[width * height];

        texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point; // 픽셀 도트가 뭉개지지 않게 설정

        // 화면에 보일 스프라이트 생성
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
        targetRenderer.sprite = sprite;
    }

    void Update()
    {
        HandleInput();
        StepSimulation();
        RenderTexture();
    }

    // New Input System 기반 마우스 클릭 처리
    void HandleInput()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;

        // 좌클릭: 선택된 원소 생성 / 우클릭: 지우기(Empty)
        bool isLeftPressed = mouse.leftButton.isPressed;
        bool isRightPressed = mouse.rightButton.isPressed;

        if (!isLeftPressed && !isRightPressed) return;

        Vector2 screenPos = mouse.position.ReadValue();
        Vector3 worldPos = Camera.main.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, 0f));

        // 월드 좌표를 스프라이트 로컬 좌표 -> 픽셀 그리드 좌표로 변환
        Vector3 localPos = targetRenderer.transform.InverseTransformPoint(worldPos);
        Bounds bounds = targetRenderer.sprite.bounds;

        float normX = (localPos.x - bounds.min.x) / bounds.size.x;
        float normY = (localPos.y - bounds.min.y) / bounds.size.y;

        int centerX = Mathf.FloorToInt(normX * width);
        int centerY = Mathf.FloorToInt(normY * height);

        ElementType spawnType = isRightPressed ? ElementType.Empty : selectedElement;
        SpawnCircle(centerX, centerY, brushRadius, spawnType);
    }

    // 중심점 (cx, cy) 기준 반지름 r 원형으로 원소 배치
    void SpawnCircle(int cx, int cy, int r, ElementType type)
    {
        int rSq = r * r;
        for (int dy = -r; dy <= r; dy++)
        {
            for (int dx = -r; dx <= r; dx++)
            {
                if (dx * dx + dy * dy > rSq) continue;

                int x = cx + dx;
                int y = cy + dy;

                if (x >= 0 && x < width && y >= 0 && y < height)
                {
                    int idx = y * width + x;
                    // 빈 공간이거나 지우개일 때만 덮어쓰기 (벽 보호 등)
                    if (type == ElementType.Empty || grid[idx] == ElementType.Empty)
                    {
                        grid[idx] = type;
                    }
                }
            }
        }
    }

    // 아래에서 위로 순회하며 물리 이동 계산
    void StepSimulation()
    {
        for (int y = 0; y < height; y++)
        {
            // 좌우 쏠림 방지를 위해 행마다 탐색 방향 교대
            bool leftToRight = (y % 2 == 0);
            for (int i = 0; i < width; i++)
            {
                int x = leftToRight ? i : (width - 1 - i);
                int idx = y * width + x;
                ElementType current = grid[idx];

                if (current == ElementType.Sand)
                {
                    UpdateSand(x, y);
                }
                else if (current == ElementType.Water)
                {
                    UpdateWater(x, y);
                }
            }
        }
    }

    void UpdateSand(int x, int y)
    {
        if (y == 0) return;

        int dir = Random.value < 0.5f ? -1 : 1;

        // 1. 바로 아래 (빈칸 또는 물이면 자리 교체)
        if (TryMoveOrSwap(x, y, x, y - 1, canSwapWater: true)) return;
        // 2. 대각선 아래
        if (TryMoveOrSwap(x, y, x + dir, y - 1, canSwapWater: true)) return;
        if (TryMoveOrSwap(x, y, x - dir, y - 1, canSwapWater: true)) return;
    }

    void UpdateWater(int x, int y)
    {
        int dir = Random.value < 0.5f ? -1 : 1;

        // 1. 아래로 낙하
        if (y > 0 && TryMoveOrSwap(x, y, x, y - 1, canSwapWater: false)) return;
        // 2. 대각선 아래
        if (y > 0 && TryMoveOrSwap(x, y, x + dir, y - 1, canSwapWater: false)) return;
        if (y > 0 && TryMoveOrSwap(x, y, x - dir, y - 1, canSwapWater: false)) return;
        // 3. 좌우 확산
        if (TryMoveOrSwap(x, y, x + dir, y, canSwapWater: false)) return;
        if (TryMoveOrSwap(x, y, x - dir, y, canSwapWater: false)) return;
    }

    bool TryMoveOrSwap(int fromX, int fromY, int toX, int toY, bool canSwapWater)
    {
        if (toX < 0 || toX >= width || toY < 0 || toY >= height) return false;

        int fromIdx = fromY * width + fromX;
        int toIdx = toY * width + toX;
        ElementType target = grid[toIdx];

        if (target == ElementType.Empty || (canSwapWater && target == ElementType.Water))
        {
            grid[toIdx] = grid[fromIdx];
            grid[fromIdx] = target;
            return true;
        }
        return false;
    }

    void RenderTexture()
    {
        for (int i = 0; i < grid.Length; i++)
        {
            colorBuffer[i] = grid[i] switch
            {
                ElementType.Sand => colorSand,
                ElementType.Water => colorWater,
                ElementType.Wall => colorWall,
                _ => colorEmpty
            };
        }

        texture.SetPixels32(colorBuffer);
        texture.Apply(false);
    }
}
