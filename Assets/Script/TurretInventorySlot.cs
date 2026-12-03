using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpartaPlanet.Combat
{
    [RequireComponent(typeof(CUIItemPointer))]
    public sealed class TurretInventorySlot : MonoBehaviour
    {
        [SerializeField] private Image background, icon;
        [SerializeField] private Text title, grade, status;
        [SerializeField] private UITheme theme;
        private ArsenalHUD owner;
        private CUIItemPointer input;
        private CUIFrame frame;
        private int slotIndex;
        public string ItemId
        {
            get; private set;
        }
        public string StatusText => status.text;

        private void Awake()
        {
            input = GetComponent<CUIItemPointer>();
            frame = GetComponent<CUIFrame>();
        }

        private void OnEnable()
        {
            input.Clicked += Click;
            input.Entered += ShowTooltip;
            input.LongPressed += ShowTooltip;
            input.Moved += ShowTooltip;
            input.Exited += HideTooltip;
            input.DragStarted += BeginDrag;
            input.Dragged += MoveDrag;
            input.DragEnded += EndDrag;
            input.Dropped += Drop;
        }

        private void OnDisable()
        {
            input.Clicked -= Click;
            input.Entered -= ShowTooltip;
            input.LongPressed -= ShowTooltip;
            input.Moved -= ShowTooltip;
            input.Exited -= HideTooltip;
            input.DragStarted -= BeginDrag;
            input.Dragged -= MoveDrag;
            input.DragEnded -= EndDrag;
            input.Dropped -= Drop;
        }

        private void Click(PointerEventData data)
        {
            if (owner)
                owner.ClickItem(ItemId);
        }

        private void ShowTooltip(PointerEventData data)
        {
            if (owner)
                owner.ShowTooltip(ItemId, data.position);
        }

        private void HideTooltip(PointerEventData data)
        {
            if (owner)
                owner.HideTooltip();
        }

        private void BeginDrag(PointerEventData data)
        {
            if (owner)
                owner.BeginItemDrag(ItemId, data.position);
        }

        private void MoveDrag(PointerEventData data)
        {
            if (owner)
                owner.MoveItemDrag(data.position);
        }

        private void EndDrag(PointerEventData data)
        {
            if (owner)
                owner.EndItemDrag();
        }

        private void Drop(PointerEventData data)
        {
            if (owner)
                owner.DropOnSlot(slotIndex);
        }

        public void Bind(ArsenalHUD hud, OwnedTurret item, TurretPlan plan, bool placing, int index = 0)
        {
            owner = hud;
            slotIndex = index;
            ItemId = item?.Id;
            title.text = item == null ? "+" : UITheme.TurretName(item.Kind);
            grade.text = item == null ? "" : "G" + item.Grade;
            status.text = item == null ? "" : item.IsDeployed ? "배치 중" : placing ? "배치 선택" : "보관 중";
            status.color = item != null && item.IsDeployed ? new Color(0.3f, 1f, 0.6f) : placing ? Color.yellow : Color.white;
            Color tint = item == null ? new Color(0.7f, 0.74f, 0.8f) : Color.Lerp(Color.white, ArsenalHUD.GradeColor(item.Grade), 0.3f);
            if (theme)
            {
                frame?.SetStyle(placing ? UIFrameKind.Selected : UIFrameKind.Slot, tint);
                grade.color = item == null ? Color.white : ArsenalHUD.GradeColor(item.Grade);
            }
            else
                background.color = tint;
            icon.enabled = item != null;
            icon.sprite = item != null && theme ? theme.TurretIcon(item.Kind) : plan?.icon;
            icon.color = item == null ? Color.clear : Color.white;
        }
    }
}
