using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace GolpeCalculado
{
    // Cabos de uma caixa de junção num nível: etiquetas de cima (da esquerda para a direita), etiquetas riscadas,
    // ponta de baixo onde acaba cada cabo e cor de cada cabo. A ordem é fixa: a pista do Difícil depende dela.
    public sealed class CableLayout
    {
        public string[] labels;
        public bool[] worn;
        public int[] bottom;
        public Color[] colors;

        // Entrada de cima do cabo da câmara (0 = primeira à esquerda).
        public int Camera => System.Array.IndexOf(labels, "CAM");
        // Ponta de baixo onde acaba o cabo da câmara.
        public int CameraEnd => bottom[Camera];
        // Cabo (entrada de cima) que acaba nesta ponta de baixo.
        public int CableAtEnd(int end) => System.Array.IndexOf(bottom, end);
    }

    // Minijogos do Normal e do Difícil: o fusível do terminal e o cabo das câmaras.
    // A janela (HeistInterface.minigame) abre com E por cima do jogo; o jogador não se mexe enquanto está aberta.
    // Normal: o mundo pára nos primeiros 10 s de cada caixa (não voltam ao fechar e reabrir; só num checkpoint).
    // Difícil: o mundo nunca pára (só enquanto o cartão da primeira vez está aberto). Fácil: não há minijogos (o E faz tudo, como antes).
    public sealed partial class HeistGame
    {
        public enum Minigame { None, Fuse, Cable }

        [Header("Minijogos (Normal e Difícil)")]
        [Tooltip("Ecrã do terminal do arquivo: preto sem fusível, aceso com o fusível instalado (em todos os níveis).")] public Renderer terminalScreen;
        public Color terminalOnColor = new Color(.25f, .85f, .75f);
        [Tooltip("Segundos de mundo parado por caixa no Normal. Não voltam ao fechar e reabrir a janela; só se repõem num checkpoint.")] public float minigamePause = 10;
        [Tooltip("Segundos que a janela fica aberta a mostrar o resultado (fusível ou cabo) antes de fechar.")] public float minigameResultTime = 1;

        // Sons (lista Sounds do Inspector, pelo número).
        public const float TerminalStartTone = 530, FuseBurnTone = 135, CableCutTone = 700, RepairTone = 395;

        // Ligações novas do sistema (diário e resumo final).
        public const string FuseBurnNote = "Um fusível fraco queima e faz ruído.";
        public const string CameraCableNote = "O cabo da câmara pode ser cortado sem apagar as luzes.";
        public const string GuardRepairNote = "Os vigilantes reparam câmaras cortadas.";

        // Fusíveis da caixa da oficina, do mais fraco para o certo. "fuse" é o de 16 A (o único no Fácil).
        public static readonly string[] FuseIds = { "fuse6", "fuse10", "fuse" };

        // Cabos de cada caixa de junção (índice = circuito: 0 câmara B, 1 câmara C), no Normal e no Difícil.
        static readonly Color Amber = new Color(.95f, .69f, .28f), Blue = new Color(.33f, .62f, .95f), Green = new Color(.38f, .80f, .45f),
            Purple = new Color(.74f, .48f, .92f), Grey = new Color(.58f, .61f, .63f);
        static readonly CableLayout[] NormalCables =
        {
            new CableLayout { labels = new[] { "LUZ 1", "CAM", "SENSOR", "LUZ 2" }, worn = new bool[4], bottom = new[] { 2, 3, 0, 1 }, colors = new[] { Amber, Blue, Green, Purple } },
            new CableLayout { labels = new[] { "SENSOR", "LUZ 2", "CAM", "LUZ 1" }, worn = new bool[4], bottom = new[] { 1, 3, 0, 2 }, colors = new[] { Green, Purple, Amber, Blue } },
        };
        // Difícil: seis cabos cinzentos, etiquetas CAM e SENSOR riscadas. A pista da Ficha de manutenção diz a entrada de cima
        // (B: 2.ª, C: 4.ª); o jogador segue o cabo com os olhos até à ponta de baixo, onde se corta.
        static readonly CableLayout[] HardCables =
        {
            new CableLayout { labels = new[] { "LUZ 1", "CAM", "LUZ 2", "ALARME", "SENSOR", "PORTA" }, worn = new[] { false, true, false, false, true, false },
                bottom = new[] { 3, 5, 0, 4, 1, 2 }, colors = Enumerable.Repeat(Grey, 6).ToArray() },
            new CableLayout { labels = new[] { "PORTA", "LUZ 2", "SENSOR", "CAM", "ALARME", "LUZ 1" }, worn = new[] { false, false, true, true, false, false },
                bottom = new[] { 2, 4, 5, 0, 3, 1 }, colors = Enumerable.Repeat(Grey, 6).ToArray() },
        };

        public Minigame ActiveMinigame { get; private set; }
        public bool MinigameOpen => ActiveMinigame != Minigame.None;
        public HeistItem MinigameItem { get; private set; }
        // Verdadeiro enquanto o mundo está parado pela janela (só no Normal).
        public bool MinigameFrozen { get; private set; }
        // Verdadeiro depois de instalar o fusível ou cortar um cabo, enquanto a janela mostra o resultado.
        public bool MinigameResult { get; private set; }
        // Cartão da primeira vez à vista (o tempo ainda não conta).
        public bool MinigameIntro { get; private set; }
        // Normal: os 10 s começam a contar ao primeiro movimento do rato ou passados MinigameClockDelay segundos.
        public bool MinigameClockStarted { get; private set; }
        public const float MinigameClockDelay = 2;

        public const string FuseIntro = "Arrasta o fusível para o encaixe. Um fusível fraco demais queima e faz barulho.";
        public const string CableIntro = "Cada cabo liga uma etiqueta de cima a uma ponta de baixo. Segue o cabo da câmara até à ponta e clica nela para a cortar. Se cortares outro cabo, as luzes apagam e o vigilante vem verificar.";

        readonly HashSet<string> introsSeen = new HashSet<string>();
        float clockWaitStart;
        Vector3 lastMouse;

        public readonly HashSet<string> BurnedFuses = new HashSet<string>();
        public readonly HashSet<string> CutJunctions = new HashSet<string>();
        // Quantas vezes um vigilante reparou uma câmara desde o início do jogo (usado pelos testes).
        public int CameraRepairs { get; private set; }

        readonly Dictionary<string, float> pauseLeft = new Dictionary<string, float>();
        readonly Dictionary<string, int> wrongCut = new Dictionary<string, int>();
        // A falha de energia de cada circuito veio de um cabo errado numa caixa de junção (muda as mensagens do vigilante).
        readonly bool[] junctionFailure = new bool[2];
        Coroutine minigameClosing;

        bool HasMinigames => Level != Difficulty.Easy;

        // ---------- Janela ----------

        public float PauseLeft(HeistItem item) => item != null && pauseLeft.TryGetValue(item.id, out float left) ? left : minigamePause;

        public bool OpenMinigame(Minigame kind, HeistItem item)
        {
            if (!Running || InVan || kind == Minigame.None || MinigameOpen)
                return false;
            ActiveMinigame = kind;
            MinigameItem = item;
            MinigameResult = false;
            // Cartão da primeira vez: uma vez por partida em cada tipo de caixa.
            MinigameIntro = introsSeen.Add(kind == Minigame.Fuse ? "fuse" : "cable");
            MinigameClockStarted = false;
            clockWaitStart = Time.realtimeSinceStartup;
            lastMouse = Input.mousePosition;
            player.controlled = false;
            player.MoveInput = Vector2.zero;
            player.RunInput = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            // O cartão da primeira vez pára o mundo em qualquer nível (também no Difícil); depois vale a regra do nível.
            FreezeWorld(MinigameIntro || (Level == Difficulty.Normal && PauseLeft(item) > 0));
            if (ui.minigame != null)
            {
                ui.minigame.Open(this, kind, item);
                ui.minigame.ShowIntro(MinigameIntro ? ForGuards(kind == Minigame.Fuse ? FuseIntro : CableIntro) : null);
            }
            RefreshMinigameBar();
            return true;
        }

        // Clique no cartão da primeira vez: fecha-o e só então começa a espera pelo rato (ou 2 s).
        public void DismissIntro()
        {
            if (!MinigameIntro)
                return;
            MinigameIntro = false;
            clockWaitStart = Time.realtimeSinceStartup;
            lastMouse = Input.mousePosition;
            if (ui.minigame != null)
                ui.minigame.HideIntro();
        }

        // O jogador mexeu o rato com a janela aberta (também usado pelos testes): no Normal, os 10 s começam a contar.
        public void MinigamePointerMoved()
        {
            if (MinigameOpen && !MinigameIntro)
                MinigameClockStarted = true;
        }

        // Fecha a janela (Esc, resultado mostrado, jogador visto ou apanhado, mudança de ecrã). Nunca penaliza.
        public void CloseMinigame()
        {
            if (!MinigameOpen)
                return;
            if (minigameClosing != null)
                StopCoroutine(minigameClosing);
            minigameClosing = null;
            ActiveMinigame = Minigame.None;
            MinigameItem = null;
            MinigameResult = false;
            MinigameFrozen = false;
            MinigameIntro = false;
            player.controlled = !InVan;
            if (Current == Page.Play)
            {
                Time.timeScale = 1;
                Cursor.lockState = TestMode ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = TestMode;
            }
            if (ui.minigame != null)
                ui.minigame.Hide();
        }

        void FreezeWorld(bool frozen)
        {
            MinigameFrozen = frozen;
            if (Current == Page.Play)
                Time.timeScale = frozen ? 0 : 1;
        }

        // Chamado em cada frame do jogo (HeistGame.Update): conta o tempo de mundo parado no Normal (tempo real).
        void UpdateMinigame()
        {
            if (!MinigameOpen)
                return;
            bool frozen = false;
            if (Level == Difficulty.Normal)
            {
                // O cartão da primeira vez e a espera pelo rato (até 2 s) não gastam os 10 s.
                float left = PauseLeft(MinigameItem);
                if (!MinigameIntro && !MinigameClockStarted
                    && (Input.mousePosition != lastMouse || Time.realtimeSinceStartup - clockWaitStart >= MinigameClockDelay))
                    MinigameClockStarted = true;
                if (MinigameClockStarted)
                {
                    left = Mathf.Max(0, left - Time.unscaledDeltaTime);
                    pauseLeft[MinigameItem.id] = left;
                }
                frozen = left > 0;
            }
            // Enquanto o cartão da primeira vez está aberto o mundo está parado, também no Difícil.
            frozen |= MinigameIntro;
            if (frozen != MinigameFrozen || Time.timeScale != (frozen ? 0 : 1))
                FreezeWorld(frozen);
            RefreshMinigameBar();
        }

        void RefreshMinigameBar()
        {
            if (ui.minigame != null && MinigameOpen)
                ui.minigame.RefreshBar(Level == Difficulty.Normal, PauseLeft(MinigameItem), minigamePause);
        }

        // Um vigilante acabou de ver o jogador: a janela fecha.
        public void PlayerSpotted()
        {
            CloseMinigame();
        }

        // Resultado mostrado na janela durante minigameResultTime e depois fecha.
        void FinishMinigame()
        {
            MinigameResult = true;
            if (minigameClosing != null)
                StopCoroutine(minigameClosing);
            minigameClosing = StartCoroutine(CloseAfterResult());
        }

        IEnumerator CloseAfterResult()
        {
            yield return new WaitForSecondsRealtime(minigameResultTime);
            minigameClosing = null;
            CloseMinigame();
        }

        // Novo jogo ou checkpoint: janela fechada, tempos de pausa repostos e falhas esquecidas.
        void ResetMinigames(HeistSnapshot s)
        {
            CloseMinigame();
            // Os cartões da primeira vez contam por partida: um novo jogo volta a mostrá-los, um checkpoint não.
            if (s.checkpoint == 0)
                introsSeen.Clear();
            foreach (string type in s.introsSeen)
                introsSeen.Add(type);
            pauseLeft.Clear();
            wrongCut.Clear();
            junctionFailure[0] = junctionFailure[1] = false;
            BurnedFuses.Clear();
            foreach (string id in s.burnedFuses)
                BurnedFuses.Add(id);
            CutJunctions.Clear();
            foreach (string id in s.cutJunctions)
                CutJunctions.Add(id);
            foreach (var box in Items.Where(i => i.kind == ItemKind.Junction))
            {
                var camera = JunctionCamera(box);
                if (camera != null)
                    camera.SetCut(CutJunctions.Contains(box.id));
            }
        }

        // Pista nova junta à mensagem (como em RestoreCircuit), para a frase da ação não ser substituída.
        void SayWithNote(string id, string note, string text)
        {
            bool newNote = !Notes.ContainsKey(id);
            if (newNote)
                Notes.Add(id, ForGuards(note));
            Say(text + (newNote ? ". Nova pista no diário · J para consultar" : ""));
        }

        // ---------- Documentos ----------

        // Texto de um documento no nível atual (as pistas do fusível e dos cabos mudam no Normal e no Difícil).
        public string DocumentText(HeistItem item)
        {
            if (Level == Difficulty.Hard && !string.IsNullOrEmpty(item.hardText))
                return item.hardText;
            if (Level != Difficulty.Easy && !string.IsNullOrEmpty(item.normalText))
                return item.normalText;
            return item.text;
        }

        // ---------- Fusível do terminal ----------

        // Fusível que o jogador tem na mão (null se nenhum). O de 16 A deixa de contar depois de instalado.
        public string HeldFuse => FuseIds.FirstOrDefault(id => Has(id) && !(id == "fuse" && VaultPower));

        public static int FuseAmps(string id) => id == "fuse6" ? 6 : id == "fuse10" ? 10 : 16;

        // Alcance do ruído de um fusível queimado: o mesmo da garrafa.
        public float FuseBurnRange
        {
            get
            {
                var bottle = thrownBottlePrefab != null ? thrownBottlePrefab.GetComponent<ThrownNoise>() : null;
                return bottle != null ? bottle.noiseRange : 18;
            }
        }

        // No Normal e no Difícil só se leva um fusível de cada vez: apanhar outro devolve o que tinha à caixa.
        public void PickUpFuse(HeistItem item)
        {
            if (item.used)
                return;
            string held = HasMinigames ? HeldFuse : null;
            if (held != null && held != item.id)
            {
                var old = Items.First(i => i.id == held);
                Inventory.Remove(held);
                old.used = false;
                old.gameObject.SetActive(true);
            }
            item.PickUp(this);
            if (held != null && held != item.id)
                Say("Recolhido: " + item.label + ". O fusível de " + FuseAmps(held) + " A voltou para a caixa.");
        }

        public void UseFuseSocket(HeistItem socket)
        {
            if (VaultPower)
            {
                Say("Alimentação auxiliar já estável.");
                return;
            }
            string held = HeldFuse;
            if (!HasMinigames)
            {
                // Fácil: como sempre, E instala o fusível de 16 A.
                if (held != "fuse")
                {
                    Say("Falta um fusível de 16 A. Consulta a oficina de manutenção.");
                    return;
                }
                PowerTerminal(socket);
                Say("Fusível instalado. Terminal do arquivo de valores alimentado.");
                return;
            }
            if (held == null)
            {
                Say(Level == Difficulty.Hard ? "Falta um fusível. Consulta a oficina de manutenção." : "Falta um fusível de 16 A. Consulta a oficina de manutenção.");
                return;
            }
            OpenMinigame(Minigame.Fuse, socket);
        }

        // Arrastar o fusível para o encaixe (ou chamada direta nos testes). Devolve falso se não havia nada para instalar.
        public bool InsertFuse()
        {
            if (ActiveMinigame != Minigame.Fuse || MinigameResult || MinigameIntro)
                return false;
            string held = HeldFuse;
            if (held == null)
                return false;
            var socket = MinigameItem;
            if (held == "fuse")
            {
                PowerTerminal(socket);
                Say("Terminal do arquivo alimentado");
                if (ui.minigame != null)
                    ui.minigame.ShowFuseResult(true);
            }
            else
            {
                // Fusível fraco: queima com faísca e estalido, faz o ruído de uma garrafa e perde-se.
                Inventory.Remove(held);
                BurnedFuses.Add(held);
                Tone(FuseBurnTone);
                Noise(socket.transform.position, FuseBurnRange);
                SayWithNote("fuseBurn", FuseBurnNote, "O fusível queimou — não aguenta o terminal");
                if (ui.minigame != null)
                    ui.minigame.ShowFuseResult(false);
            }
            FinishMinigame();
            return true;
        }

        void PowerTerminal(HeistItem socket)
        {
            VaultPower = true;
            Take("fuse-installed");
            Tone(520);
            Tone(TerminalStartTone);
            Noise(socket.transform.position, socket.noiseRange);
            RefreshTerminalScreen();
        }

        // Ecrã do terminal: preto até haver fusível instalado.
        public void RefreshTerminalScreen()
        {
            if (terminalScreen == null)
                return;
            var material = terminalScreen.material;
            Color color = VaultPower ? terminalOnColor : Color.black;
            material.color = color;
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", VaultPower ? color * 1.5f : Color.black);
            }
        }

        // ---------- Cabo das câmaras ----------

        public static string CameraName(int circuit) => circuit == 0 ? "B" : "C";
        // Nome da câmara para o título da janela e a mensagem do corte ("C (escritório)").
        public static string CameraTitle(int circuit) => circuit == 0 ? "B" : "C (escritório)";

        public CableLayout Cables(HeistItem box) => (Level == Difficulty.Hard ? HardCables : NormalCables)[Mathf.Clamp(box.circuit, 0, 1)];

        public HeistCamera JunctionCamera(HeistItem box) => CamerasOnCircuit(box.circuit).FirstOrDefault();

        public bool CameraCut(HeistItem box) => CutJunctions.Contains(box.id);

        // Cabo errado cortado nesta caixa (entrada de cima) enquanto as luzes estão apagadas; -1 se nenhum.
        public int WrongCut(HeistItem box) => !Circuits[box.circuit] && wrongCut.TryGetValue(box.id, out int top) ? top : -1;

        public void UseJunction(HeistItem box)
        {
            if (!HasMinigames)
                return;
            if (CameraCut(box))
            {
                Say("A câmara " + CameraName(box.circuit) + " já está sem sinal.");
                return;
            }
            OpenMinigame(Minigame.Cable, box);
        }

        // Clicar numa ponta de baixo corta o cabo que lá acaba (ou chamada direta nos testes).
        public bool CutCable(int end)
        {
            if (ActiveMinigame != Minigame.Cable || MinigameResult || MinigameIntro)
                return false;
            var box = MinigameItem;
            var layout = Cables(box);
            int top = layout.CableAtEnd(end);
            if (top < 0 || top == WrongCut(box))
                return false;

            Tone(CableCutTone);
            string name = CameraName(box.circuit);
            if (top == layout.Camera)
            {
                // Cabo certo: a câmara fica sem sinal e as luzes continuam acesas. Religar o quadro não a repara.
                SetCameraCut(box, true);
                SayWithNote("cameraCable", CameraCableNote, "Câmara " + CameraTitle(box.circuit) + " sem sinal");
            }
            else
            {
                // Cabo errado: as luzes da zona apagam e um vigilante vem à caixa, como numa falha elétrica.
                wrongCut[box.id] = top;
                int circuit = box.circuit;
                Circuits[circuit] = false;
                ApplyCircuits();
                junctionFailure[circuit] = true;
                Say("Cortaste o cabo errado: as luzes " + BoardName(circuit) + " apagaram-se.");
                if (powerFailures[circuit] != null)
                    StopCoroutine(powerFailures[circuit]);
                powerFailures[circuit] = StartCoroutine(InvestigatePower(circuit, JunctionServicePoint(box)));
            }
            if (ui.minigame != null)
                ui.minigame.ShowCableResult(end, top == layout.Camera);
            FinishMinigame();
            return true;
        }

        void SetCameraCut(HeistItem box, bool cut)
        {
            if (cut)
                CutJunctions.Add(box.id);
            else
                CutJunctions.Remove(box.id);
            var camera = JunctionCamera(box);
            if (camera != null)
                camera.SetCut(cut);
        }

        // Sítio no chão, em frente à caixa, onde o jogador fica e o vigilante trabalha.
        public Vector3 JunctionServicePoint(HeistItem box)
        {
            Vector3 front = box.transform.position + box.transform.forward * .9f;
            front.y = 0;
            return NavMesh.SamplePosition(front, out var hit, 2, NavMesh.AllAreas) ? hit.position : front;
        }

        // Difícil: caixa com a câmara cortada a menos de repairRange (na horizontal) deste vigilante, que o outro não esteja a reparar.
        public HeistItem CutJunctionNear(HeistGuard guard)
        {
            if (Level != Difficulty.Hard || CutJunctions.Count == 0)
                return null;
            foreach (var box in Items.Where(i => i.kind == ItemKind.Junction && i.gameObject.activeInHierarchy && CutJunctions.Contains(i.id)))
            {
                if (Guards.Any(o => o != guard && o.Repairing == box))
                    continue;
                Vector3 d = box.transform.position - guard.transform.position;
                if (new Vector2(d.x, d.z).magnitude < guard.repairRange)
                    return box;
            }
            return null;
        }

        public void RepairStarted(HeistItem box, HeistGuard guard)
        {
            Tone(RepairTone);
            Say("O vigilante está a reparar a câmara " + CameraName(box.circuit) + ".");
        }

        public void RepairCamera(HeistItem box, HeistGuard guard)
        {
            if (!CameraCut(box))
                return;
            CameraRepairs++;
            SetCameraCut(box, false);
            Tone(GuardRestoreTone);
            SayWithNote("guardCameraRepair", GuardRepairNote, "O vigilante reparou a câmara " + CameraName(box.circuit));
        }
    }
}
