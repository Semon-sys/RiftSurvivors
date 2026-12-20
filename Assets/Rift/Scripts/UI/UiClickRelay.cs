using UnityEngine;
using UnityEngine.EventSystems;

namespace RiftSurvivors.UI
{
    /// <summary>Forwards uGUI pointer clicks on an element to a plain callback.</summary>
    public sealed class UiClickRelay : MonoBehaviour, IPointerClickHandler
    {
        public System.Action OnClick;

        public void OnPointerClick(PointerEventData eventData) => OnClick?.Invoke();
    }
}
