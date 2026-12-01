using System.Collections;
using System.Linq;
using GolpeCalculado;
using UnityEngine;
using UnityEngine.AI;

// Quadros elétricos com a interação real do jogador (mesmo caminho da tecla E) e a reparação pelo vigilante.
public sealed partial class IssueAuditProbe
{
    HeistItem BoardItem(int circuit) => g.Items.First(i => i.kind == ItemKind.Power && i.circuit == circuit);

    static Bounds BoardBounds(HeistItem board) => board.GetComponent<Collider>().bounds;

    // Põe o jogador de pé em frente ao quadro, do lado de dentro, a 1,2 m e a olhar em frente (sem inclinar a câmara).
    bool StandInFront(HeistItem board)
    {
        var bounds = BoardBounds(board);
        Vector3 center = bounds.center;
        foreach (var axis in new[] { board.transform.forward, -board.transform.forward, board.transform.right, -board.transform.right })
        {
            Vector3 flat = Vector3.ProjectOnPlane(axis, Vector3.up).normalized;
            float half = Mathf.Abs(Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(flat.x), 0, Mathf.Abs(flat.z))));
            Vector3 spot = new Vector3(center.x, 0, center.z) + flat * (half + 1.2f);
            if (!NavMesh.SamplePosition(spot, out var hit, .3f, NavMesh.AllAreas))
                continue;
            // Do lado de fora há uma parede entre a câmara e o quadro: esse lado não serve.
            Vector3 eye = hit.position + Vector3.up * 1.71f;
            if (Physics.Linecast(eye, center, out var block, ~0, QueryTriggerInteraction.Ignore) && block.collider.GetComponentInParent<HeistItem>() != board)
                continue;
            g.player.Teleport(hit.position + Vector3.up * .06f, Quaternion.LookRotation(-flat));
            g.player.view.transform.localPosition = Vector3.up * 1.65f;
            g.player.view.transform.localRotation = Quaternion.identity;
            Physics.SyncTransforms();
            return true;
        }
        return false;
    }

    // O mesmo que a tecla E faz a pé (HeistGame.ReadKeys): usa o objeto para onde a câmara aponta.
    bool PressE()
    {
        var target = g.Target();
        if (target == null) return false;
        target.Use(g);
        return true;
    }

    void HidePlayer() => g.player.Teleport(g.hideout.position + Vector3.up * .1f, Quaternion.identity);

    IEnumerator Boards()
    {
        for (int level = 0; level < 3; level++)
        {
            var settings = g.difficulties[level];
            for (int circuit = 0; circuit < 2; circuit++)
            {
                NewGame((HeistGame.Difficulty)level); foreach (var gd in g.Guards) gd.enabled = false;
                var board = BoardItem(circuit);
                string name = settings.name + " quadro " + board.id;
                var b = BoardBounds(board);
                Check(Mathf.Abs(b.min.y - BoardBounds(BoardItem(0)).min.y) < .01f && b.min.y < 1.1f && b.max.y > 1.7f,
                    "Quadros: " + board.id + " a altura de alcance (" + b.min.y.ToString("0.00") + " a " + b.max.y.ToString("0.00") + " m), igual ao quadro B");

                // Interação real: em frente ao quadro aparece o aviso da tecla E e a tecla desliga-o.
                bool placed = StandInFront(board); yield return null;
                Check(placed && g.Target() == board && g.ui.promptPanel.activeSelf && g.ui.prompt.text == "E " + board.label,
                    "Quadros: " + name + " mostra '" + (placed ? g.ui.prompt.text : "sem posicao") + "' em frente ao quadro");
                bool used = PressE(); yield return null;
                var lights = circuit == 0 ? g.circuitBLights : g.circuitCLights;
                Check(used && !g.Circuits[circuit] && lights.All(l => !l.enabled) && g.CamerasOnCircuit(circuit).All(c => !c.Powered),
                    "Quadros: " + name + " desliga com a tecla E (luzes e camara)");
                used = PressE(); yield return null;
                Check(used && g.Circuits[circuit] && lights.All(l => l.enabled), "Quadros: " + name + " volta a ligar com a tecla E");

                // Vigilante junto ao quadro: a janela dura pelo menos o tempo de reação do nível.
                NavMesh.SamplePosition(board.transform.position, out var boardHit, 4, NavMesh.AllAreas);
                g.guard.ResetGuard(boardHit.position);
                StandInFront(board); PressE(); HidePlayer();
                foreach (var gd in g.Guards) gd.enabled = true;
                float start = Time.time; bool announced = false;
                // No Difícil partem os dois vigilantes e a mensagem junta-os.
                string departure = level == 2 ? "Vigilantes 1 e 2 a caminho do quadro " + HeistGame.BoardName(circuit) + "."
                    : g.ForGuards("O vigilante vai verificar o quadro " + HeistGame.BoardName(circuit) + ".");
                while (!g.Circuits[circuit] && Time.time - start < settings.powerReactionDelay + 10)
                {
                    announced |= g.Feedback == departure;
                    yield return null;
                }
                float window = Time.time - start;
                Check(g.Circuits[circuit] && window >= settings.powerReactionDelay - .05f && announced
                    && g.Feedback.StartsWith(g.ForGuards("O vigilante voltou a ligar o quadro " + HeistGame.BoardName(circuit) + ".")),
                    "Quadros: " + name + " com o vigilante perto fica desligado " + window.ToString("0.0") + " s (reacao " + settings.powerReactionDelay + " s), com aviso a partida e a chegada");

                // Vigilante longe (onde começa a ronda): tem de lá chegar e religar, mesmo que a viagem passe do tempo de investigação.
                foreach (var gd in g.Guards) gd.enabled = false;
                g.guard.ResetGuard(g.guardResetPosition);
                if (g.secondGuard != null && g.secondGuard.gameObject.activeInHierarchy) g.secondGuard.ResetGuard(g.secondGuardResetPosition);
                StandInFront(board); PressE(); HidePlayer();
                foreach (var gd in g.Guards) gd.enabled = true;
                start = Time.time;
                while (!g.Circuits[circuit] && Time.time - start < settings.powerReactionDelay + 45) yield return null;
                Check(g.Circuits[circuit] && g.Guards.All(gd => !gd.HasPendingPower(circuit)),
                    "Quadros: " + name + " com o vigilante longe e religado ao fim de " + (Time.time - start).ToString("0.0") + " s");
            }
        }

        // Dois vigilantes: no Normal só vai o mais perto (pelo caminho no NavMesh); no Difícil vão os dois,
        // o primeiro a chegar religa o quadro uma única vez e o outro volta à ronda.
        foreach (var level in new[] { HeistGame.Difficulty.Normal, HeistGame.Difficulty.Hard })
        {
            for (int circuit = 0; circuit < 2; circuit++)
            {
                NewGame(level);
                var board = BoardItem(circuit);
                NavMesh.SamplePosition(board.transform.position, out var boardHit, 4, NavMesh.AllAreas);
                var near = circuit == 0 ? g.guard : g.secondGuard; var far = near == g.guard ? g.secondGuard : g.guard;
                near.ResetGuard(boardHit.position); far.ResetGuard(circuit == 0 ? new Vector3(49, .06f, 14) : new Vector3(24, .06f, 51));
                string name = g.LevelSettings.name + " quadro " + board.id + " com o vigilante " + near.Number + " perto";
                float nearPath = HeistGame.WalkingDistance(near, board.transform.position), farPath = HeistGame.WalkingDistance(far, board.transform.position);
                StandInFront(board); PressE(); HidePlayer();
                int restores = g.GuardRestores;
                near.enabled = far.enabled = true;
                float deadline = Time.time + g.LevelSettings.powerReactionDelay + 2;
                bool nearWent = false, farWent = false, together = false, single = false;
                while (Time.time < deadline && !(nearWent && (farWent || g.Circuits[circuit])))
                {
                    nearWent |= near.PowerCircuit == circuit || g.Circuits[circuit];
                    farWent |= far.PowerCircuit == circuit;
                    together |= g.Feedback == "Vigilantes 1 e 2 a caminho do quadro " + HeistGame.BoardName(circuit) + ".";
                    single |= g.Feedback == g.ForGuards("O vigilante vai verificar o quadro " + HeistGame.BoardName(circuit) + ".");
                    yield return null;
                }
                if (level == HeistGame.Difficulty.Normal)
                    Check(nearWent && !farWent && !far.HasPendingPower(circuit) && single && nearPath < farPath,
                        "Quadros: " + name + ": so ele vai (caminho " + nearPath.ToString("0") + " m contra " + farPath.ToString("0") + " m), o outro continua a ronda");
                else
                    Check(nearWent && together, "Quadros: " + name + ": os dois partem com a mensagem 'Vigilantes 1 e 2 a caminho do quadro " + HeistGame.BoardName(circuit) + "'");
                deadline = Time.time + 30;
                while (!g.Circuits[circuit] && Time.time < deadline) yield return null;
                yield return new WaitForSeconds(1);
                bool back = far.State == HeistGuard.Mode.Patrol && far.PowerCircuit == -1 && !far.HasPendingPower(circuit) && !near.HasPendingPower(circuit);
                yield return new WaitForSeconds(5);
                Check(g.Circuits[circuit] && back && g.GuardRestores - restores == 1,
                    "Quadros: " + name + ": religado uma unica vez (" + (g.GuardRestores - restores) + ") e o outro vigilante de volta a ronda");
                near.enabled = far.enabled = false;
            }
        }

        // Garrafa a meio do caminho: o vigilante desvia-se, mas o quadro fica pendente e no fim ele volta e religa-o.
        NewGame(HeistGame.Difficulty.Normal); foreach (var gd in g.Guards) gd.enabled = false;
        var boardC = BoardItem(1); var guard = g.guard;
        StandInFront(boardC); PressE(); HidePlayer();
        guard.enabled = true;
        float limit = Time.time + guard.powerReactionDelay + 2;
        while (guard.PowerCircuit != 1 && Time.time < limit) yield return null;
        yield return new WaitForSeconds(3);
        Vector3 departed = guard.transform.position;
        var bottle = Object.Instantiate(g.thrownBottlePrefab, guard.transform.position + guard.transform.right * 3 + Vector3.up * 1.2f, Quaternion.identity);
        bottle.GetComponent<ThrownNoise>().game = g; bottle.linearVelocity = Vector3.down * 4;
        limit = Time.time + 3;
        while (guard.PowerCircuit == 1 && Time.time < limit) yield return null;
        Check(guard.State == HeistGuard.Mode.Investigate && guard.PowerCircuit == -1 && guard.HasPendingPower(1) && !g.Circuits[1]
            && Vector3.Distance(departed, boardC.transform.position) > 5,
            "Quadros: garrafa a meio do caminho desvia o vigilante e o quadro C fica pendente");
        limit = Time.time + guard.investigateTime + 45;
        bool retried = false;
        while (!g.Circuits[1] && Time.time < limit)
        {
            retried |= guard.PowerCircuit == 1;
            yield return null;
        }
        Check(retried && g.Circuits[1] && !guard.HasPendingPower(1),
            "Quadros: depois da garrafa o vigilante volta ao quadro C e religa-o");

        // Limite de segurança: se não chegar a tempo, desiste e volta à ronda, mas o quadro continua pendente.
        NewGame(HeistGame.Difficulty.Normal); foreach (var gd in g.Guards) gd.enabled = false;
        float travelLimit = guard.powerTravelLimit, retryDelay = guard.powerRetryDelay;
        Check(travelLimit == 40, "Quadros: limite de viagem do vigilante ate ao quadro e 40 s");
        guard.powerTravelLimit = 2; guard.powerRetryDelay = 3;
        StandInFront(boardC); PressE(); HidePlayer();
        guard.enabled = true;
        limit = Time.time + guard.powerReactionDelay + 2;
        while (guard.PowerCircuit != 1 && Time.time < limit) yield return null;
        yield return new WaitForSeconds(2.5f);
        Check(guard.State == HeistGuard.Mode.Patrol && guard.PowerCircuit == -1 && guard.HasPendingPower(1) && !g.Circuits[1],
            "Quadros: sem chegar ao quadro no limite de viagem volta a ronda com o quadro pendente");
        guard.powerTravelLimit = travelLimit;
        limit = Time.time + 50;
        while (!g.Circuits[1] && Time.time < limit) yield return null;
        Check(g.Circuits[1] && !guard.HasPendingPower(1), "Quadros: o quadro pendente e religado na tentativa seguinte");
        guard.powerRetryDelay = retryDelay;
        foreach (var gd in g.Guards) gd.enabled = false;
        g.ClearProgress();
    }
}
