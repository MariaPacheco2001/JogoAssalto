using UnityEngine;

namespace GolpeCalculado
{
    // Brilho (opção de acessibilidade) quando o pós-processamento está desligado (qualidade Muito Baixo e Baixo).
    // Uma só passagem no ecrã; o NightVisuals só liga este componente quando o brilho não é 0.
    [RequireComponent(typeof(Camera))]
    public sealed class BrightnessBlit : MonoBehaviour
    {
        public Shader shader;
        [Tooltip("Exposição em EV: -1 escurece para metade, +1 duplica.")] public float exposure;

        Material material;

        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (material == null && shader != null)
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            if (material == null)
            {
                Graphics.Blit(source, destination);
                return;
            }
            material.SetFloat("_Gain", Mathf.Pow(2, exposure));
            Graphics.Blit(source, destination, material);
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
