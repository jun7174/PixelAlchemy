using UnityEngine;
namespace PixelAlchemy
{
    public class StructureManager : MonoBehaviour
    {
        [SerializeField, Tooltip("구조물 목록")] // TODO : 추후 자동 할당기능
        private Structure[] structure;

        [SerializeField, Tooltip("틱을 진행할 그리드")] // TODO : 추후 자동 할당기능
        private SandboxGrid grid;
        private void Start()
        {
            if (structure == null) return;
            foreach (Structure item in structure)
            {
                if (item != null)
                {
                    item.Bind(grid);
                }
            }
        }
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
    }
}