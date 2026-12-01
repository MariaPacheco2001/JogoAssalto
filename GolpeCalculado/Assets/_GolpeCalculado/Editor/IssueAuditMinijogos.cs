using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using GolpeCalculado;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

// Minijogos do Normal e do Difícil (fusível do terminal e cabo das câmaras), parte da verificação de issues (IssueAudit).
public sealed partial class IssueAuditProbe
{
    static readonly string[] AllFuses = { "fuse6", "fuse10", "fuse" };
    const string BriefingSentence = "Alguns equipamentos podem ser manipulados de perto. Lê os documentos antes de mexer.";

    bool ScreenOff => g.terminalScreen.material.color == Color.black;
    bool ScreenOn => g.terminalScreen.material.color == g.terminalOnColor;
    static string LevelName(HeistGame.Difficulty level) => level == HeistGame.Difficulty.Easy ? "Facil" : level == HeistGame.Difficulty.Normal ? "Normal" : "Dificil";

    // Começa o nível com os vigilantes parados e o pé-de-cabra na mão (a caixa da oficina abre com ele).
    void FreshLevel(HeistGame.Difficulty level)
    {
        NewGame(level);
        foreach (var gd in g.Guards) gd.enabled = false;
        Item("crowbar").Use(g);
    }

    IEnumerator WaitClosed(float limit = 2)
    {
        float until = Time.realtimeSinceStartup + limit;
        while (g.MinigameOpen && Time.realtimeSinceStartup < until) yield return null;
    }

    // Abre a caixa de junção e corta o cabo da câmara pela ponta de baixo (como o jogador, pela janela).
    IEnumerator CutCamera(HeistItem box)
    {
        box.Use(g); g.DismissIntro(); yield return null;
        g.ui.minigame.ClickEnd(g.Cables(box).CameraEnd);
        yield return WaitClosed();
    }

    // Distância horizontal mínima de um ponto a um caminho do NavMesh.
    static float PathDistance(NavMeshPath path, Vector3 point)
    {
        float best = float.PositiveInfinity;
        var p = new Vector2(point.x, point.z);
        for (int i = 1; i < path.corners.Length; i++)
        {
            Vector2 a = new Vector2(path.corners[i - 1].x, path.corners[i - 1].z), b = new Vector2(path.corners[i].x, path.corners[i].z);
            Vector2 ab = b - a; float t = ab.sqrMagnitude < 1e-6f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
        }
        return best;
    }

    IEnumerator Minigames()
    {
        var ui = g.ui; var socket = Item("socket");
        var boxB = Item("junctionB"); var boxC = Item("junctionC"); var boxes = new[] { boxB, boxC };

        // ---------- Estrutura ----------
        var fuse16 = Item("fuse");
        Check(Vector3.Distance(fuse16.transform.position, new Vector3(51, 1.1f, 10)) < .01f
            && AllFuses.All(id => g.Items.Count(i => i.id == id && i.kind == ItemKind.Fuse && i.requires == "crowbar" && Vector3.Distance(i.transform.position, fuse16.transform.position) < .5f) == 1),
            "Fusivel: tres fusiveis (6, 10 e 16 A) na caixa da oficina, que abre com o pe-de-cabra; o de 16 A no sitio de sempre");
        Check(boxB.kind == ItemKind.Junction && boxB.circuit == 0 && Vector3.Distance(boxB.transform.position, new Vector3(27.5f, 1.3f, 20.2f)) < .01f
            && boxC.kind == ItemKind.Junction && boxC.circuit == 1 && Vector3.Distance(boxC.transform.position, new Vector3(51, 1.3f, 16.9f)) < .01f
            && g.JunctionCamera(boxB) != null && g.JunctionCamera(boxC) != null && g.JunctionCamera(boxB) != g.JunctionCamera(boxC),
            "Cabo: caixas de juncao B (27,5; 20,2) e C (51; 16,9), cada uma com a camara do seu quadro");
        var post = boxC.GetComponentsInChildren<NavMeshObstacle>(true).FirstOrDefault();
        Check(post != null && post.carving && Vector2.Distance(new Vector2(post.transform.position.x, post.transform.position.z), new Vector2(51, 17)) < .1f,
            "Cabo: poste da caixa C em (51; 17) e obstaculo do NavMesh com carve");
        var windowRect = (RectTransform)ui.minigame.transform;
        var scaler = ui.minigame.GetComponentInParent<CanvasScaler>();
        Vector2 reference = scaler != null ? scaler.referenceResolution : new Vector2(1280, 720);
        float wFrac = windowRect.rect.width / reference.x, hFrac = windowRect.rect.height / reference.y;
        Check(ui.minigame != null && !ui.minigame.gameObject.activeSelf && wFrac > .5f && wFrac < .7f && hFrac > .5f && hFrac < .75f
            && !ScreenRect(windowRect).Overlaps(ScreenRect((RectTransform)ui.messagePanel.transform)),
            "Janela: escondida fora dos minijogos, cerca de metade do ecra (" + Mathf.RoundToInt(wFrac * 100) + "% x " + Mathf.RoundToInt(hFrac * 100) + "%) e sem tapar a barra de mensagens");
        Check(ui.briefing.GetComponentsInChildren<Text>(true).Any(t => t.text.Contains(BriefingSentence)), "Briefing: frase dos equipamentos e dos documentos");
        Check(g.terminalScreen != null && g.terminalScreen.transform.IsChildOf(Item("keypad").transform), "Terminal: ecra no terminal do arquivo");
        Check(g.sounds.Count(s => new[] { HeistGame.TerminalStartTone, HeistGame.FuseBurnTone, HeistGame.CableCutTone, HeistGame.RepairTone }.Contains(s.hz) && s.clip != null) == 4,
            "Sons: arranque do terminal, fusivel a queimar, cabo cortado e ferramenta do vigilante");

        // Pista do Difícil bate certo com os cabos: CAM em 2.º (B) e em 4.º (C), etiquetas CAM e SENSOR riscadas, seis cinzentos.
        g.SetDifficulty(HeistGame.Difficulty.Hard);
        var hardB = g.Cables(boxB); var hardC = g.Cables(boxC);
        bool hardOk = hardB.Camera == 1 && hardC.Camera == 3 && new[] { hardB, hardC }.All(l => l.labels.Length == 6 && l.colors.Distinct().Count() == 1
            && Enumerable.Range(0, 6).All(i => l.worn[i] == (l.labels[i] == "CAM" || l.labels[i] == "SENSOR")) && l.bottom.Distinct().Count() == 6);
        g.SetDifficulty(HeistGame.Difficulty.Normal);
        var normalB = g.Cables(boxB); var normalC = g.Cables(boxC);
        bool normalOk = new[] { normalB, normalC }.All(l => l.labels.Length == 4 && l.colors.Distinct().Count() == 4 && !l.worn.Any(x => x) && l.labels.Contains("CAM") && l.bottom.Distinct().Count() == 4);
        Check(hardOk && normalOk && hardB.CameraEnd != hardB.Camera && hardC.CameraEnd != hardC.Camera,
            "Cabo: Normal com 4 cabos de cores diferentes e CAM visivel; Dificil com 6 cinzentos, CAM e SENSOR riscadas e CAM em 2.º (B) e 4.º (C), como diz a pista");

        // ---------- NavMesh com o poste: ronda do vigilante 1, caminho do jogador e afastamento das caixas ----------
        FreshLevel(HeistGame.Difficulty.Normal);
        yield return new WaitForSeconds(.5f); // o carve do poste aplica-se nos primeiros frames
        var patrol = g.guard.patrol.Select(p => p.position).ToArray();
        var broken = new List<string>(); float postGap = float.PositiveInfinity; float[] nearBox = { float.PositiveInfinity, float.PositiveInfinity };
        for (int i = 0; i < patrol.Length; i++)
        {
            var path = new NavMeshPath();
            NavMesh.SamplePosition(patrol[i], out var a, 4, NavMesh.AllAreas); NavMesh.SamplePosition(patrol[(i + 1) % patrol.Length], out var b, 4, NavMesh.AllAreas);
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) { broken.Add(i + ">" + (i + 1) % patrol.Length); continue; }
            postGap = Mathf.Min(postGap, PathDistance(path, post.transform.position));
            for (int k = 0; k < 2; k++) nearBox[k] = Mathf.Min(nearBox[k], PathDistance(path, boxes[k].transform.position));
        }
        var player1 = new NavMeshPath(); var player2 = new NavMeshPath();
        NavMesh.CalculatePath(new Vector3(40, .05f, 5), new Vector3(57, .05f, 18), NavMesh.AllAreas, player1);
        NavMesh.CalculatePath(new Vector3(46, .05f, 18.5f), new Vector3(56, .05f, 16), NavMesh.AllAreas, player2);
        NavMesh.SamplePosition(g.JunctionServicePoint(boxC), out var serviceHit, .5f, NavMesh.AllAreas);
        Check(broken.Count == 0 && postGap > .3f, "Poste: a ronda do vigilante 1 continua completa e nao passa pelo poste (folga " + postGap.ToString("0.0") + " m)" + (broken.Count > 0 ? ", falha " + string.Join(" ", broken) : ""));
        Check(player1.status == NavMeshPathStatus.PathComplete && player2.status == NavMeshPathStatus.PathComplete && serviceHit.hit,
            "Poste: a oficina continua com caminho livre a volta do poste e em frente a caixa C");
        Check(nearBox[0] < 6 && nearBox[1] < 6, "Cabo: a ronda do vigilante 1 passa a " + nearBox[0].ToString("0.0") + " m da caixa B e a " + nearBox[1].ToString("0.0") + " m da caixa C (menos de 6 m)");

        // A câmara de cada caixa nunca vê o jogador junto da caixa, em nenhuma fase do varrimento; e a caixa responde ao E dali.
        var sees = typeof(HeistCamera).GetMethod("SeesPlayer", BindingFlags.Instance | BindingFlags.NonPublic);
        foreach (var box in boxes)
        {
            var camera = g.JunctionCamera(box); var spot = g.JunctionServicePoint(box);
            Vector3 look = box.transform.position - spot; look.y = 0;
            g.player.Teleport(spot + Vector3.up * .06f, Quaternion.LookRotation(look)); Physics.SyncTransforms();
            var lensRotation = camera.lens.localRotation; int seen = 0, phases = 0;
            for (float yaw = camera.baseYaw - camera.sweepAngle; yaw <= camera.baseYaw + camera.sweepAngle + .01f; yaw += 1, phases++)
            {
                camera.lens.localRotation = Quaternion.Euler(camera.tilt, yaw, 0);
                if ((bool)sees.Invoke(camera, null)) seen++;
            }
            camera.lens.localRotation = lensRotation;
            g.player.view.transform.LookAt(box.transform.position); Physics.SyncTransforms();
            // O alvo verifica-se já: no frame seguinte o PlayerMotor volta a pôr a vista na inclinação dele.
            bool targeted = g.Target() == box;
            yield return null;
            string expectedPrompt = box.circuit == 0 ? "E – Abrir caixa de junção (câmara do Corredor B)" : "E – Abrir caixa de junção (câmara do escritório)";
            Check(seen == 0 && targeted && ui.prompt.text == expectedPrompt,
                "Cabo: junto da caixa " + HeistGame.CameraName(box.circuit) + " a camara nao ve o jogador em " + phases + " fases do varrimento, e aparece '" + ui.prompt.text + "'");
            g.player.view.transform.localRotation = Quaternion.identity;
        }

        // ---------- Fusível: Fácil como antes ----------
        FreshLevel(HeistGame.Difficulty.Easy); yield return null;
        Check(!Item("fuse6").gameObject.activeSelf && !Item("fuse10").gameObject.activeSelf && !boxB.gameObject.activeSelf && !boxC.gameObject.activeSelf && ScreenOff,
            "Facil: sem fusiveis de 6 e 10 A nem caixas de juncao; ecra do terminal preto");
        Item("fuse").Use(g); Item("socket").Use(g); yield return null;
        Check(g.VaultPower && !g.MinigameOpen && ScreenOn && g.Feedback == "Fusível instalado. Terminal do arquivo de valores alimentado.",
            "Facil: E apanha o fusivel de 16 A e E instala-o como antes (sem janela); o ecra acende");

        // ---------- Fusível: Normal e Difícil, cada fusível ----------
        var listen = new Vector3(42, .06f, 30); // a ~14 m da caixa: ouve a garrafa (18 m) mas nao o fusivel certo (10 m)
        foreach (var level in new[] { HeistGame.Difficulty.Normal, HeistGame.Difficulty.Hard })
        {
            foreach (string id in AllFuses)
            {
                FreshLevel(level);
                int amps = HeistGame.FuseAmps(id); string name = "Fusivel " + LevelName(level) + " " + amps + " A";
                var guard = g.guard; guard.ResetGuard(listen);
                Item(id).Use(g); yield return null;
                bool held = g.HeldFuse == id && ui.status.text.Contains("Fusível " + amps + " A");
                socket.Use(g); g.DismissIntro(); yield return null;
                bool open = g.ActiveMinigame == HeistGame.Minigame.Fuse && ui.minigame.gameObject.activeInHierarchy && ScreenOff
                    && Time.timeScale == (level == HeistGame.Difficulty.Normal ? 0 : 1);
                int alerts = g.NoiseAlerts;
                bool inserted = g.InsertFuse(); yield return null;
                if (id == "fuse")
                    Check(held && open && inserted && g.VaultPower && ScreenOn && g.Feedback == "Terminal do arquivo alimentado" && g.NoiseAlerts == alerts && guard.State == HeistGuard.Mode.Patrol,
                        name + ": janela abre, o ecra do terminal acende e aparece 'Terminal do arquivo alimentado'");
                else
                    Check(held && open && inserted && !g.VaultPower && ScreenOff && !g.Has(id) && g.BurnedFuses.Contains(id) && !Item(id).gameObject.activeSelf
                        && g.NoiseAlerts == alerts + 1 && guard.State == HeistGuard.Mode.Investigate && Vector3.Distance(guard.LastKnown, socket.transform.position) < .1f
                        && g.Feedback.StartsWith("O fusível queimou — não aguenta o terminal") && g.Notes.TryGetValue("fuseBurn", out string note) && note == HeistGame.FuseBurnNote
                        && AllFuses.Where(f => f != id).All(f => Item(f).gameObject.activeSelf && !Item(f).used),
                        name + ": queima, ruido atrai o vigilante a 14 m (alcance da garrafa " + g.FuseBurnRange + " m), fusivel perdido, pista no diario e os outros ficam na caixa");
                yield return WaitClosed();
                Check(!g.MinigameOpen && Time.timeScale == 1 && !ui.minigame.gameObject.activeSelf && g.Current == HeistGame.Page.Play, name + ": a janela mostra o resultado e fecha");
                if (id != "fuse")
                {
                    Item("fuse").Use(g); socket.Use(g); g.DismissIntro(); g.InsertFuse(); yield return WaitClosed();
                    Check(g.VaultPower && ScreenOn && g.SubmitPin(g.vaultCode), name + ": depois de queimar, o de 16 A acende o terminal e o codigo abre o arquivo");
                }
            }

            // Pista do fusível só da primeira vez.
            FreshLevel(level);
            Item("fuse6").Use(g); socket.Use(g); g.DismissIntro(); g.InsertFuse(); yield return WaitClosed();
            bool first = g.Feedback.Contains("Nova pista");
            Item("fuse10").Use(g); socket.Use(g); g.DismissIntro(); g.InsertFuse(); yield return WaitClosed();
            Check(first && g.Feedback == "O fusível queimou — não aguenta o terminal" && g.BurnedFuses.Count == 2,
                "Fusivel " + LevelName(level) + ": a pista do fusivel fraco so aparece da primeira vez");

            // Um fusível de cada vez.
            FreshLevel(level);
            Item("fuse6").Use(g); Item("fuse10").Use(g); yield return null;
            Check(g.HeldFuse == "fuse10" && !g.Has("fuse6") && Item("fuse6").gameObject.activeSelf && !Item("fuse6").used && g.Feedback.Contains("6 A voltou para a caixa")
                && ui.status.text.Contains("Fusível 10 A"), "Fusivel " + LevelName(level) + ": um de cada vez; apanhar outro devolve o anterior a caixa e o inventario mostra o novo");

            // Arrastar com o rato: largar fora do encaixe não faz nada; largar no encaixe instala.
            FreshLevel(level);
            Item("fuse").Use(g); socket.Use(g); g.DismissIntro(); yield return null;
            var w = ui.minigame;
            Vector2 slotScreen = RectTransformUtility.WorldToScreenPoint(null, w.Slot.position);
            Vector2 home = w.Card.anchoredPosition;
            w.HoverFuse(true); bool hover = w.Card.localScale.x > 1; w.HoverFuse(false);
            w.DragFuse(slotScreen + new Vector2(0, 400), false); w.DragFuse(slotScreen + new Vector2(0, 400), true);
            bool outside = !g.VaultPower && w.Card.anchoredPosition == home && g.MinigameOpen;
            w.DragFuse(slotScreen, false); w.DragFuse(slotScreen, true);
            Check(hover && outside && g.VaultPower, "Fusivel " + LevelName(level) + ": o fusivel realca com o rato, largado fora volta ao sitio e largado no encaixe instala-se");
            yield return WaitClosed();

            // Documentos: a pista muda com o nível.
            FreshLevel(level);
            Item("dia").Use(g); g.Show(HeistGame.Page.Play); Item("order").Use(g); g.Show(HeistGame.Page.Play);
            string dia = g.Notes["dia"], order = g.Notes["order"];
            socket.Use(g); g.DismissIntro(); string missing = g.Feedback;
            if (level == HeistGame.Difficulty.Normal)
                Check(dia.Contains("O terminal do arquivo precisa de um fusível de 16 A.") && order.Contains("16 A") && missing.Contains("16 A"),
                    "Fusivel Normal: a Ficha de manutencao diz 'O terminal do arquivo precisa de um fusivel de 16 A.'");
            else
                Check(dia.Contains("Terminal do arquivo: 3200 W a 230 V. Usar o fusível imediatamente acima da corrente.") && !dia.Contains("16 A") && !order.Contains("16 A") && !missing.Contains("16 A")
                    && dia.Contains("O cabo da câmara B entra em 2.º lugar a contar da esquerda; o da câmara C em 4.º."),
                    "Fusivel Dificil: a Ficha diz so os watts e os volts e a posicao dos cabos; nenhum texto do Dificil diz 16 A");
        }

        // ---------- Cabo: certo e errado em cada câmara, no Normal e no Difícil ----------
        foreach (var level in new[] { HeistGame.Difficulty.Normal, HeistGame.Difficulty.Hard })
        {
            foreach (var box in boxes)
            {
                int circuit = box.circuit; string cam = HeistGame.CameraName(circuit); string name = "Cabo " + LevelName(level) + " camara " + cam;
                FreshLevel(level); yield return null;
                var camera = g.JunctionCamera(box); var layout = g.Cables(box); var lights = circuit == 0 ? g.circuitBLights : g.circuitCLights;
                box.Use(g); g.DismissIntro(); yield return null;
                var w = ui.minigame;
                bool opened = g.ActiveMinigame == HeistGame.Minigame.Cable && w.Wires.Length == layout.labels.Length && w.Ends.Length == layout.labels.Length
                    && w.title.text.EndsWith("Câmara " + HeistGame.CameraTitle(circuit)) && w.objective.text == "Objetivo: cortar o cabo da câmara " + cam + " sem apagar as luzes.";
                // Realce: no Normal o cabo inteiro até à etiqueta; no Difícil só a ponta.
                int end = layout.CameraEnd, top = layout.Camera;
                var labelBefore = w.Labels[top].color;
                w.HoverEnd(end, true);
                bool highlight = level == HeistGame.Difficulty.Normal
                    ? w.Wires[top].width > 7 && w.Labels[top].color != labelBefore && w.Ends[end].color == Color.white
                    : Mathf.Approximately(w.Wires[top].width, 7) && w.Labels[top].color == labelBefore && w.Ends[end].color == Color.white;
                w.HoverEnd(end, false);
                w.ClickEnd(end); yield return null;
                Check(opened && highlight && camera.Cut && !camera.Working && camera.led.material.color == Color.black && g.Circuits[circuit] && lights.All(l => l.enabled)
                    && g.Feedback.StartsWith("Câmara " + HeistGame.CameraTitle(circuit) + " sem sinal") && g.Notes.ContainsKey("cameraCable")
                    && (level == HeistGame.Difficulty.Hard ? w.CameraLamp == null && w.LightsLamp == null : w.CameraLamp.color != new Color(.95f, .2f, .18f)),
                    name + ": " + (level == HeistGame.Difficulty.Normal ? "o rato realca o cabo inteiro" : "o rato realca so a ponta") + "; cabo certo apaga a camara e deixa as luzes acesas");
                yield return WaitClosed();
                g.ToggleCircuit(circuit); g.ToggleCircuit(circuit); yield return null;
                box.Use(g); g.DismissIntro();
                Check(camera.Cut && !camera.Working && !g.MinigameOpen && g.Feedback == "A câmara " + cam + " já está sem sinal.",
                    name + ": religar o quadro nao volta a ligar a camara");

                // Cabo errado: as luzes apagam e um vigilante vem à caixa, com as mensagens de sempre.
                FreshLevel(level); HidePlayer(); yield return null;
                box.Use(g); g.DismissIntro(); yield return null;
                int wrongEnd = Enumerable.Range(0, layout.labels.Length).First(e => layout.CableAtEnd(e) != layout.Camera);
                int wrongTop = layout.CableAtEnd(wrongEnd);
                ui.minigame.ClickEnd(wrongEnd); yield return null;
                bool dark = !g.Circuits[circuit] && lights.All(l => !l.enabled) && !camera.Cut && g.Feedback.StartsWith("Cortaste o cabo errado");
                yield return WaitClosed();
                bool closed = !g.MinigameOpen;
                foreach (var gd in g.Guards) gd.enabled = true;
                string departure = level == HeistGame.Difficulty.Hard ? "Vigilantes 1 e 2 a caminho da caixa de junção " + HeistGame.BoardName(circuit) + "."
                    : g.ForGuards("O vigilante vai verificar a caixa de junção " + HeistGame.BoardName(circuit) + ".");
                Vector3 service = g.JunctionServicePoint(box);
                bool announced = false, toBox = false; float start = Time.time;
                while (!g.Circuits[circuit] && Time.time - start < 80)
                {
                    announced |= g.Feedback == departure;
                    toBox |= g.Guards.Any(gd => gd.PowerCircuit == circuit && Vector3.Distance(gd.LastKnown, service) < 1.5f);
                    yield return null;
                }
                Check(dark && closed && announced && toBox && g.Circuits[circuit] && lights.All(l => l.enabled)
                    && g.Feedback.StartsWith(g.ForGuards("O vigilante voltou a ligar as luzes " + HeistGame.BoardName(circuit) + ".")),
                    name + ": cabo errado apaga as luzes, fecha a janela, o vigilante vai a caixa e volta a ligar (" + (Time.time - start).ToString("0") + " s)");
                foreach (var gd in g.Guards) gd.enabled = false;
                box.Use(g); g.DismissIntro(); yield return null;
                Check(g.MinigameOpen && ui.minigame.Wires[wrongTop].cutFrom >= ui.minigame.Wires[wrongTop].cutTo, name + ": com a luz reposta o cabo errado volta a aparecer inteiro");
                g.Back();
            }
        }

        // ---------- Normal: a câmara fica cortada até ao fim (vigilantes a passar e checkpoint) ----------
        FreshLevel(HeistGame.Difficulty.Normal); HidePlayer();
        yield return CutCamera(boxB); yield return CutCamera(boxC);
        g.SaveCheckpoint(1);
        string cp1 = Path.Combine(g.SaveDirectory, "cp1.json");
        var saved = JsonUtility.FromJson<HeistSnapshot>(File.ReadAllText(cp1));
        g.Inventory.Remove("crowbar");
        bool loaded = g.LoadCheckpoint(1); foreach (var gd in g.Guards) gd.enabled = false;
        Check(saved.cutJunctions.Length == 2 && loaded && g.JunctionCamera(boxB).Cut && g.JunctionCamera(boxC).Cut, "Cabo Normal: as camaras cortadas ficam gravadas no checkpoint");
        HidePlayer();
        int repairs = g.CameraRepairs; bool repairing = false;
        foreach (var gd in g.Guards) gd.enabled = true;
        float lapEnd = Time.time + 75;
        while (Time.time < lapEnd) { repairing |= g.Guards.Any(gd => gd.State == HeistGuard.Mode.Repair); yield return null; }
        foreach (var gd in g.Guards) gd.enabled = false;
        Check(g.JunctionCamera(boxB).Cut && g.JunctionCamera(boxC).Cut && g.CameraRepairs == repairs && !repairing,
            "Cabo Normal: com os dois vigilantes a fazer a ronda 75 s as camaras continuam cortadas");

        // Gravações antigas (sem os campos novos) carregam com as câmaras inteiras; valores impossíveis são rejeitados.
        FreshLevel(HeistGame.Difficulty.Normal);
        yield return CutCamera(boxB);
        g.SaveCheckpoint(1);
        string json = File.ReadAllText(cp1);
        File.WriteAllText(cp1, Regex.Replace(Regex.Replace(json, @",\s*""burnedFuses""\s*:\s*\[[^\]]*\]", ""), @",\s*""cutJunctions""\s*:\s*\[[^\]]*\]", ""));
        Check(!File.ReadAllText(cp1).Contains("cutJunctions") && g.LoadCheckpoint(1) && !g.JunctionCamera(boxB).Cut && g.BurnedFuses.Count == 0,
            "Gravacao antiga sem fusiveis queimados nem cabos cortados carrega com tudo inteiro");
        var bad = JsonUtility.FromJson<HeistSnapshot>(json); bad.burnedFuses = new[] { "fuse" }; File.WriteAllText(cp1, JsonUtility.ToJson(bad));
        bool badFuse = !g.HasSave(1);
        bad = JsonUtility.FromJson<HeistSnapshot>(json); bad.cutJunctions = new[] { "keypad" }; File.WriteAllText(cp1, JsonUtility.ToJson(bad));
        Check(badFuse && !g.HasSave(1), "Gravacao com fusivel de 16 A queimado ou caixa desconhecida e rejeitada");
        FreshLevel(HeistGame.Difficulty.Normal);
        Item("fuse6").Use(g); socket.Use(g); g.DismissIntro(); g.InsertFuse(); yield return WaitClosed();
        g.SaveCheckpoint(1); g.BurnedFuses.Clear();
        Check(g.LoadCheckpoint(1) && g.BurnedFuses.Contains("fuse6") && !Item("fuse6").gameObject.activeSelf && !g.Has("fuse6"), "Fusivel queimado fica perdido depois de carregar o checkpoint");
        foreach (var gd in g.Guards) gd.enabled = false;

        // ---------- Difícil: o vigilante repara a câmara ao passar, sempre da mesma forma ----------
        foreach (var box in boxes)
        {
            string cam = HeistGame.CameraName(box.circuit);
            var runs = new List<Reaction[]>(); var durations = new List<float>(); bool allOk = true; string detail = "";
            for (int r = 0; r < Repeats; r++)
            {
                FreshLevel(HeistGame.Difficulty.Hard); HidePlayer();
                yield return CutCamera(box);
                g.secondGuard.ResetGuard(g.secondGuardResetPosition);
                g.guard.ResetGuard(g.guardResetPosition);
                var camera = g.JunctionCamera(box);
                string working = g.ForGuards("O vigilante está a reparar a câmara " + cam + ".");
                float start = Time.time, workStart = -1, done = -1; Vector3 stop = Vector3.zero; int who = 0;
                g.guard.enabled = true;
                while (done < 0 && Time.time - start < 150)
                {
                    if (workStart < 0 && g.Feedback == working)
                    {
                        workStart = Time.time; stop = g.guard.transform.position; who = g.guard.Repairing == box ? 1 : 0;
                    }
                    if (!camera.Cut) done = Time.time;
                    yield return null;
                }
                g.guard.enabled = false;
                float duration = done - workStart;
                durations.Add(duration);
                bool ok = done > 0 && workStart > 0 && who == 1 && Mathf.Abs(duration - g.guard.repairTime) < .15f
                    && Vector3.Distance(new Vector3(stop.x, 0, stop.z), new Vector3(g.JunctionServicePoint(box).x, 0, g.JunctionServicePoint(box).z)) < 1
                    && g.Feedback.StartsWith(g.ForGuards("O vigilante reparou a câmara " + cam)) && g.Notes.ContainsKey("guardCameraRepair") && g.guard.State == HeistGuard.Mode.Patrol;
                allOk &= ok;
                if (!ok && detail.Length == 0) detail = " (repeticao " + (r + 1) + ": inicio " + workStart + ", fim " + done + ", vigilante " + who + ", mensagem '" + g.Feedback + "')";
                runs.Add(done > 0 ? new[] { new Reaction { guard = who, destination = box.transform.position, time = done - start } } : new Reaction[0]);
            }
            Check(allOk, "Reparacao Dificil camara " + cam + ": o vigilante 1 para junto da caixa, repara em " + string.Join("/", durations.Select(d => d.ToString("0.00"))) + " s com o som da ferramenta e mostra 'O vigilante reparou a camara " + cam + "'" + detail);
            Predictable("Dificil reparacao da camara " + cam, runs, first => first.Length == 1 && first[0].guard == 1, "o vigilante 1 repara-a ao passar");
        }

        // ---------- Pausa: Normal pára 10 s e depois continua; Difícil nunca pára; Esc fecha sempre ----------
        FreshLevel(HeistGame.Difficulty.Normal); HidePlayer();
        var walker = g.guard; walker.ResetGuard(g.guardResetPosition); walker.enabled = true;
        yield return new WaitForSeconds(1);
        Item("fuse").Use(g);
        Vector3 p0 = walker.transform.position;
        socket.Use(g); g.DismissIntro(); g.MinigamePointerMoved();
        float real0 = Time.realtimeSinceStartup; bool frozenAll = true;
        while (Time.realtimeSinceStartup - real0 < 9.5f) { frozenAll &= Time.timeScale == 0 && Vector3.Distance(walker.transform.position, p0) < .01f; yield return null; }
        string bar9 = ui.minigame.barText.text; bool barShown = ui.minigame.bar.activeSelf && ui.minigame.barFill.fillAmount > 0 && ui.minigame.barFill.fillAmount < .1f
            && ui.minigame.barFill.rectTransform.anchorMax.x < .1f;
        while (Time.realtimeSinceStartup - real0 < 10.4f) yield return null;
        bool resumed = Time.timeScale == 1;
        yield return new WaitForSeconds(1);
        Check(frozenAll && barShown && bar9 == "Mundo parado · 1 s" && resumed && Vector3.Distance(walker.transform.position, p0) > .5f
            && ui.minigame.barText.text == "O mundo voltou a correr" && g.MinigameOpen,
            "Pausa Normal: o mundo para 10 s com a barra no topo da janela e depois continua com a janela aberta");
        int captures = g.Captures, alertsBefore = g.NoiseAlerts;
        g.Back(); yield return null;
        Check(!g.MinigameOpen && g.Current == HeistGame.Page.Play && Time.timeScale == 1 && g.HeldFuse == "fuse" && !g.VaultPower && g.Captures == captures && g.NoiseAlerts == alertsBefore,
            "Pausa Normal: Esc fecha a janela sem penalizacao (nao abre a pausa, o fusivel fica na mao)");
        socket.Use(g); g.DismissIntro(); yield return null;
        Check(g.MinigameOpen && Time.timeScale == 1 && !g.MinigameFrozen && g.PauseLeft(socket) == 0 && ui.minigame.barText.text == "O mundo voltou a correr",
            "Pausa Normal: os 10 s desta caixa nao voltam ao fechar e reabrir");
        g.Back();
        boxB.Use(g); g.DismissIntro(); g.MinigamePointerMoved(); yield return new WaitForSecondsRealtime(3);
        g.Back(); bool escFrozen = !g.MinigameOpen && Time.timeScale == 1 && g.Current == HeistGame.Page.Play;
        float leftB = g.PauseLeft(boxB);
        boxB.Use(g); g.DismissIntro(); yield return null; bool frozenB = Time.timeScale == 0 && g.MinigameFrozen; g.Back();
        Check(escFrozen && frozenB && leftB > 6.5f && leftB < 7.5f,
            "Pausa Normal: cada caixa tem os seus 10 s (3 s gastos deixam " + leftB.ToString("0.0") + " s) e Esc fecha tambem com o mundo parado");
        walker.enabled = false;
        g.SaveCheckpoint(1); g.LoadCheckpoint(1); foreach (var gd in g.Guards) gd.enabled = false;
        socket.Use(g); g.DismissIntro(); yield return null;
        Check(g.MinigameFrozen && Time.timeScale == 0 && g.PauseLeft(socket) > 9.5f, "Pausa Normal: os 10 s repoem-se ao carregar um checkpoint");
        g.Back();

        FreshLevel(HeistGame.Difficulty.Hard); HidePlayer();
        walker.ResetGuard(g.guardResetPosition); walker.enabled = true;
        yield return new WaitForSeconds(1);
        Item("fuse").Use(g); socket.Use(g); g.DismissIntro();
        p0 = walker.transform.position; Vector3 me = g.player.transform.position;
        g.player.MoveInput = new Vector2(0, 1);
        yield return new WaitForSecondsRealtime(3);
        g.player.MoveInput = Vector2.zero;
        Check(g.MinigameOpen && Time.timeScale == 1 && !g.MinigameFrozen && Vector3.Distance(walker.transform.position, p0) > 1 && Vector3.Distance(g.player.transform.position, me) < .05f
            && ui.minigame.barText.text == "O mundo não para", "Pausa Dificil: o mundo nunca para e o jogador nao se mexe com a janela aberta");
        g.Back(); yield return null;
        Check(!g.MinigameOpen && g.Current == HeistGame.Page.Play && g.player.controlled, "Pausa Dificil: Esc fecha a janela e devolve o controlo");
        walker.enabled = false;

        FreshLevel(HeistGame.Difficulty.Easy);
        Item("fuse").Use(g); socket.Use(g); g.DismissIntro();
        Check(!g.MinigameOpen && g.VaultPower && Time.timeScale == 1, "Pausa Facil: sem janela (o E instala logo)");


        // ---------- Cabos sempre visíveis, rato só mostra, tempo do Normal e cartão da primeira vez ----------
        var populate = typeof(Graphic).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(VertexHelper) }, null);
        foreach (var level in new[] { HeistGame.Difficulty.Normal, HeistGame.Difficulty.Hard })
        {
            foreach (var box in boxes)
            {
                string name = "Cabos " + LevelName(level) + " camara " + HeistGame.CameraName(box.circuit);
                FreshLevel(level);
                box.Use(g); g.DismissIntro(); yield return null;
                var w = ui.minigame; var layout = g.Cables(box);
                // Sem o rato por cima: cada cabo tem quem o desenhe, malha, cor opaca e vai da sua etiqueta à sua ponta.
                bool drawn = w.Wires.Length == layout.labels.Length && Enumerable.Range(0, w.Wires.Length).All(i =>
                {
                    var wire = w.Wires[i];
                    var vh = new VertexHelper(); populate.Invoke(wire, new object[] { vh });
                    return wire.GetComponent<CanvasRenderer>() != null && wire.isActiveAndEnabled && !wire.canvasRenderer.cull && wire.color.a > .99f && wire.width >= 6
                        && vh.currentVertCount >= 40 * 4 && wire.cutFrom >= wire.cutTo
                        && Mathf.Abs(wire.from.x - w.Labels[i].rectTransform.anchoredPosition.x) < .5f && Mathf.Abs(wire.to.x - w.Ends[layout.bottom[i]].rectTransform.anchoredPosition.x) < .5f;
                });
                bool cross = Enumerable.Range(0, layout.bottom.Length).Any(i => layout.bottom[i] != i);
                bool colors = level == HeistGame.Difficulty.Normal ? w.Wires.Select(x => x.color).Distinct().Count() == w.Wires.Length : w.Wires.Select(x => x.color).Distinct().Count() == 1;
                Check(drawn && cross && colors, name + ": os " + w.Wires.Length + " cabos aparecem ao abrir, sem o rato por cima, da etiqueta de cima a ponta de baixo, a cruzar-se"
                    + (level == HeistGame.Difficulty.Normal ? ", de cores diferentes" : ", todos cinzentos"));
                // Passar o rato por todas as pontas só mostra: nada é cortado.
                for (int e = 0; e < w.Ends.Length; e++) { w.HoverEnd(e, true); w.HoverEnd(e, false); }
                Check(g.MinigameOpen && !g.MinigameResult && !g.CameraCut(box) && g.Circuits[box.circuit] && w.Wires.All(x => x.cutFrom >= x.cutTo),
                    name + ": passar o rato pelas " + w.Ends.Length + " pontas nao corta nada");
                Check(w.hint.text == (level == HeistGame.Difficulty.Normal ? "Passa o rato numa ponta para ver o cabo. Clica para o cortar." : "Segue o cabo com os olhos. Clica numa ponta para a cortar.")
                    && (level == HeistGame.Difficulty.Normal) == (w.CameraLamp != null), name + ": frase de ajuda do nivel e legenda das luzes " + (level == HeistGame.Difficulty.Normal ? "visivel" : "escondida"));
                g.Back();
            }
        }

        // Normal: os 10 s só começam com o primeiro movimento do rato, ou ao fim de 2 s.
        FreshLevel(HeistGame.Difficulty.Normal);
        Item("fuse").Use(g); socket.Use(g); g.DismissIntro();
        yield return new WaitForSecondsRealtime(1.5f);
        float beforeMove = g.PauseLeft(socket); bool frozenWaiting = Time.timeScale == 0 && !g.MinigameClockStarted;
        g.MinigamePointerMoved();
        yield return new WaitForSecondsRealtime(1);
        float afterMove = g.PauseLeft(socket);
        Check(frozenWaiting && beforeMove == g.minigamePause && afterMove > 8.7f && afterMove < 9.3f,
            "Tempo Normal: parado sem contar ate mexer o rato (" + beforeMove.ToString("0.0") + " s ao fim de 1,5 s) e a contar depois (" + afterMove.ToString("0.0") + " s 1 s depois)");
        g.Back();
        boxB.Use(g); g.DismissIntro();
        yield return new WaitForSecondsRealtime(2.6f);
        float noMove = g.PauseLeft(boxB);
        Check(g.MinigameClockStarted && noMove > 9.2f && noMove < 9.75f && Time.timeScale == 0,
            "Tempo Normal: sem mexer o rato comeca a contar ao fim de 2 s (" + noMove.ToString("0.0") + " s restantes aos 2,6 s)");
        g.Back();

        // Cartão da primeira vez: uma vez por partida em cada tipo de caixa, fecha com um clique e não gasta tempo.
        FreshLevel(HeistGame.Difficulty.Normal);
        Item("fuse").Use(g); socket.Use(g); yield return null;
        var introFuse = ui.minigame.Intro;
        bool fuseCard = g.MinigameIntro && introFuse != null && introFuse.activeInHierarchy && introFuse.GetComponentsInChildren<Text>().Any(t => t.text == HeistGame.FuseIntro);
        yield return new WaitForSecondsRealtime(3);
        bool noTime = g.PauseLeft(socket) == g.minigamePause && !g.InsertFuse() && !g.VaultPower && Time.timeScale == 0;
        introFuse.GetComponent<Button>().onClick.Invoke(); yield return null;
        bool dismissed = !g.MinigameIntro && ui.minigame.Intro == null && g.MinigameOpen;
        g.Back(); socket.Use(g); yield return null;
        bool once = !g.MinigameIntro && ui.minigame.Intro == null;
        g.Back();
        Check(fuseCard && noTime && dismissed && once,
            "Cartao do fusivel: aparece na primeira vez, nao gasta os 10 s nem deixa instalar, fecha com um clique e nao volta a aparecer");
        boxB.Use(g); yield return null;
        bool cableCard = g.MinigameIntro && ui.minigame.Intro != null && ui.minigame.Intro.GetComponentsInChildren<Text>().Any(t => t.text == g.ForGuards(HeistGame.CableIntro))
            && g.PauseLeft(boxB) == g.minigamePause && !g.CutCable(g.Cables(boxB).CameraEnd) && !g.CameraCut(boxB);
        g.DismissIntro(); g.Back();
        boxC.Use(g); yield return null;
        bool cableOnce = !g.MinigameIntro && ui.minigame.Intro == null;
        g.Back();
        g.SaveCheckpoint(1); g.LoadCheckpoint(1); foreach (var gd in g.Guards) gd.enabled = false;
        boxB.Use(g); yield return null;
        bool afterCheckpoint = !g.MinigameIntro;
        g.Back();
        FreshLevel(HeistGame.Difficulty.Normal);
        boxB.Use(g); yield return null;
        bool newGame = g.MinigameIntro;
        g.Back();
        Check(cableCard && cableOnce && afterCheckpoint && newGame,
            "Cartao das caixas de juncao: so na primeira caixa da partida (nao na segunda nem depois de um checkpoint), sem gastar tempo nem deixar cortar; volta num jogo novo");

        // Difícil: o mundo pára só enquanto o cartão da primeira vez está aberto; depois de o fechar volta a correr.
        FreshLevel(HeistGame.Difficulty.Hard); HidePlayer();
        var hardWalker = g.guard; hardWalker.ResetGuard(g.guardResetPosition); hardWalker.enabled = true;
        yield return new WaitForSeconds(1);
        Item("fuse").Use(g); socket.Use(g); yield return null;
        Vector3 cardStart = hardWalker.transform.position;
        yield return new WaitForSecondsRealtime(2);
        bool hardCardFrozen = g.MinigameIntro && Time.timeScale == 0 && g.MinigameFrozen && Vector3.Distance(hardWalker.transform.position, cardStart) < .01f;
        g.DismissIntro(); yield return null;
        Vector3 afterCard = hardWalker.transform.position;
        yield return new WaitForSecondsRealtime(2);
        bool hardRuns = g.MinigameOpen && Time.timeScale == 1 && !g.MinigameFrozen && Vector3.Distance(hardWalker.transform.position, afterCard) > 1;
        g.Back(); hardWalker.enabled = false;
        Check(hardCardFrozen && hardRuns, "Cartao no Dificil: o mundo para enquanto o cartao esta aberto e volta a correr depois de o fechar (com a janela aberta)");

        // ---------- Visto ou apanhado com a janela aberta ----------
        FreshLevel(HeistGame.Difficulty.Hard);
        Item("fuse").Use(g); socket.Use(g); g.DismissIntro();
        g.guard.ResetGuard(new Vector3(24, .06f, 34)); g.guard.transform.rotation = Quaternion.Euler(0, 180, 0);
        g.player.Teleport(new Vector3(24, .1f, 29), Quaternion.identity); Physics.SyncTransforms();
        g.guard.enabled = true; yield return new WaitForSeconds(.5f); g.guard.enabled = false;
        Check(g.guard.State == HeistGuard.Mode.Chase && !g.MinigameOpen && g.player.controlled, "Visto com a janela aberta: a janela fecha");
        FreshLevel(HeistGame.Difficulty.Normal);
        boxC.Use(g); g.DismissIntro(); bool wasOpen = g.MinigameOpen;
        g.TestMode = false; g.Captured(); g.TestMode = true;
        Check(wasOpen && !g.MinigameOpen && g.Current == HeistGame.Page.Defeat && !ui.minigame.gameObject.activeSelf, "Apanhado com a janela aberta: a janela fecha");
        g.ClearProgress();
    }
}
