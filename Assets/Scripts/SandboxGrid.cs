using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelAlchemy
{

    public class SandboxGrid : MonoBehaviour
    {
        [Header("그리드 설정")]
        public int width = 200;
        public int height = 150;
        public SpriteRenderer targetRenderer;


        [Header("브러시 설정")]
        public ElementType selectedElement = ElementType.Sand;
        [Range(1, 20)] public int brushRadius = 5;


        private ElementType[,] grid;
        private bool[,] updated;

        void Start()
        {
            grid = new ElementType[width, height];
            updated = new bool[width, height];
        }

        private void Update()
        {
            HandleInput();
            UpdateCell();
        }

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
                        // 빈 공간이거나 지우개일 때만 덮어쓰기 (벽 보호 등)
                        if (type == ElementType.Empty || grid[x,y] == ElementType.Empty)
                        {
                            grid[x,y] = type;
                            Debug.Log(type +" " +x +","+ y + "생성");
                        }
                    }
                }
            }
        }

        void UpdateCell()
        {
            foreach (ElementType element in grid)
            {
                switch (element)
                {
                    // TODO : grid에 type이 아니라 Info를 담아야함
                }
            }
        }
    }
}