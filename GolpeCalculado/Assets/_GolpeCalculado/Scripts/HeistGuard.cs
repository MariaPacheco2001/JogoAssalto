using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace GolpeCalculado
{
    // Vigilante com quatro estados: ronda, investigação (ruído ou câmara), perseguição e procura.
    // No Difícil há um quinto: reparação de uma câmara cortada numa caixa de junção por onde passa.
    public sealed class HeistGuard : MonoBehaviour
    {
        public enum Mode { Patrol, Investigate, Chase, Search, Repair }

        public HeistGame game;
        public Transform[] patrol;
        public Renderer indicator;
        [Tooltip("Salta os pontos da ronda a que não consegue chegar (por exemplo, atrás de uma porta fechada). Usado pelo segundo vigilante, que só entra no armazém com uma entrada aberta.")]
        public bool skipUnreachablePoints;

        [Header("Visão")]
        [Tooltip("Alcance da visão em metros.")] public float visionRange = 15;
        [Tooltip("Alcance quando o jogador está agachado dentro do Corredor B e o quadro B está desligado. Noutros sítios vale sempre o alcance normal.")] public float crouchDarkRange = 6;
        [Tooltip("Meio ângulo do cone de visão, em graus.")] public float visionAngle = 55;
        [Tooltip("A esta distância (na horizontal) sente o jogador em qualquer direção, mesmo fora do cone.")] public float proximityRange = 1;
        public float eyeHeight = 1.55f;
        [Tooltip("Distância a que o vigilante apanha o jogador.")] public float catchDistance = 1.2f;

        [Header("Velocidades (m/s)")]
        public float patrolSpeed = 1.8f;
        public float investigateSpeed = 2.5f;
        public float chaseSpeed = 4.3f;

        [Header("Tempos (s)")]
        public float investigateTime = 14;
        public float searchTime = 18;
        [Tooltip("Tempo sem ver o jogador até passar de perseguição a procura.")] public float lostSightDelay = 1.1f;
        [Tooltip("Tempo entre a falha de energia e o vigilante partir para o quadro. Ao chegar, volta a ligá-lo.")] public float powerReactionDelay = 2;
        [Tooltip("Tempo máximo a caminho de um quadro desligado. Se não chegar (caminho bloqueado), desiste e volta à ronda, mas o quadro fica pendente.")] public float powerTravelLimit = 40;
        [Tooltip("Depois de desistir de um quadro por não lá chegar, espera isto antes de tentar outra vez.")] public float powerRetryDelay = 20;

        // Zona do mapa (MapZone "Zona Corredor B") onde agachar às escuras ajuda.
        public const string DarkCorridorZone = "corredorB";

        // 1 para o vigilante principal, 2 para o segundo (mensagens dos quadros e do rádio).
        public int Number => game != null && this == game.secondGuard ? 2 : 1;

        public Mode State { get; private set; }
        public Vector3 LastKnown { get; private set; }
        public NavMeshAgent Agent { get; private set; }

        int nextPoint;
        float investigateUntil;
        float lostSight;
        float nextPathUpdate;
        float lastVoice;
        float lastRadio = -100;
        float closeFor, givingWayUntil;
        ObstacleAvoidanceType avoidance;

        [Header("Dois vigilantes em ronda")]
        [Tooltip("Distância mínima entre os dois vigilantes em ronda. A andar no mesmo sentido, quem vai atrás para a 1 m desta distância e só volta a andar com 2 m de folga.")]
        public float giveWayDistance = 4;
        [Tooltip("Segundos juntos antes de parar e tempo máximo parado à espera.")] public float giveWayAfter = 1, giveWayFor = 4;

        // Prioridade dos avisos (GDD 3.4): visão direta > procura > câmara > alarme > ruído e falha elétrica.
        public const int NoisePriority = 1, PowerPriority = 1, AlarmPriority = 2, CameraPriority = 3, SearchPriority = 4;
        int currentPriority;

        // Circuito cujo quadro está a investigar por causa de uma falha elétrica (-1 se nenhum).
        public int PowerCircuit { get; private set; } = -1;

        // Quadros desligados que este vigilante ainda tem de religar (circuito -> posição do quadro).
        // Uma distração ou uma perseguição a meio do caminho não os apaga: volta lá quando regressar à ronda.
        readonly Dictionary<int, Vector3> pendingPower = new Dictionary<int, Vector3>();
        float powerTravelStart;
        float powerRetryAt;

        public bool HasPendingPower(int circuit) => pendingPower.ContainsKey(circuit);

        bool Searching => State == Mode.Search || State == Mode.Investigate;

        public string Description
        {
            get
            {
                switch (State)
                {
                    case Mode.Patrol: return "RONDA";
                    case Mode.Investigate: return "INVESTIGAÇÃO";
                    case Mode.Chase: return "PERSEGUIÇÃO";
                    case Mode.Repair: return "REPARAÇÃO";
                    default: return "PROCURA";
                }
            }
        }

        [Header("Reparação de câmaras (Difícil)")]
        [Tooltip("Em ronda, a esta distância (na horizontal) de uma caixa de junção com a câmara cortada, o vigilante vai repará-la.")]
        public float repairRange = 6;
        [Tooltip("Segundos parado junto à caixa a reparar a câmara.")] public float repairTime = 5;

        // Caixa de junção que está a reparar (null se nenhuma) e quando começou o trabalho (-1 enquanto vai a caminho).
        public HeistItem Repairing { get; private set; }
        float repairStarted = -1, repairTravelStart, repairRetryAt;

        // Só para as animações (GuardAnimator): está parado junto à caixa a reparar, e quando religou um quadro pela última vez.
        // Não entram em nenhuma decisão do vigilante.
        public bool RepairWorking => State == Mode.Repair && Repairing != null && repairStarted >= 0;
        public float PowerRestoredAt { get; private set; } = -100;

        void Awake()
        {
            // O agente fica desligado na cena e só liga quando o NavMesh já está carregado.
            Agent = GetComponent<NavMeshAgent>();
            Agent.enabled = true;
            avoidance = Agent.obstacleAvoidanceType;
        }

        public bool SeesPlayer()
        {
            if (game.InVan)
                return false;

            var player = game.player;
            Vector3 origin = transform.position + Vector3.up * eyeHeight;
            Vector3 target = player.transform.position + Vector3.up * (player.IsCrouching ? .7f : 1.1f);
            Vector3 delta = target - origin;

            // O cone mede-se na horizontal: um jogador agachado mesmo à frente
            // não pode ficar "por baixo" da visão por estar mais baixo que os olhos.
            Vector3 flat = Vector3.ProjectOnPlane(delta, Vector3.up);

            // Encostado a ele, sente o jogador em qualquer direção (se não houver parede no meio).
            if (flat.magnitude < proximityRange)
                return NothingBetween(origin, target);

            // Agachado dentro do Corredor B às escuras (quadro B desligado), o vigilante vê muito menos.
            // Fora do Corredor B vale sempre o alcance normal do nível, mesmo agachado e sem luz.
            // A mesma condição dá a pista "darkCrouch" no diário (HeistGame.CrouchedInDarkCorridor).
            bool hardToSee = game.CrouchedInDarkCorridor;
            float range = hardToSee ? crouchDarkRange : visionRange;
            if (delta.magnitude > range || Vector3.Angle(transform.forward, flat) > visionAngle)
                return false;

            return NothingBetween(origin, target);
        }

        // Verdadeiro se nenhuma parede ou objeto tapa a linha entre os olhos e o jogador.
        // O vigilante não tem colliders próprios, por isso a linha nunca bate nele mesmo.
        bool NothingBetween(Vector3 origin, Vector3 target)
        {
            bool blocked = Physics.Linecast(origin, target, out var hit, ~0, QueryTriggerInteraction.Ignore);
            return !blocked || hit.transform.IsChildOf(game.player.transform);
        }

        void Go(Vector3 destination)
        {
            if (!Agent.isOnNavMesh)
                return;
            if (NavMesh.SamplePosition(destination, out var point, 4, NavMesh.AllAreas))
                Agent.SetDestination(point.position);
        }

        // Falha elétrica: o quadro fica pendente e o vigilante vai lá religá-lo.
        // Se um aviso mais importante o impedir agora, vai mais tarde, quando voltar à ronda.
        // Devolve verdadeiro se partiu agora para o quadro (ou já ia a caminho dele).
        // Com announce falso não mostra a mensagem de partida (no Difícil, o HeistGame junta os dois vigilantes numa só).
        public bool InvestigatePower(int circuit, Vector3 boardPosition, bool announce = true)
        {
            pendingPower[circuit] = boardPosition;
            if (PowerCircuit == circuit && State == Mode.Investigate)
                return true;
            if (!Investigate(boardPosition, PowerPriority))
                return false;
            PowerCircuit = circuit;
            powerTravelStart = Time.time;
            if (announce)
                game.PowerCheckStarted(circuit);
            return true;
        }

        // Outro vigilante já religou este quadro: esquece-o e, se ia a caminho dele, volta à ronda.
        public void ForgetPower(int circuit)
        {
            pendingPower.Remove(circuit);
            if (PowerCircuit == circuit && State == Mode.Investigate)
            {
                PowerCircuit = -1;
                ReturnToPatrol();
            }
        }

        // De volta à ronda: se ainda houver um quadro pendente desligado, vai lá.
        bool GoToPendingPower()
        {
            foreach (var done in pendingPower.Keys.Where(c => game.Circuits[c]).ToArray())
                pendingPower.Remove(done);
            if (pendingPower.Count == 0 || Time.time < powerRetryAt)
                return false;
            var next = pendingPower.OrderBy(p => Vector3.Distance(transform.position, p.Value)).First();
            InvestigatePower(next.Key, next.Value);
            return State == Mode.Investigate;
        }

        // A caminho do quadro, o tempo de investigação só começa a contar depois de chegar.
        void UpdatePowerTrip()
        {
            if (State != Mode.Investigate || PowerCircuit < 0)
                return;

            bool arrived = !Agent.pathPending && Agent.pathStatus == NavMeshPathStatus.PathComplete && Agent.remainingDistance < 1;
            if (arrived)
            {
                // Chegou: volta a ligá-lo e fica a investigar ali.
                game.RestoreCircuit(PowerCircuit, this);
                PowerRestoredAt = Time.time;
                pendingPower.Remove(PowerCircuit);
                PowerCircuit = -1;
                investigateUntil = Time.time + investigateTime;
            }
            else if (Time.time - powerTravelStart > powerTravelLimit)
            {
                // Não consegue chegar (caminho bloqueado): desiste por agora, mas o quadro fica pendente.
                PowerCircuit = -1;
                powerRetryAt = Time.time + powerRetryDelay;
                ReturnToPatrol();
            }
            else
            {
                investigateUntil = Time.time + investigateTime;
            }
        }

        void ReturnToPatrol()
        {
            State = Mode.Patrol;
            currentPriority = 0;
            if (patrol.Length > 0)
                Go(patrol[nextPoint % patrol.Length].position);
        }

        // Rádio do outro vigilante (só no Difícil): vai à última posição conhecida do jogador,
        // com a importância de um aviso de câmara. Não volta a passar o aviso por rádio.
        public bool HearRadio(Vector3 position)
        {
            return Investigate(position, CameraPriority, false);
        }

        // Devolve falso se o aviso foi ignorado (perseguição ou investigação mais importante).
        // Um aviso de câmara aceite passa por rádio ao outro vigilante (no Difícil).
        public bool Investigate(Vector3 position, int priority)
        {
            return Investigate(position, priority, priority == CameraPriority);
        }

        bool Investigate(Vector3 position, int priority, bool radio)
        {
            if (State == Mode.Chase)
                return false;
            // Um aviso menos importante não interrompe uma investigação ou procura mais importante.
            if (Searching && priority < currentPriority)
                return false;

            PowerCircuit = -1;
            StopRepair();
            currentPriority = priority;
            LastKnown = position;
            State = Mode.Investigate;
            investigateUntil = Time.time + investigateTime;
            Go(position);

            if (Time.time - lastVoice > 4)
            {
                game.Speak(priority == CameraPriority ? "radioCorredor" : "ouvi");
                lastVoice = Time.time;
            }
            if (radio)
                CallRadio(position);
            return true;
        }

        // Passa a última posição conhecida ao outro vigilante. No máximo uma vez a cada 4 s, para não repetir a mensagem.
        void CallRadio(Vector3 position)
        {
            if (Time.time - lastRadio < 4)
                return;
            if (game.Radio(this, position))
                lastRadio = Time.time;
        }

        // Troca a ronda (o nível escolhe a do segundo vigilante) e recomeça-a do primeiro ponto.
        public void SetPatrol(Transform[] points)
        {
            if (points == null || points.Length == 0 || points == patrol)
                return;
            patrol = points;
            nextPoint = 0;
        }

        public void ResetGuard(Vector3 position)
        {
            StopRepair();
            repairRetryAt = 0;
            State = Mode.Patrol;
            currentPriority = 0;
            PowerCircuit = -1;
            pendingPower.Clear();
            powerRetryAt = 0;
            nextPoint = 0;
            lostSight = 0;
            investigateUntil = 0;
            closeFor = 0;
            givingWayUntil = 0;
            nextPathUpdate = 0;
            lastVoice = 0;
            lastRadio = -100;
            PowerRestoredAt = -100;
            LastKnown = position;

            if (Agent.isOnNavMesh)
                Agent.Warp(position);
            else
                transform.position = position;

            if (patrol.Length > 0)
                Go(patrol[0].position);
        }

        void Update()
        {
            if (game == null || !game.Running || Time.timeScale == 0 || !Agent.isOnNavMesh)
                return;

            UpdateSight();
            Agent.speed = State == Mode.Chase ? chaseSpeed : State == Mode.Patrol ? patrolSpeed : investigateSpeed;

            if (Time.time > nextPathUpdate)
            {
                nextPathUpdate = Time.time + .3f;
                UpdatePath();
            }

            // A caminho de um quadro desligado: religa-o ao chegar, ou desiste se demorar demasiado.
            UpdatePowerTrip();

            // Em ronda, os dois vigilantes não andam juntos.
            UpdateGiveWay();

            // Difícil: passa perto de uma câmara cortada e repara-a.
            UpdateRepair();

            // Ao chegar ao sítio suspeito, olha à volta.
            if (Searching && Agent.remainingDistance < 1)
                transform.Rotate(0, 30 * Time.deltaTime, 0);

            if (indicator != null)
                Glow.SetColor(indicator, State == Mode.Chase ? Color.red : State == Mode.Patrol ? new Color(.2f, .4f, .5f) : Color.yellow);
        }

        // Os dois em ronda, a andar no mesmo sentido e a menos de giveWayDistance + 1 m há mais de giveWayAfter segundos: o que vai atrás
        // para até o da frente estar 2 m mais longe que giveWayDistance, no máximo giveWayFor segundos. Quando se cruzam em sentidos opostos não param:
        // afastam-se sozinhos (as prioridades de desvio diferentes do NavMeshAgent evitam que se bloqueiem nas portas).
        void UpdateGiveWay()
        {
            bool wait = false, crossing = false;
            var other = State == Mode.Patrol ? game.Guards.FirstOrDefault(g => g != this) : null;
            if (other != null && other.State == Mode.Patrol && other.Agent != null)
            {
                Vector3 delta = other.transform.position - transform.position;
                float distance = new Vector2(delta.x, delta.z).magnitude;
                Vector3 mine = Agent.desiredVelocity, theirs = other.Agent.velocity;
                // O outro anda à frente, no mesmo sentido: quem vai atrás espera.
                bool sameWay = theirs.sqrMagnitude > .25f && (mine.sqrMagnitude < .25f || Vector3.Dot(mine.normalized, theirs.normalized) > .3f)
                    && Vector3.Dot(theirs, delta) > 0;
                // Começa a contar 1 m antes da distância mínima e só volta a andar com 2 m de folga: assim quem vai atrás
                // (mesmo sendo mais rápido) não chega a ficar a menos de giveWayDistance do outro.
                closeFor = distance < giveWayDistance + 1 && sameWay ? closeFor + Time.deltaTime : 0;
                // A cruzar-se de frente num corredor: o de prioridade de desvio menos importante não abranda a desviar-se
                // do outro (passa rente), para não ficarem juntos mais do que o tempo de se cruzarem.
                crossing = distance < giveWayDistance && theirs.sqrMagnitude > .25f && mine.sqrMagnitude > .25f
                    && Vector3.Dot(mine.normalized, theirs.normalized) < -.3f && Agent.avoidancePriority > other.Agent.avoidancePriority;
                if (Time.time < givingWayUntil)
                    wait = distance < giveWayDistance + 2;
                else if (closeFor > giveWayAfter)
                {
                    givingWayUntil = Time.time + giveWayFor;
                    closeFor = 0;
                    wait = true;
                }
            }
            else
            {
                closeFor = 0;
                givingWayUntil = 0;
            }
            Agent.isStopped = wait;
            Agent.obstacleAvoidanceType = crossing ? ObstacleAvoidanceType.NoObstacleAvoidance : avoidance;
        }

        // Em ronda no Difícil, a menos de repairRange de uma caixa com a câmara cortada (e que o outro vigilante não esteja já a reparar):
        // vai até à caixa, fica repairTime segundos parado com o som da ferramenta, repara a câmara e volta à ronda onde a deixou.
        // Ver o jogador ou ouvir um aviso interrompe a reparação e a câmara continua cortada até ele voltar a passar.
        void UpdateRepair()
        {
            if (State == Mode.Patrol)
            {
                if (Time.time < repairRetryAt)
                    return;
                var box = game.CutJunctionNear(this);
                if (box == null)
                    return;
                Repairing = box;
                repairStarted = -1;
                repairTravelStart = Time.time;
                State = Mode.Repair;
                currentPriority = 0;
                Go(game.JunctionServicePoint(box));
                return;
            }
            if (State != Mode.Repair || Repairing == null)
                return;

            if (repairStarted < 0)
            {
                Vector3 spot = game.JunctionServicePoint(Repairing);
                Vector3 delta = spot - transform.position;
                bool arrived = new Vector2(delta.x, delta.z).magnitude < .6f
                    || (!Agent.pathPending && Agent.remainingDistance < .6f);
                if (arrived)
                {
                    repairStarted = Time.time;
                    Agent.ResetPath();
                    Vector3 look = Repairing.transform.position - transform.position;
                    look.y = 0;
                    if (look.sqrMagnitude > .01f)
                        transform.rotation = Quaternion.LookRotation(look);
                    game.RepairStarted(Repairing, this);
                }
                else if (Time.time - repairTravelStart > 20)
                {
                    // Não chega à caixa (caminho bloqueado): desiste e volta à ronda.
                    StopRepair();
                    repairRetryAt = Time.time + 20;
                    ReturnToPatrol();
                }
            }
            else if (Time.time - repairStarted >= repairTime)
            {
                var box = Repairing;
                StopRepair();
                game.RepairCamera(box, this);
                ReturnToPatrol();
            }
        }

        void StopRepair()
        {
            if (State == Mode.Repair)
                State = Mode.Patrol;
            Repairing = null;
            repairStarted = -1;
        }

        void UpdateSight()
        {
            if (SeesPlayer())
            {
                bool spotted = State != Mode.Chase;
                if (spotted)
                {
                    game.Say("Foste visto. Quebra a linha de visão e esconde-te!");
                    game.Tone(240);
                }
                if (spotted)
                    game.PlayerSpotted();
                StopRepair();
                State = Mode.Chase;
                PowerCircuit = -1;
                LastKnown = game.player.transform.position;
                // Acabou de ver o jogador: no Difícil avisa o outro vigilante por rádio.
                if (spotted)
                    CallRadio(LastKnown);
                lostSight = 0;
                if (Vector3.Distance(transform.position, LastKnown) < catchDistance)
                    game.Captured();
            }
            else if (State == Mode.Chase)
            {
                lostSight += Time.deltaTime;
                if (lostSight > lostSightDelay)
                {
                    State = Mode.Search;
                    currentPriority = SearchPriority;
                    investigateUntil = Time.time + searchTime;
                    Go(LastKnown);
                }
            }
        }

        void UpdatePath()
        {
            if (State == Mode.Chase)
            {
                Go(LastKnown);
            }
            else if (State == Mode.Repair)
            {
                // A reparar: UpdateRepair trata do caminho e do tempo.
            }
            else if (State == Mode.Patrol && GoToPendingPower())
            {
                // Foi religar um quadro que tinha ficado pendente.
            }
            else if (State == Mode.Patrol && !Agent.pathPending && Agent.remainingDistance < .8f)
            {
                nextPoint = NextPatrolPoint(nextPoint);
                Go(patrol[nextPoint].position);
            }
            else if (Searching && Time.time > investigateUntil)
            {
                // Desiste e volta à ronda onde a deixou (e daí a um quadro pendente, se houver).
                ReturnToPatrol();
            }
        }

        // Ponto seguinte da ronda. Com skipUnreachablePoints, passa à frente os que não têm caminho completo.
        int NextPatrolPoint(int from)
        {
            int next = (from + 1) % patrol.Length;
            if (!skipUnreachablePoints)
                return next;
            for (int i = 0; i < patrol.Length; i++, next = (next + 1) % patrol.Length)
                if (Reachable(patrol[next].position))
                    return next;
            return (from + 1) % patrol.Length;
        }

        bool Reachable(Vector3 destination)
        {
            var path = new NavMeshPath();
            return NavMesh.SamplePosition(destination, out var point, 4, NavMesh.AllAreas)
                && Agent.CalculatePath(point.position, path) && path.status == NavMeshPathStatus.PathComplete;
        }
    }
}
