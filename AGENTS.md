# SpartaPlanet 작업 지침

- 사용자가 작성한 코드와 씬 편집 내용을 먼저 확인하고 보존한다.
- 기능 구현 전에 Assets/Script/Component의 공통 컴포넌트를 확인하고 재사용을 우선한다.
- 여러 객체가 실제로 공유하는 기능은 Assets/Script/Component의 C이름.cs 컴포넌트로 분리하고 호출부도 공통 기능을 사용하도록 연결한다. 불필요한 사전 추상화는 만들지 않는다.
- 몬스터 이동은 CTransform.Move를 FixedUpdate에서 사용한다.
- 런타임 프리팹 복제/생성은 CClone.Create를 사용한다. 생성 대상별 Initialize/Launch와 게임 규칙은 호출자가 담당한다.
- 공통 컴포넌트를 도입할 때 RequireComponent, 기존 씬 및 프리팹 연결, 검증 코드까지 함께 갱신한다.
- 기존 Assets/Script, Editor, Prefabs, Sprites, Materials, Scenes 구조를 재사용한다. 작업별 최상위 묶음 폴더를 불필요하게 추가하지 않는다.
- Android 빌드 테스트는 사용자 요청에 따라 제외한다.

- 매니저 클래스와 파일은 역할을 나타내는 이름 + Manager 형식으로 통일하고 Assets/Script/Manager에 배치한다. 클래스명과 파일명을 일치시킨다(예: CurrencyManager, WeaponInventoryManager, TurretConstructionManager). 새 매니저 추가 시에도 이 규약을 적용한다.
- 매니저 이름이나 경로 변경 시 기존 .meta GUID를 보존하고 런타임 코드, Editor 도구, 씬·프리팹 참조를 함께 갱신한다.

## 객체 상속 및 공통 기능 설계 원칙

- 앞으로 새 기능을 설계하거나 기존 기능을 구조적으로 수정할 때 아래 원칙을 적용한다. 이 지침 추가만으로 기존 코드를 일괄 리팩터링하지 않는다.
- Unity의 GameObject와 MonoBehaviour 기반 구조를 활용하며, 모든 게임 객체를 묶는 사용자 정의 최상위 GameObject 클래스는 명확한 공통 계약이 필요한 경우가 아니면 추가하지 않는다. UnityEngine.GameObject와 혼동되는 클래스 이름도 피한다.
- 같은 계열의 객체는 공통 부모 클래스에 공통 상태, 규칙, 함수와 기본 실행 흐름을 두고, 자식 클래스가 종류별 행동을 확장하는 상속 구조를 우선 검토한다. 예: 몬스터 계열의 부모와 일반/중형/분열형 자식, 포탑 계열의 부모와 공격 방식별 자식.
- 부모 클래스는 의미 있는 공통 계약이 있을 때 abstract로 정의하고, 변경 가능한 동작만 protected virtual 또는 abstract 메서드로 제공한다. 내부 상태는 private을 기본으로 하며 자식에는 필요한 속성이나 메서드만 제공한다. 모든 필드를 protected로 노출하지 않는다.
- 몬스터와 포탑은 각각 계열별 부모를 우선 사용한다. 공격하거나 피해를 받는다는 공통점만으로 하나의 거대한 부모 클래스에 이동, 건설, 장비, 보상 등 서로 다른 책임을 모으지 않는다. 서로 다른 계열의 공통 계약은 필요할 때 인터페이스로 표현한다.
- 이동, 경로 추적, 복제, 풀링, 지속 피해, 감속, 보상, 드랍 등 여러 계열에서 재사용 가능한 기능은 기존 Assets/Script/Component의 C이름.cs 컴포넌트를 우선 재사용한다. 부모 클래스도 해당 컴포넌트를 호출하며 같은 기능을 중복 구현하지 않는다.
- 수치나 외형만 다른 객체는 데이터/프리팹 설정을 우선 사용한다. 고유 행동이 달라지는 객체는 자식 클래스에서 명시적인 확장 지점을 재정의한다. 종류별 조건 분기가 여러 곳에 반복되면 계열별 상속 구조로 정리할지 검토한다.
- Unity 생명주기 및 풀링 초기화/반환의 공통 실행 흐름은 부모가 일관되게 관리한다. 자식의 초기화, 공격, 사망 등은 명시적인 훅으로 확장하여 공통 초기화와 정리가 누락되거나 중복되지 않도록 한다.
- 상속 구조를 실제로 변경할 때 기존 직렬화 필드 값, .meta GUID, 씬·프리팹 및 Inspector 참조를 보존한다. 필드/컴포넌트 변경에 필요한 이전 처리를 하고 관련 Editor 도구와 검증 코드도 함께 갱신한다.
## 적용된 전투 상속 구조

- Monster는 공통 체력·난이도 계산·이동·풀 생명주기를 관리한다. MeleeMonster는 근접 공격, SplitterMonster는 사망 시 분열을 구현한다. 일반·중형·조각의 수치 차이는 기존 프리팹 설정으로 유지한다.
- BaseTurret는 공통 레벨·강화·장비·기지 참조를 관리한다. ProjectileTurret가 조준·발사 주기·CClone 생성 흐름을 관리하고 BasicTurret, ExplosiveTurret, ChainTurret가 공격 설정을 확장한다. SlowTurret는 CSlowAura를 조합한다.
- TurretBullet는 공통 이동·수명·타겟 생성 세대 검사·피해·풀 반환을 관리한다. SingleTargetBullet, ExplosiveBullet, ChainBullet가 피격 행동을 구현하며, 종류별 프리팹과 풀을 사용한다. 새로운 공격 방식은 이 구조와 기존 공통 컴포넌트를 먼저 확인하고 확장한다.
- abstract 부모를 직접 AddComponent하지 않는다. 런타임 참조는 부모 타입을 유지하고, 프리팹 및 Editor 생성 도구는 구체적인 자식 타입을 연결한다.
- 자식 클래스에서 Unity의 Awake/OnEnable/OnDisable/Update/FixedUpdate를 숨기지 않는다. 부모가 제공하는 OnSpawned/OnDespawned/OnDeath/AttackBase, ConfigureProjectile, ResetImpactState/ConfigureImpact/ResolveImpact 등의 확장 지점을 사용한다.
- 풀 재사용 상태는 초기 활성화뿐 아니라 반환 시에도 정리한다. 연쇄 공격의 피격 목록은 몬스터 참조와 SpawnVersion을 함께 사용한다. 분열은 치명타 사망에서만 실행하고 스테이지 정리·풀 반환에서 실행하지 않는다.
- 구조 변경 후 Tools/SpartaPlanet/Verify Combat Inheritance로 전투, 풀링, 연구·건설·저장 회귀 검증을 실행한다. 이 검증은 저장된 SampleScene을 다시 열므로 미저장 씬 수정이 있으면 먼저 보존한다. 실제 플레이어 연구 저장과 분리된 검증용 저장 키를 사용한다.

## 보급 및 포탑 보관함 규칙

- 현재 경제는 채굴 광물(Iron ID 유지), 몬스터 처치 보급 포인트(SupplyPoints), 별도 영구 연구 데이터(ResearchData)로 구성한다. 사용하지 않는 과거 자원 enum ID는 직렬화 호환 때문에 재배정하지 않는다.
- 포탑 획득은 보급 포인트로만 요청한다. TurretInventoryManager가 고유 ID, 종류, 등급, 회차 강화 레벨 및 배치 상태를 관리한다. 건설 관리자는 보유 포탑을 배치하며 광물로 새 포탑을 구매하지 않는다.
- 배치 중인 포탑도 보관 한도에 포함한다. 동일 종류·등급의 미배치 포탑 2개를 드래그 합성하며 최대 등급을 넘길 수 없다. 배치 중인 포탑은 먼저 회수해야 한다. 합성은 높은 쪽 회차 강화 레벨을 유지한다.
- 행성 이동 시 보유 포탑 종류·등급은 유지하고 배치·회차 강화·광물·보급 포인트는 초기화한다. 연구와 연구 데이터는 유지한다. 포탑 저장은 SpartaPlanet.Turrets.v1 키를 사용한다.
- 공유 UI 포인터 이벤트는 CUIItemPointer, 배치 객체와 보관 정보 연결은 CStoredTurret를 재사용한다. 추가 UI 슬롯의 런타임 생성도 CClone을 사용한다.
- 현재 보급·배치·합성·재화·행성 이동·저장 검증은 Tools/SpartaPlanet/Verify Supply and Turret Storage를 실행한다. 이전 무기 보관함 및 직접 구매를 전제로 한 검증은 현재 경제 규칙 검증으로 사용하지 않는다. 검증 저장은 실제 플레이어 저장과 분리한다.
- UI는 SampleScene의 ArsenalCanvas 및 Assets/Prefabs/TurretInventorySlot.prefab에서 편집한다. 기존 무기 드랍/관리자는 비활성화되어 있으며 자동으로 다시 연결하지 않는다.

## 전체 진행 저장 및 새 게임

- SaveManager가 존재하는 플레이에서는 전체 진행 JSON을 단일 저장 원본으로 사용한다. 연구/포탑 매니저는 개별 PlayerPrefs 저장 대신 SaveManager.RequestSave를 호출한다. 기존 연구·포탑 저장은 전체 저장 파일이 없는 첫 실행에만 가져온다.
- 저장 위치는 Application.persistentDataPath/SpartaPlanet.Progress.v1.json이다. 임시 파일 작성 후 교체하며 .bak 파일을 유지한다. 종료·일시정지·포커스 상실 시 저장하고, 기본 10초 주기 및 중요한 변경 후에도 자동 저장한다. 복원·맵 전환 중의 불완전한 상태를 저장하지 않는다.
- 재실행은 다음 행성 이동과 다르다. 재실행에서는 같은 스테이지/시드, 재화와 누적 획득량, 연구, 포탑 소유/등급/강화/배치, 기지 체력, 채굴 진행, 몬스터 상태/경로, 비콘 생성 진행, 카메라를 복원한다. 비행 중 투사체 및 선택/드래그/UI 열림 상태는 일시 상태로 간주한다. 오프라인 보상 계산은 아직 수행하지 않는다.
- NEXT PLANET은 기존 환생/행성 이동 규칙을 유지한다. SaveCanvas의 NEW GAME / RESET ALL은 별도 확인 후 연구와 보유 포탑까지 초기화한다. PlayerPrefs.DeleteAll을 사용하지 않는다. 초기화한 기본 저장과 백업 및 초기화 의도 표식을 함께 처리해 이전 저장이 되살아나지 않게 한다.
- 자동 복원은 기본 저장이 손상된 경우 백업을 시도한다. 둘 다 손상되면 자동 저장으로 덮어쓰지 않고 명시적인 새 게임을 기다린다.
- 저장/초기화 변경은 Tools/SpartaPlanet/Verify Progress Save and Reset으로 검증한다. 검증 파일과 레거시 저장 키는 .Verification으로 실제 진행과 분리한다. 기존 개별 기능 검증에서는 전체 진행 자동 복원을 끄고 각 검증의 독립된 초기 상태를 유지한다.
