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
// Um jogador automático faz o caminho até apanhar o fusível, no Normal com os dois vigilantes:
//   portão de cargas:  pé-de-cabra -> portão -> fusível
//   porta de serviço:  pé-de-cabra -> chave de serviço -> porta de serviço -> fusível (o fusível precisa do pé-de-cabra)
// Cada entrada corre 16 vezes: 8 momentos diferentes das rondas (partida desfasada 1/8 da volta do vigilante 1) × andar e correr.
// Uso: Unity.exe -batchmode -projectPath <cópia> -executeMethod MedicaoEntradas.Run -medicao <ficheiro.txt> -logFile <log>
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
    // Volta da ronda do vigilante 1 (medida em 2026-11-24): as 8 partidas espalham-se por ela.
    const float GuardLap = 69;
    const float Timeout = 300;

    HeistGame g;
    readonly List<string> lines = new List<string>();

    struct Run
    {
        public string entrance;
        public int phase;
        public bool running;
        public float seconds;
        public int noiseAlerts, sightings;
        public bool finished;
    }

    HeistItem Item(string id) => g.Items.First(i => i.id == id);

    IEnumerator Start()
    {
        yield return null;
        g = FindFirstObjectByType<HeistGame>();
        g.TestMode = true; g.player.ExternalInput = true; g.van.ExternalInput = true;
        Time.captureDeltaTime = 1f / 50;
        var runs = new List<Run>();
        foreach (var entrance in new[] { "portao", "servico" })
            for (int phase = 0; phase < 8; phase++)
                foreach (bool running in new[] { false, true })
                {
                    var run = new Run { entrance = entrance, phase = phase, running = running };
                    yield return Play(run, r => run = r);
                    runs.Add(run);
                    string line = (entrance == "portao" ? "Portao" : "Servico") + " fase " + phase + " " + (running ? "a correr" : "a andar") + ": "
                        + (run.finished ? run.seconds.ToString("0.0") + " s" : "nao chegou ao fusivel") + ", ruido atraiu " + run.noiseAlerts + " vez(es), visto " + run.sightings + " vez(es)";
                    lines.Add(line); Debug.Log("MEDICAO " + line);
                }

        lines.Add("");
        lines.Add("Resumo (Normal, 2 vigilantes, 16 execucoes por entrada: 8 fases x andar/correr)");
        foreach (var entrance in new[] { "portao", "servico" })
        {
            var mine = runs.Where(r => r.entrance == entrance).ToList();
            string label = entrance == "portao" ? "Portao de cargas" : "Porta de servico";
            foreach (bool running in new[] { false, true })
            {
                var some = mine.Where(r => r.running == running && r.finished).Select(r => r.seconds).ToList();
                lines.Add(label + (running ? ", a correr" : ", a andar") + ": tempo ate ao fusivel media " + (some.Count > 0 ? some.Average().ToString("0.0") : "-")
                    + " s (min " + (some.Count > 0 ? some.Min().ToString("0.0") : "-") + ", max " + (some.Count > 0 ? some.Max().ToString("0.0") : "-") + ", " + some.Count + "/8 chegaram)");
            }
            lines.Add(label + ": o ruido atraiu um vigilante em " + mine.Count(r => r.noiseAlerts > 0) + "/16 execucoes (" + mine.Sum(r => r.noiseAlerts) + " vezes no total); "
                + "um vigilante viu o jogador em " + mine.Count(r => r.sightings > 0) + "/16 execucoes (" + mine.Sum(r => r.sightings) + " vezes no total)");
        }
        foreach (var l in lines.Skip(lines.Count - 7)) Debug.Log("MEDICAO " + l);

        var args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args, "-medicao");
        if (index >= 0) { Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[index + 1]))); File.WriteAllLines(args[index + 1], lines); }
        Time.captureDeltaTime = 0;
        g.ClearProgress();
        EditorApplication.isPlaying = false;
    }

    IEnumerator Play(Run run, Action<Run> done)
    {
        g.ClearProgress(); g.Show(HeistGame.Page.Menu); g.RequestNewGame(); g.UI_SetDifficulty((int)HeistGame.Difficulty.Normal); g.UI_StartHeist();
        Vector3 start = g.player.transform.position; Quaternion startRotation = g.player.transform.rotation;

        // Partida desfasada: as rondas andam com o jogador escondido na carrinha.
        g.van.SetOccupied(true);
        float wait = run.phase * GuardLap / 8;
        for (float t = 0; t < wait; t += Time.deltaTime) yield return null;
        g.van.SetOccupied(false);
        g.player.Teleport(start, startRotation); Physics.SyncTransforms();

        int noise0 = g.NoiseAlerts;
        var chasing = g.Guards.ToDictionary(x => x, x => x.State == HeistGuard.Mode.Chase);
        float t0 = Time.time;
        var steps = run.entrance == "portao" ? new[] { "crowbar", "loadingDoor", "fuse" } : new[] { "crowbar", "staffKey", "serviceDoor", "fuse" };
        g.player.RunInput = run.running;
        foreach (var id in steps)
        {
            var target = Item(id);
            bool reached = false;
            while (!reached && Time.time - t0 < Timeout)
            {
                yield return WalkTo(target, t0, ok => reached = ok, chasing, () => run.sightings++);
                if (!reached) break;
            }
            if (!reached) break;
            g.player.MoveInput = Vector2.zero;
            target.Use(g);
            if (g.Current != HeistGame.Page.Play) g.Show(HeistGame.Page.Play);
            if (target.kind == ItemKind.Door)
                for (float t = 0; t < 1; t += Time.deltaTime) { CountSightings(chasing, () => run.sightings++); yield return null; }
            if (id == "fuse" && g.Has("fuse")) { run.finished = true; run.seconds = Time.time - t0; }
        }
        g.player.MoveInput = Vector2.zero; g.player.RunInput = false;
        run.noiseAlerts = g.NoiseAlerts - noise0;
        done(run);
    }

    void CountSightings(Dictionary<HeistGuard, bool> chasing, Action seen)
    {
        foreach (var guard in g.Guards)
        {
            bool now = guard.State == HeistGuard.Mode.Chase;
            if (now && !chasing[guard]) seen();
            chasing[guard] = now;
        }
    }

    // Ponto no chão onde o jogador consegue chegar e de onde alcança o objeto (a menos de 1,8 m do centro).
    bool Approach(HeistItem target, out Vector3 point)
    {
        var bounds = target.GetComponent<Collider>() != null ? target.GetComponent<Collider>().bounds : new Bounds(target.transform.position, Vector3.one * .2f);
        Vector3 center = bounds.center;
        var candidates = new List<Vector3>();
        for (int i = 0; i < 16; i++)
        {
            float angle = i * Mathf.PI / 8;
            foreach (float r in new[] { .6f, 1f, 1.4f })
            {
                Vector3 flat = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                float half = Mathf.Abs(Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(flat.x), 0, Mathf.Abs(flat.z))));
                candidates.Add(new Vector3(center.x, g.player.transform.position.y, center.z) + flat * (half + r));
            }
        }
        float best = float.MaxValue; point = Vector3.zero;
        foreach (var c in candidates)
        {
            if (!NavMesh.SamplePosition(c, out var hit, .5f, NavMesh.AllAreas)) continue;
            var path = new NavMeshPath();
            if (!NavMesh.SamplePosition(g.player.transform.position, out var from, 2, NavMesh.AllAreas)) continue;
            if (!NavMesh.CalculatePath(from.position, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
            float length = 0;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            if (length < best) { best = length; point = hit.position; }
        }
        return best < float.MaxValue;
    }

    // Segue o caminho do NavMesh até ao objeto, a andar ou a correr, virando o jogador para o próximo canto.
    IEnumerator WalkTo(HeistItem target, float t0, Action<bool> done, Dictionary<HeistGuard, bool> chasing, Action seen)
    {
        if (!Approach(target, out var goal)) { Debug.LogWarning("MEDICAO sem caminho para " + target.id); done(false); yield break; }
        var path = new NavMeshPath();
        float nextPath = 0, lastProgress = Time.time; Vector3 lastPosition = g.player.transform.position;
        Vector3[] corners = new Vector3[0]; int corner = 0;
        while (Time.time - t0 < Timeout)
        {
            Vector3 p = g.player.transform.position;
            if (Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(goal.x, 0, goal.z)) < .35f) { done(true); yield break; }
            if (Time.time > nextPath)
            {
                nextPath = Time.time + .5f;
                NavMesh.SamplePosition(p, out var from, 2, NavMesh.AllAreas);
                if (NavMesh.CalculatePath(from.position, goal, NavMesh.AllAreas, path)) { corners = path.corners; corner = 1; }
            }
            while (corner < corners.Length - 1 && Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(corners[corner].x, 0, corners[corner].z)) < .3f) corner++;
            Vector3 aim = corner < corners.Length ? corners[corner] : goal;
            Vector3 dir = Vector3.ProjectOnPlane(aim - p, Vector3.up);
            if (dir.sqrMagnitude > .0001f) g.player.transform.rotation = Quaternion.LookRotation(dir.normalized);
            g.player.MoveInput = Vector2.up;
            // Encravado (por exemplo numa esquina): recalcula o caminho.
            if (Vector3.Distance(p, lastPosition) > .5f) { lastPosition = p; lastProgress = Time.time; }
            else if (Time.time - lastProgress > 3) { nextPath = 0; lastProgress = Time.time; g.player.Teleport(p + g.player.transform.right * .2f, g.player.transform.rotation); }
            CountSightings(chasing, seen);
            yield return null;
        }
        done(false);
    }
}
