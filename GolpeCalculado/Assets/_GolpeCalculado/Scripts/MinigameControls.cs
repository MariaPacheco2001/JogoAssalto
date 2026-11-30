using UnityEngine;
using UnityEngine.EventSystems;

namespace GolpeCalculado
{
    // Ponta solta de baixo de um cabo: realça ao passar o rato e corta ao clicar. Criada pela MinigameWindow.
    public sealed class CableEnd : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public MinigameWindow window;
        public int index;

        public void OnPointerEnter(PointerEventData eventData) => window.HoverEnd(index, true);
        public void OnPointerExit(PointerEventData eventData) => window.HoverEnd(index, false);
        public void OnPointerClick(PointerEventData eventData) => window.ClickEnd(index);
    }

    // Cartão do fusível: realça ao passar o rato e arrasta-se até ao encaixe. Criado pela MinigameWindow.
    public sealed class FuseCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public MinigameWindow window;

        public void OnPointerEnter(PointerEventData eventData) => window.HoverFuse(true);
        public void OnPointerExit(PointerEventData eventData) => window.HoverFuse(false);
        public void OnBeginDrag(PointerEventData eventData) => window.DragFuse(eventData.position, false);
        public void OnDrag(PointerEventData eventData) => window.DragFuse(eventData.position, false);
        public void OnEndDrag(PointerEventData eventData) => window.DragFuse(eventData.position, true);
    }
}
