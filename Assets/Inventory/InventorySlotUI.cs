using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class InventorySlotUI : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    public int index;
    public InventoryUI owner;
    [Tooltip("frame = the slot's panel (catches clicks), edge = its outline, rim = a second outline just inside it, " +
             "glow = the light under the equipped slot.")]
    public Image frame, edge, rim, glow, background, icon, lockIcon;
    public TextMeshProUGUI number, count;

    public void OnPointerClick(PointerEventData e) => owner.OnSlotClick(index);
    public void OnBeginDrag(PointerEventData e) => owner.OnSlotBeginDrag(index, e);
    public void OnDrag(PointerEventData e) => owner.OnSlotDrag(e);
    public void OnEndDrag(PointerEventData e) => owner.OnSlotEndDrag();
    public void OnDrop(PointerEventData e) => owner.OnSlotDrop(index);
}
