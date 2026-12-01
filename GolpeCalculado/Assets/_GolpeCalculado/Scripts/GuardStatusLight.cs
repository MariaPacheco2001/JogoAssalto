using UnityEngine;

namespace GolpeCalculado
{
    // Luzes de estado do vigilante (só visual): o rádio no ombro esquerdo (à frente) e a luz no ombro direito (atrás).
    // O HeistGuard continua a pôr a cor no seu indicator (a luz do rádio), exatamente como antes;
    // aqui, depois disso, a mesma cor passa para a luz de trás e as duas ganham brilho próprio (emissão HDR),
    // para se verem às escuras de frente, de lado e de costas.
    [DefaultExecutionOrder(100)] // depois do HeistGuard (que muda a cor no Update)
    [RequireComponent(typeof(HeistGuard))]
    public sealed class GuardStatusLight : MonoBehaviour
    {
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [Tooltip("Outras luzes que repetem a cor do indicador do HeistGuard (a luz de costas).")] public Renderer[] copies;
        [Tooltip("Brilho próprio: valor do canal mais forte da emissão (acima de 1,15 o bloom faz um pequeno halo).")] public float emission = 2.2f;
        [Tooltip("Saturação extra só no brilho, para a cor não ficar esbranquiçada quando brilha (a cor da luz não muda).")] public float glowSaturation = 1.4f;

        HeistGuard guard;

        void Awake() => guard = GetComponent<HeistGuard>();

        void LateUpdate()
        {
            if (guard.indicator == null)
                return;
            var color = guard.indicator.material.color;
            Apply(guard.indicator, color);
            if (copies != null)
                foreach (var r in copies)
                    if (r != null)
                        Apply(r, color);
        }

        // Mesma cor (mesmo tom), mais saturada e com o canal mais forte em emission.
        Color GlowColor(Color color)
        {
            Color.RGBToHSV(color, out float h, out float s, out float v);
            return v <= 0 ? Color.black : Color.HSVToRGB(h, Mathf.Min(1, s * glowSaturation), 1) * emission;
        }

        void Apply(Renderer r, Color color)
        {
            var material = r.material;
            material.color = color;
            if (material.HasProperty(EmissionColor))
                material.SetColor(EmissionColor, GlowColor(color));
        }
    }
}
