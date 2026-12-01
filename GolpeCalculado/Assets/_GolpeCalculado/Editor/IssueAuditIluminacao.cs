using System.Collections;
using System.Linq;
using GolpeCalculado;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

// Iluminação noturna: cada quadro apaga só as luzes da sua zona, faróis, níveis de qualidade e brilho.
// A iluminação é só visual: as regras (circuitos, agachar no escuro) continuam a ler HeistGame.Circuits.
public sealed partial class IssueAuditProbe
{
    // Zonas do mapa alimentadas por cada quadro (as luminárias de teto ficam por cima delas).
    static readonly string[][] CircuitZones = { new[] { "cais", "corredorB", "vestiario" }, new[] { "oficina", "escritorio", "arquivo" } };

    bool InCircuitZone(int circuit, Vector3 point) => CircuitZones[circuit].Any(z => g.InMapZone(z, new Vector3(point.x, 1, point.z)));

    IEnumerator Lighting()
    {
        NewGame(HeistGame.Difficulty.Normal);
        yield return null;
        var lamps = FindObjectsByType<LampGlow>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var lampLights = lamps.Select(l => l.lamp).ToArray();
        var otherLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(l => !lampLights.Contains(l) && l.enabled && !g.alarmLights.Contains(l) && l.GetComponentInParent<VanHeadlights>() == null).ToArray();
        var emergency = otherLights.Where(l => l.name.StartsWith("Luz de emergência")).ToArray();
        var outside = otherLights.Where(l => l.type != LightType.Directional && !emergency.Contains(l)).ToArray();

        var wiredB = g.circuitBLights; var wiredC = g.circuitCLights;
        Check(lamps.Length == 15 && lamps.All(l => l.lamp != null && l.fixture != null && l.lit != null && l.unlit != null)
            && wiredB.Intersect(wiredC).Count() == 0 && lampLights.All(l => wiredB.Contains(l) ^ wiredC.Contains(l)),
            "Iluminacao: as " + lamps.Length + " luminarias de teto estao cada uma num so quadro (B " + wiredB.Length + ", C " + wiredC.Length + ")");
        Check(lamps.All(l => InCircuitZone(wiredB.Contains(l.lamp) ? 0 : 1, l.transform.position)),
            "Iluminacao: cada luminaria fica por cima de uma zona do seu quadro (B: cais, corredor, vestiario; C: oficina, escritorio, arquivo)");
        Check(emergency.Length == 4 && outside.Length >= 5 && RenderSettings.sun != null && RenderSettings.sun.enabled,
            "Iluminacao: " + emergency.Length + " luzes de emergencia, " + outside.Length + " luzes do patio e a lua fora dos circuitos");

        for (int circuit = 0; circuit < 2; circuit++)
        {
            string board = circuit == 0 ? "B" : "C";
            g.ToggleCircuit(circuit);
            yield return null;
            var zone = lamps.Where(l => InCircuitZone(circuit, l.transform.position)).ToArray();
            var rest = lamps.Except(zone).ToArray();
            Check(!g.Circuits[circuit] && zone.Length > 0 && zone.All(l => !l.Lit && l.fixture.sharedMaterial == l.unlit),
                "Iluminacao: desligar o quadro " + board + " apaga as " + zone.Length + " luzes da zona (e as luminarias deixam de brilhar)");
            Check(rest.Length > 0 && rest.All(l => l.Lit && l.fixture.sharedMaterial == l.lit) && otherLights.All(l => l.enabled),
                "Iluminacao: com o quadro " + board + " desligado as outras " + rest.Length + " luminarias, as de emergencia, o patio e a lua continuam acesas");
            g.ToggleCircuit(circuit);
            yield return null;
            Check(g.Circuits[circuit] && lamps.All(l => l.Lit && l.fixture.sharedMaterial == l.lit), "Iluminacao: voltar a ligar o quadro " + board + " acende tudo");
        }

        // A luz é só visual: apagar todas as luzes à mão não mexe nos circuitos nem na regra do escuro.
        foreach (var l in lampLights) l.enabled = false;
        yield return null;
        Check(g.Circuits.All(c => c) && !g.CrouchedInDarkCorridor, "Iluminacao: apagar as luzes a mao nao muda os circuitos nem o agachar no escuro");
        g.ApplyCircuits();
        yield return null;

        // Faróis: só a conduzir.
        var headlights = g.van.GetComponent<VanHeadlights>();
        yield return null;
        bool offOnFoot = headlights != null && headlights.lights.Length == 2 && headlights.lights.All(l => !l.enabled && l.shadows == LightShadows.None);
        g.van.SetOccupied(true); yield return null;
        bool onDriving = headlights != null && headlights.lights.All(l => l.enabled);
        g.van.SetOccupied(false); yield return null;
        Check(offOnFoot && onDriving && headlights.lights.All(l => !l.enabled), "Iluminacao: farois da carrinha so acesos a conduzir (sem sombras)");

        // Níveis de qualidade: pós-processamento e sombras.
        var visuals = g.player.view.GetComponent<NightVisuals>();
        var layer = g.player.view.GetComponent<PostProcessLayer>();
        int startQuality = QualitySettings.GetQualityLevel();
        Check(visuals != null && layer != null && visuals.Volume != null && visuals.Volume.isGlobal && g.player.view.actualRenderingPath == RenderingPath.DeferredShading,
            "Iluminacao: camara em Deferred com pos-processamento e volume global da noite");
        int[] expectedShadows = { 0, 0, 0, 4, 4, 4 };
        for (int q = 0; q < QualitySettings.names.Length; q++)
        {
            QualitySettings.SetQualityLevel(q, true);
            yield return null;
            var profile = visuals.Volume.profile;
            bool bloom = profile.GetSetting<Bloom>().enabled.value, ao = profile.GetSetting<AmbientOcclusion>().enabled.value, grading = profile.GetSetting<ColorGrading>().enabled.value;
            int shadows = lampLights.Count(l => l.shadows != LightShadows.None);
            int tier = NightVisuals.Tier(q);
            bool expected = layer.enabled == (tier > 0) && grading == (tier >= 1) && bloom == (tier >= 2) && ao == (tier >= 3)
                && shadows == (q < expectedShadows.Length ? expectedShadows[q] : 4)
                && RenderSettings.sun.shadows == (tier == 0 ? LightShadows.None : tier == 1 ? LightShadows.Hard : LightShadows.Soft);
            Check(expected, "Iluminacao: qualidade " + QualitySettings.names[q] + ": pos-processamento " + (layer.enabled ? "ligado" : "desligado")
                + ", bloom " + bloom + ", AO " + ao + ", " + shadows + " lampadas com sombras, lua " + RenderSettings.sun.shadows);
        }

        // Brilho: controlo nas Opções, aplicado na hora e gravado em PlayerPrefs.
        var backup = OptionKeys.All.Where(PlayerPrefs.HasKey).ToDictionary(k => k, k => FloatOptions.Contains(k) ? (object)PlayerPrefs.GetFloat(k) : PlayerPrefs.GetInt(k));
        var slider = g.ui.brightness;
        bool wired = slider != null && slider.minValue == -1 && slider.maxValue == 1 && !slider.wholeNumbers && slider.transform.IsChildOf(g.ui.options.transform)
            && slider.onValueChanged.GetPersistentEventCount() == 1 && slider.onValueChanged.GetPersistentTarget(0) == g
            && slider.onValueChanged.GetPersistentMethodName(0) == "UI_SetBrightness";
        Check(wired, "Iluminacao: controlo de brilho (-1 a +1) no ecra de Opcoes ligado a UI_SetBrightness");
        QualitySettings.SetQualityLevel(3, true); yield return null;
        var gradingSetting = visuals.Volume.profile.GetSetting<ColorGrading>();
        float baseExposure = gradingSetting.postExposure.value - NightVisuals.Brightness;
        if (wired) slider.value = .5f;
        yield return null;
        Check(Mathf.Approximately(NightVisuals.Brightness, .5f) && Mathf.Approximately(gradingSetting.postExposure.value, baseExposure + .5f),
            "Iluminacao: brilho +0,5 aplicado na exposicao do pos-processamento (Alto)");
        QualitySettings.SetQualityLevel(1, true); yield return null;
        var blit = g.player.view.GetComponent<BrightnessBlit>();
        Check(blit != null && blit.enabled && Mathf.Approximately(blit.exposure, .5f) && !layer.enabled, "Iluminacao: brilho tambem funciona sem pos-processamento (Baixo)");
        g.SaveOptions();
        Check(Mathf.Approximately(PlayerPrefs.GetFloat(OptionKeys.Brightness), .5f), "Iluminacao: brilho gravado em PlayerPrefs (brilho)");

        foreach (var key in OptionKeys.All) PlayerPrefs.DeleteKey(key);
        foreach (var pair in backup)
            if (pair.Value is float f) PlayerPrefs.SetFloat(pair.Key, f); else PlayerPrefs.SetInt(pair.Key, (int)pair.Value);
        PlayerPrefs.Save();
        QualitySettings.SetQualityLevel(startQuality, true);
        g.LoadOptions(); g.ApplyOptions();
        yield return null;
        g.ClearProgress();
        yield return NightExtras();
    }

    // Exterior e interior com transição, lanternas dos vigilantes e textos com um ou dois vigilantes.
    IEnumerator NightExtras()
    {
        NewGame(HeistGame.Difficulty.Normal);
        yield return null;
        var ambience = FindAnyObjectByType<NightAmbience>();
        g.player.Teleport(new Vector3(24, .1f, 30), Quaternion.identity); Physics.SyncTransforms();
        yield return new WaitForSecondsRealtime(1.3f);
        bool inside = ambience != null && ambience.ViewerInside && RenderSettings.ambientSkyColor == ambience.interior.sky && RenderSettings.sun.intensity == ambience.interior.moonIntensity;
        g.player.Teleport(new Vector3(0, .1f, -30), Quaternion.identity); Physics.SyncTransforms();
        yield return new WaitForSecondsRealtime(.4f);
        bool midway = RenderSettings.sun.intensity > ambience.interior.moonIntensity && RenderSettings.sun.intensity < ambience.exterior.moonIntensity;
        yield return new WaitForSecondsRealtime(.9f);
        bool outside = !ambience.ViewerInside && RenderSettings.ambientSkyColor == ambience.exterior.sky && RenderSettings.sun.intensity == ambience.exterior.moonIntensity;
        Check(inside && midway && outside && ambience.blendSeconds == 1 && ambience.exterior.moonIntensity > ambience.interior.moonIntensity,
            "Iluminacao: exterior com mais luz que o interior e troca gradual de 1 s ao passar a porta");

        // Lanternas: modelo na mão direita (sem colisor, com lâmpada a brilhar) e feixe estável para onde o vigilante olha.
        var guards = FindObjectsByType<HeistGuard>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        yield return null;
        bool torches = guards.Length == 2 && guards.All(gd =>
        {
            var t = gd.GetComponent<GuardTorch>();
            var hand = gd.GetComponent<GuardAnimator>().animator.GetBoneTransform(HumanBodyBones.RightHand);
            var l = t != null ? t.beam : null;
            return l != null && gd.GetComponentsInChildren<Light>(true).Length == 1 && l.type == LightType.Spot && l.shadows == LightShadows.None
                && Mathf.Abs(l.spotAngle - 70) < .1f && Mathf.Abs(l.range - 18) < .1f
                && t.tip != null && t.tip.IsChildOf(hand) && t.tip.parent.GetComponentsInChildren<Collider>(true).Length == 0
                && t.tip.parent.GetComponentsInChildren<Renderer>().Any(r => r.sharedMaterial.IsKeywordEnabled("_EMISSION") && r.sharedMaterial.GetColor("_EmissionColor").maxColorComponent > 4)
                && Vector3.Distance(l.transform.position, t.tip.position) < .01f;
        });
        float vision = g.guard.visionRange, angle = g.guard.visionAngle;
        var torch = g.guard.GetComponent<GuardTorch>();
        g.guard.transform.Rotate(0, 90, 0);
        yield return null;
        bool smooth = Vector3.Angle(Vector3.ProjectOnPlane(torch.beam.transform.forward, Vector3.up), g.guard.transform.forward) > 3;
        yield return new WaitForSeconds(1);
        bool follows = Vector3.Angle(Vector3.ProjectOnPlane(torch.beam.transform.forward, Vector3.up), g.guard.transform.forward) < 1;
        Check(torches && smooth && follows && g.guard.visionRange == vision && g.guard.visionAngle == angle,
            "Iluminacao: cada vigilante tem lanterna na mao direita (lampada emissiva, sem colisor) e feixe de 70 graus e 18 m, sem sombras, que segue o olhar suavizado; visao igual");

        // Textos: singular no Fácil, plural no Normal e no Difícil.
        string[] expected = { "e o vigilante estão ligados", "e os vigilantes estão ligados", "e os vigilantes estão ligados" };
        string[] reacts = { "O vigilante reage ao que vê e ouve.", "Os vigilantes reagem ao que veem e ouvem.", "Os vigilantes reagem ao que veem e ouvem." };
        bool briefingOk = g.briefingBody != null;
        for (int level = 0; level < 3 && briefingOk; level++)
        {
            g.ClearProgress(); g.Show(HeistGame.Page.Menu); g.RequestNewGame(); g.UI_SetDifficulty(level); yield return null;
            briefingOk = g.briefingBody.text.Contains(expected[level]) && g.briefingBody.text.Contains(reacts[level]);
            g.Say("O vigilante vai verificar o quadro do Corredor B.");
            briefingOk &= g.Feedback.StartsWith(level == 0 ? "O vigilante" : "Um vigilante");
        }
        Check(briefingOk, "Textos: briefing e avisos com 'o vigilante' no Facil e 'os vigilantes' no Normal e Dificil");
        var phrases = new[] { "Uma falha pode levar o vigilante ao quadro.", "O vigilante volta a ligar os quadros que encontra desligados", "o vigilante só te vê muito perto",
            "avisam o vigilante", "desviam o vigilante", "atrai o vigilante", "nem chamar o vigilante", "O vigilante apanhou-te", "O vigilante continua a procurar", "o vigilante vem verificar" };
        Check(phrases.All(p => HeistGame.ForGuards(p, true) != p && !HeistGame.ForGuards(p, true).Contains("o vigilante ") && HeistGame.ForGuards(p, false) == p),
            "Textos: diario, resumo final e avisos passam ao plural com dois vigilantes");
        g.ClearProgress();
    }
}
