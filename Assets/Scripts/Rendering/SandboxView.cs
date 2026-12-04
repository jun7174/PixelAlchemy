using UnityEngine;

namespace PixelAlchemy
{
    /// <summary>
    /// SandboxGrid의 셀 데이터를 텍스처 픽셀로 옮겨 화면에 그린다.
    /// 그리드를 읽기만 하고 수정하지 않는다.
    /// </summary>
    public class SandboxView : MonoBehaviour
    {
        [Header("연결 대상")]
        [SerializeField, Tooltip("그릴 대상 그리드 (비어 있으면 씬에서 자동으로 찾는다)")]
        private SandboxGrid sandboxGrid;
        [SerializeField, Tooltip("월드 1유닛당 픽셀 수")]
        private float pixelsPerUnit = 20f;
        [SerializeField, Tooltip("빈 칸 색상")]
        private Color32 backgroundColor = new Color32(30, 30, 35, 255);

        private Texture2D texture;     // 그리드를 그릴 텍스처
        private Color32[] pixelBuffer; // 텍스처에 한 번에 올릴 픽셀 배열 (인덱스 = y * width + x)
        private int width;             // 그리드 가로 칸 수
        private int height;            // 그리드 세로 칸 수

        /// <summary>
        /// 인스펙터에서 그리드가 연결되지 않았으면 씬에서 찾아 연결한다.
        /// </summary>
        private void Awake()
        {
            if (sandboxGrid == null)
            {
                sandboxGrid = FindFirstObjectByType<SandboxGrid>();
            }
        }

        /// <summary>
        /// 그리드 크기에 맞는 텍스처와 픽셀 버퍼를 만들고, 그리드의 렌더러에 스프라이트로 연결한다.
        /// 그리드 배열은 SandboxGrid.Awake에서 이미 만들어졌으므로 여기서 바로 크기를 읽을 수 있다.
        /// </summary>
        private void Start()
        {
            if (sandboxGrid == null)
            {
                Debug.LogError("[SandboxView] SandboxGrid를 찾을 수 없습니다.");
                return;
            }
            if (sandboxGrid.TargetRenderer == null)
            {
                Debug.LogError("[SandboxView] SandboxGrid의 Target Renderer가 비어 있습니다.");
                return;
            }

            width = sandboxGrid.Width;
            height = sandboxGrid.Height;

            texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            pixelBuffer = new Color32[width * height];

            sandboxGrid.TargetRenderer.sprite = Sprite.Create(
                texture,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit
            );
        }

        /// <summary>
        /// 시뮬레이션(Update)이 끝난 뒤 셀마다 원소 색상을 픽셀 버퍼에 채우고 텍스처에 한 번에 업로드한다.
        /// </summary>
        private void LateUpdate()
        {
            if (texture == null || !ElementDatabase.IsInitialized) return;

            for (int y = 0; y < height; y++)
            {
                int rowOffset = y * width;
                for (int x = 0; x < width; x++)
                {
                    ElementType type = sandboxGrid.GetCell(x, y).Type;
                    pixelBuffer[rowOffset + x] = (type == ElementType.Empty)
                        ? backgroundColor
                        : ElementDatabase.GetInfo(type).Color;
                }
            }

            texture.SetPixels32(pixelBuffer);
            texture.Apply(false);
        }

        /// <summary>
        /// 런타임에 만든 텍스처는 자동으로 해제되지 않으므로 오브젝트가 파괴될 때 직접 해제한다.
        /// </summary>
        private void OnDestroy()
        {
            if (texture != null)
            {
                Destroy(texture);
            }
        }
    }
}
