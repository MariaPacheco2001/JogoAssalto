using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GolpeCalculado;
using UnityEngine;
using UnityEngine.AI;

// Mala transportada: nunca atravessa paredes, portas, prateleiras, coberturas nem a carrinha, e nunca fica pousada dentro de nada.
public sealed partial class IssueAuditProbe
{
    // Corre depois do HeistGame.LateUpdate e conta os fotogramas em que a mala atravessa alguma coisa.
    [DefaultExecutionOrder(200)]
    sealed class CaseWatcher : MonoBehaviour
    {
        public HeistGame g;
        public int frames, bad;
        public string first = "";
        void LateUpdate()
        {
            if (!g.CarryingCase) return;
            frames++;
            var hit = CaseInside(g).FirstOrDefault();
            if (hit == null) return;
            if (bad++ == 0) first = hit.name + " com o jogador em " + g.player.transform.position.ToString("0.00");
        }
    }

    struct CasePose { public Vector3 feet; public Vector3 normal, point; public string kind; public Collider surface; }

    // Colisores que tocam no volume real da mala (sem folga), menos o jogador e a própria mala.
    static IEnumerable<Collider> CaseInside(HeistGame g)
    {
        var t = g.caseItem.transform;
        return Physics.OverlapBox(t.position, t.lossyScale * .5f - Vector3.one * .002f, t.rotation, ~0, QueryTriggerInteraction.Ignore)
            .Where(c => c.transform != t && !c.transform.IsChildOf(g.player.transform));
    }

    static IEnumerable<Vector3> CaseCorners(HeistGame g)
    {
        var t = g.caseItem.transform;
        for (int i = 0; i < 8; i++)
            yield return t.TransformPoint(new Vector3((i & 1) - .5f, (i >> 1 & 1) - .5f, (i >> 2 & 1) - .5f));
    }

    string SurfaceKind(Collider c, Transform covers)
    {
        if (c.transform.IsChildOf(covers)) return "coberturas";
        if (c.transform.IsChildOf(g.van.transform)) return "carrinha";
        var item = c.GetComponentInParent<HeistItem>();
        if (item != null && item.kind == ItemKind.Door) return "portas";
        for (var t = c.transform; t != null; t = t.parent)
            if (t.name.StartsWith("Estante")) return "prateleiras";
        return c.name.StartsWith("Parede") || c.name.StartsWith("Muro") || c.name.StartsWith("Limite") ? "paredes" : "outros";
    }

    // Sítios onde o jogador fica encostado (a "gap" m) a uma superfície, à volta de todo o mapa acessível.
    List<CasePose> CasePoses(float gap, float step)
    {
        var covers = GameObject.Find("Ambiente da missão/Coberturas").transform;
        var poses = new List<CasePose>();
        for (float x = -24; x <= 60; x += step)
            for (float z = -42; z <= 62; z += step)
            {
                if (!NavMesh.SamplePosition(new Vector3(x, .1f, z), out var nav, .5f, NavMesh.AllAreas)) continue;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 dir = Quaternion.Euler(0, k * 45, 0) * Vector3.forward;
                    if (!Physics.Raycast(nav.position + Vector3.up * .7f, dir, out var hit, 1.6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    Vector3 n = Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
                    if (n == Vector3.zero || hit.collider.transform.IsChildOf(g.player.transform) || hit.collider.GetComponentInParent<HeistGuard>() != null) continue;
                    Vector3 feet = new Vector3(hit.point.x, nav.position.y, hit.point.z) + n * gap;
                    // Os pés no chão verdadeiro (o NavMesh fica uns centímetros abaixo do passeio).
                    if (!Physics.Raycast(feet + Vector3.up * .6f, Vector3.down, out var ground, 1, ~0, QueryTriggerInteraction.Ignore)) continue;
                    feet.y = ground.point.y + .035f;
                    if (Physics.CheckCapsule(feet + Vector3.up * .42f, feet + Vector3.up * 1.5f, .31f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    poses.Add(new CasePose { feet = feet, normal = n, point = hit.point, kind = SurfaceKind(hit.collider, covers), surface = hit.collider });
                }
            }
        return poses;
    }

    static readonly BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
    Vector3 NormalCaseOffset => (Vector3)typeof(HeistGame).GetField("CarriedCaseOffset", Hidden).GetValue(null);

    // Põe o jogador na pose (altura dos olhos, direção e inclinação) e calcula a posição da mala, como num fotograma acabado de chegar.
    void PlaceCase(Vector3 feet, float yaw, float pitch, bool crouched)
    {
        g.player.transform.SetPositionAndRotation(feet, Quaternion.Euler(0, yaw, 0));
        g.player.view.transform.localPosition = Vector3.up * (crouched ? .9f : 1.65f);
        g.player.view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        typeof(HeistGame).GetField("caseSettled", Hidden).SetValue(g, false);
        typeof(HeistGame).GetMethod("UpdateCarriedCase", Hidden).Invoke(g, null);
    }

    void GiveCase()
    {
        NewGame(HeistGame.Difficulty.Normal);
        g.VaultOpen = true; g.Take("manifest");
        g.PickCase(g.caseItem);
        foreach (var gd in g.Guards) gd.enabled = false;
    }

    IEnumerator CarriedCase()
    {
        GiveCase(); yield return null;
        var box = g.caseItem.GetComponent<Collider>();
        Check(g.CarryingCase && !box.enabled && g.player.SpeedMultiplier == g.carrySpeedMultiplier, "Mala: transporte com o colisor desligado e a mesma velocidade (x" + g.carrySpeedMultiplier + ")");

        // Encostado a todas as superfícies do mapa, a 8 direções, a olhar para cima e para baixo, de pé e agachado.
        g.player.enabled = false;
        var poses = CasePoses(.34f, 1.5f).Concat(CasePoses(.5f, 1.5f)).ToList();
        float[] pitches = { -80, -45, 0, 45, 80 };
        foreach (var group in poses.GroupBy(p => p.kind).OrderBy(p => p.Key))
        {
            int total = 0, bad = 0, across = 0, control = 0; string first = "";
            foreach (var p in group)
                foreach (bool crouched in new[] { false, true })
                    for (int k = 0; k < 8; k++)
                        foreach (float pitch in pitches)
                        {
                            total++;
                            float yaw = Quaternion.LookRotation(-p.normal).eulerAngles.y + k * 45;
                            PlaceCase(p.feet, yaw, pitch, crouched);
                            var inside = CaseInside(g).FirstOrDefault();
                            if (inside != null && bad++ == 0)
                                first = " (" + inside.name + ", jogador em " + p.feet.ToString("0.00") + ", direcao " + yaw.ToString("0") + ", inclinacao " + pitch + (crouched ? ", agachado)" : ", de pe)");
                            // Do outro lado: centro da mala tapado para o corpo, ou (paredes e portas) um canto para lá da superfície.
                            bool plane = p.kind == "paredes" || p.kind == "portas";
                            if (Physics.Linecast(p.feet + Vector3.up * (crouched ? .35f : 1.1f), g.caseItem.transform.position, ~0, QueryTriggerInteraction.Ignore)
                                || plane && k == 0 && CaseCorners(g).Any(c => Vector3.Dot(c - p.point, p.normal) < -.005f)) across++;
                            g.caseItem.transform.localPosition = NormalCaseOffset;
                            if (CaseInside(g).Any()) control++;
                        }
            Check(bad == 0 && across == 0 && control > 0, "Mala " + group.Key + ": encostado a " + group.Count() + " sitios, " + total + " poses: " + bad + " atravessam e " + across
                + " ficam do outro lado; com a posicao fixa antiga atravessava em " + control + first);
        }
        foreach (var kind in new[] { "paredes", "portas", "prateleiras", "coberturas", "carrinha" })
            Check(poses.Any(p => p.kind == kind), "Mala: ha poses de teste junto a " + kind + " (" + poses.Count(p => p.kind == kind) + ")");
        var coverNames = poses.Where(p => p.kind == "coberturas").Select(p => { var t = p.surface.transform; while (t.parent.name != "Coberturas") t = t.parent; return t.name; }).Distinct().ToArray();
        Check(coverNames.Length == 3, "Mala: as tres coberturas foram verificadas (" + string.Join(", ", coverNames) + ")");

        // Pousar em todas essas poses: ou recusa com a mensagem, ou a mala fica inteira num sítio livre.
        int dropped = 0, refused = 0, stuck = 0, wrong = 0; string firstDrop = "";
        var say = typeof(HeistGame).GetField("message", Hidden);
        foreach (var p in poses)
            for (int k = 0; k < 8; k++)
            {
                PlaceCase(p.feet, Quaternion.LookRotation(-p.normal).eulerAngles.y + k * 45, 0, false);
                if (g.DropCase())
                {
                    dropped++;
                    var inside = CaseInside(g).FirstOrDefault();
                    if (inside != null && stuck++ == 0) firstDrop = " (" + inside.name + ", jogador em " + p.feet.ToString("0.00") + ")";
                    g.PickCase(g.caseItem);
                }
                else
                {
                    refused++;
                    string text = (string)say.GetValue(g);
                    if (!g.CarryingCase || text != "Sem espaço para pousar a mala." && text != "Procura chão livre.") wrong++;
                }
            }
        Check(dropped > 0 && refused > 0 && stuck == 0 && wrong == 0, "Mala pousar: " + dropped + " pousadas, " + refused + " recusadas com mensagem; " + stuck + " dentro de alguma coisa" + firstDrop);

        // Encostado a uma parede: de frente e de lado.
        var wall = poses.First(p => p.kind == "paredes");
        float face = Quaternion.LookRotation(-wall.normal).eulerAngles.y;
        PlaceCase(wall.feet, face, 0, false);
        bool front = !g.DropCase() && g.CarryingCase && (string)say.GetValue(g) == "Sem espaço para pousar a mala.";
        PlaceCase(wall.feet, face + 90, 0, false);
        bool side = !g.DropCase() || !CaseInside(g).Any();
        if (!g.CarryingCase) g.PickCase(g.caseItem);
        Check(front && side, "Mala pousar encostado a parede: de frente recusa com \"Sem espaço para pousar a mala.\"; de lado nunca fica dentro da parede");
        g.player.enabled = true;

        // Regresso suave: junto à parede e depois em campo aberto.
        g.player.Teleport(wall.feet, Quaternion.Euler(0, face, 0));
        for (int i = 0; i < 30; i++) yield return null;
        float near = Vector3.Distance(g.caseItem.transform.localPosition, NormalCaseOffset);
        g.player.Teleport(new Vector3(24, .1f, 27), Quaternion.identity); Physics.SyncTransforms();
        Time.captureDeltaTime = 1f / 60;
        yield return null; yield return null;
        float early = Vector3.Distance(g.caseItem.transform.localPosition, NormalCaseOffset);
        float biggest = 0; Vector3 last = g.caseItem.transform.localPosition;
        for (int i = 0; i < 90; i++) { yield return null; biggest = Mathf.Max(biggest, Vector3.Distance(last, g.caseItem.transform.localPosition)); last = g.caseItem.transform.localPosition; }
        float late = Vector3.Distance(last, NormalCaseOffset);
        Check(near > .2f && early > .05f && early < near && biggest < near * .3f && late < .01f, "Mala: volta suavemente a posicao normal (junto a parede a " + near.ToString("0.00")
            + " m dela, 1.o fotograma livre " + early.ToString("0.00") + " m, maior passo " + biggest.ToString("0.00") + " m, ao fim de 1,5 s " + late.ToString("0.000") + " m)");

        // Entrar e sair das portas a andar, todos os fotogramas, com a porta aberta a partir de 2 m.
        var watcher = new GameObject("Vigia da mala").AddComponent<CaseWatcher>(); watcher.g = g;
        foreach (var door in g.Items.Where(i => i.kind == ItemKind.Door && i.gameObject.activeInHierarchy).ToArray())
            foreach (int way in new[] { 1, -1 })
            {
                door.SetOpen(false, false); yield return new WaitForFixedUpdate();
                var b = door.GetComponent<Collider>().bounds;
                Vector3 axis = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
                Vector3 from = new Vector3(b.center.x, b.min.y + .15f, b.center.z) - axis * way * 2;
                g.player.Teleport(from, Quaternion.LookRotation(axis * way)); Physics.SyncTransforms();
                watcher.frames = watcher.bad = 0; watcher.first = "";
                g.player.MoveInput = Vector2.up;
                for (int i = 0; i < 70; i++) yield return null; // encosta à porta fechada
                g.player.MoveInput = Vector2.zero;
                door.SetOpen(true, true);
                for (int i = 0; i < 60; i++) yield return null;
                g.player.MoveInput = Vector2.up;
                for (int i = 0; i < 150; i++) { g.player.LookInput = new Vector2(0, Mathf.Sin(i * .12f) * 2.5f); yield return null; }
                g.player.MoveInput = g.player.LookInput = Vector2.zero;
                float passed = Vector3.Dot(g.player.transform.position - from, axis * way);
                Check(watcher.frames > 250 && watcher.bad == 0, "Mala porta " + door.id + (way > 0 ? " ida" : " volta") + ": " + watcher.bad + " de " + watcher.frames + " fotogramas a atravessar"
                    + " (andou " + passed.ToString("0.0") + " m)" + (watcher.bad > 0 ? ": " + watcher.first : ""));
                g.Show(HeistGame.Page.Play);
            }
        Destroy(watcher.gameObject);
        Time.captureDeltaTime = 0;
        Check(g.CarryingCase && !box.enabled && g.player.SpeedMultiplier == g.carrySpeedMultiplier, "Mala: no fim o colisor continua desligado e a velocidade igual");
        g.DropCase();
        HidePlayer();
        g.ClearProgress();
    }
}
