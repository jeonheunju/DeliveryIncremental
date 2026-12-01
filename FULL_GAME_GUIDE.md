# *1-Second Delivery* 전체 게임 가이드 (Unity 6 URP 완성본)

> **프로젝트 경로:** `D:\DeliveryIncremental` (Unity `6000.6.10f1` URP)  
> **씬 파일:** `Assets/Scenes/SampleScene.unity` (`GameBootstrapper` + `DefaultGameConfig` + URP Post-Processing 세팅 완료)

---

## 1. 바로 실행하는 방법
1. **Unity Hub**에서 **`D:\DeliveryIncremental`** 프로젝트를 엽니다.
2. `Assets/Scenes/SampleScene.unity`가 이미 전체 게임 구성으로 저장되어 있으므로, **바로 상단 Play(▶) 버튼을 누르면** 타이틀 화면(뒤에서 동네 배달 데모 실시간 구동)과 함께 게임이 시작됩니다.
   - 필요 시 상단 메뉴 **`Tools > 1-Second Delivery > Setup Full Game Scene`**으로 언제든 씬을 재구성할 수 있습니다.
   - 타이틀 화면에서 **`빠른 체험 모드 (3배속)`**를 켜면 전체 4단계 진행과 엔딩을 훨씬 빠르게 테스트할 수 있습니다.

---

## 2. 조작법 & 초반 온보딩
게임 시작 시 좌상단 아래에 **초반 3단계 온보딩 미션 칩**이 표시됩니다.
1. **미션 1/3:** 마우스 커서를 배달원 위로 올려 가속 오라 체험 (`+₩15` 보너스)
2. **미션 2/3:** 가게 앞 상자 더미를 마우스로 훑어(스윕) 강제 상차 (`+₩25` 보너스)
3. **미션 3/3:** 하단 추천 슬롯 또는 `[TAB]` 스킬 트리에서 첫 스킬 업그레이드

| 조작 | 동작 |
| :--- | :--- |
| **마우스 커서 이동** | 커서 주변 **가속 오라** 안의 운송수단 속도 & 수익 배율 대폭 증가 |
| **상자 위 훑기(스윕) / 좌클릭** | 가게·허브에 쌓인 택배 병목을 훑어 **강제 상차 / 즉각 해소** |
| **상단 마일스톤 카드 클릭** | 다음 Phase 진출 비용이 모이면 카드가 황금빛으로 발광하며 **원클릭 즉시 줌아웃** 가능 |
| **Phase 2 허브 클릭** | 점선 원으로 표시된 미건설 구(區) 허브를 클릭해 자금으로 건설 & 노선 자동 연결 |
| **Phase 2~4 허브 드래그** | 활성 허브에서 다른 허브로 마우스를 끌어 **도로·철도·해로·항공 노선 직접 개설** |
| **Phase 4 커서 브러시** | 바다·하늘 위로 마우스를 움직여 **빛나는 제트기류**를 그리면 선박·비행기 초음속 폭주 |
| **황금 VIP 특급 주문** | 24초 주기로 등장하는 황금 상자를 **목적지까지 드래그 투척**하거나 **클릭 발송** |
| **`Space`** | 피버 게이지 100% 시 **다크모드 네온 피버** 발동 (BGM 업비트 전환 + URP Bloom 발광 + 가로등 점등 + 수익/속도 폭발) |
| **`Tab`** / **`Esc`** | **39노드 거미줄 스킬 트리** 열기/닫기 (배경 0.14x 슬로우모션, 드래그 이동 / 휠 줌) |
| **`1` ~ `4`** | 해금된 Phase 시점 자유 전환 (`동네` / `도시` / `전국` / `세계`) |
| **`WASD` / 중클릭 드래그 / 휠** | 카메라 평면 이동 및 줌 인/아웃 (우클릭은 블랙홀 전용) |

---

## 3. 4단계 심리스 줌아웃 & 10종 탈것 밸런스 (Lv.1~3 강화)
모든 핵심 탈것(`자전거`, `전기자전거`, `오토바이`, `트럭`, `트레일러`, `열차`, `선박`, `비행기`)은 **Lv.1 해금 후 Lv.2~3 강화 시 속도 +35%, 수익 +65%씩, 적재량 +2씩** 추가 폭증합니다.

1. **Phase 1. 동네 (`Neighborhood`):** 도보 → 자전거 · 4개 고유 어닝 가게(`바삭치킨`, `화덕피자`, `달콤카페`, `번개마트`) · 바닥 도로명(`잔다리로` 등) · 공원 데크 · 외곽 도시 실루엣
2. **Phase 2. 도시 (`City`):** 기본 자전거 → 전기자전거 → 오토바이 → 1톤 트럭(보조 드론 2대 사출) · 굴곡 한강/여의도 섬/교량 4개 · 남산타워/63/스파이어 랜드마크 · 7개 구 허브 건설
3. **Phase 3. 전국 (`National`):** 기본 트럭 → 대형 트레일러 → 화물 열차(3~9량 뱀 추종 + KTX 네온 잔상) · 18블록 한반도 지형 & 피라미드 산맥(태백·소백·한라산) · 8대 도시 노선 연결
4. **Phase 4. 전세계 (`Global`):** 컨테이너 선박 → 3D 포물선 화물 비행기 → 궤도 로켓 (`전 세계 1초 배송 프로젝트`) · 6대륙 다층 지형 + 에펠탑/엠파이어/부르즈 할리파/오페라하우스 등 6대 랜드마크 + 유영 구름
   - 최종 스킬 해금 시 **14.5초 동네→전세계 시네마틱 타임랩스 줌아웃 리플레이** 후 **Rank S+** 최종 성과표가 출력됩니다.

---

## 4. 구현된 스크립트 모듈 (총 38종, `Assets/Scripts/`)
- **Core:** `GameEnums.cs`, `GameConfig.cs`, `SkillDatabase.cs`, `InputAdapter.cs`, `ProceduralVisuals.cs`, `SaveLoadManager.cs`, `GameManager.cs`, `ObjectPool.cs`
- **Visuals:** `VehicleMeshFactory.cs`, `VfxParticleManager.cs`, `ProceduralIconFactory.cs`
- **Map:** `DeliveryNode.cs`, `ParcelBox.cs`, `RoadGraph.cs`, `ShopNode.cs`, `DestinationNode.cs`, `NeighborhoodMapGenerator.cs`, `MacroHubNode.cs`, `RouteLineVisual.cs`, `WorldPhaseMapController.cs`
- **Courier:** `CourierAgent.cs`, `CourierManager.cs`, `MacroTransportAgent.cs`, `RouteNetworkController.cs`
- **Interaction:** `CameraRigController.cs`, `CursorAuraController.cs`, `GoldenOrderManager.cs`, `FeverAndRushManager.cs`
- **Feedback:** `FloatingTextPopup.cs`, `FloatingTextManager.cs`, `ProceduralAudioManager.cs`
- **UI:** `UIStyleKit.cs`, `GameHudController.cs`, `SkillTreeUIController.cs`, `TitleAndEndingUIController.cs`
- **Bootstrap & Editor:** `GameBootstrapper.cs`, `Week1MvpBootstrapper.cs`, `FullGameSceneSetupMenu.cs`
