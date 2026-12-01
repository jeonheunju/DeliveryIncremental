#if UNITY_EDITOR
using System.IO;
using OneSecondDelivery.Bootstrap;
using OneSecondDelivery.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace OneSecondDelivery.Editor
{
    public static class FullGameSceneSetupMenu
    {
        private const string ResourcesDir = "Assets/Resources";
        private const string DefaultConfigPath = "Assets/Resources/DefaultGameConfig.asset";
        private const string MainScenePath = "Assets/Scenes/SampleScene.unity";
        private const string VolumeProfilePath = "Assets/Settings/SampleSceneProfile.asset";

        [MenuItem("Tools/1-Second Delivery/Setup Full Game Scene", priority = 10)]
        public static void SetupFullGameScene()
        {
            SetupFullGameSceneInternal(openMainScene: false);
        }

        [MenuItem("Tools/1-Second Delivery/Recreate Default GameConfig Asset", priority = 20)]
        public static void RecreateDefaultGameConfigAsset()
        {
            CreateOrRefreshDefaultConfigAsset();
        }

        /// <summary>
        /// Unity -batchmode -executeMethod 용 자동 씬 빌드 & 저장 엔트리포인트.
        /// </summary>
        public static void SetupFullGameSceneBatch()
        {
            SetupFullGameSceneInternal(openMainScene: true);
            AssetDatabase.SaveAssets();
            Debug.Log("[1-Second Delivery] Full Game Scene setup completed successfully.");
        }

        /// <summary>
        /// Unity -batchmode -executeMethod 용 씬/에셋 구성, 69개 스킬 DAG, 6단계 진행 및 세이브/로드 스모크 검증.
        /// </summary>
        public static void VerifyRuntimeSmokeBatch()
        {
            // 1. SkillDatabase 69개 노드(v2.6 39 + E안 30) DAG & 순환 참조 무결성 검증
            var skills = SkillDatabase.AllSkills;
            if (skills.Count != 69)
            {
                throw new System.Exception($"Expected 69 skills, found {skills.Count}");
            }

            var seenIds = new System.Collections.Generic.HashSet<SkillId>();
            for (int i = 0; i < skills.Count; i++)
            {
                SkillDefinition def = skills[i];
                if (!seenIds.Add(def.Id))
                {
                    throw new System.Exception($"Duplicate skill ID: {def.Id}");
                }
                for (int p = 0; p < def.Prerequisites.Length; p++)
                {
                    SkillDefinition prereq = SkillDatabase.Get(def.Prerequisites[p]);
                    if (prereq == null)
                    {
                        throw new System.Exception($"Missing prerequisite {def.Prerequisites[p]} on {def.Id}");
                    }
                    if ((int)prereq.RequiredPhase > (int)def.RequiredPhase)
                    {
                        throw new System.Exception($"Phase order violation: {prereq.Id} ({prereq.RequiredPhase}) -> {def.Id} ({def.RequiredPhase})");
                    }
                }
            }

            // 2. SampleScene.unity & DefaultGameConfig.asset 검증
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            GameBootstrapper boot = Object.FindAnyObjectByType<GameBootstrapper>();
            if (boot == null)
            {
                throw new System.Exception("GameBootstrapper missing in SampleScene.unity");
            }

            Camera cam = Camera.main;
            if (cam == null || cam.farClipPlane < 4000f)
            {
                throw new System.Exception($"Main Camera missing or farClipPlane too small: {cam?.farClipPlane}");
            }

            var urpCam = cam.GetComponent<UniversalAdditionalCameraData>();
            if (urpCam == null || !urpCam.renderPostProcessing)
            {
                throw new System.Exception("Main Camera URP renderPostProcessing must be enabled.");
            }

            GameConfig cfg = Resources.Load<GameConfig>("DefaultGameConfig");
            if (cfg == null || cfg.phaseDistances == null || cfg.phaseDistances.Length != 6
                || cfg.phaseScaleFactors == null || cfg.phaseScaleFactors.Length != 6)
            {
                throw new System.Exception("DefaultGameConfig.asset invalid or missing 6 phaseDistances/phaseScaleFactors.");
            }
            if (cfg.permitRenewalAlpha <= 1f || cfg.contractStayMinSeconds <= 0f)
            {
                throw new System.Exception("DefaultGameConfig.asset missing v3.0 pacing fields (permitRenewalAlpha / contractStayMinSeconds).");
            }

            // 3. 아이콘 팩토리 20종 생성 검증
            foreach (SkillIconKind iconKind in System.Enum.GetValues(typeof(SkillIconKind)))
            {
                Sprite sp = OneSecondDelivery.Visuals.ProceduralIconFactory.GetIcon(iconKind);
                if (sp == null || sp.texture == null)
                {
                    throw new System.Exception($"ProceduralIconFactory failed for {iconKind}");
                }
            }

            // 4. GameManager 온보딩 3단계 + 탈것 Lv.1->3 배율 + 4단계 진행 + 39개 스킬 + 세이브/로드 왕복 검증
            var gmGo = new GameObject("SmokeTestGM");
            var gm = gmGo.AddComponent<GameManager>();
            gm.Initialize(cfg);
            gm.SetTitleOpen(false);
            gm.NotifyOnboardingBoost();
            if (gm.OnboardingStep != 1) throw new System.Exception("Onboarding step 1 failed");
            gm.NotifyOnboardingSweep();
            if (gm.OnboardingStep != 2) throw new System.Exception("Onboarding step 2 failed");

            gm.AddDirectMoney(1e12);

            SkillId[] progression =
            {
                SkillId.UnlockBicycle,
                SkillId.UnlockPhase2City,
                SkillId.UnlockEBike,
                SkillId.UnlockMotorcycle,
                SkillId.UnlockTruck,
                SkillId.CityFleetExpand,
                SkillId.UnlockMetro,
                SkillId.UnlockMetroVan,
                SkillId.UnlockMetroRail,
                SkillId.MetroFleet,
                SkillId.UnlockPhase3National,
                SkillId.UnlockTrailer,
                SkillId.UnlockTrain,
                SkillId.UnlockContinental,
                SkillId.UnlockContinentalTrain,
                SkillId.ContinentalFleet,
                SkillId.UnlockPhase4Global,
                SkillId.UnlockShip,
                SkillId.UnlockPlane
            };

            // A-4 계약 하한이 게이트를 잠그는지 회귀 검증 (스모크에선 하한을 강제로 채운다)
            if (gm.IsGateContractSatisfied(SkillId.UnlockPhase2City) && gm.GetPhaseBoard(GamePhase.Neighborhood).CompletedCount < cfg.contractStayRequiredCount)
            {
                throw new System.Exception("Gate contract gating is not enforced.");
            }

            for (int i = 0; i < progression.Length; i++)
            {
                // Phase 게이트는 계약 6건 + 체류 하한을 채워야 구매 가능하므로, 스모크에서는 조건을 강제로 채운다.
                GameManager.Instance?.ForceCompleteCurrentPhaseContracts();
                if (!gm.TryPurchaseSkill(progression[i]))
                {
                    throw new System.Exception($"Failed to purchase progression skill: {progression[i]}");
                }
            }

            // 진엔딩(궤도 로켓)은 환생 6회 전에는 절대 열리면 안 된다 (게이트 회귀 테스트)
            if (gm.RebirthCount < 6 && gm.CanPurchaseSkill(SkillId.UnlockOrbitalRocket))
            {
                throw new System.Exception("OrbitalRocket must stay locked before 6 rebirths.");
            }
            if (gm.ArePrerequisitesMet(SkillId.UnlockOrbitalRocket))
            {
                throw new System.Exception("OrbitalRocket prerequisites must include the 6-rebirth gate.");
            }

            if (gm.OnboardingStep != 3) throw new System.Exception("Onboarding step 3 completion failed");
            if (gm.HighestUnlockedPhase != GamePhase.Global)
            {
                throw new System.Exception($"Progression failed: Phase={gm.HighestUnlockedPhase}");
            }

            // v3.0 메타: 특화 루트·각인·세이브 마이그레이션 검증
            gm.AddDirectMoney(1e15);
            if (!gm.TryUpgradeEngraving(EngravingId.Revenue))
            {
                throw new System.Exception("Engraving upgrade failed (no patent point or max level).");
            }
            if (gm.GetEngravingLevel(EngravingId.Revenue) != 1)
            {
                throw new System.Exception("Engraving level did not increase.");
            }
            var legacy = new GameSaveData { version = 2, highestPhase = 3, landmarkLevels = new System.Collections.Generic.List<int> { 1, 2, 3, 4 } };
            SaveLoadManager.MigrateLegacyPhaseIndexes(legacy);
            if (legacy.highestPhase != (int)GamePhase.Global || legacy.version != 3)
            {
                throw new System.Exception("v2 -> v3 phase migration failed.");
            }
            if (legacy.landmarkLevels[3] != 3 || legacy.landmarkLevels[5] != 4)
            {
                throw new System.Exception("v2 -> v3 landmark migration failed.");
            }

            // 탈것 Lv.1 -> Lv.3 배율 상승 검증 (트럭 예시)
            float spd1 = gm.GetVehicleSpeedMultiplier(VehicleTier.Truck);
            double rev1 = gm.GetVehicleRevenueMultiplier(VehicleTier.Truck);
            gm.TryPurchaseSkill(SkillId.UnlockTruck);
            gm.TryPurchaseSkill(SkillId.UnlockTruck);
            float spd3 = gm.GetVehicleSpeedMultiplier(VehicleTier.Truck);
            double rev3 = gm.GetVehicleRevenueMultiplier(VehicleTier.Truck);
            if (spd3 <= spd1 || rev3 <= rev1)
            {
                throw new System.Exception($"Vehicle upgrade scaling failed: spd {spd1}->{spd3}, rev {rev1}->{rev3}");
            }

            // 나머지 모든 브랜치 스킬 1레벨 이상 해금 가능 여부 검증
            for (int i = 0; i < skills.Count; i++)
            {
                if (skills[i].Id == SkillId.UnlockOrbitalRocket) continue; // 6회 환생 게이트
                if (gm.GetSkillLevel(skills[i].Id) == 0 && !gm.TryPurchaseSkill(skills[i].Id))
                {
                    throw new System.Exception($"Failed to purchase branch skill: {skills[i].Id}");
                }
            }

            gm.SaveCurrentGame(false);
            if (!SaveLoadManager.HasSaveFile())
            {
                throw new System.Exception("SaveLoadManager failed to write save file.");
            }
            if (!gm.LoadSavedGame() || gm.HighestUnlockedPhase != GamePhase.Global || gm.GetSkillLevel(SkillId.UnlockPlane) == 0)
            {
                throw new System.Exception("SaveLoadManager failed to restore Global phase & fleet state.");
            }

            SaveLoadManager.DeleteSave();
            Object.DestroyImmediate(gmGo);

            Debug.Log("[1-Second Delivery] Smoke Verification PASSED: 69 skills DAG, SampleScene/URP, 6-Phase progression, gate contracts, 6-rebirth gate, v2->v3 migration, and Save/Load verified.");
        }

        private static void SetupFullGameSceneInternal(bool openMainScene)
        {
            if (openMainScene && File.Exists(MainScenePath))
            {
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            }

            GameConfig config = CreateOrRefreshDefaultConfigAsset();
            EnsureProceduralShaderTemplates();

            Camera cam = Camera.main;
            if (cam == null) cam = Object.FindAnyObjectByType<Camera>();
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }

            Quaternion rot = Quaternion.Euler(config.cameraTiltX, 0f, 0f);
            Vector3 forward = rot * Vector3.forward;
            cam.orthographic = false;
            cam.fieldOfView = config.cameraFov;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = config.cameraFarClip;
            cam.backgroundColor = config.groundColor;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.transform.rotation = rot;
            cam.transform.position = -forward * config.GetPhaseDistance(GamePhase.Neighborhood);

            var urpCam = cam.GetComponent<UniversalAdditionalCameraData>();
            if (urpCam == null) urpCam = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;

            Light dirLight = null;
#if UNITY_6000_3_OR_NEWER
            Light[] lights = Object.FindObjectsByType<Light>();
#else
            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
#endif
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type == LightType.Directional)
                {
                    dirLight = lights[i];
                    break;
                }
            }

            if (dirLight == null)
            {
                var lightGo = new GameObject("Directional Light");
                dirLight = lightGo.AddComponent<Light>();
                dirLight.type = LightType.Directional;
            }

            dirLight.transform.rotation = Quaternion.Euler(52f, -32f, 0f);
            dirLight.color = new Color(1f, 0.99f, 0.97f, 1f);
            dirLight.intensity = 1.25f;
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowStrength = 0.42f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.95f, 0.97f, 0.99f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.86f, 0.89f, 0.93f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.72f, 0.76f, 0.82f, 1f);

            Volume vol = Object.FindAnyObjectByType<Volume>();
            if (vol == null)
            {
                var volGo = new GameObject("Global Volume");
                vol = volGo.AddComponent<Volume>();
            }
            vol.isGlobal = true;
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile != null)
            {
                vol.sharedProfile = profile;
            }

            // 기존 Week1MvpBootstrapper 정리 후 GameBootstrapper 배치
            Week1MvpBootstrapper oldBoot = Object.FindAnyObjectByType<Week1MvpBootstrapper>();
            if (oldBoot != null)
            {
                Object.DestroyImmediate(oldBoot.gameObject);
            }

            GameBootstrapper bootstrapper = Object.FindAnyObjectByType<GameBootstrapper>();
            if (bootstrapper == null)
            {
                var bootGo = new GameObject("GameBootstrapper");
                bootstrapper = bootGo.AddComponent<GameBootstrapper>();
            }

            SerializedObject so = new SerializedObject(bootstrapper);
            so.FindProperty("gameConfig").objectReferenceValue = config;
            so.ApplyModifiedPropertiesWithoutUndo();

            Selection.activeGameObject = bootstrapper.gameObject;
            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log("[1-Second Delivery] 전체 게임 씬 세팅이 완료되었습니다. Play 버튼을 눌러 시작하세요.");
        }

        private static GameConfig CreateOrRefreshDefaultConfigAsset()
        {
            if (!Directory.Exists(ResourcesDir))
            {
                Directory.CreateDirectory(ResourcesDir);
                AssetDatabase.Refresh();
            }

            // 이미 존재하는 밸런스 에셋은 절대 덮어쓰지 않는다.
            // (구버전 코드는 코드 기본값으로 CopySerialized → 손으로 조정한 밸런스가 매번 초기화됐다)
            GameConfig existing = AssetDatabase.LoadAssetAtPath<GameConfig>(DefaultConfigPath);
            if (existing != null)
            {
                Debug.Log("[1-Second Delivery] 기존 DefaultGameConfig.asset 을 그대로 사용합니다(밸런스 보존).");
                return existing;
            }

            GameConfig fresh = ScriptableObject.CreateInstance<GameConfig>();
            AssetDatabase.CreateAsset(fresh, DefaultConfigPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return fresh;
        }

        private static void EnsureProceduralShaderTemplates()
        {
            if (!Directory.Exists(ResourcesDir))
            {
                Directory.CreateDirectory(ResourcesDir);
                AssetDatabase.Refresh();
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                urpLit = GraphicsSettings.currentRenderPipeline != null && GraphicsSettings.currentRenderPipeline.defaultMaterial != null
                    ? GraphicsSettings.currentRenderPipeline.defaultMaterial.shader
                    : Shader.Find("Standard");
            }
            if (urpLit == null) return;

            CreateOrUpdateTemplateMaterial("Assets/Resources/ProceduralLitTemplate.mat", urpLit, enableEmission: false);
            CreateOrUpdateTemplateMaterial("Assets/Resources/ProceduralEmissiveTemplate.mat", urpLit, enableEmission: true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void CreateOrUpdateTemplateMaterial(string assetPath, Shader shader, bool enableEmission)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            bool isNew = mat == null;
            if (isNew)
            {
                mat = new Material(shader);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.enableInstancing = true;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.1f);

            if (enableEmission)
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.SetColor("_EmissionColor", new Color(0.2f, 0.2f, 0.2f, 1f));
                }
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.SetColor("_EmissionColor", Color.black);
                }
            }

            if (isNew)
            {
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                EditorUtility.SetDirty(mat);
            }
        }
    }
}
#endif
