using UnityEngine.UI;

namespace FactoryEscape.UI
{
    internal sealed class PdaMapSymbols : MaskableGraphic
    {
        private PdaMapGraphic _map;

        public void Bind(PdaMapGraphic map)
        {
            _map = map;
            raycastTarget = false;
            maskable = map.maskable;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_map != null)
            {
                _map.PopulateSymbols(mesh);
            }
        }
    }
}
