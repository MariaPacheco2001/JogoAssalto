using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using GolpeCalculado;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

// Decoração do armazém (só visual): nada novo pode mudar o NavMesh, os caminhos ou as linhas de visão.
// "Ambiente da missão/Decoração do armazém" tem três grupos:
//   Paredes e teto  — calhas, condutas, tubos, extintores, placas, quadros de avisos, aros das portas: sem colisores;
//   Faixas pintadas — faixas no chão: sem colisores;
//   Adereços no chão — paletes, barris, caixas, pneus, cones e empilhador: em cantos, com caixa de colisão,
//                      até 1,4 m de altura (menos o empilhador), longe dos caminhos e dos objetos interativos.
public sealed partial class IssueAuditProbe
{
    // MD5 do ficheiro do NavMesh gravado (Scenes/M02_AssaltoArmazem/NavMesh-Navegação armazém.asset).
    // Se o NavMesh for gerado outra vez de propósito, atualizar este valor e voltar a correr a medição das entradas.
    const string NavMeshMd5 = "37f9dafe613ef0c22a06ef58d958c333";
    const float PropMaxHeight = 1.4f, PathClearance = 1f, ItemClearance = 3f;

    static float FlatDistance(Bounds b, Vector3 p)
    {
        float dx = Mathf.Max(b.min.x - p.x, 0, p.x - b.max.x), dz = Mathf.Max(b.min.z - p.z, 0, p.z - b.max.z);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    static List<Vector3> Samples(Vector3[] corners, float step)
    {
        var list = new List<Vector3>();
        for (int i = 1; i < corners.Length; i++)
        {
            float len = Vector3.Distance(corners[i - 1], corners[i]);
            int n = Mathf.Max(1, Mathf.CeilToInt(len / step));
            for (int k = 0; k < n; k++) list.Add(Vector3.Lerp(corners[i - 1], corners[i], k / (float)n));
        }
        if (corners.Length > 0) list.Add(corners[corners.Length - 1]);
        return list;
    }

    static bool NavPath(Vector3 a, Vector3 b, out Vector3[] corners)
    {
        corners = null;
        if (!NavMesh.SamplePosition(a, out var ha, 2.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out var hb, 2.5f, NavMesh.AllAreas)) return false;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return false;
        corners = path.corners;
        return true;
    }

    IEnumerator Scenery()
    {
        NewGame(HeistGame.Difficulty.Hard);
        yield return null;
        var root = GameObject.Find("Ambiente da missão/Decoração do armazém");
        var walls = root != null ? root.transform.Find("Paredes e teto") : null;
        var paint = root != null ? root.transform.Find("Faixas pintadas") : null;
        var props = root != null ? root.transform.Find("Adereços no chão") : null;
        Check(walls != null && paint != null && props != null && props.childCount > 0,
            "Cenario: decoracao do armazem com paredes e teto, faixas pintadas e " + (props != null ? props.childCount : 0) + " aderecos no chao");
        if (props == null) yield break;

        // Shaders novos compilam (um erro deixa as paredes invisíveis).
        var shaders = new[] { "GolpeCalculado/Chão armazém", "GolpeCalculado/Parede em duas faixas", "GolpeCalculado/Triplanar" };
        Check(shaders.All(n => Shader.Find(n) != null && !ShaderUtil.ShaderHasError(Shader.Find(n))), "Cenario: shaders do chao e das paredes compilam sem erros");

        // Paredes, teto e faixas: nenhum colisor nem obstáculo de navegação.
        int extra = walls.GetComponentsInChildren<Collider>(true).Length + paint.GetComponentsInChildren<Collider>(true).Length
            + root.GetComponentsInChildren<NavMeshObstacle>(true).Length + root.GetComponentsInChildren<NavMeshModifier>(true).Length;
        Check(extra == 0, "Cenario: paredes e teto e faixas sem colisores; nenhuma peca com NavMeshObstacle ou NavMeshModifier");

        // Adereços do chão: uma caixa de colisão cada, baixos (menos o empilhador), longe dos objetos interativos.
        var items = FindObjectsByType<HeistItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var boxes = new List<(string name, Bounds b)>();
        bool shape = true, low = true, apart = true; float nearestItem = float.MaxValue;
        foreach (Transform p in props)
        {
            var cols = p.GetComponentsInChildren<Collider>(true);
            shape &= cols.Length == 1 && cols[0] is BoxCollider && !cols[0].isTrigger;
            if (cols.Length == 0) continue;
            var b = cols[0].bounds; boxes.Add((p.name, b));
            if (!p.name.StartsWith("Empilhador")) low &= b.max.y <= PropMaxHeight + .05f;
            float d = items.Min(i => FlatDistance(b, i.transform.position));
            nearestItem = Mathf.Min(nearestItem, d); apart &= d > ItemClearance;
        }
        Check(shape, "Cenario: cada adereco do chao tem uma so caixa de colisao (sem triggers)");
        Check(low, "Cenario: aderecos do chao com no maximo " + PropMaxHeight + " m de altura (menos o empilhador), abaixo dos olhos dos vigilantes");
        Check(apart, "Cenario: aderecos a mais de " + ItemClearance + " m dos objetos interativos (o mais perto a " + nearestItem.ToString("0.0") + " m)");

        // NavMesh gravado igual.
        var surface = FindAnyObjectByType<NavMeshSurface>();
        string navPath = surface != null && surface.navMeshData != null ? AssetDatabase.GetAssetPath(surface.navMeshData) : null;
        string md5 = "";
        if (navPath != null) using (var h = MD5.Create()) md5 = string.Concat(h.ComputeHash(File.ReadAllBytes(navPath)).Select(x => x.ToString("x2")));
        Check(md5 == NavMeshMd5, "Cenario: NavMesh gravado igual (" + (md5.Length > 8 ? md5.Substring(0, 8) : "sem ficheiro") + ")");

        // Caminhos com as portas abertas (sem o recorte dos obstáculos das portas).
        var obstacles = FindObjectsByType<NavMeshObstacle>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(o => o.enabled).ToArray();
        foreach (var o in obstacles) o.enabled = false;
        yield return null; yield return null;

        var patrols = new[] { g.guard.patrol, g.secondGuardNormalPatrol, g.secondGuardHardPatrol }.Where(p => p != null && p.Length > 1).ToArray();
        var guardPaths = new List<Vector3[]>(); var playerPaths = new List<Vector3[]>();
        foreach (var patrol in patrols)
            for (int i = 0; i < patrol.Length; i++)
                if (NavPath(patrol[i].position, patrol[(i + 1) % patrol.Length].position, out var c)) guardPaths.Add(c);
        var targets = items.Where(i => i.gameObject.activeInHierarchy).Select(i => i.transform.position).ToList();
        foreach (var patrol in patrols) foreach (var pt in patrol) foreach (var t in targets)
            if (NavPath(pt.position, t, out var c)) guardPaths.Add(c);
        Vector3 start = g.player.transform.position;
        var spots = new List<Vector3> { start }; spots.AddRange(targets);
        for (int i = 0; i < spots.Count; i++) for (int j = i + 1; j < spots.Count; j++)
            if (NavPath(spots[i], spots[j], out var c)) playerPaths.Add(c);
        foreach (var o in obstacles) o.enabled = true;
        yield return null;

        // Distância dos adereços a todos os caminhos.
        float closest = float.MaxValue; string closestName = "";
        foreach (var path in guardPaths.Concat(playerPaths))
            foreach (var s in Samples(path, .1f))
                foreach (var (name, b) in boxes)
                {
                    float d = FlatDistance(b, s);
                    if (d < closest) { closest = d; closestName = name; }
                }
        Check(closest >= PathClearance, "Cenario: aderecos a pelo menos " + PathClearance + " m dos " + (guardPaths.Count + playerPaths.Count)
            + " caminhos do NavMesh (rondas, rondas ate cada objeto, jogador entre objetos); o mais perto: " + closestName + " a " + closest.ToString("0.00") + " m");

        // Linhas de visão: iguais com e sem a decoração.
        var eyes = new List<(Vector3 p, float range)>();
        foreach (var path in guardPaths.Take(patrols.Sum(p => p.Length))) foreach (var s in Samples(path, 1f)) eyes.Add((s + Vector3.up * g.guard.eyeHeight, 20));
        foreach (var cam in FindObjectsByType<HeistCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) eyes.Add((cam.lens.position, cam.range));
        var cells = new HashSet<Vector3Int>(); var points = new List<Vector3>();
        foreach (var path in playerPaths) foreach (var s in Samples(path, .5f))
            if (cells.Add(Vector3Int.RoundToInt(s * 2))) points.Add(s);
        var heights = new[] { .7f, 1.1f, 1.15f };
        var before = new List<bool>();
        void Cast(List<bool> into)
        {
            foreach (var (eye, range) in eyes) foreach (var p in points)
            {
                if ((p - eye).sqrMagnitude > range * range) continue;
                foreach (float hgt in heights) into.Add(Physics.Linecast(eye, p + Vector3.up * hgt, ~0, QueryTriggerInteraction.Ignore));
            }
        }
        Cast(before);
        root.SetActive(false); Physics.SyncTransforms();
        var without = new List<bool>(); Cast(without);
        root.SetActive(true); Physics.SyncTransforms();
        int changed = before.Where((v, i) => v != without[i]).Count();
        Check(before.Count == without.Count && before.Count > 10000 && changed == 0,
            "Cenario: linhas de visao iguais com e sem decoracao (" + before.Count + " linhas de " + eyes.Count + " pontos de ronda e camaras para "
            + points.Count + " pontos dos caminhos do jogador; diferentes: " + changed + ")");

        // Controlo: o mesmo teste deteta uma caixa alta posta em cima de um caminho do jogador.
        var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
        probe.transform.position = points[points.Count / 2] + Vector3.up * 1.25f; probe.transform.localScale = new Vector3(1, 2.5f, 1);
        Physics.SyncTransforms();
        var withProbe = new List<bool>(); Cast(withProbe);
        DestroyImmediate(probe); Physics.SyncTransforms();
        int detected = before.Where((v, i) => v != withProbe[i]).Count();
        Check(detected > 0, "Cenario: controlo do teste das linhas de visao (uma caixa de 2,5 m num caminho muda " + detected + " linhas)");
    }
}
