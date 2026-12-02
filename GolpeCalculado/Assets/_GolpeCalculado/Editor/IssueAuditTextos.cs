using System.Collections;
using System.Linq;
using GolpeCalculado;
using UnityEngine;

// Textos do mundo (placas e etiquetas): legíveis pela frente, nunca visíveis por trás (ao contrário) nem através das paredes.
public sealed partial class IssueAuditProbe
{
    // Placas soltas (sem parede atrás) que se leem dos dois lados, além das mesas com documento e das câmaras.
    static readonly string[] TwoSidedSigns = { "CORREDOR B", "ESCONDERIJO", "FERRAMENTAS", "FUSÍVEIS 16 A", "NC-17 / SENSOR ATIVO", "PIQUETE / CHAVES" };

    IEnumerator WorldTexts()
    {
        NewGame(HeistGame.Difficulty.Normal);
        yield return null;
        var texts = WorldTextProbe.All();
        var problems = WorldTextProbe.Problems(texts);
        Check(texts.Length > 0 && problems.Count == 0, "Textos: os " + texts.Length + " textos do mundo leem-se pela frente e nao se veem por tras (7 angulos) nem atraves de uma parede"
            + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""));

        var signs = texts.Where(t => t.transform.parent != null && (t.transform.parent.name.StartsWith("Mesa com documento") || t.transform.parent.name.StartsWith("Câmara zona")
            || t.transform.parent.name == "Sinais" && TwoSidedSigns.Contains(t.text))).ToArray();
        var single = signs.Where(t => !WorldTextProbe.HasReverse(t, texts)).Select(WorldTextProbe.Name).ToArray();
        Check(signs.Length == 30 && single.Length == 0, "Textos: " + signs.Length / 2 + " placas soltas (documentos, camaras, objetos, Corredor B e esconderijo) com copia igual virada para o outro lado"
            + (single.Length > 0 ? "; sem copia: " + string.Join("; ", single) : ""));

        // Controlo: um texto com o material de origem da fonte (dois lados, por cima de tudo) tem de ser apanhado.
        var go = new GameObject("Texto de controlo");
        go.transform.position = new Vector3(22, 1.7f, 50);
        var control = go.AddComponent<TextMesh>();
        control.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        control.fontSize = 64; control.characterSize = .06f; control.anchor = TextAnchor.MiddleCenter; control.text = "CONTROLO";
        go.GetComponent<MeshRenderer>().sharedMaterial = control.font.material;
        yield return null;
        var caught = WorldTextProbe.Problems(new[] { control });
        DestroyImmediate(go);
        Check(caught.Count == 2 && caught.Any(p => p.StartsWith("visível por trás")) && caught.Any(p => p.StartsWith("visível através")),
            "Textos: controlo (um texto com o material de origem da fonte e apanhado por tras e atraves da parede)");
    }
}
