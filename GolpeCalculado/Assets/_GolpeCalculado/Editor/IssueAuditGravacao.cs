using System.Collections;
using GolpeCalculado;
using UnityEngine;

// Modo de gravação (F10): esconde a interface só durante o jogo, sem tocar nos menus nem nos checkpoints.
public sealed partial class IssueAuditProbe
{
    IEnumerator RecordingMode()
    {
        g.ClearProgress(); g.Show(HeistGame.Page.Menu); g.RequestNewGame(); g.UI_StartHeist();
        g.Say("Mensagem de teste");
        yield return null; yield return null;
        bool before = g.ui.hud.activeSelf && g.ui.messagePanel.activeSelf;

        g.SetInterfaceHidden(true);
        yield return null; yield return null;
        Check(before && !g.ui.hud.activeSelf && !g.ui.messagePanel.activeSelf && !g.ui.subtitlePanel.activeSelf,
            "F10 Esconde o HUD, as mensagens e as legendas durante o jogo");

        g.Show(HeistGame.Page.Pause);
        yield return null; yield return null;
        Check(g.ui.screens.activeSelf && g.ui.pause.activeSelf, "F10 Os menus continuam visiveis");

        g.Show(HeistGame.Page.Play);
        g.SaveCheckpoint(1);
        g.SetInterfaceHidden(false);
        g.LoadCheckpoint(1);
        yield return null; yield return null;
        Check(!g.InterfaceHidden && g.ui.hud.activeSelf, "F10 O checkpoint nao guarda o modo de gravacao");

        g.SetInterfaceHidden(true);
        g.Show(HeistGame.Page.Menu);
        yield return null; yield return null;
        Check(!g.InterfaceHidden && g.ui.menu.activeSelf, "F10 Voltar ao menu repoe a interface");
    }
}
