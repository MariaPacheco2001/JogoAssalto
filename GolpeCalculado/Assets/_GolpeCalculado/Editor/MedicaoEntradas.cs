using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GolpeCalculado;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

// Medição das duas entradas para o GDD (não é um teste: não falha, só regista números).
// Um jogador automático faz o caminho até apanhar e até instalar o fusível, no Normal com os dois vigilantes:
//   portão de cargas:  pé-de-cabra -> portão -> fusível -> chave do escritório -> porta do escritório -> tomada
//   porta de serviço:  pé-de-cabra -> chave de serviço -> porta de serviço -> chave do escritório -> fusível -> porta do escritório -> tomada
// Dois modos, 16 execuções cada por entrada:
//   direto:    anda sempre, sem esperar (8 momentos das rondas × andar e correr);
//   cauteloso: no início de cada troço (num canto do caminho) espera enquanto VÊ um vigilante (linha de vista até ele) ao
//              alcance de deteção do nível e virado para si ou para algum ponto do troço; depois faz o troço sem parar
//              (16 momentos das rondas). Só usa o que um jogador veria: não sabe onde estão os vigilantes que não vê.
//              Cada espera dura no máximo 60 s. Com as coberturas ("Ambiente da missão/Coberturas"), nas duas entradas:
//              passa pelas que ficam perto do caminho, agacha-se e só avança depois de ver o vigilante passar e afastar-se
//              (ou, num troço curto, quando nenhum vigilante à vista está virado para ele); se um troço estiver à vista,
//              volta à cobertura mais próxima. Agachado, vê a partir de 0,9 m. Cada espera numa cobertura dura no máximo 90 s.
// Uso: Unity.exe -batchmode -projectPath <cópia> -executeMethod MedicaoEntradas.Run -medicao <ficheiro.txt> [-entrada portao|servico] -logFile <log>
[InitializeOnLoad]
public static class MedicaoEntradas
{
    static MedicaoEntradas()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (!SessionState.GetBool("MedicaoEntradas", false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
                new GameObject("Medicao das entradas").AddComponent<MedicaoEntradasBot>();
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool("MedicaoEntradas", false);
                EditorApplication.delayCall += () => EditorApplication.Exit(0);
            }
        };
    }

    [MenuItem("Golpe Calculado/Medir as duas entradas (Normal)")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(HeistBuilder.ScenePath);
        SessionState.SetBool("MedicaoEntradas", true);
        EditorApplication.isPlaying = true;
    }
}

public sealed class MedicaoEntradasBot : MonoBehaviour
{
    // As partidas espalham-se por uma volta da ronda mais longa (vigilante 2, cerca de 94 s).
    const float Lap = 96;
    const float Timeout = 600;
    const float MaxWait = 60;
    // Coberturas: espera máxima (a volta do vigilante 1 dura cerca de 70 s), desvio aceite para passar por uma, comprimento de um
    // troço curto e segundos seguidos sem um vigilante virado para o troço antes de avançar.
    const float MaxCoverWait = 90, MaxDetour = 14, ShortLeg = 12, ClearFor = 6;

    HeistGame g;
    readonly List<string> lines = new List<string>();

    sealed class Run
    {
        public string entrance, mode;
        public int phase;
        public bool running;
        public float pickup = -1, install = -1;
        public int noiseAlerts, seenBy1, seenBy2, waits;
        public float waitTime;
        public readonly List<string> where = new List<string>();
        public bool Seen => seenBy1 + seenBy2 > 0;
        public bool inside;
        public int seenOutside;
    }

    Vector3[] covers = new Vector3[0];

    HeistItem Item(string id) => g.Items.First(i => i.id == id);

    IEnumerator Start()
    {
        yield return null;
        g = FindFirstObjectByType<HeistGame>();
        g.TestMode = true; g.player.ExternalInput = true; g.van.ExternalInput = true;
        Time.captureDeltaTime = 1f / 50;
        var coverRoot = GameObject.Find("Ambiente da missão/Coberturas");
        if (coverRoot != null) covers = coverRoot.transform.Cast<Transform>().Select(c => c.Find("Ponto de espera").position).ToArray();
        var runs = new List<Run>();
        // -entrada portao | servico mede só uma das entradas (por omissão, as duas).
        var argv = Environment.GetCommandLineArgs();
        int only = Array.IndexOf(argv, "-entrada");
        var entrances = only >= 0 && only + 1 < argv.Length ? new[] { argv[only + 1] } : new[] { "portao", "servico" };
        foreach (var entrance in entrances)
        {
            var plan = new List<Run>();
            for (int phase = 0; phase < 8; phase++)
                foreach (bool running in new[] { false, true })
                    plan.Add(new Run { entrance = entrance, mode = "direto", phase = phase, running = running });
            for (int phase = 0; phase < 16; phase++)
                plan.Add(new Run { entrance = entrance, mode = "cauteloso", phase = phase });
            foreach (var run in plan)
            {
                yield return Play(run);
                runs.Add(run);
                string line = Label(run.entrance) + " " + run.mode + " fase " + run.phase + (run.mode == "direto" ? (run.running ? " a correr" : " a andar") : "") + ": apanhar "
                    + Secs(run.pickup) + ", instalar " + Secs(run.install) + ", ruido " + run.noiseAlerts + ", visto V1 " + run.seenBy1 + " V2 " + run.seenBy2
                    + ", esperas " + run.waits + " (" + run.waitTime.ToString("0.0") + " s)" + (run.where.Count > 0 ? " · visto em " + string.Join(" ", run.where) : "");
                lines.Add(line); Debug.Log("MEDICAO " + line);
            }
        }

        lines.Add("");
        lines.Add("Resumo: Normal, 2 vigilantes, 16 execucoes por entrada e modo. Direto = 8 momentos x andar/correr; cauteloso = 16 momentos, a andar.");
        lines.Add("Cauteloso: no inicio de cada troco espera enquanto ve um vigilante (linha de vista) ao alcance e virado para si ou para o troco; depois faz o troco sem parar; esperas de 60 s no maximo. Agacha-se nas coberturas perto do caminho e avanca depois de ver o vigilante afastar-se; 90 s no maximo por cobertura.");
        lines.Add("\"Visto antes de entrar\" conta so o caminho no patio ate abrir o portao ou a porta de servico; o resto (fusivel, escritorio, tomada) e comum as duas entradas.");
        lines.Add("");
        lines.Add("| Entrada | Modo | Apanhar o fusivel | Instalar o fusivel | Ruido atraiu um vigilante | Visto (execucoes) | Visto antes de entrar | Visto pelo V1 / V2 (execucoes) | Esperas (total / tempo) |");
        lines.Add("|---|---|---|---|---|---|---|---|---|");
        foreach (var entrance in entrances)
            foreach (var mode in new[] { "direto", "cauteloso" })
            {
                var some = runs.Where(r => r.entrance == entrance && r.mode == mode).ToList();
                string times(Func<Run, float> f) => mode == "direto"
                    ? Stat(some.Where(r => !r.running).Select(f)) + " a andar; " + Stat(some.Where(r => r.running).Select(f)) + " a correr"
                    : Stat(some.Select(f));
                lines.Add("| " + Label(entrance) + " | " + mode + " | " + times(r => r.pickup) + " | " + times(r => r.install) + " | "
                    + some.Count(r => r.noiseAlerts > 0) + "/" + some.Count + " (" + some.Sum(r => r.noiseAlerts) + " vezes) | "
                    + some.Count(r => r.Seen) + "/" + some.Count + " (" + some.Sum(r => r.seenBy1 + r.seenBy2) + " vezes) | "
                    + some.Count(r => r.seenOutside > 0) + "/" + some.Count + " | "
                    + some.Count(r => r.seenBy1 > 0) + " / " + some.Count(r => r.seenBy2 > 0) + " | "
                    + some.Sum(r => r.waits) + " / " + some.Sum(r => r.waitTime).ToString("0") + " s |");
            }
        foreach (var l in lines.Skip(lines.Count - 8)) Debug.Log("MEDICAO " + l);

        var args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args, "-medicao");
        if (index >= 0) { Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[index + 1]))); File.WriteAllLines(args[index + 1], lines); }
        Time.captureDeltaTime = 0;
        g.ClearProgress();
        EditorApplication.isPlaying = false;
    }

    static string Label(string entrance) => entrance == "portao" ? "Portao de cargas" : "Porta de servico";
    static string Secs(float s) => s < 0 ? "nao chegou" : s.ToString("0.0") + " s";

    // Média (mínimo a máximo) das execuções que chegaram, e quantas chegaram.
    static string Stat(IEnumerable<float> values)
    {
        var all = values.ToList(); var ok = all.Where(v => v >= 0).ToList();
        if (ok.Count == 0) return "- (0/" + all.Count + ")";
        string range = Mathf.Approximately(ok.Min(), ok.Max()) ? "" : " (" + ok.Min().ToString("0.0") + "-" + ok.Max().ToString("0.0") + ")";
        return ok.Average().ToString("0.0") + " s" + range + (ok.Count < all.Count ? " [" + ok.Count + "/" + all.Count + "]" : "");
    }

    IEnumerator Play(Run run)
    {
        g.ClearProgress(); g.Show(HeistGame.Page.Menu); g.RequestNewGame(); g.UI_SetDifficulty((int)HeistGame.Difficulty.Normal); g.UI_StartHeist();
        Vector3 start = g.player.transform.position; Quaternion startRotation = g.player.transform.rotation;

        // Partida desfasada: as rondas andam com o jogador escondido na carrinha.
        g.van.SetOccupied(true);
        float wait = run.phase * Lap / (run.mode == "direto" ? 8 : 16);
        for (float t = 0; t < wait; t += Time.deltaTime) yield return null;
        g.van.SetOccupied(false);
        g.player.Teleport(start, startRotation); Physics.SyncTransforms();

        int noise0 = g.NoiseAlerts;
        var chasing = g.Guards.ToDictionary(x => x, x => x.State == HeistGuard.Mode.Chase);
        float t0 = Time.time;
        var steps = run.entrance == "portao"
            ? new[] { "crowbar", "loadingDoor", "fuse", "officeKey", "officeDoor", "socket" }
            : new[] { "crowbar", "staffKey", "serviceDoor", "officeKey", "fuse", "officeDoor", "socket" };
        g.player.RunInput = run.running;
        foreach (var id in steps)
        {
            var target = Item(id);
            bool reached = false;
            yield return WalkTo(run, target, t0, ok => reached = ok, chasing);
            if (!reached) break;
            g.player.MoveInput = Vector2.zero;
            target.Use(g);
            // Normal: a caixa de alimentação abre a janela do fusível; o bot leva o de 16 A (o certo) e instala-o logo.
            if (id == "socket" && g.MinigameOpen) { g.DismissIntro(); g.InsertFuse(); g.CloseMinigame(); }
            if (g.Current != HeistGame.Page.Play) g.Show(HeistGame.Page.Play);
            if (target.kind == ItemKind.Door && (id == "loadingDoor" || id == "serviceDoor")) run.inside = true;
            if (target.kind == ItemKind.Door)
                for (float t = 0; t < 1; t += Time.deltaTime) { CountSightings(run, chasing); yield return null; }
            if (id == "fuse" && g.Has("fuse")) run.pickup = Time.time - t0;
            if (id == "socket" && g.VaultPower) run.install = Time.time - t0;
        }
        g.player.MoveInput = Vector2.zero; g.player.RunInput = false; g.player.CrouchInput = false;
        run.noiseAlerts = g.NoiseAlerts - noise0;
    }

    void CountSightings(Run run, Dictionary<HeistGuard, bool> chasing)
    {
        foreach (var guard in g.Guards)
        {
            bool now = guard.State == HeistGuard.Mode.Chase;
            if (now && !chasing[guard])
            {
                if (guard.Number == 1) run.seenBy1++; else run.seenBy2++;
                if (!run.inside) run.seenOutside++;
                var p = g.player.transform.position;
                run.where.Add("V" + guard.Number + "@" + p.x.ToString("0") + ";" + p.z.ToString("0"));
            }
            chasing[guard] = now;
        }
    }

    // O que o jogador vê: um vigilante com linha de vista a partir dos olhos do jogador, ao alcance de deteção do nível
    // (dito no briefing) e virado para o jogador ou para o ponto onde ele vai a seguir. Vigilantes fora de vista não contam.
    bool ThreatInSight(Vector3 next)
    {
        Vector3 from = g.player.transform.position;
        float length = Vector3.Distance(from, next);
        int samples = Mathf.Max(1, Mathf.CeilToInt(length / 2));
        for (int i = 0; i <= samples; i++)
            if (ThreatTo(Vector3.Lerp(from, next, (float)i / samples))) return true;
        return false;
    }

    bool ThreatTo(Vector3 next)
    {
        Vector3 eye = g.player.transform.position + Vector3.up * (g.player.IsCrouching ? .9f : 1.6f);
        foreach (var guard in g.Guards)
        {
            if (guard.State == HeistGuard.Mode.Chase) continue;
            Vector3 head = guard.transform.position + Vector3.up * 1.6f;
            if (Vector3.Distance(eye, head) > 45) continue;
            if (Physics.Linecast(eye, head, out var hit, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(guard.transform) && !hit.transform.IsChildOf(g.player.transform)) continue;
            float range = guard.visionRange + 3, cone = guard.visionAngle + 15;
            Vector3 forward = Vector3.ProjectOnPlane(guard.transform.forward, Vector3.up);
            Vector3 toPlayer = Vector3.ProjectOnPlane(g.player.transform.position - guard.transform.position, Vector3.up);
            Vector3 toNext = Vector3.ProjectOnPlane(next - guard.transform.position, Vector3.up);
            if (toPlayer.magnitude < range && Vector3.Angle(forward, toPlayer) < cone) return true;
            if (toNext.magnitude < range && Vector3.Angle(forward, toNext) < cone) return true;
        }
        return false;
    }

    // Ponto no chão onde o jogador consegue chegar e de onde alcança o objeto.
    bool Approach(HeistItem target, out Vector3 point)
    {
        var bounds = target.GetComponent<Collider>() != null ? target.GetComponent<Collider>().bounds : new Bounds(target.transform.position, Vector3.one * .2f);
        Vector3 center = bounds.center;
        float best = float.MaxValue; point = Vector3.zero;
        if (!NavMesh.SamplePosition(g.player.transform.position, out var from, 2, NavMesh.AllAreas)) return false;
        for (int i = 0; i < 16; i++)
        {
            float angle = i * Mathf.PI / 8;
            foreach (float r in new[] { .6f, 1f, 1.4f })
            {
                Vector3 flat = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                float half = Mathf.Abs(Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(flat.x), 0, Mathf.Abs(flat.z))));
                Vector3 c = new Vector3(center.x, g.player.transform.position.y, center.z) + flat * (half + r);
                if (!NavMesh.SamplePosition(c, out var hit, .5f, NavMesh.AllAreas)) continue;
                var path = new NavMeshPath();
                if (!NavMesh.CalculatePath(from.position, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                float length = 0;
                for (int k = 1; k < path.corners.Length; k++) length += Vector3.Distance(path.corners[k - 1], path.corners[k]);
                if (length < best) { best = length; point = hit.position; }
            }
        }
        return best < float.MaxValue;
    }

    static float PathLength(Vector3 a, Vector3 b, out Vector3[] corners)
    {
        corners = new Vector3[0];
        var path = new NavMeshPath();
        if (!NavMesh.SamplePosition(a, out var from, 2, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out var to, 2, NavMesh.AllAreas)
            || !NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return float.MaxValue;
        corners = path.corners;
        float length = 0;
        for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
        return length;
    }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    // Vai até ao objeto. No modo cauteloso, dentro do armazém, passa pelas coberturas que ficam perto do caminho.
    IEnumerator WalkTo(Run run, HeistItem target, float t0, Action<bool> done, Dictionary<HeistGuard, bool> chasing)
    {
        if (!Approach(target, out var goal)) { Debug.LogWarning("MEDICAO sem caminho para " + target.id); done(false); yield break; }
        var stops = new List<Vector3>();
        if (run.mode == "cauteloso" && run.inside)
        {
            Vector3 p = g.player.transform.position;
            float direct = PathLength(p, goal, out _);
            stops = covers.Where(c => Flat(c, p) > 1).Select(c => (c, first: PathLength(p, c, out _), rest: PathLength(c, goal, out _)))
                .Where(x => x.first + x.rest - direct < MaxDetour).OrderBy(x => x.first).Select(x => x.c).ToList();
        }
        stops.Add(goal);
        for (int i = 0; i < stops.Count; i++)
        {
            bool reached = false, cover = i < stops.Count - 1;
            yield return WalkPoint(run, stops[i], t0, ok => reached = ok, chasing, cover ? .12f : .35f);
            if (!reached) { done(false); yield break; }
            if (cover) yield return WaitAtCover(run, stops[i + 1], chasing);
        }
        done(true);
    }

    // Agachado atrás da cobertura: espera até ver um vigilante passar e afastar-se do troço seguinte, só com o que vê por cima dela.
    IEnumerator WaitAtCover(Run run, Vector3 next, Dictionary<HeistGuard, bool> chasing)
    {
        g.player.MoveInput = Vector2.zero; g.player.CrouchInput = true;
        float length = PathLength(g.player.transform.position, next, out var corners), walked = 0;
        var leg = new List<Vector3> { g.player.transform.position };
        for (int i = 1; i < corners.Length && walked < 14; i++)
        {
            float part = Vector3.Distance(corners[i - 1], corners[i]);
            for (float d = 0; d < part && walked < 14; d++, walked++) leg.Add(Vector3.Lerp(corners[i - 1], corners[i], d / part));
        }
        float start = Time.time, clearFor = 0;
        bool sighted = false, shortLeg = length < ShortLeg;
        while (Time.time - start < MaxCoverWait)
        {
            CountSightings(run, chasing);
            yield return null;
            foreach (var guard in g.Guards)
                // Um vigilante junto a uma porta da rua está a sair ou a entrar: não diz nada sobre quem ficou cá dentro.
                if (InSight(guard)) sighted = !new[] { "serviceDoor", "loadingDoor" }.Any(id => Flat(guard.transform.position, Item(id).transform.position) < 5);
            clearFor = leg.Any(ThreatTo) || !shortLeg && !sighted ? 0 : clearFor + Time.deltaTime;
            if (clearFor >= (shortLeg ? 1 : ClearFor)) break;
        }
        run.waits++; run.waitTime += Time.time - start;
        g.player.CrouchInput = false;
    }

    // O jogador vê a cabeça deste vigilante (linha de vista dos olhos, de pé ou agachado).
    bool InSight(HeistGuard guard)
    {
        Vector3 eye = g.player.transform.position + Vector3.up * (g.player.IsCrouching ? .9f : 1.6f), head = guard.transform.position + Vector3.up * 1.6f;
        return Vector3.Distance(eye, head) <= 45 && (!Physics.Linecast(eye, head, out var hit, ~0, QueryTriggerInteraction.Ignore)
            || hit.transform.IsChildOf(guard.transform) || hit.transform.IsChildOf(g.player.transform));
    }

    // Segue o caminho do NavMesh até ao ponto. No modo cauteloso pára enquanto vê um vigilante perigoso (60 s no máximo por espera)
    // ou, se houver uma cobertura a menos de 12 m, vai esconder-se lá.
    IEnumerator WalkPoint(Run run, Vector3 goal, float t0, Action<bool> done, Dictionary<HeistGuard, bool> chasing, float tolerance, bool look = true)
    {
        int retreats = 0;
        bool careful = look && run.mode == "cauteloso";
        var path = new NavMeshPath();
        float nextPath = 0, lastProgress = Time.time, waitStart = -1;
        Vector3 legAim = new Vector3(float.MaxValue, 0, 0);
        Vector3 lastPosition = g.player.transform.position;
        Vector3[] corners = new Vector3[0]; int corner = 0;
        while (Time.time - t0 < Timeout)
        {
            Vector3 p = g.player.transform.position;
            if (Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(goal.x, 0, goal.z)) < tolerance) { waitStart = EndWait(run, waitStart); done(true); yield break; }
            if (Time.time > nextPath)
            {
                nextPath = Time.time + .5f;
                NavMesh.SamplePosition(p, out var from, 2, NavMesh.AllAreas);
                if (NavMesh.CalculatePath(from.position, goal, NavMesh.AllAreas, path)) { corners = path.corners; corner = 1; }
            }
            while (corner < corners.Length - 1 && Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(corners[corner].x, 0, corners[corner].z)) < .3f) corner++;
            Vector3 aim = corner < corners.Length ? corners[corner] : goal;

            // Cauteloso: só decide no início de cada troço (onde ainda está ao abrigo do canto anterior). Espera enquanto vê um
            // vigilante ao alcance e virado para si ou para algum ponto do troço; depois de arrancar, faz o troço todo sem parar.
            bool newLeg = Vector3.Distance(aim, legAim) > .5f;
            bool hold = false;
            if (careful && (newLeg || waitStart >= 0))
            {
                hold = ThreatInSight(aim);
                if (hold && waitStart < 0 && run.inside && retreats < 3)
                {
                    var near = covers.Where(c => Flat(c, goal) > 1 && Flat(c, p) > 1).Select(c => (c, d: PathLength(p, c, out _))).Where(x => x.d < ShortLeg).OrderBy(x => x.d).ToList();
                    if (near.Count > 0)
                    {
                        retreats++;
                        yield return WalkPoint(run, near[0].c, t0, _ => { }, chasing, .12f, false);
                        yield return WaitAtCover(run, goal, chasing);
                        nextPath = 0; legAim = new Vector3(float.MaxValue, 0, 0); lastProgress = Time.time;
                        continue;
                    }
                }
                if (hold && waitStart < 0) { waitStart = Time.time; run.waits++; }
                if (hold && Time.time - waitStart >= MaxWait) hold = false;
                if (!hold) waitStart = EndWait(run, waitStart);
            }
            if (!hold) legAim = aim;

            if (hold)
            {
                g.player.MoveInput = Vector2.zero;
                lastProgress = Time.time;
            }
            else
            {
                Vector3 dir = Vector3.ProjectOnPlane(aim - p, Vector3.up);
                if (dir.sqrMagnitude > .0001f) g.player.transform.rotation = Quaternion.LookRotation(dir.normalized);
                g.player.MoveInput = Vector2.up;
                // Encravado (por exemplo numa esquina): recalcula o caminho.
                if (Vector3.Distance(p, lastPosition) > .5f) { lastPosition = p; lastProgress = Time.time; }
                else if (Time.time - lastProgress > 3) { nextPath = 0; lastProgress = Time.time; g.player.Teleport(p + g.player.transform.right * .2f, g.player.transform.rotation); }
            }
            CountSightings(run, chasing);
            yield return null;
        }
        waitStart = EndWait(run, waitStart);
        done(false);
    }

    // Fecha a espera em curso (se houver) e soma o tempo; devolve -1 (sem espera).
    static float EndWait(Run run, float waitStart)
    {
        if (waitStart >= 0) run.waitTime += Time.time - waitStart;
        return -1;
    }
}
