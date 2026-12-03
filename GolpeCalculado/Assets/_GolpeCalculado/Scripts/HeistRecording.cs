using UnityEngine;

namespace GolpeCalculado
{
    // Modo de gravação (F10): esconde o HUD, as mensagens, as legendas e a mira para gravar vídeo.
    // Só muda o que se vê durante o jogo: os menus e a janela dos minijogos continuam visíveis e nada fica gravado
    // nos checkpoints nem nas opções. Voltar ao menu inicial repõe a interface.
    public sealed partial class HeistGame
    {
        public const KeyCode RecordingKey = KeyCode.F10;
        public bool InterfaceHidden { get; private set; }

        public void SetInterfaceHidden(bool hidden)
        {
            InterfaceHidden = hidden;
        }

        void UpdateRecordingMode()
        {
            if (Current == Page.Menu)
                InterfaceHidden = false;
            else if (Running && Input.GetKeyDown(RecordingKey))
                InterfaceHidden = !InterfaceHidden;
        }
    }
}
