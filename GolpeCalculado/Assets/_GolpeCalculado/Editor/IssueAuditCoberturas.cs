using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GolpeCalculado;
using UnityEngine;
using UnityEngine.AI;

// Coberturas do caminho interior da porta de serviço ("Ambiente da missão/Coberturas"): três pilhas de paletes com caixas, com 0,88 m.
// Agachado no "Ponto de espera" de cada uma, o jogador não é visto por nenhum vigilante em ronda; de pé, é.
// A altura fica entre o alvo agachado (0,7 m) e a câmara agachada (0,9 m): o jogador vê o vigilante por cima sem ser visto.
public sealed partial class IssueAuditProbe
{
    const float CoverHeight = .88f;

    struct Pose { public HeistGuard guard; public Vector3 position; public Quaternion rotation; }

    // Ronda dos vigilantes durante "seconds", com o jogador na carrinha e as portas abertas (no Difícil também o Escritório e o Arquivo).
    IEnumerator RecordPatrol(HeistGame.Difficulty level, float seconds, List<Pose> poses)
    {
        NewGame(level); yield return null;
        foreach (var id in level == HeistGame.Difficulty.Hard ? new[] { "loadingDoor", "serviceDoor", "officeDoor", "vaultDoor" } : new[] { "loadingDoor", "serviceDoor" })
            Item(id).SetOpen(true, false);
        yield return new WaitForSeconds(.6f); // recorte do NavMesh atualizado
        foreach (var gd in g.Guards) gd.ResetGuard(gd == g.guard ? g.guardResetPosition : g.secondGuardResetPosition);
        g.van.SetOccupied(true);
        // 1/49 e não 1/50: o vigilante decide de 0,3 em 0,3 s, que a 1/50 dá exatamente 15 fotogramas e o arredondamento variava entre corridas.
        Time.captureDeltaTime = 1f / 49;
        yield return null;
        foreach (var gd in g.Guards) gd.enabled = true;
        for (int frame = 0; frame < seconds * 49; frame++)
        {
            if (frame % 5 == 0) foreach (var gd in g.Guards) poses.Add(new Pose { guard = gd, position = gd.transform.position, rotation = gd.transform.rotation });
            yield return null;
        }
        foreach (var gd in g.Guards) gd.enabled = false;
        Time.captureDeltaTime = 0;
        g.van.SetOccupied(false);
    }

    // Em quantas posições da ronda cada vigilante vê o jogador (com HeistGuard.SeesPlayer, a mesma conta do jogo).
    int[] SightingsFrom(List<Pose> poses, out float nearest)
    {
        var seen = new int[3]; nearest = float.MaxValue;
        foreach (var gd in g.Guards) gd.Agent.enabled = false;
        foreach (var p in poses)
        {
            p.guard.transform.SetPositionAndRotation(p.position, p.rotation);
            Vector3 d = p.position - g.player.transform.position; d.y = 0;
            nearest = Mathf.Min(nearest, d.magnitude);
            if (p.guard.SeesPlayer()) seen[p.guard.Number]++;
        }
        foreach (var gd in g.Guards) gd.Agent.enabled = true;
        return seen;
    }


    IEnumerator Covers()
    {
        NewGame(HeistGame.Difficulty.Hard); yield return null;
        var root = GameObject.Find("Ambiente da missão/Coberturas");
        Check(root != null && root.transform.childCount == 3, "Coberturas: tres coberturas na cena");
        if (root == null) yield break;
        var covers = root.transform.Cast<Transform>().ToArray();
        var boxes = root.GetComponentsInChildren<BoxCollider>();
        var obstacles = root.GetComponentsInChildren<NavMeshObstacle>();
        const float floor = .04f;
        Check(boxes.Length == 6 && boxes.All(b => !b.isTrigger && Mathf.Abs(b.bounds.max.y - floor - CoverHeight) < .01f) && obstacles.Length == 6 && obstacles.All(o => o.carving),
            "Coberturas: 6 paletes com caixa de colisao de " + CoverHeight + " m e NavMeshObstacle que recorta");

        // Cálculo: com a cobertura a 0,5 m do jogador agachado, a linha dos olhos (1,55 m) ao alvo (0,7 m) fica tapada a mais desta distância.
        float hidden = (g.guard.eyeHeight - .7f) * .5f / (CoverHeight - .7f);
        Check(hidden < 2.5f, "Coberturas altura: tapa o alvo agachado com o vigilante a mais de " + hidden.ToString("0.0")
            + " m; abaixo da camara agachada (0,9 m) e do alvo de pe (1,1 m)");

        // Distância aos objetos interativos, às rondas, aos caminhos do jogador e à linha portão -> fusível.
        var items = FindObjectsByType<HeistItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        float item = boxes.Min(b => items.Min(i => FlatDistance(b.bounds, i.transform.position)));
        Check(item > ItemClearance, "Coberturas: a mais de " + ItemClearance + " m de portas e objetos interativos (o mais perto a " + item.ToString("0.0") + " m)");
        var doors = FindObjectsByType<NavMeshObstacle>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(o => o.enabled && !obstacles.Contains(o)).ToArray();
        foreach (var o in doors) o.enabled = false;
        var patrols = new[] { g.guard.patrol, g.secondGuardNormalPatrol, g.secondGuardHardPatrol };
        var spots = items.Where(i => i.gameObject.activeInHierarchy).Select(i => i.transform.position).Append(g.player.transform.position).ToArray();
        List<Vector3[]> Paths()
        {
            var list = new List<Vector3[]>();
            foreach (var p in patrols) for (int i = 0; i < p.Length; i++) if (NavPath(p[i].position, p[(i + 1) % p.Length].position, out var c)) list.Add(c);
            for (int i = 0; i < spots.Length; i++) for (int j = i + 1; j < spots.Length; j++) if (NavPath(spots[i], spots[j], out var c)) list.Add(c);
            foreach (var p in patrols) foreach (var pt in p) foreach (var t in spots) if (NavPath(pt.position, t, out var c)) list.Add(c);
            return list;
        }
        yield return new WaitForSeconds(.6f);
        var with = Paths();
        foreach (var o in obstacles) o.enabled = false;
        yield return new WaitForSeconds(.6f);
        var without = Paths();
        bool gateFound = NavPath(Item("loadingDoor").transform.position, Item("fuse").transform.position, out var gate);
        // Percursos da missão (as duas entradas até à tomada) e rondas: folga de 1 m.
        var main = new List<Vector3[]>();
        foreach (var p in patrols) for (int i = 0; i < p.Length; i++) if (NavPath(p[i].position, p[(i + 1) % p.Length].position, out var c)) main.Add(c);
        foreach (var route in new[] { new[] { "staffKey", "serviceDoor", "officeKey", "fuse", "officeDoor", "socket" }, new[] { "crowbar", "loadingDoor", "fuse", "officeKey", "officeDoor", "socket" } })
            for (int i = 1; i < route.Length; i++) if (NavPath(Item(route[i - 1]).transform.position, Item(route[i]).transform.position, out var c)) main.Add(c);
        foreach (var o in obstacles) o.enabled = true;
        foreach (var o in doors) o.enabled = true;
        yield return null;
        float clear = without.Min(p => Samples(p, .1f).Min(s => boxes.Min(b => FlatDistance(b.bounds, s))));
        Check(clear >= .55f, "Coberturas: nenhum dos " + without.Count + " caminhos possiveis (rondas, rondas ate cada objeto, jogador entre objetos) passa por cima de uma (o mais perto a " + clear.ToString("0.00") + " m)");
        float mainClear = main.Min(p => Samples(p, .1f).Min(s => boxes.Min(b => FlatDistance(b.bounds, s))));
        Check(mainClear >= PathClearance, "Coberturas: a pelo menos " + PathClearance + " m das rondas e dos percursos da missao pelas duas entradas (" + main.Count + " trocos; o mais perto a " + mainClear.ToString("0.00") + " m)");
        float Len(Vector3[] c) { float l = 0; for (int i = 1; i < c.Length; i++) l += Vector3.Distance(c[i - 1], c[i]); return l; }
        // O recorte divide o NavMesh de outra forma, e o A* (que conta por polígonos) pode escolher uma variante um pouco mais curta ou mais longa do mesmo
        // caminho: por isso aceita até 2,5 m. O que tem de ser igual ao milímetro são as rondas, comparadas em baixo.
        float longer = with.Count == without.Count ? with.Zip(without, (x, y) => Len(x) - Len(y)).Max() : float.MaxValue;
        int changed = with.Count == without.Count ? with.Where((x, i) => Mathf.Abs(Len(x) - Len(without[i])) > .05f).Count() : with.Count;
        Check(longer < 2.5f, "Coberturas: com elas continuam a existir os " + with.Count + " caminhos; " + changed + " mudam de comprimento, no maximo " + longer.ToString("0.0") + " m mais longos");
        float gateGap = gateFound ? Samples(gate, .1f).Min(s => boxes.Min(b => FlatDistance(b.bounds, s))) : 0;
        Check(gateGap > 2, "Coberturas: nenhuma no caminho portao -> fusivel (a mais perto a " + gateGap.ToString("0.0") + " m)");

        // Pontos de espera: com chão para o jogador, fora da vista das câmaras em todo o varrimento.
        foreach (var c in covers)
        {
            Vector3 spot = c.Find("Ponto de espera").position, chest = spot + Vector3.up * 1.15f;
            bool camera = Cameras().Any(cam =>
            {
                Vector3 to = chest - cam.lens.position;
                float yaw = Mathf.DeltaAngle(Quaternion.LookRotation(Vector3.ProjectOnPlane(to, Vector3.up)).eulerAngles.y, cam.lens.parent.eulerAngles.y + cam.baseYaw);
                return to.magnitude < cam.range && Mathf.Abs(yaw) < cam.sweepAngle + cam.viewAngle && !Physics.Linecast(cam.lens.position, chest, ~0, QueryTriggerInteraction.Ignore);
            });
            Check(!camera && NavMesh.SamplePosition(spot, out _, .3f, NavMesh.AllAreas), c.name + ": ponto de espera acessivel e fora da vista das camaras");
        }

        // Nos três níveis, ao longo das rondas reais: agachado não é visto; de pé é; sem a cobertura, agachado também é (controlo).
        foreach (var level in new[] { HeistGame.Difficulty.Easy, HeistGame.Difficulty.Normal, HeistGame.Difficulty.Hard })
        {
            string lv = g.difficulties[(int)level].name;
            var poses = new List<Pose>(); var again = new List<Pose>(); var bare = new List<Pose>();
            yield return RecordPatrol(level, 240, poses);
            yield return RecordPatrol(level, 240, again);
            root.SetActive(false);
            yield return RecordPatrol(level, 240, bare);
            root.SetActive(true);
            // Primeiros 70 s (uma volta) na mesma posição em cada instante, como no teste com e sem animações. Daí para a frente, duas rondas
            // iguais já se desfasam no tempo (o vigilante só vê de 0,3 em 0,3 s se chegou ao ponto), por isso compara-se o trajeto.
            int lap = 70 * 10 * g.Guards.Count();
            float Same(List<Pose> x, List<Pose> y) => x.Count == y.Count ? x.Take(lap).Zip(y, (m, n) => Vector3.Distance(m.position, n.position)).Max() : float.MaxValue;
            float Track(List<Pose> x, List<Pose> y) => x.Where((m, i) => i % 3 == 0).Max(m => y.Where(n => n.guard == m.guard).Min(n => (n.position - m.position).sqrMagnitude));
            float diff = Same(poses, bare), control = Same(poses, again), track = Mathf.Sqrt(Track(poses, bare)), trackControl = Mathf.Sqrt(Track(poses, again));
            Check(diff < .05f && track < .25f, "Coberturas " + lv + ": rondas iguais com e sem coberturas (primeira volta: diferenca max " + diff.ToString("0.000") + " m, controlo com/com "
                + control.ToString("0.000") + " m; trajeto de 240 s: desvio max " + track.ToString("0.000") + " m, controlo " + trackControl.ToString("0.000") + " m)");
            foreach (var c in covers)
            {
                g.player.Teleport(c.Find("Ponto de espera").position + Vector3.up * .05f, Quaternion.identity); Physics.SyncTransforms();
                g.player.CrouchInput = true;
                for (int i = 0; i < 10; i++) yield return null;
                bool crouched = g.player.IsCrouching;
                var low = SightingsFrom(poses, out float nearest);
                root.SetActive(false); Physics.SyncTransforms();
                var open = SightingsFrom(poses, out _);
                root.SetActive(true); Physics.SyncTransforms();
                // Vigilante parado a 6 m, do outro lado da cobertura e virado para o jogador.
                Vector3 toward = Vector3.ProjectOnPlane(c.GetComponentsInChildren<BoxCollider>().Select(b => b.bounds.center).Aggregate((a, b) => a + b) / 2 - g.player.transform.position, Vector3.up).normalized;
                var post = new List<Pose> { new Pose { guard = g.guard, position = c.position + toward * 6, rotation = Quaternion.LookRotation(-toward) } };
                int lowPost = SightingsFrom(post, out _).Sum();
                g.player.CrouchInput = false;
                for (int i = 0; i < 10; i++) yield return null;
                bool standing = !g.player.IsCrouching;
                var high = SightingsFrom(poses, out _);
                int highPost = SightingsFrom(post, out _).Sum();
                Check(crouched && standing && lowPost == 0 && highPost == 1, c.name + " " + lv + ": vigilante parado a 6 m, virado para a cobertura: agachado " + (lowPost == 0 ? "nao visto" : "VISTO") + ", de pe " + (highPost == 1 ? "visto" : "NAO VISTO"));
                // No Fácil o vigilante só vê a 12 m: na cobertura 1 a ronda nunca chega tão perto, nem com o jogador de pé.
                bool inRange = nearest < g.guard.visionRange;
                Check(low.Sum() == 0 && (!inRange || high.Sum() > 0 && open.Sum() > 0), c.name + " " + lv + ": agachado visto em " + low.Sum() + " de " + poses.Count
                    + " posicoes da ronda (V1 " + low[1] + ", V2 " + low[2] + "); de pe em " + high.Sum() + " (V1 " + high[1] + ", V2 " + high[2] + "); agachado sem a cobertura em " + open.Sum()
                    + "; vigilante mais perto a " + nearest.ToString("0.0") + " m");
            }
            HidePlayer();
        }
        g.ClearProgress();
    }
}
