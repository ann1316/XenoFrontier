using UnityEngine;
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
        public string ItemId { get; private set; }
        public string StatusText => status.text;

        private void Awake()
        {
            var input = GetComponent<CUIItemPointer>();
            input.Clicked += data => { if (owner) owner.ClickItem(ItemId); };
            input.Entered += data => { if (owner) owner.ShowTooltip(ItemId, data.position); };
            input.Moved += data => { if (owner) owner.ShowTooltip(ItemId, data.position); };
            input.Exited += data => { if (owner) owner.HideTooltip(); };
            input.DragStarted += data => { if (owner) owner.BeginItemDrag(ItemId, data.position); };
            input.Dragged += data => { if (owner) owner.MoveItemDrag(data.position); };
            input.DragEnded += data => { if (owner) owner.EndItemDrag(); };
            input.Dropped += data => { if (owner) owner.DropItem(ItemId); };
        }

        public void Bind(ArsenalHUD hud, OwnedTurret item, TurretPlan plan, bool placing)
        {
            owner = hud;
            ItemId = item?.Id;
            title.text = item == null ? "+" : UITheme.TurretName(item.Kind);
            grade.text = item == null ? "" : "G" + item.Grade;
            status.text = item == null ? "" : item.IsDeployed ? "배치 중" : placing ? "배치 선택" : "Lv." + item.UpgradeLevel;
            status.color = item != null && item.IsDeployed ? new Color(0.3f, 1f, 0.6f) : placing ? Color.yellow : Color.white;
            Color tint = item == null ? new Color(0.7f, 0.74f, 0.8f) : Color.Lerp(Color.white, ArsenalHUD.GradeColor(item.Grade), 0.3f);
            if (theme)
            {
                GetComponent<CUIFrame>()?.SetStyle(placing ? UIFrameKind.Selected : UIFrameKind.Slot, tint);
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
