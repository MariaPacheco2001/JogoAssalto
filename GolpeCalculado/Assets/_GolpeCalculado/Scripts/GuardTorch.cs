using UnityEngine;

namespace GolpeCalculado
{
    // Lanterna do vigilante (só visual; a deteção continua no HeistGuard).
    // O modelo da lanterna está na mão direita e balança com o braço. O feixe nasce na ponta da
    // lanterna mas aponta para onde o vigilante olha (corpo + cabeça ao olhar à volta), suavizado,
    // para não abanar com o balanço do braço ao andar ou correr.
    [DefaultExecutionOrder(50)] // depois do GuardAnimator, que roda a cabeça no LateUpdate
    public sealed class GuardTorch : MonoBehaviour
    {
        [Tooltip("Ponta da lanterna (filho do modelo na mão).")] public Transform tip;
        [Tooltip("Luz do feixe (spot, sem sombras). Fica fora da mão para a direção não abanar.")] public Light beam;
        public GuardAnimator animator;
        [Tooltip("Inclinação do feixe para baixo, em graus.")] public float downTilt = 8;
        [Tooltip("Inclinação do feixe para baixo com a lanterna levantada (procura), em graus.")] public float raisedTilt = 2;
        [Tooltip("Rapidez com que o feixe acompanha o olhar (maior = mais rápido).")] public float follow = 8;

        Quaternion aim;
        bool started;

        // Direção para onde o vigilante está a olhar (sem o balanço do braço).
        public Quaternion LookRotation
        {
            get
            {
                bool animated = animator != null && animator.isActiveAndEnabled;
                float yaw = animated ? animator.LookYaw : 0;
                float tilt = Mathf.Lerp(downTilt, raisedTilt, animated ? animator.TorchRaise : 0);
                Vector3 forward = Quaternion.AngleAxis(yaw, Vector3.up) * Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                return Quaternion.LookRotation(forward) * Quaternion.Euler(tilt, 0, 0);
            }
        }

        void OnEnable() => started = false;

        void LateUpdate()
        {
            if (beam == null)
                return;
            var target = LookRotation;
            aim = started ? Quaternion.Slerp(aim, target, 1 - Mathf.Exp(-follow * Time.deltaTime)) : target;
            started = true;
            beam.transform.SetPositionAndRotation(tip != null ? tip.position : transform.position + Vector3.up * 1.2f, aim);
        }
    }
}
