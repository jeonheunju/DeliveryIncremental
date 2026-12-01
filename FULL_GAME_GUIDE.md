# *1-Second Delivery* 전체 게임 가이드 (Unity 6 URP · v3.0 E안)

> **프로젝트 경로:** `D:\DeliveryIncremental` (Unity `6000.6.10f1` URP)
> **씬 파일:** `Assets/Scenes/SampleScene.unity` (`GameBootstrapper` + `DefaultGameConfig` + URP Post-Processing)
> **이번 버전:** v2.6(4단계·39노드·40~90분) → **v3.0 E안(6단계·69노드·148~188분, 중앙값 153분)**

---

## 1. 바로 실행하는 방법
1. **Unity Hub**에서 **`D:\DeliveryIncremental`** 프로젝트를 엽니다.
2. `Assets/Scenes/SampleScene.unity`가 전체 게임 구성으로 저장되어 있으므로 **Play(▶)** 를 누르면 바로 시작됩니다.
   - 씬을 다시 만들려면 **`Tools > 1-Second Delivery > Setup Full Game Scene`**.
   - `DefaultGameConfig.asset`은 **기존 밸런스 보존**을 위해 덮어쓰지 않습니다. v3.0 필드가 비어 있으면
     **`Tools > 1-Second Delivery > Recreate Default GameConfig Asset`** 전에 기존 에셋을 백업하세요.
3. **빠른 체험 모드(3배속)** 로 6단계 진행과 엔딩을 압축해서 볼 수 있습니다.
   (WebGL `docs/` 빌드는 PC Unity 에디터에서 다시 빌드해야 v3.0이 반영됩니다.)

---

## 2. 조작법 & 온보딩
| 조작 | 동작 |
| :--- | :--- |
| **마우스 커서 이동** | 커서 주변 **가속 오라** 안 운송수단 속도·수익 배율 상승 |
| **상자 위 훑기(스윕)** | 가게·허브 병목을 훑어 **강제 상차** (Phase 계약 '스윕' 진행도) |
| **좌클릭 홀드 → 놓기** | **집어 던지기**(CargoToss): 상자를 집어 커서 방향으로 투척, 거리·정확도 비례 **x1.8~3.5** |
| **우클릭 2.5초 홀드** | **특이점 붕괴**(SingularityCollapse): 흡입 반경 x2.5, 흡입 상자당 단가 +6%(최대 +60%), 쿨 12초 |
| **`Space`** | 피버 발동. **피버 체인**(FeverChain) 보유 시 배달마다 지속 +0.5초(최대 25초) |
| **`Tab` / `Esc`** | **69노드 스킬 트리** (배경 0.14x 슬로우모션, 드래그 이동 / 휠 줌) |
| **`R`** | 환생·특허·정책·랜드마크 모달 |
| **`M`** | **메타 패널** — 특화 루트 3택1 · 각인 5종 · 계약 사다리 12건 · 거점 특화 |
| **`1` ~ `6`** | 해금된 Phase 시점 전환 (동네 / 도시 / **수도권** / 전국 / **대륙** / 세계) |
| **`WASD` / 중클릭 드래그 / 휠** | 카메라 이동·줌 (우클릭은 블랙홀/특이점 전용) |
| **허브 드래그** | 활성 허브 → 다른 허브로 끌어 도로·전철·철도·근해 항로 개설 |

---

## 3. 6단계 심리스 줌아웃 (E안)
탈것은 **3층 사다리**입니다: **Lv.1 해금 → Lv.2~3 강화(속도·수익 +35%, 적재 +2) → Lv.4~5 명장(속도 +8%, 수익 +12%, 적재 +1, Lv.5 노선당 함대 +1)**.
Lv.4~5는 해당 Phase **정비 계약**(Bike/City/Metro/National/Continental/GlobalServiceContract)이 있어야 열립니다.

1. **Phase 1. 동네 (`Neighborhood`)** — 도보 → 자전거 · 4개 가게(`바삭치킨`·`화덕피자`·`달콤카페`·`번개마트`)
2. **Phase 2. 도시 (`City`)** — 전기자전거·오토바이·1톤 트럭 · 한강/여의도/교량 4개 · 7개 구 허브 건설
3. **Phase 2.5. 수도권 (`Metro`)** — **서울 25구 압축 10허브**(종로·강남·영등포·마포·송파·노원·강서·관악·성동·용산) · 한강 · 전철 순환선 · **광역 화물 밴(19·6) / 수도권 전철(24·10)** · 광화문·남산 랜드마크 · 배율 3.4 · 상자당 ₩90
4. **Phase 3. 전국 (`National`)** — 대형 트레일러·화물 열차(3~9량) · 한반도 18블록 · 8대 도시
5. **Phase 3.5. 대륙 (`Continental`)** — **동아시아 12허브**(서울·베이징·도쿄·상하이·오사카·타이베이·마닐라·싱가포르·블라디보스토크·하노이·울란바토르·홍콩) · **국제 화물열차(26·14) / 근해 컨테이너선(14·16)** · 후지산 · 배율 10.5 · 상자당 ₩950
6. **Phase 4. 전세계 (`Global`)** — 컨테이너선·화물 비행기·궤도 로켓(**전 세계 1초 배송 프로젝트**, 진엔딩 타임랩스)

회차당 Phase 게이트는 **6개**입니다: `도시 진출 → 도시 물류 허가(PermitCityB) → 수도권 진출 → 광역 운송 허가(PermitMetroB) → 전국 진출 → …` 체인으로 이어지고, 각 게이트는 **해당 Phase 계약 6건 + 체류 9.5분**을 요구합니다.

---

## 4. v3.0 신규 시스템

### 4.1 허가 갱신 (회차 스케일)
Phase 게이트 비용 = 기본가 × **1.5^환생회차**. 최종 궤도 로켓은 제외(엔딩 요구액 곡선이 담당).
→ 콘텐츠만 늘리면 짧아지던 v2.6의 문제를 막는 핵심 장치입니다.

### 4.2 Phase 계약 (체류 하한)
`[Phase 계약 N/6 · 체류 MM:SS 남음]` 칩이 HUD 상단에 표시됩니다. 계약은 새 미션이 아니라 그 Phase의 기존 행동(스윕·정산·피버·허브 연결·황금 VIP)이며, 6건과 9.5분을 모두 채워야 다음 허가를 살 수 있습니다.

### 4.3 액티브 진화 4종
| 노드 | 해금 | 효과 |
| :--- | :--- | :--- |
| CargoToss 집어 던지기 | 오라 강화 | 좌클릭 홀드로 상자 집기 → 투척, x1.8~3.5 |
| SingularityCollapse 특이점 붕괴 | 블랙홀 | 우클릭 2.5초 홀드, 반경 x2.5, 단가 +6%/상자(최대 +60%), 쿨 12초 |
| FeverChain 피버 체인 | 피버 오버드라이브 | 피버 중 배달마다 +0.5초(최대 25초), 종료 시 체인 건수 × 현재 DPS × 2% 정산 |
| ViralFandom 브랜드 팬덤 | 바이럴 별점 | 바이럴 콤보 25 → 15, 발동 중 네 가게 황금 오라 |

HUD 좌하단에 **액티브 4칸 쿨다운 스트립**이 항상 표시됩니다.

### 4.4 특화 루트 · 각인 · 계약 사다리 · 거점 특화 (`M`)
- **특화 루트(3회차 3택1, 5회차 1회 변경)**: 자동화 제국(자동 x1.6/액티브 x0.7) · 손맛 장인(액티브·오라 x1.5/자동 x0.85) · 물량 왕(적재·노선·함대 x1.4/속도 x0.9)
- **각인 5종(Lv.1~10, 특허 포인트 1pt = 1Lv)**: 수익 +6%/Lv · 속도 +4%/Lv · 적재 +8%/Lv · 액티브 +7%/Lv · 시작 자금 0.5%/Lv
- **계약 사다리 12건(3라인×4단계)**: 완료 1건당 **계약 인장(영구 수익 x1.04)**, 라인 완주 시 특허 포인트 +1
- **거점 특화(허브당 1회, 환생 시 초기화)**: 수출 거점(단가 +35%) · 환적 거점(물량 +40%, 대기 -20%) · 내수 거점(노선 속도 +25%)

### 4.5 환생 메타 (7사이클)
환생 6회 + 엔딩 1회 = **7사이클**. 특허 1~6 + **특허 7(대륙 항로 인가, 환생 5회)** + **특허 8(시간 잔상, 환생 6회)**.
환생 요구액은 v2.6 그대로(1.8M → 200B), 요구 Phase는 6단계에 맞춰 **도시/도시/수도권/전국/대륙/세계**로 재매핑됩니다.

---

## 5. 구현된 스크립트 모듈 (`Assets/Scripts/`)
- **Core:** `GameEnums.cs`, `GameConfig.cs`, `SkillDatabase.cs`, `ProgressionContracts.cs`, `InputAdapter.cs`, `ProceduralVisuals.cs`, `SaveLoadManager.cs`, `GameManager.cs`, `ObjectPool.cs`
- **Visuals:** `VehicleMeshFactory.cs`, `VfxParticleManager.cs`, `ProceduralIconFactory.cs`
- **Map:** `DeliveryNode.cs`, `ParcelBox.cs`, `RoadGraph.cs`, `ShopNode.cs`, `DestinationNode.cs`, `NeighborhoodMapGenerator.cs`, `MacroHubNode.cs`, `RouteLineVisual.cs`, `WorldPhaseMapController.cs`
- **Courier:** `CourierAgent.cs`, `CourierManager.cs`, `MacroTransportAgent.cs`, `RouteNetworkController.cs`
- **Interaction:** `CameraRigController.cs`, `CursorAuraController.cs`, `ActiveSkillController.cs`, `GoldenOrderManager.cs`, `FeverAndRushManager.cs`, `WorldEventAndPolicyManager.cs`
- **Feedback:** `FloatingTextPopup.cs`, `FloatingTextManager.cs`, `ProceduralAudioManager.cs`
- **UI:** `UIStyleKit.cs`, `GameHudController.cs`, `SkillTreeUIController.cs`, `ProgressionUIController.cs`, `TitleAndEndingUIController.cs`
- **Bootstrap & Editor:** `GameBootstrapper.cs`, `Week1MvpBootstrapper.cs`, `FullGameSceneSetupMenu.cs`

## 6. 세이브
`one_second_delivery_save_v3.json` (v3). v2/v1 세이브는 로드 시 자동 마이그레이션됩니다.
- 6단계 Phase 중간 삽입으로 v2의 `2(전국)/3(세계)` → v3의 `3(전국)/5(세계)`로 재매핑
- 랜드마크 레벨 4칸 → 6칸 재매핑, 노선 `phase` 값 재매핑
- 특화 루트/각인/계약 인장/계약 진행도/거점 특화도 v3 필드로 저장
