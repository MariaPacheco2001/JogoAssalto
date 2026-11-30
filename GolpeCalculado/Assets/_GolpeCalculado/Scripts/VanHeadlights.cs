using UnityEngine;

namespace GolpeCalculado
{
    // Faróis da carrinha: acesos só enquanto o jogador está a conduzir (VanMotor.Occupied).
    public sealed class VanHeadlights : MonoBehaviour
    {
        public VanMotor van;
        [Tooltip("Luzes dos faróis (spot, sem sombras).")] public Light[] lights;
        [Tooltip("Peças visíveis dos faróis (opcional): usam o material aceso enquanto os faróis estão ligados.")] public Renderer[] lenses;
        public Material lensOn, lensOff;

        bool shown;
        bool initialized;

        public bool On => van != null && van.Occupied;

        void LateUpdate()
        {
            bool on = On;
            if (initialized && on == shown) return;
            shown = on;
            initialized = true;
            foreach (var light in lights)
                if (light != null) light.enabled = on;
            foreach (var lens in lenses)
                if (lens != null && lensOn != null && lensOff != null) lens.sharedMaterial = on ? lensOn : lensOff;
        }
    }
}
