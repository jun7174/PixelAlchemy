using System.Reflection;
using UnityEngine;

namespace PixelAlchemy
{
    public class SandboxView : MonoBehaviour
    {
        [Header("연결 대상")]
        public SandboxGrid sandboxGrid;
        public float pixelsPerUnit = 20f;
        public Color32 backgroundColor = new Color32(30, 30, 35, 255); // 빈 공간 표시용

        private Texture2D texture;
        private Color32[] pixelBuffer;
        private ElementType[,] gridRef;
        private FieldInfo gridField;
        private int width;
        private int height;

        private void Awake()
        {
            if (sandboxGrid == null)
                sandboxGrid = FindFirstObjectByType<SandboxGrid>();

            gridField = typeof(SandboxGrid).GetField(
                "grid",
                BindingFlags.NonPublic | BindingFlags.Instance
            );
        }

        private void Start()
        {
            if (sandboxGrid == null)
            {
                Debug.LogError("[SandboxView] SandboxGrid를 찾을 수 없습니다!");
                return;
            }
            if (sandboxGrid.targetRenderer == null)
            {
                Debug.LogError("[SandboxView] SandboxGrid의 Target Renderer가 비어 있습니다!");
                return;
            }

            width = sandboxGrid.width;
            height = sandboxGrid.height;

            texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            pixelBuffer = new Color32[width * height];

            sandboxGrid.targetRenderer.sprite = Sprite.Create(
                texture,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit
            );
        }

        private void LateUpdate()
        {
            if (texture == null || sandboxGrid == null) return;

            // SandboxGrid.Start()가 늦게 실행됐을 경우를 대비해 LateUpdate에서 참조 확보
            if (gridRef == null && gridField != null)
            {
                gridRef = gridField.GetValue(sandboxGrid) as ElementType[,];
                if (gridRef == null) return;
            }

            for (int y = 0; y < height; y++)
            {
                int rowOffset = y * width;
                for (int x = 0; x < width; x++)
                {
                    ElementType type = gridRef[x, y];
                    pixelBuffer[rowOffset + x] = (type == ElementType.Empty)
                        ? backgroundColor
                        : ElementDatabase.Infos[(int)type].Color;
                }
            }

            texture.SetPixels32(pixelBuffer);
            texture.Apply(false);
        }

        private void OnDestroy()
        {
            if (texture != null) Destroy(texture);
        }
    }
}
