using UnityEngine;

namespace GolpeCalculado
{
    // Mala transportada: só a posição visual. A mala segue a câmara e, quando há uma superfície no caminho
    // (parede, porta, prateleira, cobertura, carrinha), encosta-se ao corpo em vez de a atravessar.
    // O colisor continua desligado durante o transporte e nada aqui mexe na velocidade ou nos vigilantes.
    public sealed partial class HeistGame
    {
        // Folga da mala às superfícies e altura, abaixo dos olhos, a que fica quando está junto ao corpo.
        const float CaseSkin = .01f, CaseBodyDrop = .55f;
        // Rapidez do regresso à posição normal (maior = mais rápido).
        const float CaseReturnSpeed = 9;
        // A mala não pode tapar o centro do ecrã: altura máxima do canto da frente em relação à distância, como na posição normal.
        const float CaseViewSlope = .3f;

        static readonly Collider[] caseOverlaps = new Collider[32];
        static readonly RaycastHit[] caseHits = new RaycastHit[32];
        bool caseSettled;

        Vector3 CaseHalfSize => caseItem.transform.lossyScale * .5f;

        void UpdateCarriedCase()
        {
            if (!CarryingCase)
                return;

            Transform eye = player.view.transform;
            Vector3 target = eye.InverseTransformPoint(FitCarriedCase(eye));
            Vector3 local = target;
            if (caseSettled)
            {
                // Movimento suave, mas só enquanto não atravessar nada: senão vai logo para a posição livre.
                Vector3 smooth = Vector3.Lerp(caseItem.transform.localPosition, target, 1 - Mathf.Exp(-CaseReturnSpeed * Time.deltaTime));
                if (CaseFits(eye, eye.TransformPoint(smooth)))
                    local = smooth;
            }
            caseItem.transform.localPosition = local;
            caseSettled = true;
        }

        // Posição livre mais perto da normal: parte do corpo (sempre livre) e desliza até encontrar uma superfície.
        Vector3 FitCarriedCase(Transform eye)
        {
            Vector3 normal = eye.TransformPoint(CarriedCaseOffset);
            Vector3 start = FreeCaseSpotNear(eye.position + Vector3.down * CaseBodyDrop, eye.rotation);
            Vector3 end = SlideCase(start, normal, eye.rotation);

            // Do fim para o corpo, a primeira posição que não atravessa nada nem tapa a vista.
            Vector3 best = start;
            float bestBlock = float.MaxValue;
            for (int i = 0; i <= 10; i++)
            {
                Vector3 point = Vector3.Lerp(end, start, i / 10f);
                if (!CaseFits(eye, point))
                    continue;
                float block = CaseViewBlock(eye.InverseTransformPoint(point));
                if (block <= .01f)
                    return point;
                if (block < bestBlock)
                {
                    bestBlock = block;
                    best = point;
                }
            }
            return best;
        }

        float CaseViewBlock(Vector3 local)
        {
            Vector3 half = CaseHalfSize;
            float front = local.z + half.z;
            return front < player.view.nearClipPlane ? -1 : local.y + half.y + CaseViewSlope * front;
        }

        // Sem nada dentro da mala nem entre ela e o corpo.
        bool CaseFits(Transform eye, Vector3 point)
        {
            return !CaseOverlaps(point, eye.rotation, CaseHalfSize) && !CaseLineBlocked(eye.position + Vector3.down * CaseBodyDrop, point);
        }

        bool IgnoredByCase(Collider c)
        {
            return c.transform == caseItem.transform || c.transform.IsChildOf(player.transform);
        }

        bool CaseOverlaps(Vector3 point, Quaternion rotation, Vector3 half)
        {
            int count = Physics.OverlapBoxNonAlloc(point, half, caseOverlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!IgnoredByCase(caseOverlaps[i]))
                    return true;
            return false;
        }

        bool CaseLineBlocked(Vector3 from, Vector3 to)
        {
            Vector3 path = to - from;
            int count = Physics.RaycastNonAlloc(from, path.normalized, caseHits, path.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!IgnoredByCase(caseHits[i].collider))
                    return true;
            return false;
        }

        // A mala é mais larga do que o jogador: encostado a uma parede de esguelha, junto ao corpo ainda lhe tocaria.
        // Procura à volta, do mais perto para o mais longe, o primeiro sítio livre.
        Vector3 FreeCaseSpotNear(Vector3 body, Quaternion rotation)
        {
            Vector3 half = CaseHalfSize + Vector3.one * (CaseSkin + .002f);
            if (!CaseOverlaps(body, rotation, half))
                return body;
            // Primeiro à mesma altura; só depois mais acima (agachado entre um passeio e uma parede).
            for (int lift = 0; lift <= 2; lift++)
                for (float radius = lift == 0 ? .03f : 0; radius < .35f; radius += .03f)
                    for (int i = 0; i < 16; i++)
                    {
                        Vector3 point = body + Vector3.up * lift * .1f + Quaternion.Euler(0, player.transform.eulerAngles.y + i * 22.5f, 0) * Vector3.back * radius;
                        if (!CaseOverlaps(point, rotation, half) && !CaseLineBlocked(body, point))
                            return point;
                    }
            return body;
        }

        // BoxCast do tamanho da mala; ao tocar numa superfície continua ao longo dela.
        Vector3 SlideCase(Vector3 from, Vector3 to, Quaternion rotation)
        {
            Vector3 half = CaseHalfSize + Vector3.one * CaseSkin;
            Vector3 left = to - from;
            for (int pass = 0; pass < 4 && left.sqrMagnitude > .000001f; pass++)
            {
                Vector3 direction = left.normalized;
                float length = left.magnitude, distance = length;
                Vector3 surface = Vector3.zero;
                int count = Physics.BoxCastNonAlloc(from, half, direction, caseHits, rotation, length, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    if (IgnoredByCase(caseHits[i].collider) || caseHits[i].distance >= distance)
                        continue;
                    distance = caseHits[i].distance;
                    surface = caseHits[i].normal;
                }
                from += direction * Mathf.Max(0, distance - .002f);
                if (surface == Vector3.zero)
                    break;
                left = Vector3.ProjectOnPlane(direction * (length - distance), surface);
            }
            return from;
        }

        // Pousar: a mala inteira tem de caber no sítio, sem nada entre ela e o jogador.
        bool CaseSpotFree(Vector3 from, Vector3 point, Quaternion rotation)
        {
            return !CaseOverlaps(point, rotation, CaseHalfSize) && !CaseLineBlocked(from, point);
        }
    }
}
