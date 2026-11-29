using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GolpeCalculado;
using UnityEngine;
using UnityEngine.AI;

// Previsibilidade (RNF01): o mesmo estímulo, repetido 5 vezes, dá sempre a mesma reação em cada nível,
// com os dois vigilantes e o rádio do Difícil. Uma reação é igual se for dos mesmos vigilantes, para o mesmo
// destino (até 0,1 m) e no mesmo tempo (até 0,2 s de diferença em relação à primeira repetição).
public sealed partial class IssueAuditProbe
{
    const int Repeats = 5;
    const float TimeTolerance = .2f;
    static readonly Vector3 GuardSpot = new Vector3(24, .06f, 34);

    // Reação de um vigilante a um estímulo: destino e segundos desde o estímulo (-1 se não reagiu).
    struct Reaction
    {
        public int guard;
        public Vector3 destination;
        public float time;
    }

    static string Who(int number) => "Vigilante " + number;

    // Compara as repetições com a primeira e regista a percentagem de reações iguais.
    void Predictable(string name, List<Reaction[]> runs, System.Func<Reaction[], bool> expected, string expectation)
    {
        var first = runs[0];
        int same = 0; float worst = 0;
        foreach (var run in runs)
        {
            bool equal = run.Length == first.Length;
            for (int i = 0; equal && i < run.Length; i++)
            {
                equal = run[i].guard == first[i].guard && Vector3.Distance(run[i].destination, first[i].destination) < .1f
                    && Mathf.Abs(run[i].time - first[i].time) <= TimeTolerance;
                worst = Mathf.Max(worst, Mathf.Abs(run[i].time - first[i].time));
            }
            if (equal) same++;
        }
        int percent = Mathf.RoundToInt(100f * same / runs.Count);
        string reaction = first.Length == 0 ? "ninguem reage"
            : string.Join(" + ", first.Select(r => Who(r.guard) + " para (" + r.destination.x.ToString("0.0") + "; " + r.destination.z.ToString("0.0") + ") em " + r.time.ToString("0.00") + " s"));
        Check(percent == 100 && runs.Count >= Repeats && expected(first),
            "Previsibilidade " + name + ": " + percent + "% reacoes iguais (" + same + "/" + runs.Count + ", variacao max " + worst.ToString("0.00") + " s) · " + reaction + " · esperado " + expectation);
    }

    HeistGuard Other(HeistGuard guard) => g.Guards.FirstOrDefault(x => x != guard);

    // Os dois vigilantes parados: o que reage no sítio indicado e o outro longe, no pátio (sem caminho para o interior com as portas fechadas).
    void PlaceGuards(HeistGuard main, Vector3 spot, float yaw)
    {
        foreach (var gd in g.Guards) gd.enabled = false;
        var other = Other(main);
        if (other != null) other.ResetGuard(g.secondGuardResetPosition);
        main.ResetGuard(spot); main.transform.rotation = Quaternion.Euler(0, yaw, 0);
        foreach (var c in Cameras()) c.ResetObservation();
        Physics.SyncTransforms();
    }

    // Segue os vigilantes até "done" (ou até ao limite) e regista quando cada um começou a reagir.
    IEnumerator Follow(float start, float limit, System.Func<HeistGuard, bool> reacting, Reaction[] result, System.Func<bool> done = null)
    {
        var guards = g.Guards.ToArray();
        var times = new float[guards.Length];
        for (int i = 0; i < times.Length; i++) times[i] = -1;
        while (Time.time < start + limit)
        {
            for (int i = 0; i < guards.Length; i++)
                if (times[i] < 0 && reacting(guards[i])) { times[i] = Time.time - start; result[i] = new Reaction { guard = guards[i].Number, destination = guards[i].LastKnown, time = times[i] }; }
            if (done != null && done()) break;
            yield return null;
        }
    }

    static Reaction[] Reacted(Reaction[] all) => all.Where(r => r.guard > 0).OrderBy(r => r.guard).ToArray();

    // Uma câmara a funcionar e o ponto no chão 3,5 m à frente dela (dentro do armazém), para pôr lá o jogador.
    bool CameraSpot(out HeistCamera camera, out Vector3 spot)
    {
        foreach (var c in Cameras().Where(c => c.Powered && c.gameObject.activeInHierarchy))
        {
            Vector3 ahead = Vector3.ProjectOnPlane(c.lens.forward, Vector3.up).normalized;
            if (Physics.Raycast(c.lens.position + ahead * 3.5f, Vector3.down, out var ground, 10, ~0, QueryTriggerInteraction.Ignore))
            {
                camera = c; spot = ground.point + Vector3.up * .06f;
                if (!g.InMapZone("patio", spot) && NavMesh.SamplePosition(spot, out _, 1, NavMesh.AllAreas)) return true;
            }
        }
        camera = null; spot = Vector3.zero;
        return false;
    }

    IEnumerator Predictability()
    {
        for (int level = 0; level < 3; level++)
        {
            var settings = g.difficulties[level];
            bool hard = level == 2;
            NewGame((HeistGame.Difficulty)level); yield return null;
            var guards = g.Guards.ToArray();
            string lv = settings.name;

            // ---------- Câmara: avisa o vigilante mais perto; no Difícil o outro vai por rádio ----------
            // Câmaras paradas na posição de base (sem varrimento) antes de escolher o ponto à frente de uma.
            var sweeps = Cameras().Select(c => c.sweepSpeed).ToArray();
            foreach (var c in Cameras()) c.sweepSpeed = 0;
            yield return null;
            bool found = CameraSpot(out var camera, out var cameraSpot);
            Check(found, "Previsibilidade " + lv + ": ha uma camara com chao a frente para o teste");
            if (found)
            {
                foreach (var main in guards)
                {
                    var runs = new List<Reaction[]>();
                    for (int r = 0; r < Repeats; r++)
                    {
                        HidePlayer(); yield return null;
                        PlaceGuards(main, GuardSpot, 0);
                        var result = new Reaction[guards.Length];
                        g.player.Teleport(cameraSpot, Quaternion.identity); Physics.SyncTransforms();
                        yield return Follow(Time.time, camera.exposureToReport + 1.5f, x => x.State == HeistGuard.Mode.Investigate, result);
                        runs.Add(Reacted(result));
                        HidePlayer();
                    }
                    int n = main.Number;
                    Predictable(lv + " camera com o " + Who(n) + " mais perto", runs,
                        f => f.Length == (hard ? 2 : 1) && f.Any(x => x.guard == n && Vector3.Distance(x.destination, cameraSpot) < .2f && Mathf.Abs(x.time - settings.cameraReportTime) < TimeTolerance),
                        Who(n) + " a investigar em " + settings.cameraReportTime + " s" + (hard ? " e o outro por radio" : ""));
                    if (hard)
                    {
                        var radio = runs.Select(x => x.Where(y => y.guard != n).ToArray()).ToList();
                        Predictable(lv + " radio depois da camera (" + Who(n) + " avisa)", radio,
                            f => f.Length == 1 && Vector3.Distance(f[0].destination, cameraSpot) < .2f && Mathf.Abs(f[0].time - settings.cameraReportTime) < TimeTolerance,
                            "o outro vigilante vai a mesma posicao no mesmo instante");
                    }
                }
            }
            for (int i = 0; i < sweeps.Length; i++) Cameras()[i].sweepSpeed = sweeps[i];

            // ---------- Visão: a 13,5 m só o Normal e o Difícil veem; a 16,5 m só o Difícil ----------
            float[] distances = { 13.5f, 16.5f };
            bool[] expectedSeen = { level >= 1, level >= 2 };
            foreach (var main in guards)
            {
                for (int d = 0; d < 2; d++)
                {
                    var runs = new List<Reaction[]>();
                    Vector3 playerSpot = new Vector3(24, .1f, 34 - distances[d]);
                    for (int r = 0; r < Repeats; r++)
                    {
                        HidePlayer(); yield return null;
                        PlaceGuards(main, GuardSpot, 180);
                        var result = new Reaction[guards.Length];
                        g.player.Teleport(playerSpot, Quaternion.identity); Physics.SyncTransforms();
                        main.enabled = true;
                        yield return Follow(Time.time, .8f, x => x == main ? x.State == HeistGuard.Mode.Chase : x.State == HeistGuard.Mode.Investigate, result);
                        main.enabled = false;
                        runs.Add(Reacted(result));
                    }
                    int n = main.Number; bool seen = expectedSeen[d];
                    Predictable(lv + " visao do " + Who(n) + " a " + distances[d] + " m", runs,
                        f => seen ? f.Length == (hard ? 2 : 1) && f.Any(x => x.guard == n && x.time < .2f) : f.Length == 0,
                        seen ? "visto logo" + (hard ? " e o outro vigilante avisado por radio" : "") : "nao visto");
                    if (hard && seen)
                    {
                        var radio = runs.Select(x => x.Where(y => y.guard != n).ToArray()).ToList();
                        Predictable(lv + " radio depois da visao (" + Who(n) + " ve o jogador)", radio,
                            f => f.Length == 1 && Vector3.Distance(f[0].destination, playerSpot) < .3f && f[0].time < .2f,
                            "o outro vigilante vai a ultima posicao conhecida");
                    }
                }
            }
            HidePlayer();

            // ---------- Falha elétrica no quadro B ----------
            var board = BoardItem(0);
            NavMesh.SamplePosition(board.transform.position, out var boardHit, 4, NavMesh.AllAreas);
            Vector3 farInside = new Vector3(49, .06f, 14);
            foreach (var main in guards)
            {
                var runs = new List<Reaction[]>();
                bool otherFree = true;
                for (int r = 0; r < Repeats; r++)
                {
                    HidePlayer(); yield return null;
                    PlaceGuards(main, boardHit.position, 0);
                    var other = Other(main);
                    if (other != null) other.ResetGuard(farInside);
                    g.Circuits[0] = true; g.ApplyCircuits();
                    var result = new Reaction[guards.Length];
                    g.ToggleCircuit(0);
                    yield return Follow(Time.time, settings.powerReactionDelay + 1.5f, x => x.PowerCircuit == 0, result);
                    if (!hard && other != null) otherFree &= !other.HasPendingPower(0) && other.PowerCircuit == -1;
                    runs.Add(Reacted(result));
                    g.Circuits[0] = true; g.ApplyCircuits();
                    foreach (var gd in guards) gd.ResetGuard(GuardSpot);
                }
                int n = main.Number;
                Predictable(lv + " falha eletrica com o " + Who(n) + " junto ao quadro", runs,
                    f => (hard && guards.Length > 1 ? f.Length == 2 : f.Length == 1 && f[0].guard == n) && otherFree
                        && f.All(x => Mathf.Abs(x.time - settings.powerReactionDelay) < TimeTolerance && Vector3.Distance(x.destination, board.transform.position) < .2f),
                    (hard && guards.Length > 1 ? "os dois vigilantes partem" : "so o " + Who(n) + " parte") + " para o quadro em " + settings.powerReactionDelay + " s");
            }

            // ---------- Ruído: vai quem está dentro do alcance ----------
            Vector3 noise = new Vector3(24, .1f, 38);
            foreach (var main in guards)
            {
                var runs = new List<Reaction[]>();
                for (int r = 0; r < Repeats; r++)
                {
                    PlaceGuards(main, GuardSpot, 0);
                    var result = new Reaction[guards.Length];
                    float start = Time.time;
                    g.Noise(noise, 12);
                    yield return Follow(start, .3f, x => x.State == HeistGuard.Mode.Investigate, result);
                    runs.Add(Reacted(result));
                }
                int n = main.Number;
                Predictable(lv + " ruido perto do " + Who(n), runs,
                    f => f.Length == 1 && f[0].guard == n && Vector3.Distance(f[0].destination, noise) < .1f && f[0].time < .05f,
                    "so o " + Who(n) + " (o outro esta fora do alcance) vai logo a origem do som");
            }
            if (guards.Length > 1)
            {
                var runs = new List<Reaction[]>();
                for (int r = 0; r < Repeats; r++)
                {
                    PlaceGuards(g.guard, GuardSpot, 0);
                    g.secondGuard.ResetGuard(new Vector3(24, .06f, 44));
                    var result = new Reaction[guards.Length];
                    float start = Time.time;
                    g.Noise(noise, 12);
                    yield return Follow(start, .3f, x => x.State == HeistGuard.Mode.Investigate, result);
                    runs.Add(Reacted(result));
                }
                Predictable(lv + " ruido com os dois vigilantes no alcance", runs,
                    f => f.Length == 2 && f.All(x => Vector3.Distance(x.destination, noise) < .1f && x.time < .05f), "os dois vao logo a origem do som");
            }
            foreach (var gd in guards) { gd.enabled = false; gd.ResetGuard(GuardSpot); }
        }
        g.ClearProgress();
    }
}
