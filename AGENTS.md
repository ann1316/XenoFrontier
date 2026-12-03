# SpartaPlanet 작업 지침

- 사용자가 작성한 코드와 씬 편집 내용을 먼저 확인하고 보존한다.
- 기능 구현 전에 Assets/Script/Component의 공통 컴포넌트를 확인하고 재사용을 우선한다.
- 여러 객체가 실제로 공유하는 기능은 Assets/Script/Component의 C이름.cs 컴포넌트로 분리하고 호출부도 공통 기능을 사용하도록 연결한다. 불필요한 사전 추상화는 만들지 않는다.
- 몬스터 이동은 CTransform.Move를 FixedUpdate에서 사용한다.
- 런타임 프리팹 복제/생성은 CClone.Create를 사용한다. 생성 대상별 Initialize/Launch와 게임 규칙은 호출자가 담당한다.
- 공통 컴포넌트를 도입할 때 RequireComponent, 기존 씬 및 프리팹 연결, 검증 코드까지 함께 갱신한다.
- 기존 Assets/Script, Editor, Prefabs, Sprites, Materials, Scenes 구조를 재사용한다. 작업별 최상위 묶음 폴더를 불필요하게 추가하지 않는다.
- Android 빌드 테스트는 사용자 요청에 따라 제외한다.

- 매니저 클래스와 파일은 역할을 나타내는 이름 + Manager 형식으로 통일하고 Assets/Script/Manager에 배치한다. 클래스명과 파일명을 일치시킨다(예: CurrencyManager, TurretInventoryManager, TurretConstructionManager). 새 매니저 추가 시에도 이 규약을 적용한다.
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
- BaseTurret는 공통 등급·전역 강화 효과·기지 참조를 관리한다. 개별 포탑 레벨 강화는 제거되었다. ProjectileTurret가 조준·발사 주기·CClone 생성 흐름을 관리하고 BasicTurret, ExplosiveTurret, ChainTurret가 공격 설정을 확장한다. SlowTurret는 CSlowAura를 조합한다.
- TurretBullet는 공통 이동·수명·타겟 생성 세대 검사·피해·풀 반환을 관리한다. SingleTargetBullet, ExplosiveBullet, ChainBullet가 피격 행동을 구현하며, 종류별 프리팹과 풀을 사용한다. 새로운 공격 방식은 이 구조와 기존 공통 컴포넌트를 먼저 확인하고 확장한다.
- abstract 부모를 직접 AddComponent하지 않는다. 런타임 참조는 부모 타입을 유지하고, 프리팹 및 Editor 생성 도구는 구체적인 자식 타입을 연결한다.
- 자식 클래스에서 Unity의 Awake/OnEnable/OnDisable/Update/FixedUpdate를 숨기지 않는다. 부모가 제공하는 OnSpawned/OnDespawned/OnDeath/AttackBase, ConfigureProjectile, ResetImpactState/ConfigureImpact/ResolveImpact 등의 확장 지점을 사용한다.
- 풀 재사용 상태는 초기 활성화뿐 아니라 반환 시에도 정리한다. 연쇄 공격의 피격 목록은 몬스터 참조와 SpawnVersion을 함께 사용한다. 분열은 치명타 사망에서만 실행하고 스테이지 정리·풀 반환에서 실행하지 않는다.
- 구조 변경 후 Tools/SpartaPlanet/Verify Combat Inheritance로 전투, 풀링, 연구·건설·저장 회귀 검증을 실행한다. 이 검증은 저장된 SampleScene을 다시 열므로 미저장 씬 수정이 있으면 먼저 보존한다. 실제 플레이어 연구 저장과 분리된 검증용 저장 키를 사용한다.

## 보급 및 포탑 보관함 규칙

- 현재 경제는 채굴 광물(Iron ID 유지), 몬스터 처치 연구표본(ResearchSpecimens, 기존 ID 5 유지), 행성 이동 보상 돌연변이 포인트(MutationPoints, 기존 ID 4 유지)로 구성한다. 사용하지 않는 과거 자원 enum ID는 직렬화 호환 때문에 재배정하지 않는다.
- 포탑 획득은 연구표본로만 요청한다. TurretInventoryManager가 고유 ID, 종류, 등급, 슬롯 위치 및 배치 상태를 관리한다. 이전 upgradeLevel은 저장 호환용이며 1로 정규화한다. 건설 관리자는 보유 포탑을 배치하며 광물로 새 포탑을 구매하지 않는다.
- 배치 중인 포탑도 보관 한도에 포함한다. 동일 종류·등급의 미배치 포탑 2개를 드래그 합성하며 최대 등급을 넘길 수 없다. 배치 중인 포탑은 먼저 회수해야 한다. 합성은 등급을 높이며 개별 레벨 강화는 제공하지 않는다.
- 행성 이동 시 보유 포탑 종류·등급은 유지하고 배치·광물·연구표본은 초기화한다. 돌연변이 강화와 포인트는 유지하고 스테이지 레벨·포인트와 일시 강화는 초기화한다. 포탑 저장은 SpartaPlanet.Turrets.v1 키를 사용한다.
- 공유 UI 포인터 이벤트는 CUIItemPointer, 배치 객체와 보관 정보 연결은 CStoredTurret를 재사용한다. 추가 UI 슬롯의 런타임 생성도 CClone을 사용한다.
- 현재 보급·배치·합성·재화·행성 이동·저장 검증은 Tools/SpartaPlanet/Verify Supply and Turret Storage를 실행한다. 이전 무기 보관함 및 직접 구매를 전제로 한 검증은 현재 경제 규칙 검증으로 사용하지 않는다. 검증 저장은 실제 플레이어 저장과 분리한다.
- UI는 SampleScene의 ArsenalCanvas 및 Assets/Prefabs/TurretInventorySlot.prefab에서 편집한다. 기존 무기 드랍/관리자/장착 컴포넌트는 제거되었으며 자동으로 다시 연결하지 않는다.

## 전체 진행 저장 및 새 게임

- SaveManager가 존재하는 플레이에서는 전체 진행 JSON을 단일 저장 원본으로 사용한다. 연구/포탑 매니저는 개별 PlayerPrefs 저장 대신 SaveManager.RequestSave를 호출한다. 기존 연구·포탑 저장은 전체 저장 파일이 없는 첫 실행에만 가져온다.
- 저장 위치는 Application.persistentDataPath/SpartaPlanet.Progress.v1.json이다. 임시 파일 작성 후 교체하며 .bak 파일을 유지한다. 종료·일시정지·포커스 상실 시 저장하고, 기본 10초 주기 및 중요한 변경 후에도 자동 저장한다. 복원·맵 전환 중의 불완전한 상태를 저장하지 않는다.
- 재실행은 다음 행성 이동과 다르다. 재실행에서는 같은 행성/시드, 재화와 누적 획득량, 연구, 포탑 소유/등급/슬롯/배치, 기지 체력, 채굴 진행, 몬스터 상태/경로, 비콘 생성 진행, 카메라를 복원한다. 오프라인 정산으로 스테이지 레벨·포인트·재화를 먼저 갱신한다. 비행 중 투사체 및 선택/드래그/UI 열림 상태는 일시 상태로 간주한다.
- 행성 이동은 확인 UI를 거친 뒤 기존 환생 규칙을 적용한다. 설정의 게임 재시작은 별도 확인 후 영구 강화와 보유 포탑까지 초기화한다. PlayerPrefs.DeleteAll을 사용하지 않는다. 초기화한 기본 저장과 백업 및 초기화 의도 표식을 함께 처리해 이전 저장이 되살아나지 않게 한다.
- 자동 복원은 기본 저장이 손상된 경우 백업을 시도한다. 둘 다 손상되면 자동 저장으로 덮어쓰지 않고 명시적인 새 게임을 기다린다.
- 저장/초기화 변경은 Tools/SpartaPlanet/Verify Progress Save and Reset으로 검증한다. 검증 파일과 레거시 저장 키는 .Verification으로 실제 진행과 분리한다. 기존 개별 기능 검증에서는 전체 진행 자동 복원을 끄고 각 검증의 독립된 초기 상태를 유지한다.

## 코드 작성 양식 — TeamProject_3D 담당 영역 분석 반영

- UIObject 및 Karaoke_Manager의 생명주기 분리, 역할별 함수 분해, 공통 부모/컴포넌트 재사용을 유지한다. C++ 메모리 관리·헝가리안 표기·빈 수명주기 함수를 C#에 기계적으로 옮기지 않는다.
- 새로 작성하거나 구조적으로 수정하는 C#은 Allman 중괄호, 의미 있는 작업당 한 문장을 기본으로 한다. 여러 함수나 조건·대입을 한 줄에 밀어 넣지 않는다. 단순 읽기 전용 속성과 짧은 위임 함수는 식 본문을 허용한다.
- Inspector 참조, 설정값, 런타임 상태를 구분한다. 필드는 private camelCase, 공개 메서드·속성은 PascalCase로 작성하고 불필요한 setter를 공개하지 않는다.
- UI는 표시와 입력 전달을 담당한다. 비용 검증·재화 차감·효과 계산·저장 상태 변경은 해당 Manager가 일관되게 처리한다. 문자열 상태 대신 enum과 안정적인 데이터 ID를 사용한다.
- 조건이 복잡해지면 의미를 드러내는 보조 함수로 나누고 조기 반환을 사용한다. 공통 부모에 관련 없는 책임을 계속 추가하지 않는다. 이벤트 구독/해제와 풀 초기화/반환은 대칭적으로 관리한다.
- 기존 코드 전체를 양식만으로 일괄 변경하지 않는다. 사용자가 전체 정리를 요청한 경우에만 범위를 넓힌다. 수정 범위에서 위 기준을 적용하고 기존 직렬화 필드와 GUID, 사용자 Inspector 설정은 보존한다.

## 게임 흐름 및 시각 피드백

- GameFlowManager가 Title/Loading/Playing/Travelling/Defeat 상태와 시간 정지를 관리한다. GameFlowHUD는 씬에 저장된 화면의 표시와 입력만 담당한다. 타이틀 버튼을 누르기 전에 진행 복원/시뮬레이션/저장을 시작하지 않는다.
- 새로운 게임과 패배 후 재시작은 영구 강화를 포함한 전체 초기화다. 행성 이동은 기존 환생 보존 규칙을 유지하며 기본 3초의 실제 시간 전환 화면 후 실행한다. 새 게임은 기존 저장이 있으면 확인 UI를 거친다.
- CHealthBar는 기지/몬스터 체력 표시를 공유한다. 몬스터는 첫 피해 때 표시하고 풀 재사용 시 다시 숨긴다. CImpactEmitter는 CClone으로 CImpactEffect를 생성하며 효과는 Animator로 재생하고 PoolManager에 반환한다.
- 보관함의 slotIndex는 보유 목록 순서와 독립적이다. 내부 저장 v2는 슬롯 위치를 유지하고 v1은 기존 순서로 이전한다. 합성이 가능하면 대상 슬롯에서 합성하고, 그 외에는 빈 칸 이동 또는 위치 교환을 한다. 배치된 포탑은 이동 가능하나 합성할 수 없다.
- UIFrameKind.Fill은 Image.Type.Filled/Horizontal을 유지한다. 테마 갱신 시 Sliced로 덮어쓰지 않는다. 배치 가능 여부는 실제 CanPlace와 동일한 검사로 녹색/빨간색 실루엣에 반영한다.
- 검증 저장 여부는 SaveManager.Awake에서 확정하고 실행 도중 변경하지 않는다. 새 검증은 실제 저장을 먼저 백업하고, 초기화/불러오기 전에 .Verification 저장 경로인지 검사한다. 공용 Editor SessionState 플래그가 다른 검증 도구에 의해 해제될 수 있으므로 재실행 직전 다시 설정한다.
- 현행 변경 검증은 GameplayPolish.request의 verify, UI 회귀는 Verify Frontier UI, 몬스터 전투/Animator/풀 회귀는 Verify Monster Sprite Art를 사용한다. Android 빌드는 제외한다.

## 스테이지 성장 및 교체된 강화 규칙

- CurrentPlanet은 맵 순서, StageLevel은 현재 행성 안의 성장 난이도다. 두 값을 혼용하지 않는다. 실제 채굴 지급량과 몬스터 사망만 CStagePointReward를 통해 스테이지 포인트를 지급한다. 디버그 재화 추가·저장 복원·풀 반환은 지급 원인이 아니다.
- 몬스터 능력치는 프리팹 초기값에서 스테이지 배율과 추가 보너스를 계산한다. 기존 최종 능력치에 난이도를 반복 곱하지 않는다. 살아 있는 몬스터의 레벨 변경은 체력 비율을 유지한다.
- 기존 연구 목록은 완전히 교체되었다. RunUpgradeManager: 광물로 모든 포탑 공격력·공격속도·채굴속도 3종 반복 강화. PermanentUpgradeManager: 돌연변이 포인트로 추가 투사체 피해 배율·처치 연구표본 보상 배율 2종 반복 강화. 공통 구매/효과 계산은 UpgradeManager를 상속한다.
- 강화 목록과 비용·증가량은 Assets/Settings의 Run_*.asset, Mutation_*.asset 데이터로 관리한다. 과거 사거리·감속 해금·기지 폭발 연구를 자동으로 다시 연결하지 않는다. 모든 포탑 종류는 보급 후보로 사용한다.
- 추가 투사체는 CAdditionalProjectile과 기존 CClone/PoolManager를 사용한다. 소수 연구표본 보상은 CurrencyAccount에 누적하고 저장하여 작은 배율도 여러 처치에 걸쳐 반영한다.
- 기본 행성 이동 보상은 (StageLevel - 1) × 설정값이다. 목적지 생성 검증 후 한 번만 지급하고 일시 진행을 초기화한다. 레벨 1 반복 이동으로 돌연변이 포인트를 획득하지 않는다.
- 전체 저장 payload v2는 스테이지 레벨·포인트·일시 강화·재화 소수 잔여량을 포함한다. 기존 v1 파일명과 envelope를 유지하며 이전 저장을 읽는다. 구 연구 데이터 ID 4 잔액을 유지하고 v1 연구의 구 목록 투자 비용을 한 번 환급한 뒤 v2로 저장한다. 실제 저장을 테스트로 덮어쓰지 않는다.
- 현행 통합 검증은 Tools/SpartaPlanet/Verify Stage Growth and Mutations이다. 위에 기록된 과거 Research, Supply, Save, Combat Inheritance 검증은 구 연구 목록을 전제하는 부분이 있으므로 현행 연구 검증으로 그대로 사용하지 않는다. 보급·합성 UI 등을 수정하면 해당 동작의 검사도 현행 규칙에 맞게 갱신한다.

## 전투력 기반 오프라인 진행

- OfflineProgressManager는 종료 시점의 전투력·생산 속도·평균 처치 보상·스테이지 규칙을 전체 저장 payload v4의 OfflineSnapshot에 기록한다. 저장 파일명과 envelope는 유지하며 v1/v2/v3 저장도 읽는다. 스냅샷이 없는 옛 저장은 첫 실행에서 기준만 생성한다.
- JsonUtility는 누락된 직렬화 클래스도 빈 인스턴스로 만들 수 있으므로 null 여부만으로 오프라인 기록의 존재를 판단하지 않는다. v4는 hasOfflineSnapshot을 명시적으로 저장한다. v1/v2는 오프라인 기록 없음, v3는 기록 있음으로 먼저 정규화한 후 검증한다. 옛 JSON 필드가 실제로 생략된 파일의 읽기·변환·재실행까지 검사한다.
- CCombatPower는 기지 및 배치된 포탑의 최종 능력치를 읽는다. 등급/일시 강화가 이미 포함된 수치를 중복 배율 처리하지 않는다. 보관함의 미배치 포탑은 전투력에서 제외하고, 감속은 공격 전투력에 대한 상한 있는 지원 배율로 계산한다.
- OfflineProgressCalculator는 저장 복사본을 숫자로 계산하며 몬스터/발사체를 생성하지 않는다. 다음 레벨까지 필요한 시간별로 구간을 나누고 새 스테이지의 요구 전투력·채굴량·처치 속도를 다시 적용한다. StageGrowthRules는 온라인/오프라인이 공유한다.
- Assets/Settings/OfflineProgress.asset에서 최대 시간, 시작 요구 전투력, 요구 전투력 성장률, 종류별 보정과 지원 상한을 조절한다. 기본 인정 시간 8시간, 요구 전투력의 50% 미만은 채굴·처치 모두 정지, 효율 최대 200%다. 실제 배치 경로 전투를 재현하지 않는 추정 모델이다.
- 자동 구매·자동 보급 요청·자동 행성 이동·돌연변이 지급은 하지 않는다. 방어 한계는 오프라인 진행만 멈추며 기존 기지 체력은 보존한다. 파괴된 기지는 보상을 받지 않는다.
- 로컬 UTC 시각으로 경과 시간을 계산한다. 역행은 보상 없이 미래 기준 시각을 유지한다. 서버 인증 시간이나 조작 방지 기능으로 간주하지 않는다. 현재는 프로그램 재실행 시 정산하며 실행 중 포커스 변경은 별도 오프라인 정산을 하지 않는다.
- SaveManager는 정산 결과와 새 시각을 함께 커밋한 뒤 플레이 상태를 복원한다. 정산 후 백업도 갱신해 이전 구간이 재지급되지 않게 한다. OfflineProgressHUD는 지급 버튼이 아닌 영수증이며 결과창을 닫는 동작에서 재화를 지급하지 않는다.
- 오프라인 포인트 및 재화의 소수 잔여량은 저장한다. 행성 이동과 전체 초기화에서 일시 진행 잔여량도 초기화한다. Tools/SpartaPlanet/Verify Offline Progress로 실제 재실행·시간 상한·역행·중복 정산·전체 초기화를 검증한다. 기존 Stage Growth 테스트에서는 자동 오프라인 정산을 제외해 정확한 재실행 조건을 유지한다.

## 몬스터 스프라이트 애니메이션

- 일반·중형·분열형·조각 몬스터는 Assets/Sprites/Monster_Normal.png, Monster_Heavy.png, Monster_Splitter.png, Monster_Fragment.png의 각 18프레임(이동·공격·사망 각 6개)을 사용한다. Assets/Settings/Monster_*.anim과 .controller에서 프레임, 재생 시간, 상태 전환을 편집한다. CSpriteAnimation은 Animator 입력과 재생 완료 통지만 담당하며 프레임을 직접 교체하지 않는다. 이동 방향에 따른 좌우 반전은 SpriteRenderer에만 적용한다.
- Monster는 이동·공격·사망 상태를 공통 CSpriteAnimation에 전달한다. 처치 시 전투 목록 제외와 보상 지급은 즉시, 풀 반환은 사망 재생 종료 후 처리한다. 살아 있는지 판단할 때 GameObject 활성 여부 대신 IsDead를 사용한다.
- 행성 전환 등 강제 풀 반환은 사망 재생 완료 콜백을 취소한다. 재사용 시 이미지·방향·물리·체력바를 복원한다. 분열형은 처치 순간 조각 2마리를 생성하고 부모는 사망 애니메이션 종료 후 풀로 돌아간다. 조각도 Animator를 사용한다. 스프라이트 컴포넌트가 없는 객체만 즉시 반환한다.
- Tools/SpartaPlanet/Verify Monster Sprite Art는 빈 임시 씬에서 검사하고 원래 씬을 복원한다. 미저장 씬이 있으면 중단하며 실제 플레이어 저장을 사용하지 않는다. 결과는 Logs/MonsterSprites/verification.json에 기록한다.

## Animator 애니메이션 지침

- 사용자의 지침에 따라 기존·신규 스프라이트 애니메이션은 Unity Animator와 Animation Clip을 사용한다. 별도 Update 루프에서 Sprite 배열을 순회하는 재생기를 다시 추가하지 않는다.
- CSpriteAnimation은 공통 Animator 어댑터로 유지한다. Moving, Alive, Attack, Death, AttackSpeed 파라미터를 사용하며 공격 판정·보상은 기존 게임 로직이 담당한다.
- Animator는 applyRootMotion=false, AlwaysAnimate로 설정한다. 몬스터가 화면 밖에 있어도 Death 재생과 풀 반환이 완료되어야 한다. 풀 반환/재사용 시 트리거와 완료 콜백을 정리하고 Idle로 복원한다.
- Assets/Settings/Structure_*.controller와 .anim은 기지·기본·폭발·전달·감속 포탑용이다. Assets/Sprites/Structure_*.png는 월드 애니메이션이며 기존 UI_*.png 보관함 아이콘과 구분한다.
- CStructureVisual은 기지 피격 반응, 구조물 작동 상태, 좌우 반전과 발사 위치를 공유한다. 루트 Transform, 충돌 범위, 공격 간격·피해량을 시각 효과 때문에 변경하지 않는다.
- Tools/SpartaPlanet/Install Structure Sprite Art는 초기 자산 연결 도구다. 이후 수동으로 편집한 클립을 다시 초기화할 의도가 없으면 재실행하지 않는다. 일반 편집은 Animation/Animator 창과 프리팹에서 한다.
- 변경 후 Verify Structure Sprite Art와 Verify Monster Sprite Art로 실제 발사·감속·사망·풀 재사용을 검증한다. 저장은 검증용으로 분리한다.

## 지형 아트와 경로 표시

- EnvironmentData의 Terrain artwork에서 바닥·길 텍스처, 장애물·장식 스프라이트, 길 폭과 가장자리 흐림을 관리한다. 기존 색상·obstacleSprite는 아트 미연결 시 대체 표시용으로 유지한다.
- CMapSurface는 MapLayout.Routes로 연속된 길 마스크를 만들고 TerrainSurface 머티리얼로 바닥과 길을 섞는다. 이미지 타일마다 길을 개별 배치하지 않는다. 길 폭은 기존 3칸 통행 예약 영역 안에 제한한다.
- 맵 아트 변경으로 MapLayout.Roads/Blocked/Safe, 시드 생성, 건설 판정을 수정하지 않는다. 외형 선택은 별도 난수열을 사용하고 런타임 오브젝트는 CClone으로 생성한다.
- 생성된 마스크와 머티리얼은 맵 교체·종료 시 CMapSurface가 해제한다. Tools/SpartaPlanet/Verify Terrain Artwork로 실제 플레이어 저장과 분리하여 행성 전환, 길 폭·연결, 시드, 자원 해제를 검사한다.

- 몬스터 프레임별 사각형과 피벗 기준은 Assets/Editor/MonsterFrameRegistration.json으로 관리한다. 몸통 중심과 접지선을 맞추며 루트/Body의 Transform 위치를 애니메이션으로 보정하지 않는다. MonsterSpriteTools 재설치도 이 등록값을 우선 사용한다. Apply Registered Monster Animations는 분열형·조각 클립을 다시 구성하므로 수동 클립 수정 후에는 의도 없이 재실행하지 않는다.

## 연구표본 재화 명칭

- 몬스터 처치 재화는 연구표본이다. CurrencyType.ResearchSpecimens(5), ResearchSpecimenCost, ResearchSpecimenMultiplier, researchSpecimensPerKill을 사용한다. 포탑 뽑기 행동은 보급 요청으로 유지하고 비용에는 연구표본을 표시한다.
- 화석 아이콘은 Assets/Sprites/UI_ResearchSpecimen.png이며 UITheme의 두 번째 아이콘이다. 이전 아이콘 GUID를 유지한다.
- 이전 저장 호환을 위해 supplyCost는 FormerlySerializedAs로 읽고 JSON의 supplyPerKill은 원본 체크섬 검증 후 SaveManager에서 키를 변환하며, 강화의 영속 ID mutation_supply_reward는 유지한다. 화면 이름·새 코드 변수와 영속 저장 ID를 혼동하여 저장 내역을 초기화하지 않는다.

## UI 확인 흐름 및 종료 검증 (2026-12-03)

- GameFlowManager가 행성 이동·재시작·종료 확인 상태와 일시정지, 선택한 1/1.5/2배속을 관리한다. 확인 취소 및 오프라인 결과창 닫기에서 이전 배속을 복원한다. 개별 UI에서 임의로 Time.timeScale=1을 설정하지 않는다.
- 행성 이동은 보상 돌연변이 수량과 질문을 표시하고 이동/보류로 결정한다. 이동 확정 후 3초는 실제 시간이며 배속에 영향을 받지 않는다.
- 종료 확인은 먼저 SaveManager.SaveNow에 성공한 후 Application.Quit를 호출한다. Editor에서는 Play Mode를 종료한다. 저장 실패 시 종료하지 않는다.
- 저장이 없으면 타이틀 불러오기는 비활성화하고 새 게임은 확인 없이 시작한다. 기존 저장이 있으면 초기화 경고를 표시한다.
- 좌측 하단은 기지 체력, 실제 채굴 간격, 전역 추가 공격력/공격속도 비율을 표시한다. 채굴 프로그레스바와 DEV 자원 UI/DebugResourceHUD는 제거되어 다시 연결하지 않는다.
- 개별 포탑 강화 UI·재화 지출·능력치 효과는 제거한다. 기존 Level/SetLevel/TryUpgrade API와 직렬화 값은 이전 데이터 및 Editor 코드 호환용으로만 유지하며 Level=1, TryUpgrade=false다. 등급 합성과 전역 광물 강화는 유지한다.
- 현행 UI/종료 검증은 Tools/SpartaPlanet/Verify UI Revision and Shutdown으로 실행한다. 검증용 JSON으로 두 번의 Play 세션, 최초 실행/불러오기, 확인 UI, 배속, 이동, 재시작, 종료 전 저장 및 종료 후 객체 해제를 확인한다. 실제 저장과 백업의 바이트가 변경되지 않아야 한다.
- 종료 검사는 매니저 정적 참조, 전투/건설 등록 목록, 런타임 풀 객체, 생성된 지형 Texture2D/Material을 확인한다. 이 검사 통과를 장시간 실행의 모든 메모리 누수 부재 보장으로 표현하지 않는다.
- 스폰 비콘은 Assets/Sprites/Beacon_Burrow_Animation.png의 4개 대기/4개 생성 프레임과 Assets/Settings/Beacon_Burrow.controller를 사용한다. CSpriteAnimation과 CStructureVisual을 재사용하고 MonsterBeacon.Spawned 이벤트는 시각 반응만 실행한다. 애니메이션에서 몬스터를 추가 생성하거나 스폰 타이머/루트 Transform을 변경하지 않는다. 프레임은 하단 뿌리 기준 피벗으로 정렬한다. 애니메이션 수동 편집 후 Apply Burrow Beacon Animation을 의도 없이 재실행하지 않는다.

## PC·Android 공통 입력

- 월드 선택·배치·카메라 입력은 기존 CPointerInput.Read의 공통 프레임을 사용한다. 개별 호출부에서 Mouse.current만 읽는 구조를 새로 추가하지 않는다. 터치는 EnhancedTouch를 사용하고 활성화·해제를 대칭으로 유지한다.
- 터치 선택은 드래그가 아닌 손 떼기, 배치는 미리보기를 이동한 뒤 손 떼기로 확정한다. UI에서 시작한 제스처, 취소된 터치, 두 손가락 조작은 월드 선택·배치로 연결하지 않는다. 두 손가락 조작 후에는 모든 손가락을 뗀 다음 새 제스처를 시작한다.
- 보관함 입력은 CUIItemPointer의 짧게 누르기·길게 누르기·드래그를 재사용한다. 길게 누르기와 드래그 뒤에 클릭을 중복 실행하지 않는다. 배치 중 기존 보관함 토글은 취소 동작을 제공한다.
- Tools/SpartaPlanet/Verify Mobile Touch Input은 검증용 저장과 가상 터치 입력을 사용하는 Editor 검사다. APK/실기기 테스트로 표현하지 않는다. 2026-12-03 이번 터치 변경의 PC 조작 재검증은 사용자 요청으로 생략했다.

## 미사용 코드 및 자산 정리 (2026-12-03)

- 구형 Enemy 이동, WeaponPickup, WeaponInventoryManager, CWeaponDrop, CWeaponSlot과 연결된 비활성 씬 객체·무기 프리팹을 제거했다. 현재 보급 포탑 보관함·합성 시스템과 StageBeacon 프리팹 기반 스폰을 사용한다.
- 사용되지 않는 Research_*.asset 6개는 제거했다. 현재 Run_*.asset, Mutation_*.asset, ResearchDefinition과 영속 enum/저장 ID는 유지한다. 런타임에서 생성되는 컴포넌트와 추상 부모는 씬 참조가 없다는 이유만으로 제거하지 않는다.
- 위에 역사적으로 기록된 Verify Combat Inheritance, Verify Supply and Turret Storage 메뉴는 구형 규칙을 전제하여 제거되었다. 현행 Monster Sprite Art, Stage Growth and Mutations, Gameplay Polish, UI Revision and Shutdown, Offline Progress 검증을 변경 범위에 맞게 사용한다.
- ResearchTools는 공용 UI 작성 도우미와 격리 검증 키만, SupplyTools는 공용 직렬화 참조 도우미만 유지한다. 구 연구/무기 설치 및 요청 자동 실행 기능은 제거했다. 프리팹 경로 검색은 CombatEditorTypes.PrefabPath를 사용한다.
- 향후 미사용 정리는 코드 참조와 씬·프리팹 GUID, 런타임 생성, 저장 호환을 함께 확인하고 프로젝트 외부에 원본을 보존한 뒤 수행한다. Editor 파일 전체를 일괄 삭제하지 않는다.