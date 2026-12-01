using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace GolpeCalculado
{
    // Luz ambiente, lua e nevoeiro diferentes no exterior e dentro do armazém.
    // A luz ambiente do Unity é uma só para a cena inteira: este componente troca os valores
    // conforme a câmara está dentro ou fora das caixas do interior. Só visual.
    public sealed class NightAmbience : MonoBehaviour
    {
        [System.Serializable]
        public struct Look
        {
            public Color sky, equator, ground;
            public Color moonColor;
            public float moonIntensity;
            public Color fog;
            [Tooltip("Lift da correção de cor (pós-processamento) nesta zona.")] public Vector4 lift;
        }

        [Tooltip("Câmara que decide se se usa o interior ou o exterior (vazio = Camera.main).")] public Transform viewer;
        [Tooltip("Caixas do interior (coordenadas do mundo). Sem caixas, usa-se sempre o exterior.")] public Bounds[] interiors = new Bounds[0];
        public Look exterior;
        public Look interior;
        [Tooltip("Segundos da transição ao passar uma porta.")] public float blendSeconds = 1;

        float blend = -1; // 0 = exterior, 1 = interior
        ColorGrading grading;

        public bool ViewerInside
        {
            get
            {
                var t = viewer != null ? viewer : Camera.main != null ? Camera.main.transform : null;
                if (t == null) return false;
                foreach (var box in interiors)
                    if (box.Contains(t.position)) return true;
                return false;
            }
        }

        void LateUpdate()
        {
            float target = ViewerInside ? 1 : 0;
            blend = blend < 0 || blendSeconds <= 0 ? target : Mathf.MoveTowards(blend, target, Time.unscaledDeltaTime / blendSeconds);
            Apply(blend);
        }

        public void Apply(float t)
        {
            RenderSettings.ambientSkyColor = Color.Lerp(exterior.sky, interior.sky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(exterior.equator, interior.equator, t);
            RenderSettings.ambientGroundColor = Color.Lerp(exterior.ground, interior.ground, t);
            RenderSettings.fogColor = Color.Lerp(exterior.fog, interior.fog, t);
            var moon = RenderSettings.sun;
            if (moon != null)
            {
                moon.color = Color.Lerp(exterior.moonColor, interior.moonColor, t);
                moon.intensity = Mathf.Lerp(exterior.moonIntensity, interior.moonIntensity, t);
            }
            if (grading == null && Application.isPlaying)
            {
                var visuals = FindAnyObjectByType<NightVisuals>();
                if (visuals != null && visuals.Volume != null) visuals.Volume.profile.TryGetSettings(out grading);
            }
            if (grading != null) grading.lift.Override(Vector4.Lerp(exterior.lift, interior.lift, t));
        }
    }
}
