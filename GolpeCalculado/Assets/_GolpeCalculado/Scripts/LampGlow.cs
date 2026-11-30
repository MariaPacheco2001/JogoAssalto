using UnityEngine;

namespace GolpeCalculado
{
    // Luminária: a peça visível brilha enquanto a luz está ligada e apaga-se com ela.
    // Quem liga e desliga a luz continua a ser o quadro elétrico (On Switched -> Light.enabled);
    // este componente só acompanha esse estado, por isso não muda nenhuma regra do jogo.
    public sealed class LampGlow : MonoBehaviour
    {
        [Tooltip("Luz desta luminária (a que o quadro liga e desliga).")] public Light lamp;
        [Tooltip("Peça visível da luminária.")] public Renderer fixture;
        [Tooltip("Material com a luminária acesa (com emissão).")] public Material lit;
        [Tooltip("Material com a luminária apagada.")] public Material unlit;
        [Tooltip("Esta luz faz sombras nos níveis de qualidade Alto ou superior (poucas luzes com sombras, para manter o desempenho).")]
        public bool castsShadows;

        bool shown;
        bool initialized;

        public bool Lit => lamp != null && lamp.enabled && lamp.gameObject.activeInHierarchy;

        void OnEnable() => initialized = false;

        void LateUpdate() => Refresh();

        public void Refresh()
        {
            bool on = Lit;
            if (initialized && on == shown) return;
            shown = on;
            initialized = true;
            if (fixture != null)
                fixture.sharedMaterial = on ? lit : unlit;
        }
    }
}
