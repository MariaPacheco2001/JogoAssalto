using UnityEngine;

namespace GolpeCalculado
{
    // Passos do vigilante: som 3D cada vez que um pé assenta no chão. O pé que assenta é o que passa a ser o mais baixo
    // (pela altura dos ossos dos pés), por isso acompanha sempre o ritmo da animação, a andar ou a correr.
    // Andar mais suave, correr mais forte, e o volume desce com a distância.
    // Só som: não passa por nenhum código de ruído, por isso os vigilantes não o ouvem.
    // Não usa UnityEngine.Random (a variação é de um gerador próprio), para não mexer em nada do jogo.
    [DefaultExecutionOrder(60)] // depois do GuardAnimator (que roda os ossos no LateUpdate)
    [RequireComponent(typeof(GuardAnimator))]
    public sealed class GuardFootsteps : MonoBehaviour
    {
        public AudioClip[] walkClips;
        public AudioClip[] runClips;
        [Range(0, 1)] public float walkVolume = .45f;
        [Range(0, 1)] public float runVolume = .95f;
        [Tooltip("Até esta distância ouve-se com o volume todo (m).")] public float fullVolumeDistance = 1.5f;
        [Tooltip("A partir desta distância deixa de se ouvir (m).")] public float silentDistance = 25;
        [Tooltip("Diferença de altura entre os pés para um deles passar a ser o pé de apoio (m). Evita passos a dobrar.")] public float switchMargin = .02f;

        GuardAnimator anim;
        HeistGuard guard;
        AudioSource source;
        Transform leftFoot, rightFoot;
        int support; // 0 = ainda nenhum, -1 = pé esquerdo em baixo, 1 = pé direito em baixo
        System.Random variation;
        int next;

        // Número de passos tocados (para os testes).
        public int Steps { get; private set; }
        public AudioSource Source => source;

        void Awake()
        {
            anim = GetComponent<GuardAnimator>();
            guard = GetComponent<HeistGuard>();
            variation = new System.Random(name.GetHashCode());
            var go = new GameObject("Passos");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0, .1f, 0);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = fullVolumeDistance;
            source.maxDistance = silentDistance;
            source.dopplerLevel = 0;
            if (anim.animator != null && anim.animator.isHuman)
            {
                leftFoot = anim.animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                rightFoot = anim.animator.GetBoneTransform(HumanBodyBones.RightFoot);
            }
        }

        void Start()
        {
            if (guard.game != null && guard.game.effects != null)
                source.outputAudioMixerGroup = guard.game.effects.outputAudioMixerGroup;
        }

        void LateUpdate()
        {
            if (leftFoot == null || rightFoot == null)
                return;
            float difference = leftFoot.position.y - rightFoot.position.y;
            int lower = difference < -switchMargin ? -1 : difference > switchMargin ? 1 : support;
            if (lower == support)
                return;
            bool first = support == 0;
            support = lower;
            if (!first && anim.Moving && Time.timeScale > 0)
                Step(anim.Running);
        }

        void Step(bool running)
        {
            var clips = running ? runClips : walkClips;
            if (clips == null || clips.Length == 0)
                return;
            next = (next + 1 + variation.Next(clips.Length > 1 ? clips.Length - 1 : 1)) % clips.Length;
            var clip = clips[next];
            if (clip == null)
                return;
            float effects = guard.game != null ? guard.game.effectsVolume : 1;
            source.pitch = (running ? .95f : 1.02f) + (float)(variation.NextDouble() - .5) * .1f;
            source.PlayOneShot(clip, (running ? runVolume : walkVolume) * effects);
            Steps++;
        }
    }
}
