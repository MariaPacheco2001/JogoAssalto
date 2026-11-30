using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace GolpeCalculado
{
    // Aspeto noturno na câmara do jogador: pós-processamento, sombras e brilho conforme o nível de qualidade.
    // Só mexe no que se vê. As regras do jogo (deteção, agachar no escuro no Corredor B) não leem nada daqui.
    //   Muito Baixo e Baixo: sem pós-processamento, sem sombras nas lâmpadas nem na lua.
    //   Médio: cor noturna, vinheta e FXAA; lua com sombras duras, lâmpadas sem sombras.
    //   Alto: + bloom e sombras nas lâmpadas marcadas (LampGlow.castsShadows).
    //   Muito Alto e Ultra: + oclusão ambiente e SMAA.
    [RequireComponent(typeof(Camera))]
    public sealed class NightVisuals : MonoBehaviour
    {
        public const string BrightnessKey = "brilho";

        [Tooltip("Camada de pós-processamento desta câmara.")] public PostProcessLayer layer;
        [Tooltip("Brilho sem pós-processamento (níveis Muito Baixo e Baixo).")] public BrightnessBlit brightnessBlit;

        static float? brightness;

        // Brilho escolhido nas Opções, de -1 a +1 (0 = normal). Gravado em PlayerPrefs "brilho" pelas Opções.
        public static float Brightness
        {
            get
            {
                if (brightness == null) brightness = Mathf.Clamp(PlayerPrefs.GetFloat(BrightnessKey, 0), -1, 1);
                return brightness.Value;
            }
            set => brightness = Mathf.Clamp(value, -1, 1);
        }

        // Volta a ler o brilho gravado (por exemplo depois de os testes repetirem as Opções).
        public static void ReloadBrightness() => brightness = null;

        // 0 = sem pós-processamento, 1 = Médio, 2 = Alto, 3 = Muito Alto e Ultra.
        public static int Tier(int qualityLevel) => qualityLevel <= 1 ? 0 : qualityLevel == 2 ? 1 : qualityLevel == 3 ? 2 : 3;

        public int AppliedTier { get; private set; } = -1;
        public PostProcessVolume Volume { get; private set; }

        int appliedQuality = -1;
        float appliedBrightness = float.NaN;
        float baseExposure;
        ColorGrading grading;
        Bloom bloom;
        AmbientOcclusion occlusion;
        Vignette vignette;

        void Start()
        {
            Volume = FindAnyObjectByType<PostProcessVolume>();
            if (Volume != null && Volume.sharedProfile != null)
            {
                // Cópia do perfil só para esta partida: o ficheiro Noite.asset não muda.
                var profile = Volume.profile;
                profile.TryGetSettings(out grading);
                profile.TryGetSettings(out bloom);
                profile.TryGetSettings(out occlusion);
                profile.TryGetSettings(out vignette);
                if (grading != null) baseExposure = grading.postExposure.value;
            }
            Refresh();
        }

        void LateUpdate() => Refresh();

        public void Refresh()
        {
            int quality = QualitySettings.GetQualityLevel();
            if (quality != appliedQuality) Apply(quality);
            if (Brightness != appliedBrightness) ApplyBrightness();
        }

        void Apply(int quality)
        {
            appliedQuality = quality;
            int tier = Tier(quality);
            AppliedTier = tier;
            if (layer != null)
            {
                layer.enabled = tier > 0;
                layer.antialiasingMode = tier == 3 ? PostProcessLayer.Antialiasing.SubpixelMorphologicalAntialiasing
                    : PostProcessLayer.Antialiasing.FastApproximateAntialiasing;
            }
            if (bloom != null) bloom.enabled.Override(tier >= 2);
            if (occlusion != null) occlusion.enabled.Override(tier >= 3);
            if (vignette != null) vignette.enabled.Override(tier >= 1);
            if (grading != null) grading.enabled.Override(tier >= 1);

            foreach (var lamp in FindObjectsByType<LampGlow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (lamp.lamp != null) lamp.lamp.shadows = tier >= 2 && lamp.castsShadows ? LightShadows.Soft : LightShadows.None;
            if (RenderSettings.sun != null)
                RenderSettings.sun.shadows = tier == 0 ? LightShadows.None : tier == 1 ? LightShadows.Hard : LightShadows.Soft;
            appliedBrightness = float.NaN;
        }

        void ApplyBrightness()
        {
            appliedBrightness = Brightness;
            bool postProcessing = layer != null && layer.enabled && grading != null;
            if (grading != null) grading.postExposure.Override(baseExposure + Brightness);
            if (brightnessBlit != null)
            {
                brightnessBlit.exposure = Brightness;
                brightnessBlit.enabled = !postProcessing && Mathf.Abs(Brightness) > .001f;
            }
        }
    }
}
