using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GolpeCalculado;
using UnityEngine;
using UnityEngine.AI;

// Dois vigilantes: quantos há em cada nível, modelo e carrinha iguais em todos, rondas do vigilante 2,
// afastamento em patrulha e regras do rádio do Difícil.
public sealed partial class IssueAuditProbe
{
    // Ronda do vigilante 1, igual em todos os níveis (Ronda 0 a 4).
    static readonly Vector3[] FirstGuardRoute = { new Vector3(24, 0, 34), new Vector3(24, 0, 16), new Vector3(39, 0, 10), new Vector3(49, 0, 14), new Vector3(24, 0, 51) };

    // Aspeto de um vigilante: modelo, controller, avatar e malhas visíveis (sem o indicador de estado).
    static string GuardLooks(HeistGuard guard)
    {
        var anim = guard.GetComponent<GuardAnimator>();
        if (anim == null || anim.animator == null) return "sem GuardAnimator";
        var meshes = guard.GetComponentsInChildren<Renderer>(true).Where(r => r != guard.indicator)
            .Select(MeshName).OrderBy(n => n);
        var controller = anim.animator.runtimeAnimatorController; var avatar = anim.animator.avatar;
        return (controller != null ? controller.name : "") + "|" + (avatar != null ? avatar.name : "") + "|" + string.Join(",", meshes);
    }

    static string MeshName(Renderer r)
    {
        if (r is SkinnedMeshRenderer skinned) return skinned.sharedMesh != null ? skinned.sharedMesh.name : "";
        var filter = r.GetComponent<MeshFilter>();
        return filter != null && filter.sharedMesh != null ? filter.sharedMesh.name : "";
    }

    // Aspeto da carrinha: renderers ativos e as suas malhas.
    string VanLooks() => string.Join(",", g.van.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled)
        .Select(r => r.name + ":" + MeshName(r)).OrderBy(n => n));

    bool VanIsNew() => g.van.transform.Find("Aspeto (Kenney)") is Transform k && k.gameObject.activeInHierarchy && k.Find("Modelo carrinha") != null
        && g.van.transform.Find("Aspeto original") == null && !Item("loadVan").GetComponent<MeshRenderer>().enabled;

    IEnumerator Levels()
    {
        var second = g.secondGuard;
        float firstPatrolSpeed = g.guard.patrolSpeed;
        Check(System.Type.GetType("GolpeCalculado.DifficultyVisual, Assembly-CSharp") == null && !g.guard.transform.Cast<Transform>().Any(c => c.name == "Tronco"),
            "Niveis: ja nao ha aspeto por nivel (DifficultyVisual) nem o vigilante de pecas simples");
        Check(second.name == "Vigilante 2" && second.game == g && GuardLooks(g.guard) == GuardLooks(second) && !GuardLooks(second).StartsWith("sem")
            && GuardLooks(second).StartsWith("Vigilante|"),
            "Niveis: os dois vigilantes com o mesmo modelo animado e o controller Vigilante (" + GuardLooks(g.guard) + ")");
        Check(g.guard.indicator != null && second.indicator != null && g.guard.indicator.transform.IsChildOf(g.guard.transform) && second.indicator.transform.IsChildOf(second.transform),
            "Niveis: cada vigilante tem o seu indicador de estado");
        Check(second.visionAngle == g.guard.visionAngle && second.catchDistance == g.guard.catchDistance
            && second.investigateSpeed == g.guard.investigateSpeed && second.powerTravelLimit == g.guard.powerTravelLimit,
            "Niveis: os dois vigilantes com os mesmos valores fora dos que mudam por nivel (angulo de visao, captura, investigacao, limite de viagem)");
        // Valores por nível: o vigilante 1 com os de sempre; o vigilante 2 mais leve no Normal e igual ao vigilante 1 no Difícil.
        var table = g.difficulties;
        Check(table[1].secondGuard.patrolSpeed == 1.5f && table[1].secondGuard.visionRange == 12 && table[1].secondGuard.chaseSpeed == 3.8f
            && table[2].secondGuard.patrolSpeed == firstPatrolSpeed && table[2].secondGuard.visionRange == table[2].visionRange && table[2].secondGuard.chaseSpeed == table[2].chaseSpeed
            && table[0].visionRange == 12 && table[1].visionRange == 15 && table[2].visionRange == 18 && table[1].chaseSpeed == 4.3f,
            "Niveis: tabela do vigilante 2 no Inspector (Normal 1,5 m/s, 12 m, 3,8 m/s; Dificil igual ao vigilante 1) e vigilante 1 sem mudancas");
        Check(g.guard.Agent.avoidancePriority != second.Agent.avoidancePriority,
            "Niveis: prioridades de desvio diferentes (vigilante 1 " + g.guard.Agent.avoidancePriority + ", vigilante 2 " + second.Agent.avoidancePriority + ")");
        Check(g.guard.patrol.Length == FirstGuardRoute.Length && g.guard.patrol.Select(p => p.position).Zip(FirstGuardRoute, (a, b) => Vector3.Distance(a, b) < .01f).All(x => x),
            "Niveis: o vigilante 1 mantem a ronda de sempre (Ronda 0 a 4)");
        Check(g.secondGuardNormalPatrol.Length == 6 && g.secondGuardHardPatrol.Length == 8 && g.secondGuardNormalPatrol.All(g.secondGuardHardPatrol.Contains)
            && g.secondGuardHardPatrol.Except(g.secondGuardNormalPatrol).Select(p => p.name).OrderBy(n => n).SequenceEqual(new[] { "Ronda 2 · Arquivo de valores (só Difícil)", "Ronda 2 · Escritório (só Difícil)" }),
            "Niveis: ronda do vigilante 2 com 6 pontos no Normal e mais o Escritorio e o Arquivo no Dificil");
        // Partida e regresso pelo pátio oeste, por trás da fila de blocos (x = -24): a porta de serviço só é vigiada quando ele lá passa.
        var north = g.secondGuardNormalPatrol.First(p => p.name.Contains("(norte)")).position; var south = g.secondGuardNormalPatrol.First(p => p.name.Contains("(sul)")).position;
        var serviceSpot = g.secondGuardNormalPatrol.First(p => p.name.Contains("porta de serviço")).position;
        var patioZone = g.mapZones.First(z => z.id == "patio");
        var westPoints = new[] { north, south, g.secondGuardResetPosition };
        bool navigable = westPoints.Concat(g.secondGuardHardPatrol.Select(p => p.position)).All(p => NavMesh.SamplePosition(p, out var hit, .3f, NavMesh.AllAreas) && Vector3.Distance(Flat(hit.position), Flat(p)) < .3f);
        Check(navigable && westPoints.All(p => patioZone.Contains(p + Vector3.up) && HasPath(serviceSpot, p)) && Vector3.Distance(g.secondGuardResetPosition, new Vector3(-24, .06f, 20)) < .1f
            && Vector3.Distance(north, new Vector3(-24, 0, 50)) < .1f && Vector3.Distance(south, new Vector3(-24, 0, -35)) < .1f,
            "Rondas: partida (-24;20) e regresso por (-24;50) e (-24;-35), dentro do patio, no NavMesh e com caminho ate a porta de servico");
        Check(12 - north.x > g.difficulties[2].visionRange + 1, "Rondas: o regresso fica a " + (12 - north.x) + " m da parede oeste, fora do alcance de visao em todos os niveis");

        string looks1 = null, van = null;
        for (int level = 0; level < 3; level++)
        {
            var name = g.difficulties[level].name; bool easy = level == 0, hard = level == 2;
            NewGame((HeistGame.Difficulty)level); yield return null;
            Check(g.guard.gameObject.activeSelf && second.gameObject.activeSelf == !easy && g.Guards.Count() == (easy ? 1 : 2),
                "Niveis " + name + ": " + (easy ? "1 vigilante" : "2 vigilantes"));
            if (looks1 == null) { looks1 = GuardLooks(g.guard); van = VanLooks(); }
            Check(GuardLooks(g.guard) == looks1 && (easy || GuardLooks(second) == looks1) && VanIsNew() && VanLooks() == van,
                "Niveis " + name + ": mesmo modelo de vigilante e mesma carrinha nova que nos outros niveis");
            var lvl = g.difficulties[level];
            Check(g.guard.visionRange == lvl.visionRange && g.guard.chaseSpeed == lvl.chaseSpeed && g.guard.powerReactionDelay == lvl.powerReactionDelay && g.guard.patrolSpeed == firstPatrolSpeed,
                "Niveis " + name + ": vigilante 1 com " + lvl.visionRange + " m, perseguicao " + lvl.chaseSpeed + " m/s e ronda " + firstPatrolSpeed + " m/s");
            if (!easy)
                Check(second.patrol == (hard ? g.secondGuardHardPatrol : g.secondGuardNormalPatrol) && second.visionRange == lvl.secondGuard.visionRange
                    && second.patrolSpeed == lvl.secondGuard.patrolSpeed && second.chaseSpeed == lvl.secondGuard.chaseSpeed
                    && second.powerReactionDelay == lvl.powerReactionDelay && second.State == HeistGuard.Mode.Patrol
                    && Vector3.Distance(second.transform.position, g.secondGuardResetPosition) < .2f && !second.SeesPlayer(),
                    "Niveis " + name + ": vigilante 2 com a ronda do nivel, ronda a " + second.patrolSpeed + " m/s, visao " + second.visionRange + " m, perseguicao " + second.chaseSpeed + " m/s, no inicio da ronda e sem ver o jogador");
        }

        // Animações ligadas à velocidade real do agente: parado, a andar (ronda) e a correr (perseguição).
        NewGame(HeistGame.Difficulty.Normal); yield return null;
        foreach (var gd in g.Guards.ToArray())
        {
            var anim = gd.GetComponent<GuardAnimator>().animator;
            HidePlayer();
            var otherGuard = Other(gd); if (otherGuard != null) otherGuard.ResetGuard(new Vector3(49, .06f, 14));
            gd.ResetGuard(GuardSpot); gd.Agent.ResetPath();
            yield return new WaitForSeconds(.8f);
            int stopped = anim.GetInteger("Estado");
            gd.ResetGuard(GuardSpot); gd.enabled = true;
            yield return new WaitForSeconds(1.5f);
            int walking = anim.GetInteger("Estado"); float walkPace = anim.GetFloat("Ritmo"); float walkSpeed = gd.Agent.velocity.magnitude;
            gd.ResetGuard(GuardSpot); gd.transform.rotation = Quaternion.Euler(0, 180, 0);
            g.player.Teleport(new Vector3(24, .1f, 24), Quaternion.identity); Physics.SyncTransforms();
            yield return new WaitForSeconds(.8f);
            int running = anim.GetInteger("Estado"); float runPace = anim.GetFloat("Ritmo");
            gd.enabled = false; gd.ResetGuard(GuardSpot); HidePlayer();
            Check(stopped == GuardAnimator.Stopped && walking == GuardAnimator.Patrol && running == GuardAnimator.Chase && walkPace > .5f && runPace > .5f
                && Mathf.Abs(walkPace - walkSpeed / gd.GetComponent<GuardAnimator>().walkClipSpeed) < .35f,
                "Animacoes " + Who(gd.Number) + ": parado, andar a " + walkSpeed.ToString("0.0") + " m/s (ritmo " + walkPace.ToString("0.00") + ") e correr (ritmo " + runPace.ToString("0.00") + ")");
        }

        // Checkpoints: o nível gravado decide quantos vigilantes há e a ronda do vigilante 2.
        NewGame(HeistGame.Difficulty.Hard); g.SaveCheckpoint(1);
        g.SetDifficulty(HeistGame.Difficulty.Easy);
        Check(!second.gameObject.activeSelf && VanIsNew(), "Niveis: mudar para Facil desliga o vigilante 2 e mantem a carrinha nova");
        Check(g.LoadCheckpoint(1) && g.Level == HeistGame.Difficulty.Hard && second.gameObject.activeSelf && second.patrol == g.secondGuardHardPatrol
            && Vector3.Distance(second.transform.position, g.secondGuardResetPosition) < .2f, "Niveis: carregar checkpoint do Dificil repoe o vigilante 2 com a ronda do Dificil");
        NewGame(HeistGame.Difficulty.Easy); g.SaveCheckpoint(1); g.SetDifficulty(HeistGame.Difficulty.Normal);
        Check(second.gameObject.activeSelf && second.patrol == g.secondGuardNormalPatrol, "Niveis: mudar para Normal liga o vigilante 2 com a ronda do Normal");
        Check(g.LoadCheckpoint(1) && !second.gameObject.activeSelf && g.Guards.Count() == 1, "Niveis: carregar checkpoint do Facil fica com 1 vigilante");

        // Rondas no NavMesh: com as portas fechadas fica no pátio; cada porta aberta junta a parte do interior que lhe corresponde.
        NewGame(HeistGame.Difficulty.Hard); yield return new WaitForSeconds(1);
        var normal = g.secondGuardNormalPatrol.Select(p => p.position).ToArray();
        var hardRoute = g.secondGuardHardPatrol.Select(p => p.position).ToArray();
        var outside = g.secondGuardNormalPatrol.Where(p => p.name.Contains("Pátio")).Select(p => p.position).ToArray();
        var dock = g.secondGuardNormalPatrol.First(p => p.name.Contains("Cais")).position;
        var corridor = g.secondGuardNormalPatrol.First(p => p.name.Contains("Corredor B")).position;
        var office = g.secondGuardHardPatrol.First(p => p.name.Contains("Escritório")).position;
        var archive = g.secondGuardHardPatrol.First(p => p.name.Contains("Arquivo")).position;
        var brokenClosed = new List<string>();
        Check(outside.Length == 3 && Legs(outside, true, brokenClosed) && !HasPath(outside[0], dock) && !HasPath(outside[0], corridor) && second.skipUnreachablePoints && !g.guard.skipUnreachablePoints,
            "Rondas: portas fechadas, o vigilante 2 fica no patio (3 pontos ligados, sem caminho para o interior)" + (brokenClosed.Count > 0 ? ", falha " + string.Join(" ", brokenClosed) : ""));
        Item("loadingDoor").SetOpen(true, false); yield return new WaitForSeconds(1);
        var broken = new List<string>();
        Check(Legs(normal, true, broken) && !HasPath(corridor, office) && !HasPath(corridor, archive),
            "Rondas: so com o portao aberto a ronda do Normal fecha e o Escritorio e o Arquivo ficam de fora" + (broken.Count > 0 ? ", falha " + string.Join(" ", broken) : ""));
        Item("loadingDoor").SetOpen(false, false); Item("serviceDoor").SetOpen(true, false); yield return new WaitForSeconds(1);
        broken.Clear();
        Check(Legs(normal, true, broken), "Rondas: so com a porta de servico aberta a ronda do Normal fecha" + (broken.Count > 0 ? ", falha " + string.Join(" ", broken) : ""));
        Item("loadingDoor").SetOpen(true, false); Item("officeDoor").SetOpen(true, false); yield return new WaitForSeconds(1);
        Check(HasPath(corridor, office) && !HasPath(corridor, archive), "Rondas: com o escritorio aberto o Escritorio entra na ronda do Dificil, o Arquivo ainda nao");
        g.vaultDoor.SetOpen(true, false); yield return new WaitForSeconds(1);
        broken.Clear();
        Check(Legs(hardRoute, true, broken), "Rondas: com todas as portas abertas os 8 trocos da ronda do Dificil ficam completos" + (broken.Count > 0 ? ", falha " + string.Join(" ", broken) : ""));

        // Captura pelo vigilante 2 dá derrota (fora do modo de teste), já no Normal.
        NewGame(HeistGame.Difficulty.Normal);
        var spot = new Vector3(10.75f, .06f, 22);
        second.ResetGuard(spot); second.transform.rotation = Quaternion.identity; g.guard.ResetGuard(GuardSpot);
        g.player.Teleport(spot + new Vector3(0, .05f, .8f), Quaternion.identity); Physics.SyncTransforms();
        g.TestMode = false; second.enabled = true;
        float until = Time.realtimeSinceStartup + 1;
        while (g.Current != HeistGame.Page.Defeat && Time.realtimeSinceStartup < until) yield return null;
        g.TestMode = true; second.enabled = false;
        Check(g.Current == HeistGame.Page.Defeat && Time.timeScale == 0, "Niveis: captura pelo vigilante 2 da derrota no Normal");
        g.ClearProgress();
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

    static bool HasPath(Vector3 from, Vector3 to)
    {
        var path = new NavMeshPath();
        NavMesh.SamplePosition(from, out var a, 4, NavMesh.AllAreas); NavMesh.SamplePosition(to, out var b, 4, NavMesh.AllAreas);
        return NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
    }

    // Em patrulha normal os dois vigilantes não andam juntos: nunca ficam a menos de 4 m um do outro durante mais de 3 s seguidos.
    IEnumerator Spacing()
    {
        var scenarios = new (HeistGame.Difficulty level, float open, string name)[]
        {
            (HeistGame.Difficulty.Normal, -1, "Normal, vigilante 1 (1,8 m/s) atras do vigilante 2 (1,5 m/s) no Corredor B"),
            (HeistGame.Difficulty.Normal, 0, "Normal, entradas abertas desde o inicio"),
            (HeistGame.Difficulty.Normal, 40, "Normal, entradas abertas aos 40 s"),
            (HeistGame.Difficulty.Normal, 95, "Normal, entradas abertas aos 95 s"),
            (HeistGame.Difficulty.Hard, 0, "Dificil, todas as portas abertas desde o inicio"),
            (HeistGame.Difficulty.Hard, 60, "Dificil, todas as portas abertas aos 60 s"),
        };
        const float duration = 300;
        foreach (var s in scenarios)
        {
            NewGame(s.level); yield return null;
            var a = g.guard; var b = g.secondGuard;
            if (s.open < 0)
            {
                // O vigilante 2, mais lento, parte 4 m à frente do vigilante 1, no mesmo sentido (para o cais): o vigilante 1 tem de esperar.
                Item("loadingDoor").SetOpen(true, false); Item("serviceDoor").SetOpen(true, false);
                b.ResetGuard(new Vector3(24, .06f, 30));
            }
            g.van.SetOccupied(true); // jogador escondido na carrinha: ninguém o vê nem ouve
            a.enabled = b.enabled = true;
            float start = Time.time, run = 0, longest = 0, closest = float.MaxValue, near = 0, walkedA = 0, walkedB = 0, runStart = 0, longestAt = 0;
            Vector3 longestWhere = Vector3.zero; string longestHow = "";
            Vector3 lastA = a.transform.position, lastB = b.transform.position;
            bool opened = false, calm = true;
            Time.timeScale = 4;
            while (Time.time - start < duration)
            {
                if (!opened && Time.time - start >= Mathf.Max(0, s.open))
                {
                    opened = true;
                    Item("loadingDoor").SetOpen(true, false); Item("serviceDoor").SetOpen(true, false);
                    if (s.level == HeistGame.Difficulty.Hard) { Item("officeDoor").SetOpen(true, false); g.vaultDoor.SetOpen(true, false); }
                }
                yield return null;
                float d = Vector3.Distance(Vector3.ProjectOnPlane(a.transform.position, Vector3.up), Vector3.ProjectOnPlane(b.transform.position, Vector3.up));
                closest = Mathf.Min(closest, d);
                if (d < 4) { if (run == 0) runStart = Time.time - start; run += Time.deltaTime; near += Time.deltaTime; } else run = 0;
                if (run > longest)
                {
                    longest = run; longestAt = runStart; longestWhere = a.transform.position;
                    var va = a.Agent.velocity; var vb = b.Agent.velocity;
                    longestHow = va.sqrMagnitude < .1f || vb.sqrMagnitude < .1f ? "um parado" : Vector3.Dot(va.normalized, vb.normalized) > .3f ? "mesmo sentido" : "a cruzar";
                }
                walkedA += Vector3.Distance(lastA, a.transform.position); walkedB += Vector3.Distance(lastB, b.transform.position);
                lastA = a.transform.position; lastB = b.transform.position;
                calm &= a.State == HeistGuard.Mode.Patrol && b.State == HeistGuard.Mode.Patrol;
            }
            Time.timeScale = 1;
            a.enabled = b.enabled = false; g.van.SetOccupied(false);
            Check(calm && longest <= 3 && walkedA > 250 && walkedB > 250,
                "Afastamento " + s.name + " (" + duration + " s): no maximo " + longest.ToString("0.0") + " s seguidos a menos de 4 m (total " + near.ToString("0.0")
                + " s, minimo " + closest.ToString("0.0") + " m; mais longo aos " + longestAt.ToString("0") + " s perto de (" + longestWhere.x.ToString("0") + "; " + longestWhere.z.ToString("0") + "), " + longestHow + "); andaram " + walkedA.ToString("0") + " m e " + walkedB.ToString("0") + " m");
        }
        g.ClearProgress();
    }

    // Rádio do Difícil: quem o recebe, prioridades, pista no diário e mensagem.
    IEnumerator RadioRules()
    {
        var spotted = new Vector3(24, .1f, 29);
        var radioSound = g.sounds.FirstOrDefault(s => s.hz == HeistGame.RadioTone);
        Check(radioSound != null && radioSound.clip != null && radioSound.clip.length < 1, "Radio: som curto de radio (" + (radioSound != null && radioSound.clip != null ? radioSound.clip.length.ToString("0.00") + " s" : "sem som") + ")");

        // Fácil e Normal: ver o jogador não chama o outro vigilante.
        foreach (var level in new[] { HeistGame.Difficulty.Easy, HeistGame.Difficulty.Normal })
        {
            NewGame(level); yield return null;
            g.guard.ResetGuard(GuardSpot); g.guard.transform.rotation = Quaternion.Euler(0, 180, 0);
            if (g.secondGuard.gameObject.activeSelf) g.secondGuard.ResetGuard(new Vector3(24, .06f, 16));
            g.player.Teleport(spotted, Quaternion.identity); Physics.SyncTransforms();
            g.guard.enabled = true; yield return new WaitForSeconds(.5f); g.guard.enabled = false;
            Check(g.guard.State == HeistGuard.Mode.Chase && g.secondGuard.State == HeistGuard.Mode.Patrol && !g.Notes.ContainsKey("guardRadio") && !g.Feedback.Contains("a caminho"),
                "Radio: no " + g.LevelSettings.name + " os vigilantes nao comunicam por radio");
            HidePlayer();
        }

        // Difícil: primeira vez com pista no diário; depois só a mensagem.
        NewGame(HeistGame.Difficulty.Hard); yield return null;
        var a = g.guard; var b = g.secondGuard;
        a.ResetGuard(GuardSpot); a.transform.rotation = Quaternion.Euler(0, 180, 0); b.ResetGuard(new Vector3(24, .06f, 16));
        g.player.Teleport(spotted, Quaternion.identity); Physics.SyncTransforms();
        a.enabled = true; yield return null; yield return null; a.enabled = false;
        Check(a.State == HeistGuard.Mode.Chase && b.State == HeistGuard.Mode.Investigate && Vector3.Distance(b.LastKnown, spotted) < .3f
            && g.Notes.TryGetValue("guardRadio", out var note) && note == HeistGame.RadioNote && g.Feedback.StartsWith("Vigilante 2 a caminho.") && g.Feedback.Contains("Nova pista"),
            "Radio: o vigilante 1 ve o jogador, o vigilante 2 vai a ultima posicao, mensagem 'Vigilante 2 a caminho' e pista no diario da primeira vez");
        HidePlayer(); yield return null;
        a.ResetGuard(new Vector3(24, .06f, 16)); b.ResetGuard(GuardSpot); b.transform.rotation = Quaternion.Euler(0, 180, 0);
        g.player.Teleport(spotted, Quaternion.identity); Physics.SyncTransforms();
        int notes = g.Notes.Count;
        b.enabled = true; yield return null; yield return null; b.enabled = false;
        Check(b.State == HeistGuard.Mode.Chase && a.State == HeistGuard.Mode.Investigate && g.Feedback == "Vigilante 1 a caminho." && g.Notes.Count == notes,
            "Radio: o vigilante 2 ve o jogador e chama o vigilante 1 ('Vigilante 1 a caminho'), sem repetir a pista");
        HidePlayer();

        // Prioridades: o rádio vale como um aviso de câmara.
        a.ResetGuard(GuardSpot); b.ResetGuard(new Vector3(24, .06f, 16));
        b.Investigate(new Vector3(30, .1f, 34), HeistGuard.SearchPriority);
        Check(!g.Radio(a, spotted) && Vector3.Distance(b.LastKnown, new Vector3(30, .1f, 34)) < .1f, "Radio: nao interrompe uma procura do outro vigilante");
        b.ResetGuard(new Vector3(24, .06f, 16));
        b.Investigate(new Vector3(30, .1f, 34), HeistGuard.NoisePriority);
        Check(g.Radio(a, spotted) && Vector3.Distance(b.LastKnown, spotted) < .1f, "Radio: passa a frente de um ruido");
        b.ResetGuard(new Vector3(24, .06f, 16)); a.ResetGuard(GuardSpot);
        var board = BoardItem(1);
        b.InvestigatePower(1, board.transform.position);
        Check(g.Radio(a, spotted) && b.PowerCircuit == -1 && b.HasPendingPower(1) && a.State == HeistGuard.Mode.Patrol,
            "Radio: passa a frente de um quadro, que fica pendente; quem recebe o radio nao o volta a passar");
        foreach (var gd in g.Guards) { gd.enabled = false; gd.ResetGuard(GuardSpot); }
        g.ClearProgress();
    }
}
