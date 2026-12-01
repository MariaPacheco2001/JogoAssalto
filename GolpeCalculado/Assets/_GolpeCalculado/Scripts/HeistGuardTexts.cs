using UnityEngine;
using UnityEngine.UI;

namespace GolpeCalculado
{
    // Textos que falam do vigilante: no Fácil há um só vigilante; no Normal e no Difícil há dois.
    // Os textos estão escritos no singular (Fácil) e ForGuards troca as frases para o Normal e o Difícil.
    public sealed partial class HeistGame
    {
        [Header("Briefing")]
        [Tooltip("Texto do briefing (escrito para um só vigilante). No Normal e no Difícil passa ao plural.")] public Text briefingBody;

        string briefingSingular;

        // Frase no singular -> frase com dois vigilantes.
        static readonly string[,] GuardPhrases =
        {
            { "e o vigilante estão ligados", "e os vigilantes estão ligados" },
            { "O vigilante reage ao que vê e ouve.", "Os vigilantes reagem ao que veem e ouvem." },
            { "vigilante mais rápido a perseguir", "vigilantes mais rápidos a perseguir" },
            { "vigilante mais lento a perseguir", "vigilantes mais lentos a perseguir" },
            { "levar o vigilante ao quadro", "levar um vigilante ao quadro" },
            { "leva o vigilante ao quadro", "leva um vigilante ao quadro" },
            { "e o vigilante vai ver o que se passa", "e um vigilante vai ver o que se passa" },
            { "avisam o vigilante", "avisam os vigilantes" },
            { "desviam o vigilante", "desviam os vigilantes" },
            { "atraem o vigilante", "atraem os vigilantes" },
            { "atrai o vigilante", "atrai um vigilante" },
            { "nem chamar o vigilante", "nem chamar os vigilantes" },
            { "O vigilante volta a ligar os quadros que encontra desligados", "Os vigilantes voltam a ligar os quadros que encontram desligados" },
            { "o vigilante só te vê muito perto", "os vigilantes só te veem muito perto" },
            { "O vigilante vai verificar", "Um vigilante vai verificar" },
            { "O vigilante voltou a ligar", "Um vigilante voltou a ligar" },
            { "O vigilante apanhou-te", "Um vigilante apanhou-te" },
            { "O vigilante continua a procurar", "Os vigilantes continuam a procurar" },
            { "o vigilante vem verificar", "um vigilante vem verificar" },
            { "O vigilante está a reparar", "Um vigilante está a reparar" },
            { "O vigilante reparou", "Um vigilante reparou" },
            { "O vigilante repara", "Um vigilante repara" },
        };

        // Há mais do que um vigilante neste nível (Normal e Difícil).
        public bool SeveralGuards => Level != Difficulty.Easy;

        public string ForGuards(string text) => ForGuards(text, SeveralGuards);

        public static string ForGuards(string text, bool several)
        {
            if (!several || string.IsNullOrEmpty(text))
                return text;
            for (int i = 0; i < GuardPhrases.GetLength(0); i++)
                text = text.Replace(GuardPhrases[i, 0], GuardPhrases[i, 1]);
            return text;
        }

        // Briefing com o número de vigilantes do nível escolhido.
        void RefreshBriefingText()
        {
            if (briefingBody == null)
                return;
            if (briefingSingular == null)
                briefingSingular = briefingBody.text;
            briefingBody.text = ForGuards(briefingSingular);
        }
    }
}
