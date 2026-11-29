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
