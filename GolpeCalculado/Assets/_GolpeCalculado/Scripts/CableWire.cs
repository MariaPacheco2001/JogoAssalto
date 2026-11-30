using UnityEngine;
using UnityEngine.UI;

namespace GolpeCalculado
{
    // Um cabo da caixa de junção, desenhado como uma curva em S da entrada de cima (from) até à ponta de baixo (to).
    // Não recebe cliques: o corte faz-se nas pontas de baixo (CableEnd). Um corte deixa uma falha perto da ponta.
    public sealed class CableWire : MaskableGraphic
    {
        public Vector2 from, to;
        public float width = 8;
        [Tooltip("Troço cortado, em fração do comprimento (0 = em cima, 1 = em baixo). Sem corte se cutFrom >= cutTo.")]
        public float cutFrom = 1, cutTo = 1;
        const int Segments = 40;

        public void SetCut(bool cut)
        {
            cutFrom = cut ? .8f : 1;
            cutTo = cut ? .88f : 1;
            SetVerticesDirty();
        }

        public Vector2 Point(float t)
        {
            float h = from.y - to.y;
            Vector2 a = from, b = new Vector2(from.x, from.y - h * .45f), c = new Vector2(to.x, to.y + h * .45f), d = to;
            float u = 1 - t;
            return u * u * u * a + 3 * u * u * t * b + 3 * u * t * t * c + t * t * t * d;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float half = width * .5f;
            for (int i = 0; i < Segments; i++)
            {
                float t0 = i / (float)Segments, t1 = (i + 1) / (float)Segments;
                if (cutFrom < cutTo && t1 > cutFrom && t0 < cutTo)
                    continue;
                Vector2 p0 = Point(t0), p1 = Point(t1);
                // Prolonga um pouco cada troço para não ficarem frestas nas curvas.
                Vector2 dir = (p1 - p0).normalized;
                Vector2 n = new Vector2(-dir.y, dir.x) * half;
                p0 -= dir * half * .5f;
                p1 += dir * half * .5f;
                int start = vh.currentVertCount;
                vh.AddVert(p0 - n, color, Vector2.zero);
                vh.AddVert(p0 + n, color, Vector2.zero);
                vh.AddVert(p1 + n, color, Vector2.zero);
                vh.AddVert(p1 - n, color, Vector2.zero);
                vh.AddTriangle(start, start + 1, start + 2);
                vh.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
