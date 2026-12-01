using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GolpeCalculado;
using UnityEngine;
using UnityEngine.AI;

// Animações de estado dos vigilantes (só visuais): olhar à volta ao investigar, procura com a lanterna levantada,
// sobressalto ao passar a perseguir, gesto de interação no quadro e na caixa de junção, e passos 3D.
// No fim, o mesmo cenário com e sem animações (tempo fixo de 1/50 s por frame) tem de dar o mesmo percurso,
// os mesmos estados e os mesmos tempos em cada estado, nos três níveis.
public sealed partial class IssueAuditProbe
{
    static float Spread(List<float> values) => values.Count == 0 ? 0 : values.Max() - values.Min();
    static float ClipLength(GuardAnimator anim, string clip) => anim.animator.runtimeAnimatorController.animationClips.First(c => c.name == clip).length;

    IEnumerator Animations()
    {
        NewGame(HeistGame.Difficulty.Normal); yield return null;
        var guard = g.guard; var anim = guard.GetComponent<GuardAnimator>(); var torch = guard.GetComponent<GuardTorch>();
        var steps = guard.GetComponent<GuardFootsteps>();
        var other = Other(guard);
        Check(anim.animator.GetLayerIndex(GuardAnimator.UpperLayer) > 0 && steps != null && (other == null || other.GetComponent<GuardFootsteps>() != null),
            "Animacoes: camada 'Parte de cima' no controller e passos nos dois vigilantes");

        // ---------- Investigar: chega ao ponto, pára e olha à volta (cabeça e tronco), o feixe acompanha ----------
        HidePlayer(); if (other != null) other.ResetGuard(new Vector3(49, .06f, 14));
        guard.ResetGuard(GuardSpot); guard.transform.rotation = Quaternion.Euler(0, 0, 0);
        guard.Investigate(GuardSpot + new Vector3(0, 0, -3), HeistGuard.NoisePriority);
        guard.enabled = true;
        float start = Time.time;
        yield return new WaitForSeconds(.5f);
        while (Time.time - start < 8 && (guard.State != HeistGuard.Mode.Investigate || anim.Moving || guard.Agent.pathPending || guard.Agent.remainingDistance > 1)) yield return null;
        var yaws = new List<float>(); var beamGaps = new List<float>(); int stoppedFrames = 0, frames = 0;
        start = Time.time;
        while (Time.time - start < 6)
        {
            yaws.Add(anim.LookYaw); frames++;
            if (anim.animator.GetInteger("Estado") == GuardAnimator.Stopped) stoppedFrames++;
            // O feixe aponta para corpo + LookYaw (com o atraso da suavização).
            beamGaps.Add(Vector3.Angle(Vector3.ProjectOnPlane(torch.beam.transform.forward, Vector3.up), Vector3.ProjectOnPlane(torch.LookRotation * Vector3.forward, Vector3.up)));
            yield return null;
        }
        Check(guard.State == HeistGuard.Mode.Investigate && stoppedFrames >= frames * .9f && yaws.Max() > 25 && yaws.Min() < -25 && beamGaps.Average() < 15,
            "Animacoes investigar: parado no ponto (" + (100f * stoppedFrames / frames).ToString("0") + "% do tempo) a olhar a volta (" + yaws.Min().ToString("0") + " a " + yaws.Max().ToString("0") + " graus), feixe a acompanhar (desvio medio " + beamGaps.Average().ToString("0.0") + " graus)");

        // ---------- Perseguir: sobressalto na parte de cima sem parar as pernas ----------
        guard.enabled = false;
        guard.ResetGuard(GuardSpot); guard.transform.rotation = Quaternion.Euler(0, 180, 0);
        g.player.Teleport(new Vector3(24, .1f, 20.5f), Quaternion.identity); Physics.SyncTransforms();
        guard.enabled = true;
        start = Time.time; float chaseAt = -1, startleSeen = -1, startleEnd = -1; float maxWeight = 0, layerWeight = 0; bool legsRun = false; var modelStart = anim.animator.transform.localRotation; float modelTurn = 0;
        while (Time.time - start < 1.5f && (startleEnd < 0 || Time.time - startleEnd < .05f))
        {
            if (chaseAt < 0 && guard.State == HeistGuard.Mode.Chase) chaseAt = Time.time;
            if (anim.Startle > 0) { if (startleSeen < 0) startleSeen = Time.time; maxWeight = Mathf.Max(maxWeight, anim.Startle); layerWeight = Mathf.Max(layerWeight, anim.UpperWeight); modelTurn = Mathf.Max(modelTurn, Quaternion.Angle(anim.animator.transform.localRotation, modelStart)); }
            else if (startleSeen >= 0 && startleEnd < 0) startleEnd = Time.time;
            legsRun |= startleSeen >= 0 && anim.animator.GetInteger("Estado") == GuardAnimator.Chase && guard.Agent.velocity.magnitude > 1;
            yield return null;
        }
        Check(chaseAt >= 0 && startleSeen >= 0 && startleSeen - chaseAt < .1f && startleEnd > 0 && startleEnd - startleSeen < .6f && maxWeight > .9f && layerWeight == 0 && modelTurn < .01f && legsRun,
            "Animacoes sobressalto (por codigo): comeca " + ((startleSeen - chaseAt) * 1000).ToString("0") + " ms depois de passar a perseguir, dura " + (startleEnd - startleSeen).ToString("0.00") + " s (forca max " + maxWeight.ToString("0.00") + "), sem clip na camada de cima (peso " + layerWeight.ToString("0.00") + "), corpo na rotacao real e as pernas continuam a correr");

        // ---------- Procurar: anda a varrer com a cabeça e a lanterna levantada ----------
        HidePlayer(); Physics.SyncTransforms();
        start = Time.time;
        while (Time.time - start < 4 && guard.State != HeistGuard.Mode.Search) yield return null;
        yaws.Clear(); float raise = 0; int walkFrames = 0; float walkTime = 0; float tiltSearch = 1;
        start = Time.time;
        while (Time.time - start < 3 && guard.State == HeistGuard.Mode.Search)
        {
            if (anim.animator.GetInteger("Estado") == GuardAnimator.SearchWalk) { walkFrames++; walkTime += Time.deltaTime; yaws.Add(anim.LookYaw); }
            raise = Mathf.Max(raise, anim.TorchRaise);
            if (anim.TorchRaise > .95f) tiltSearch = -(torch.LookRotation * Vector3.forward).y; // já com a lanterna levantada
            yield return null;
        }
        float tiltNormal = -(Quaternion.Euler(torch.downTilt, 0, 0) * Vector3.forward).y;
        Check(walkFrames > 20 && raise > .95f && Spread(yaws) > 40 && tiltSearch < tiltNormal,
            "Animacoes procura: " + walkTime.ToString("0.0") + " s a andar a varrer com a cabeca (" + yaws.DefaultIfEmpty().Min().ToString("0") + " a " + yaws.DefaultIfEmpty().Max().ToString("0") + " graus) e lanterna levantada (feixe " + torch.raisedTilt + " graus em vez de " + torch.downTilt + ")");
        guard.enabled = false; guard.ResetGuard(GuardSpot);

        // ---------- Religar um quadro: gesto de cerca de 1 s, com o corpo sempre na rotação real ----------
        var board = BoardItem(0);
        NavMesh.SamplePosition(board.transform.position, out var boardHit, 4, NavMesh.AllAreas);
        guard.ResetGuard(boardHit.position);
        StandInFront(board); PressE(); HidePlayer();
        guard.enabled = true;
        start = Time.time; float restoredAt = -1, gestureEnd = -1; float worstBody = 0; bool gesture = false; var modelRest = anim.animator.transform.localRotation;
        while (Time.time - start < g.difficulties[1].powerReactionDelay + 8 && (restoredAt < 0 || Time.time - restoredAt < 2))
        {
            if (restoredAt < 0 && g.Circuits[0]) restoredAt = Time.time;
            if (restoredAt >= 0)
            {
                bool on = anim.UpperState == GuardAnimator.UpperInteract;
                gesture |= on;
                if (on) worstBody = Mathf.Max(worstBody, Quaternion.Angle(anim.animator.transform.localRotation, modelRest));
                if (gesture && !on && gestureEnd < 0) gestureEnd = Time.time;
            }
            yield return null;
        }
        guard.enabled = false;
        float gestureTime = gestureEnd - restoredAt;
        Check(restoredAt > 0 && gesture && gestureTime > .8f && gestureTime < 1.3f && worstBody < 1 && Mathf.Abs(guard.PowerRestoredAt - restoredAt) < .05f,
            "Animacoes quadro: gesto de interacao durante " + gestureTime.ToString("0.00") + " s ao religar, com o modelo sempre na rotacao real do vigilante (diferenca max " + worstBody.ToString("0.0") + " graus)");

        // ---------- Passos: 3D, mais fortes a correr, sincronizados com o ritmo e sem contar como ruído ----------
        var src = steps.Source;
        Check(src.spatialBlend == 1 && src.rolloffMode == AudioRolloffMode.Linear && src.maxDistance >= 20 && src.outputAudioMixerGroup == g.effects.outputAudioMixerGroup
            && steps.walkClips.Length >= 3 && steps.runClips.Length >= 3 && steps.walkClips.Concat(steps.runClips).All(c => c != null) && steps.runVolume > steps.walkVolume,
            "Passos: som 3D (atenuacao linear ate " + src.maxDistance + " m, grupo Efeitos), 3 sons a andar e 3 a correr, correr mais forte");
        int alerts = g.NoiseAlerts;
        guard.ResetGuard(GuardSpot); guard.enabled = true;
        yield return new WaitForSeconds(.5f);
        int before = steps.Steps; float walkStart = Time.time; float walked = 0; Vector3 last = guard.transform.position; float walkCycles = 0;
        while (Time.time - walkStart < 4) { walkCycles += 2 * anim.animator.GetFloat("Ritmo") * Time.deltaTime / ClipLength(anim, "Andar"); walked += Vector3.Distance(Flat(last), Flat(guard.transform.position)); last = guard.transform.position; yield return null; }
        int walkSteps = steps.Steps - before;
        guard.ResetGuard(GuardSpot); guard.transform.rotation = Quaternion.Euler(0, 180, 0);
        g.player.Teleport(new Vector3(24, .1f, 20), Quaternion.identity); Physics.SyncTransforms();
        while (guard.State != HeistGuard.Mode.Chase && Time.time - walkStart < 8) yield return null;
        yield return new WaitForSeconds(.4f);
        before = steps.Steps; float runStart = Time.time; float ran = 0; last = guard.transform.position; float runCycles = 0;
        while (Time.time - runStart < 1.5f) { runCycles += 2 * anim.animator.GetFloat("Ritmo") * Time.deltaTime / ClipLength(anim, "Correr"); ran += Vector3.Distance(Flat(last), Flat(guard.transform.position)); last = guard.transform.position; yield return null; }
        int runSteps = steps.Steps - before;
        guard.enabled = false; HidePlayer(); guard.ResetGuard(GuardSpot);
        // Dois passos por ciclo da animação: os passos esperados vêm do ritmo real da animação (parâmetro Ritmo), não do comprimento da passada.
        Check(Mathf.Abs(walkSteps - walkCycles) <= 1.5f && Mathf.Abs(runSteps - runCycles) <= 1.5f && walkSteps >= 4 && runSteps >= 2 && g.NoiseAlerts == alerts,
            "Passos: " + walkSteps + " passos a andar em 4 s (a animacao assentou o pe " + walkCycles.ToString("0.0") + " vezes, " + walked.ToString("0.0") + " m) e " + runSteps + " a correr em 1,5 s ("
            + runCycles.ToString("0.0") + " vezes, " + ran.ToString("0.0") + " m), sem alertas de ruido nos vigilantes");

        // ---------- Difícil: gesto de interação durante toda a reparação da caixa de junção ----------
        FreshLevel(HeistGame.Difficulty.Hard); HidePlayer();
        var boxB = Item("junctionB");
        yield return CutCamera(boxB);
        g.secondGuard.ResetGuard(g.secondGuardResetPosition); g.guard.ResetGuard(g.guardResetPosition);
        guard.enabled = true;
        start = Time.time; float workStart = -1, workEnd = -1; int workFrames = 0, interactFrames = 0;
        while (Time.time - start < 60 && workEnd < 0)
        {
            if (guard.RepairWorking)
            {
                if (workStart < 0) workStart = Time.time;
                if (Time.time - workStart > .3f) { workFrames++; if (anim.UpperState == GuardAnimator.UpperInteract && anim.UpperWeight > .9f) interactFrames++; }
            }
            else if (workStart >= 0) workEnd = Time.time;
            yield return null;
        }
        guard.enabled = false;
        Check(workStart > 0 && workEnd > 0 && workFrames > 0 && interactFrames == workFrames && Mathf.Abs(workEnd - workStart - guard.repairTime) < .15f,
            "Animacoes caixa de juncao (Dificil): gesto de interacao em toda a reparacao (" + (workEnd - workStart).ToString("0.00") + " s, igual ao tempo de reparacao " + guard.repairTime + " s)");

        yield return SamePathWithAndWithoutAnimation();
    }

    // ---------- O mesmo cenário com e sem animações ----------
    // Tempo fixo de 1/50 s por frame. Cenário de 70 s: ronda, ruído junto ao vigilante 1 aos 3 s (investigação), quadro B desligado aos 22 s
    // (viagem e religar), jogador à vista durante 1 s aos 45 s (perseguição e procura). No Difícil começa com a câmara do Corredor B cortada (reparação).
    // Regista posição e estado de cada vigilante a cada 0,5 s e o tempo total em cada estado. Corre com animações, sem animações e de novo com.

    sealed class Trace
    {
        public readonly List<string> samples = new List<string>();
        public readonly Dictionary<string, float> timeIn = new Dictionary<string, float>();
        public readonly List<Vector3> positions = new List<Vector3>();
        public readonly List<string> changes = new List<string>();
    }

    void SetAnimations(bool on)
    {
        foreach (var gd in new[] { g.guard, g.secondGuard })
        {
            var anim = gd.GetComponent<GuardAnimator>();
            anim.enabled = on; anim.animator.enabled = on;
            gd.GetComponent<GuardFootsteps>().enabled = on;
            gd.GetComponent<GuardTorch>().enabled = on;
        }
    }

    IEnumerator Scenario(HeistGame.Difficulty level, bool animations, Trace trace)
    {
        FreshLevel(level); HidePlayer();
        SetAnimations(animations);
        if (level == HeistGame.Difficulty.Hard) yield return CutCamera(Item("junctionB"));
        foreach (var gd in g.Guards) gd.ResetGuard(gd == g.guard ? g.guardResetPosition : g.secondGuardResetPosition);
        Physics.SyncTransforms();
        Time.captureDeltaTime = 1f / 50;
        yield return null;
        foreach (var gd in g.Guards) gd.enabled = true;
        var guards = g.Guards.ToArray();
        var last = guards.Select(gd => gd.State).ToArray();
        int frame = 0; const int Frames = 70 * 50;
        while (frame < Frames)
        {
            float t = frame / 50f;
            if (frame == 3 * 50) g.Noise(g.guard.transform.position + g.guard.transform.right * 3, 8);
            if (frame == 22 * 50) g.ToggleCircuit(0);
            if (frame == 45 * 50) { var p = g.guard.transform.position + g.guard.transform.forward * 5; g.player.Teleport(new Vector3(p.x, .1f, p.z), Quaternion.identity); Physics.SyncTransforms(); }
            if (frame == 46 * 50) { HidePlayer(); Physics.SyncTransforms(); }
            for (int i = 0; i < guards.Length; i++)
            {
                string key = "V" + guards[i].Number + " " + guards[i].State;
                trace.timeIn[key] = (trace.timeIn.TryGetValue(key, out var s) ? s : 0) + 1f / 50;
                if (guards[i].State != last[i]) { trace.changes.Add("V" + guards[i].Number + " " + last[i] + ">" + guards[i].State + "@" + t.ToString("0.00")); last[i] = guards[i].State; }
                if (frame % 25 == 0) { trace.positions.Add(guards[i].transform.position); trace.samples.Add(guards[i].State.ToString()); }
            }
            frame++;
            yield return null;
        }
        foreach (var gd in g.Guards) gd.enabled = false;
        Time.captureDeltaTime = 0;
        SetAnimations(true);
    }

    IEnumerator SamePathWithAndWithoutAnimation()
    {
        foreach (var level in new[] { HeistGame.Difficulty.Easy, HeistGame.Difficulty.Normal, HeistGame.Difficulty.Hard })
        {
            var with = new Trace(); var without = new Trace(); var again = new Trace();
            yield return Scenario(level, true, with);
            yield return Scenario(level, false, without);
            yield return Scenario(level, true, again);
            string name = g.difficulties[(int)level].name;
            float worst = with.positions.Count == without.positions.Count ? with.positions.Zip(without.positions, Vector3.Distance).DefaultIfEmpty().Max() : float.MaxValue;
            float control = with.positions.Count == again.positions.Count ? with.positions.Zip(again.positions, Vector3.Distance).DefaultIfEmpty().Max() : float.MaxValue;
            bool sameStates = with.samples.SequenceEqual(without.samples) && with.changes.SequenceEqual(without.changes);
            float worstTime = with.timeIn.Keys.Union(without.timeIn.Keys).Select(k => Mathf.Abs((with.timeIn.TryGetValue(k, out var a) ? a : 0) - (without.timeIn.TryGetValue(k, out var b) ? b : 0))).DefaultIfEmpty().Max();
            string times = string.Join(", ", with.timeIn.OrderBy(p => p.Key).Select(p => p.Key + " " + p.Value.ToString("0.00") + "/" + (without.timeIn.TryGetValue(p.Key, out var b) ? b : 0).ToString("0.00") + " s"));
            Debug.Log("PERCURSO " + name + " com: " + string.Join(" ", with.changes));
            Debug.Log("PERCURSO " + name + " sem: " + string.Join(" ", without.changes));
            // Tolerância de 1 cm na posição: duas corridas iguais (com/com) já diferem uns milímetros (simulação do NavMesh);
            // os estados, os instantes de cada mudança e o tempo em cada estado têm de ser exatamente iguais.
            Check(sameStates && worst < .01f && worstTime < .001f && with.changes.Count >= 3,
                "Percurso com e sem animacoes " + name + ": " + with.positions.Count + " amostras, diferenca max " + worst.ToString("0.0000") + " m (controlo com/com " + control.ToString("0.0000") + " m), "
                + with.changes.Count + " mudancas de estado iguais nos mesmos instantes; tempo em cada estado com/sem: " + times);
        }
    }
}
