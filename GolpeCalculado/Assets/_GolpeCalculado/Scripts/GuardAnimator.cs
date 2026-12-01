using UnityEngine;

namespace GolpeCalculado
{
    // Só visual: escolhe a animação do vigilante a partir do estado do HeistGuard
    // e acerta o ritmo das passadas com a velocidade real do NavMeshAgent.
    // Não mexe no agente, na visão nem na lógica: o corpo (transform do vigilante) roda sempre como a lógica manda,
    // e o que se acrescenta aqui (cabeça, tronco, braço, gestos) fica por cima, sem mudar para onde ele vê.
    //   Investigar (parado no ponto) e procurar parado: cabeça, pescoço e tronco a varrer devagar para os lados.
    //   Procurar a andar: a mesma varredura, mais rápida, com o braço da lanterna e o feixe um pouco levantados.
    //   Passar a perseguir: solavanco curto (cerca de 0,4 s) feito por código na parte de cima do corpo: os ombros sobem,
    //   a cabeça recua um pouco e vira para o jogador. As pernas não param e o corpo não roda.
    //   Reparar uma caixa de junção: gesto de interação durante toda a reparação.
    //   Religar um quadro: gesto curto (cerca de 1 s) no instante em que liga, sem virar o corpo.
    [RequireComponent(typeof(HeistGuard))]
    public sealed class GuardAnimator : MonoBehaviour
    {
        // Valores do parâmetro "Estado" do Animator Controller "Vigilante".
        public const int Stopped = 0, Patrol = 1, Investigate = 2, SearchWalk = 3, SearchLook = 4, Chase = 5, Captured = 6;

        // Estados da camada "Parte de cima" (máscara: tronco, cabeça, braços e dedos).
        public const string UpperLayer = "Parte de cima", UpperNone = "Nada", UpperInteract = "Interagir";

        public Animator animator;

        [Header("Velocidade natural das animações (m/s)")]
        [Tooltip("Velocidade a que os pés não deslizam com a animação de andar a ritmo normal.")] public float walkClipSpeed = 1.4f;
        [Tooltip("Velocidade a que os pés não deslizam com a animação de correr a ritmo normal.")] public float runClipSpeed = 3.5f;
        [Tooltip("Abaixo desta velocidade o vigilante está parado.")] public float stopSpeed = .15f;

        [Header("Olhar à volta a andar (procura)")]
        [Tooltip("Ângulo máximo para cada lado, em graus.")] public float lookAngle = 60;
        [Tooltip("Voltas por segundo do olhar à volta.")] public float lookFrequency = .35f;

        [Header("Olhar à volta parado (investigação e procura)")]
        [Tooltip("Ângulo máximo para cada lado, em graus.")] public float stillLookAngle = 45;
        [Tooltip("Voltas por segundo (mais calmo que a andar).")] public float stillLookFrequency = .18f;

        [Header("Lanterna levantada (procura)")]
        [Tooltip("Graus que o braço da lanterna sobe durante a procura.")] public float torchRaise = 18;

        [Header("Sobressalto ao passar a perseguir (por código)")]
        [Tooltip("Duração do solavanco, em segundos.")] public float startleTime = .4f;
        [Tooltip("Graus que cada ombro sobe no pico.")] public float startleShoulders = 10;
        [Tooltip("Graus que o peito recua no pico.")] public float startleChest = 5;
        [Tooltip("Graus que a cabeça recua (queixo para cima e para trás) no pico.")] public float startleHead = 12;
        [Tooltip("Ângulo máximo que a cabeça vira para o jogador, em graus.")] public float startleTurn = 40;

        [Header("Gestos (camada Parte de cima)")]
        [Tooltip("Duração do gesto ao religar um quadro, em segundos. O quadro liga no instante em que ele chega; o gesto não atrasa nada.")]
        public float powerGestureTime = 1;

        HeistGuard guard;
        Transform head, neck, chest, spine, upperArm, lowerArm, leftUpperArm, leftShoulder, rightShoulder;
        int upperLayer = -1;
        string upperState = UpperNone;
        float upperWeight;
        float speed;
        float lookWeight, lookAmplitude, lookPhase;
        bool wasChasing;
        float startleAt = -100;

        // Ângulo (graus, à volta do eixo vertical) para onde a cabeça está virada em relação ao corpo, ao olhar à volta.
        public float LookYaw { get; private set; }
        // 0 a 1: quanto a lanterna está levantada (procura). O GuardTorch levanta o feixe na mesma proporção.
        public float TorchRaise { get; private set; }
        // Para os passos (GuardFootsteps): a andar/correr e se está a correr.
        public bool Moving { get; private set; }
        public bool Running { get; private set; }
        // 0 a 1: força do sobressalto neste frame (0 fora dele).
        public float Startle { get; private set; }
        // Ângulo para onde a cabeça vira no sobressalto (graus, em relação ao corpo; positivo para a direita).
        public float StartleYaw { get; private set; }
        // Estado atual da camada "Parte de cima" (Nada ou Interagir) e o seu peso.
        public string UpperState => upperWeight > 0 ? upperState : UpperNone;
        public float UpperWeight => upperWeight;

        void Awake()
        {
            guard = GetComponent<HeistGuard>();
            if (animator != null && animator.isHuman)
            {
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                neck = animator.GetBoneTransform(HumanBodyBones.Neck);
                chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                upperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                lowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftShoulder);
                rightShoulder = animator.GetBoneTransform(HumanBodyBones.RightShoulder);
                leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            }
            if (animator != null)
                upperLayer = animator.GetLayerIndex(UpperLayer);
        }

        void Update()
        {
            if (animator == null || guard.Agent == null)
                return;

            var game = guard.game;
            bool captured = game != null && game.Current == HeistGame.Page.Defeat;

            // Velocidade real (suavizada) do agente, na horizontal.
            float real = guard.Agent.enabled ? Vector3.ProjectOnPlane(guard.Agent.velocity, Vector3.up).magnitude : 0;
            speed = Mathf.Lerp(speed, real, 1 - Mathf.Exp(-12 * Time.deltaTime));
            bool moving = speed > stopSpeed && !captured;

            int state;
            if (captured)
                state = Captured;
            else if (guard.State == HeistGuard.Mode.Search)
                state = moving ? SearchWalk : SearchLook;
            else if (!moving)
                state = Stopped;
            else if (guard.State == HeistGuard.Mode.Chase)
                state = Chase;
            else if (guard.State == HeistGuard.Mode.Investigate)
                state = Investigate;
            else
                state = Patrol;

            // Ritmo das passadas = velocidade real / velocidade natural da animação.
            float clipSpeed = state == Chase ? runClipSpeed : walkClipSpeed;
            float pace = moving ? Mathf.Clamp(speed / clipSpeed, .5f, 2.2f) : 1;

            animator.SetInteger("Estado", state);
            animator.SetFloat("Ritmo", pace);
            Moving = moving;
            Running = moving && state == Chase;

            // Gestos da parte de cima do corpo.
            bool chasing = guard.State == HeistGuard.Mode.Chase && !captured;
            if (chasing && !wasChasing)
                startleAt = Time.time;
            wasChasing = chasing;
            float sincePower = Time.time - guard.PowerRestoredAt;
            bool repairing = guard.RepairWorking && !captured;
            bool powerGesture = sincePower >= 0 && sincePower < powerGestureTime && !captured;
            UpdateUpperBody(repairing, powerGesture, sincePower);

            // Sobressalto: sobe depressa (0,07 s) e desce suave até startleTime. A cabeça vira para onde viu o jogador
            // (dentro do cone de visão, por isso nunca contraria para onde ele está a ver).
            float sinceStartle = Time.time - startleAt;
            Startle = !chasing || sinceStartle >= startleTime ? 0
                : sinceStartle < .07f ? Mathf.SmoothStep(0, 1, sinceStartle / .07f)
                : Mathf.SmoothStep(1, 0, (sinceStartle - .07f) / (startleTime - .07f));
            if (Startle > 0)
            {
                Vector3 toPlayer = Vector3.ProjectOnPlane(guard.LastKnown - transform.position, Vector3.up);
                Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                StartleYaw = toPlayer.sqrMagnitude > .01f ? Mathf.Clamp(Vector3.SignedAngle(forward, toPlayer, Vector3.up), -startleTurn, startleTurn) : 0;
            }

            // Olhar à volta: parado a investigar ou a procurar (calmo) e a andar à procura (mais rápido).
            bool stillLook = !captured && !moving && (guard.State == HeistGuard.Mode.Investigate || guard.State == HeistGuard.Mode.Search);
            bool walkLook = state == SearchWalk;
            bool busy = upperWeight > 0 && upperState == UpperInteract;
            float targetWeight = (stillLook || walkLook) && !busy ? 1 : 0;
            // Ao passar a perseguir, a cabeça volta à frente depressa (0,2 s); nos outros casos entra e sai devagar.
            lookWeight = Mathf.MoveTowards(lookWeight, targetWeight, (chasing ? 5 : 1.5f) * Time.deltaTime);
            float amplitude = walkLook ? lookAngle : stillLookAngle;
            float frequency = walkLook ? lookFrequency : stillLookFrequency;
            lookAmplitude = Mathf.MoveTowards(lookAmplitude, amplitude, 30 * Time.deltaTime);
            // A fase avança com a frequência atual: mudar de calmo para rápido não dá saltos.
            lookPhase = (lookPhase + frequency * 2 * Mathf.PI * Time.deltaTime) % (2 * Mathf.PI);
            if (lookWeight <= 0)
                lookPhase = 0;

            TorchRaise = Mathf.MoveTowards(TorchRaise, guard.State == HeistGuard.Mode.Search && !captured ? 1 : 0, 2 * Time.deltaTime);
        }

        // Camada "Parte de cima": Interagir (caixa de junção durante a reparação; quadro durante powerGestureTime).
        // Sem gesto, o peso desce a 0 e só então volta a "Nada" (o estado vazio nunca se mistura com o corpo).
        void UpdateUpperBody(bool repairing, bool powerGesture, float sincePower)
        {
            if (upperLayer < 0)
                return;
            string want = repairing || powerGesture ? UpperInteract : null;
            float target = 0;
            if (want == UpperInteract)
            {
                // No quadro o gesto inteiro (2 s no clip) cabe em powerGestureTime; na caixa vai ao ritmo normal enquanto repara.
                animator.SetFloat("Ritmo gesto", repairing ? 1 : 2 / Mathf.Max(.2f, powerGestureTime));
                target = repairing ? 1 : Mathf.Clamp01((powerGestureTime - sincePower) / .25f);
            }

            if (want != null && want != upperState)
            {
                animator.CrossFadeInFixedTime(want, upperWeight > 0 ? .12f : 0, upperLayer, 0);
                upperState = want;
            }
            upperWeight = Mathf.MoveTowards(upperWeight, target, (target > upperWeight ? 6 : 4) * Time.deltaTime);
            if (want == null && upperWeight <= 0 && upperState != UpperNone)
            {
                animator.Play(UpperNone, upperLayer, 0);
                upperState = UpperNone;
            }
            animator.SetLayerWeight(upperLayer, upperWeight);
        }

        // Depois do Animator: roda tronco, pescoço e cabeça para os lados e levanta o braço da lanterna.
        // A rotação divide-se por quatro ossos (no máximo 16 a 21° cada) para nunca torcer um só osso.
        void LateUpdate()
        {
            LookYaw = 0;
            if (head == null)
                return;
            float angle = Mathf.Sin(lookPhase) * lookAmplitude * lookWeight;
            LookYaw = angle;
            Vector3 up = transform.up;
            float torso = 0;
            if (lookWeight > 0)
            {
                if (spine != null) { spine.rotation = Quaternion.AngleAxis(angle * .15f, up) * spine.rotation; torso += angle * .15f; }
                if (chest != null) { chest.rotation = Quaternion.AngleAxis(angle * .2f, up) * chest.rotation; torso += angle * .2f; }
                if (neck != null) neck.rotation = Quaternion.AngleAxis(angle * .3f, up) * neck.rotation;
                float rest = angle * (1 - (spine != null ? .15f : 0) - (chest != null ? .2f : 0) - (neck != null ? .3f : 0));
                head.rotation = Quaternion.AngleAxis(rest, up) * head.rotation;
            }
            if (TorchRaise > 0 && upperArm != null)
            {
                // Eixo "direita" do tronco já rodado: o braço sobe para a frente de onde o tronco está virado.
                Vector3 right = Quaternion.AngleAxis(torso, up) * transform.right;
                upperArm.rotation = Quaternion.AngleAxis(-torchRaise * TorchRaise, right) * upperArm.rotation;
                if (lowerArm != null)
                    lowerArm.rotation = Quaternion.AngleAxis(-torchRaise * .6f * TorchRaise, right) * lowerArm.rotation;
            }
            if (Startle > 0)
                ApplyStartle(up);
        }

        // Solavanco do sobressalto, só nos ossos de cima (por cima da animação de correr): ombros sobem,
        // peito e cabeça recuam um pouco e a cabeça vira para o jogador. Ângulos pequenos, para não atravessar o corpo.
        void Shrug(Transform shoulder, HumanBodyBones armBone, Quaternion lift)
        {
            if (shoulder == null)
                return;
            shoulder.rotation = lift * shoulder.rotation;
            var arm = armBone == HumanBodyBones.RightUpperArm ? upperArm : leftUpperArm;
            if (arm != null)
                arm.rotation = Quaternion.Inverse(lift) * arm.rotation;
        }

        void ApplyStartle(Vector3 up)
        {
            Vector3 forward = transform.forward, right = transform.right;
            if (chest != null)
                chest.rotation = Quaternion.AngleAxis(-startleChest * Startle, right) * chest.rotation;
            // Ombros: o esquerdo aponta para a esquerda e o direito para a direita; rodar à volta da frente levanta-os.
            // O braço desfaz a mesma rotação: sobe com o ombro mas continua a apontar para onde a animação o pôs (não abre para os lados).
            Shrug(leftShoulder, HumanBodyBones.LeftUpperArm, Quaternion.AngleAxis(-startleShoulders * Startle, forward));
            Shrug(rightShoulder, HumanBodyBones.RightUpperArm, Quaternion.AngleAxis(startleShoulders * Startle, forward));
            // Cabeça: vira para o jogador (metade no pescoço, metade na cabeça) e recua (queixo para cima).
            float yaw = StartleYaw * Startle;
            if (neck != null)
            {
                neck.rotation = Quaternion.AngleAxis(yaw * .5f, up) * neck.rotation;
                yaw *= .5f;
            }
            head.rotation = Quaternion.AngleAxis(-startleHead * Startle, Quaternion.AngleAxis(StartleYaw * Startle, up) * right)
                * Quaternion.AngleAxis(yaw, up) * head.rotation;
        }
    }
}
