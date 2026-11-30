using UnityEngine;

namespace GolpeCalculado
{
    // Indicadores que têm de se ver de noite (estado do vigilante, LED das câmaras):
    // a cor também vai para a emissão, por isso brilham mesmo às escuras. Só visual.
    public static class Glow
    {
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        public static void SetColor(Renderer renderer, Color color)
        {
            var material = renderer.material;
            material.color = color;
            if (material.HasProperty(EmissionColor))
                material.SetColor(EmissionColor, color * .9f);
        }
    }
}
