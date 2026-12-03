using System;
using SpartaPlanet.Economy;
using UnityEngine;


namespace SpartaPlanet.Combat
{
    [Serializable]
    public sealed class TurretPlan
    {
        public TurretKind kind;
        public BaseTurret prefab;
        public Sprite icon;
        [Min(0)] public int supplyWeight = 1;
        // Retained for old Editor tools; current placement never purchases a turret.
        public CurrencyType currency = CurrencyType.Iron;
        [Min(1)] public int cost = 20;
        public SpartaPlanet.Research.ResearchDefinition requiredResearch;
    }

    [RequireComponent(typeof(CClone), typeof(CPointerInput)), DisallowMultipleComponent]
    public sealed class TurretConstructionManager : MonoBehaviour
    {
        [SerializeField] private CurrencyManager wallet;
        [SerializeField] private TurretInventoryManager inventory;
        [SerializeField] private DefenseBase station;
        [SerializeField] private SpriteRenderer terrain;
        [SerializeField] private SpriteRenderer preview;
        [SerializeField] private SpriteRenderer selection;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private TurretPlan[] plans;
        [SerializeField, Min(0.1f)] private float gridSize = 0.5f;
        [SerializeField] private SpartaPlanet.World.MapManager map;
        [SerializeField] private ResearchHUD researchHUD;

        private bool transitionLocked;
        private CClone cloning;
        private CPointerInput pointer;
        private string pendingItemId;
        private int placementStartedFrame;

        public BaseTurret Selected
        {
            get; private set;
        }
        public string Message { get; private set; } = "Request supplies, then click a stored turret to place it.";
        public event Action Changed;
        public bool CanAct => !transitionLocked && station && !station.IsDestroyed
            && (!GameFlowManager.Instance || GameFlowManager.Instance.IsPlaying);
        public bool IsBuilding => !string.IsNullOrEmpty(pendingItemId);
        public bool InventoryDragging
        {
            get; private set;
        }
        public bool ResearchOpen => researchHUD && researchHUD.IsOpen;
        public string PendingItemId => pendingItemId;
        public int PlanCount => plans.Length;
        public TurretPlan Plan(int index) => plans[index];
        public int PlanIndex(TurretKind kind) => Array.FindIndex(plans, plan => plan.kind == kind);

        private void Awake()
        {
            cloning = GetComponent<CClone>();
            pointer = GetComponent<CPointerInput>();
        }

        private void Start()
        {
            Select(null);
            if (preview)
                preview.enabled = false;
        }

        public void SetTransitionLocked(bool value)
        {
            transitionLocked = value;
            if (value)
                Cancel();
            Changed?.Invoke();
        }

        public void SetInventoryDragging(bool value) => InventoryDragging = value;
        public void Say(string value)
        {
            Message = value;
            Changed?.Invoke();
        }

        public bool IsPlanUnlocked(int index)
        {
            if (index < 0 || index >= plans.Length)
                return false;
            var manager = PermanentUpgradeManager.Instance;
            return !plans[index].requiredResearch
                || (manager && manager.IsInCatalog(plans[index].requiredResearch) && manager.Level(plans[index].requiredResearch) > 0);
        }

        public bool BeginPlacement(string id)
        {
            var item = inventory ? inventory.Find(id) : null;
            if (!CanAct || item == null)
                return false;
            if (item.IsDeployed)
            {
                Cancel();
                Select(item.Deployed);
                return false;
            }
            if (PlanIndex(item.Kind) < 0)
            {
                Say("Turret definition missing.");
                return false;
            }
            if (researchHUD)
                researchHUD.Close();
            Selected = null;
            pendingItemId = id;
            placementStartedFrame = Time.frameCount;
            ConfigurePreview(plans[PlanIndex(item.Kind)]);
            Say("포탑을 놓을 위치를 선택하세요. 터치: 이동 후 손을 떼면 배치 · 보관함 버튼: 취소");
            return true;
        }

        // Compatibility for callers that select by type; only an already-owned turret can be placed.
        public void BeginBuild(int index)
        {
            if (!inventory || index < 0 || index >= plans.Length)
                return;
            var item = inventory.FindUndeployed(plans[index].kind);
            if (item == null)
            {
                Say("Request supplies to acquire this turret first.");
                return;
            }
            BeginPlacement(item.Id);
        }

        public void Cancel()
        {
            pendingItemId = null;
            InventoryDragging = false;
            if (preview)
                preview.enabled = false;
            if (researchHUD)
                researchHUD.Close();
            Select(null);
            Say("Placement cancelled. Stored turrets are kept.");
        }

        public void Select(BaseTurret turret)
        {
            Selected = turret;
            if (turret && researchHUD)
                researchHUD.Close();
            Changed?.Invoke();
        }

        private Vector2 Snap(Vector2 position) => new Vector2(
            Mathf.Round(position.x / gridSize) * gridSize, Mathf.Round(position.y / gridSize) * gridSize);

        public bool CanPlace(int index, Vector2 position, out string reason)
            => CanPlaceInternal(index, position, false, out reason);

        private bool CanPlaceInternal(int index, Vector2 position, bool restoring, out string reason)
        {
            reason = "";
            if (!restoring && !CanAct)
            {
                reason = "Placement unavailable.";
                return false;
            }
            if (index < 0 || index >= plans.Length || !plans[index].prefab || !terrain)
            {
                reason = "Placement configuration missing.";
                return false;
            }

            var footprint = plans[index].prefab.GetComponent<CBuildFootprint>();
            if (!footprint)
            {
                reason = "Turret footprint missing.";
                return false;
            }
            float radius = footprint.Radius;
            var bounds = map && map.Layout != null ? map.MapBounds : terrain.bounds;
            if (map && !map.CanBuild(position, radius, out reason))
                return false;
            if (position.x - radius < bounds.min.x || position.x + radius > bounds.max.x
                || position.y - radius < bounds.min.y || position.y + radius > bounds.max.y)
            {
                reason = "Outside the build area.";
                return false;
            }

            foreach (var obstacle in CBuildFootprint.Active)
                if (obstacle.gameObject.activeInHierarchy
                    && (position - (Vector2)obstacle.transform.position).sqrMagnitude < Mathf.Pow(radius + obstacle.Radius + 0.05f, 2f))
                {
                    reason = "Space occupied. Keep turrets apart.";
                    return false;
                }
            return true;
        }

        public bool TryDeploy(string id, Vector2 position, out BaseTurret built)
            => Deploy(id, position, false, out built);

        internal bool RestoreDeployment(string id, Vector2 position, out BaseTurret built)
            => Deploy(id, position, true, out built);

        private bool Deploy(string id, Vector2 position, bool restoring, out BaseTurret built)
        {
            built = null;
            var item = inventory ? inventory.Find(id) : null;
            if ((!restoring && !CanAct) || item == null || item.IsDeployed)
            {
                Say("This turret is not available in storage.");
                return false;
            }
            int index = PlanIndex(item.Kind);
            position = Snap(position);
            if (!CanPlaceInternal(index, position, restoring, out string reason))
            {
                Say(reason);
                return false;
            }

            var instance = cloning.Create(plans[index].prefab, new Vector3(position.x, position.y, 0f), Quaternion.identity);
            instance.Initialize(station);
            if (!inventory.Attach(id, instance))
            {
                instance.gameObject.SetActive(false);
                Destroy(instance.gameObject);
                return false;
            }
            built = instance;
            pendingItemId = null;
            if (preview)
                preview.enabled = false;
            Select(built);
            Say(item.Kind + " G" + item.Grade + " deployed. No placement cost.");
            return true;
        }

        public bool TryBuild(int index, Vector2 position, out BaseTurret built)
        {
            built = null;
            if (!inventory || index < 0 || index >= plans.Length)
                return false;
            var item = inventory.Find(pendingItemId);
            if (item == null || item.Kind != plans[index].kind)
                item = inventory.FindUndeployed(plans[index].kind);
            return item != null && TryDeploy(item.Id, position, out built);
        }

        private void Update()
        {
            if (selection)
            {
                selection.enabled = Selected;
                if (Selected)
                    selection.transform.position = Selected.transform.position;
            }
            if (!CanAct)
            {
                pointer.SuppressTouchGesture();
                if (preview)
                    preview.enabled = false;
                return;
            }
            var input = pointer.Read();
            if (!worldCamera || InventoryDragging)
                return;
            if (input.CancelPressed)
            {
                Cancel();
                return;
            }

            if (!input.HasPointer || (input.IsTouch && (input.Blocked || input.MultiTouch || input.Cancelled)))
            {
                if (preview)
                    preview.enabled = false;
                return;
            }
            Vector2 screen = input.Position;
            if (!pointer.IsInsideView(worldCamera, screen))
            {
                if (preview)
                    preview.enabled = false;
                return;
            }
            bool overUI = pointer.IsOverUI(screen);
            Vector2 point = pointer.GroundPoint(worldCamera, screen);
            if (IsBuilding)
            {
                var item = inventory.Find(pendingItemId);
                if (item == null || item.IsDeployed)
                {
                    Cancel();
                    return;
                }
                point = Snap(point);
                RefreshPreview(point, overUI);
                bool confirm = input.IsTouch ? input.Released : input.Pressed;
                if (!overUI && Time.frameCount > placementStartedFrame && confirm)
                    TryDeploy(item.Id, point, out _);
                return;
            }

            bool select = input.IsTouch ? input.Tap : input.Pressed;
            if (overUI || !select)
                return;
            if (researchHUD && researchHUD.TryToggleAt(point))
                return;
            BaseTurret nearest = null;
            float best = 0.75f;
            foreach (var turret in BaseTurret.Active)
            {
                float distance = Vector2.Distance(point, turret.transform.position);
                if (distance < best)
                {
                    nearest = turret;
                    best = distance;
                }
            }
            Select(nearest == Selected ? null : nearest);
        }

        private void ConfigurePreview(TurretPlan plan)
        {
            if (!preview || !plan.icon)
                return;
            preview.sprite = plan.icon;
            preview.drawMode = SpriteDrawMode.Simple;
            preview.sortingOrder = 90;
            float width = plan.prefab.GetComponent<CBuildFootprint>().Radius * 2f;
            preview.transform.localScale = Vector3.one * (width / Mathf.Max(0.01f, plan.icon.bounds.size.x));
        }

        public void RefreshPreview(Vector2 point, bool overUI)
        {
            var item = inventory.Find(pendingItemId);
            if (!preview || item == null)
                return;
            point = Snap(point);
            bool valid = CanPlace(PlanIndex(item.Kind), point, out _);
            preview.enabled = !overUI && CanAct;
            preview.transform.position = new Vector3(point.x, point.y, 0f);
            preview.color = valid ? new Color(0.3f, 1f, 0.5f, 0.7f) : new Color(1f, 0.2f, 0.2f, 0.7f);
        }
    }
}
