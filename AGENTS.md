# SpartaPlanet 작업 지침

- 사용자가 작성한 코드와 씬 편집 내용을 먼저 확인하고 보존한다.
- 기능 구현 전에 Assets/Script/Component의 공통 컴포넌트를 확인하고 재사용을 우선한다.
- 여러 객체가 실제로 공유하는 기능은 Assets/Script/Component의 C이름.cs 컴포넌트로 분리하고 호출부도 공통 기능을 사용하도록 연결한다. 불필요한 사전 추상화는 만들지 않는다.
- 몬스터 이동은 CTransform.Move를 FixedUpdate에서 사용한다.
- 런타임 프리팹 복제/생성은 CClone.Create를 사용한다. 생성 대상별 Initialize/Launch와 게임 규칙은 호출자가 담당한다.
- 공통 컴포넌트를 도입할 때 RequireComponent, 기존 씬 및 프리팹 연결, 검증 코드까지 함께 갱신한다.
- 기존 Assets/Script, Editor, Prefabs, Sprites, Materials, Scenes 구조를 재사용한다. 작업별 최상위 묶음 폴더를 불필요하게 추가하지 않는다.
- Android 빌드 테스트는 사용자 요청에 따라 제외한다.
