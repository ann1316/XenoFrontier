using System;
using SpartaPlanet.Economy;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpartaPlanet.Combat
{
    [Serializable] public sealed class TurretPlan
    {
        public TurretKind kind;
        public BaseTurret prefab;
        public CurrencyType currency=CurrencyType.Iron;
        [Min(1)] public int cost=20;
        public SpartaPlanet.Research.ResearchDefinition requiredResearch;
    }
    [RequireComponent(typeof(CClone),typeof(CPointerInput)),DisallowMultipleComponent]
    public sealed class TurretConstructionManager : MonoBehaviour
    {
        [SerializeField] private CurrencyManager wallet;
        [SerializeField] private DefenseBase station;
        [SerializeField] private SpriteRenderer terrain;
        [SerializeField] private SpriteRenderer preview;
        [SerializeField] private SpriteRenderer selection;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private TurretPlan[] plans;
        [SerializeField,Min(.1f)] private float gridSize=.5f;
        [SerializeField] private SpartaPlanet.World.MapManager map; private bool transitionLocked; public void SetTransitionLocked(bool value){transitionLocked=value;Changed?.Invoke();} private CClone cloning;
        private int pending=-1;
        private CPointerInput pointer;
        [SerializeField] private ResearchHUD researchHUD;
        public bool ResearchOpen=>researchHUD && researchHUD.IsOpen;
        public bool IsPlanUnlocked(int index)
        {
            if(index<0 || index>=plans.Length)return false;
            var manager=PermanentUpgradeManager.Instance;
            if(plans[index].kind==TurretKind.Slow && (!manager || manager.Effect(SpartaPlanet.Research.ResearchEffectKind.UnlockSlowTurret)<=0))return false;
            return !plans[index].requiredResearch || (manager && manager.IsInCatalog(plans[index].requiredResearch) && manager.Level(plans[index].requiredResearch)>0);
        }
        public BaseTurret Selected {get;private set;}
        public string Message {get;private set;}="Choose a turret, then click the ground.";
        public event Action Changed;
        public bool CanAct => !transitionLocked && station && !station.IsDestroyed;
        public bool IsBuilding=>pending>=0;
        public TurretPlan Plan(int index)=>plans[index];
        public int PlanCount=>plans.Length;
        private void Awake(){cloning=GetComponent<CClone>();pointer=GetComponent<CPointerInput>();}
        private void Start(){Select(null);if(preview)preview.enabled=false;}
        public void Say(string value){Message=value;Changed?.Invoke();}
        public void BeginBuild(int index)
        {
            if(!CanAct || index<0 || index>=plans.Length)return;
            if(!IsPlanUnlocked(index)){Say("Research this turret first.");return;}
            if(researchHUD)researchHUD.Close();
            if(!wallet.CanAfford(plans[index].currency,plans[index].cost)){Say("Not enough resources.");return;}
            pending=index;Say("Click green ground to build. Right-click / Esc cancels.");
        }
        public void Cancel(){pending=-1;if(preview)preview.enabled=false;if(researchHUD)researchHUD.Close();Select(null);Say("Selection cleared. Drag empty ground to pan.");}
        public void Select(BaseTurret turret){Selected=turret;if(turret && researchHUD)researchHUD.Close();Changed?.Invoke();}
        private Vector2 Snap(Vector2 position)=>new Vector2(Mathf.Round(position.x/gridSize)*gridSize,Mathf.Round(position.y/gridSize)*gridSize);
        public bool CanPlace(int index,Vector2 position,out string reason)
        {
            reason="";
            if(!CanAct){reason="Base destroyed.";return false;}
            if(index<0 || index>=plans.Length || !plans[index].prefab || !terrain){reason="Build configuration missing.";return false;}
            if(!IsPlanUnlocked(index)){reason="Research required.";return false;}
            var footprint=plans[index].prefab.GetComponent<CBuildFootprint>();
            if(!footprint){reason="Turret footprint missing.";return false;}
            float radius=footprint.Radius;var bounds=map && map.Layout!=null?map.MapBounds:terrain.bounds; if(map && !map.CanBuild(position,radius,out reason))return false;
            if(position.x-radius<bounds.min.x || position.x+radius>bounds.max.x || position.y-radius<bounds.min.y || position.y+radius>bounds.max.y)
            {reason="Outside the build area.";return false;}
            foreach(var obstacle in FindObjectsByType<CBuildFootprint>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(obstacle.gameObject.activeInHierarchy && Vector2.Distance(position,obstacle.transform.position)<radius+obstacle.Radius+.05f)
                {reason="Space occupied. Keep turrets apart.";return false;}
            return true;
        }
        public bool TryBuild(int index,Vector2 position,out BaseTurret built)
        {
            built=null;position=Snap(position);
            if(!CanPlace(index,position,out string reason)){Say(reason);return false;}
            var plan=plans[index];
            if(!wallet.TrySpend(plan.currency,plan.cost)){Say("Not enough resources.");return false;}
            built=cloning.Create(plan.prefab,new Vector3(position.x,position.y,0),Quaternion.identity);
            built.Initialize(station);Select(built);Say(plan.kind+" turret built.");return true;
        }
        private void Update()
        {
            if(selection){selection.enabled=Selected; if(Selected)selection.transform.position=Selected.transform.position;}
            if(!CanAct){if(preview)preview.enabled=false;return;}
            if(Mouse.current==null || !worldCamera)return;
            if(Mouse.current.rightButton.wasPressedThisFrame || (Keyboard.current!=null && Keyboard.current.escapeKey.wasPressedThisFrame)){Cancel();return;}
            Vector2 screen=Mouse.current.position.ReadValue();
            if(!pointer.IsInsideView(worldCamera,screen))return;
            bool over=pointer.IsOverUI(screen);
            Vector2 point=pointer.GroundPoint(worldCamera,screen);
            if(pending>=0)
            {
                point=Snap(point);bool valid=CanPlace(pending,point,out _);
                if(preview){preview.enabled=!over;preview.transform.position=new Vector3(point.x,point.y,0);preview.color=valid?new Color(.25f,1,.4f,.4f):new Color(1,.2f,.2f,.45f);}
                if(!over && Mouse.current.leftButton.wasPressedThisFrame && TryBuild(pending,point,out _)){pending=-1;if(preview)preview.enabled=false;Changed?.Invoke();}
                return;
            }
            if(over || !Mouse.current.leftButton.wasPressedThisFrame)return;
            if(researchHUD && researchHUD.TryToggleAt(point))return;
            BaseTurret nearest=null;float best=.75f;
            foreach(var turret in FindObjectsByType<BaseTurret>())
            {
                float distance=Vector2.Distance(point,turret.transform.position);
                if(distance<best){nearest=turret;best=distance;}
            }
            Select(nearest == Selected ? null : nearest);
        }
    }
}
