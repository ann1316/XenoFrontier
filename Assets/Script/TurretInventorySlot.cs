using UnityEngine;
using UnityEngine.UI;

namespace SpartaPlanet.Combat
{
    [RequireComponent(typeof(CUIItemPointer))]
    public sealed class TurretInventorySlot : MonoBehaviour
    {
        [SerializeField] private Image background, icon;
        [SerializeField] private Text title, grade, status;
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
            title.text = item == null ? "EMPTY" : item.Kind.ToString().ToUpper();
            grade.text = item == null ? "" : "G" + item.Grade + " / Lv." + item.UpgradeLevel;
            status.text = item == null ? "" : item.IsDeployed ? "DEPLOYED" : placing ? "PLACING" : "STORED";
            status.color = item != null && item.IsDeployed ? new Color(0.3f, 1f, 0.6f) : placing ? Color.yellow : Color.white;
            background.color = item == null ? new Color(0.08f, 0.12f, 0.17f) : ArsenalHUD.GradeColor(item.Grade) * 0.55f;
            icon.enabled = item != null;
            icon.sprite = plan?.icon;
            icon.color = item == null ? Color.clear : ArsenalHUD.KindColor(item.Kind);
        }
    }
}
