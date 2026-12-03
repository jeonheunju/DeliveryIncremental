using OneSecondDelivery.Core;
using OneSecondDelivery.Courier;
using OneSecondDelivery.Feedback;
using OneSecondDelivery.Interaction;
using OneSecondDelivery.Map;
using OneSecondDelivery.UI;
using OneSecondDelivery.Visuals;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OneSecondDelivery.Bootstrap
{
    /// <summary>
    /// 1-Second Delivery 전체 게임의 모든 매니저(경제, 4단계 월드맵, 운송 네트워크, VFX, 오디오, 피버, VIP, UI)를 의존성 순서대로 초기화한다.
    /// </summary>
    public sealed class GameBootstrapper : MonoBehaviour
    {
        [SerializeField] private GameConfig gameConfig;

        private bool _initialized;

        private void Start()
        {
            InitializeAll();
        }

        public void InitializeAll()
        {
            if (_initialized) return;
            _initialized = true;

            GameConfig config = ResolveConfig();
            Camera mainCam = EnsureCamera(config);
            Light dirLight = EnsureLighting();
            Volume globalVolume = EnsureGlobalVolume();

            var gm = GetOrCreateChildComponent<GameManager>("GameManager");
            gm.Initialize(config);

            var audio = GetOrCreateChildComponent<ProceduralAudioManager>("AudioManager");
            audio.Initialize();

            var vfx = GetOrCreateChildComponent<VfxParticleManager>("VfxParticleManager");
            vfx.Initialize();

            var cameraRig = GetOrCreateChildComponent<CameraRigController>("CameraRig");
            cameraRig.Initialize(mainCam, config, Vector3.zero);

            var floatingText = GetOrCreateChildComponent<FloatingTextManager>("FloatingTextManager");
            floatingText.Initialize(config, mainCam);

            var worldMap = GetOrCreateChildComponent<WorldPhaseMapController>("WorldPhaseMap");
            worldMap.GenerateAllPhases(config);

            var courierManager = GetOrCreateChildComponent<CourierManager>("CourierManager");
            courierManager.Initialize(config, worldMap.NeighborhoodMap);

            var trafficAndPeds = GetOrCreateChildComponent<TrafficAndPedestrianManager>("TrafficAndPedestrians");
            trafficAndPeds.Initialize(worldMap.NeighborhoodMap);

            var playerCourier = GetOrCreateChildComponent<PlayerCourierController>("PlayerCourier");
            playerCourier.Initialize(config, worldMap.NeighborhoodMap, courierManager);

            var baeminConnect = GetOrCreateChildComponent<BaeminConnectController>("BaeminConnect");
            baeminConnect.Initialize(config, worldMap.NeighborhoodMap, courierManager);

            var routeNetwork = GetOrCreateChildComponent<RouteNetworkController>("RouteNetwork");
            routeNetwork.Initialize(config, worldMap, mainCam);

            var goldenVip = GetOrCreateChildComponent<GoldenOrderManager>("GoldenOrderManager");
            goldenVip.Initialize(config, worldMap, mainCam);

            var feverRush = GetOrCreateChildComponent<FeverAndRushManager>("FeverAndRushManager");
            feverRush.Initialize(config, mainCam, dirLight, globalVolume);

            var cursorAura = GetOrCreateChildComponent<CursorAuraController>("CursorAura");
            cursorAura.Initialize(config, worldMap, courierManager, routeNetwork, mainCam);

            var activeSkills = GetOrCreateChildComponent<ActiveSkillController>("ActiveSkillController");
            activeSkills.Initialize(config, worldMap, cursorAura, mainCam);

            var worldEvent = GetOrCreateChildComponent<WorldEventAndPolicyManager>("WorldEventAndPolicyManager");
            worldEvent.Initialize(config, mainCam);

            var hud = GetOrCreateChildComponent<GameHudController>("GameHUD");
            hud.Initialize(config);

            var skillTree = GetOrCreateChildComponent<SkillTreeUIController>("SkillTreeUI");
            skillTree.Initialize(config);

            var progressionUi = GetOrCreateChildComponent<ProgressionUIController>("ProgressionUI");
            progressionUi.Initialize(config);

            var titleAndEnding = GetOrCreateChildComponent<TitleAndEndingUIController>("TitleAndEndingUI");
            titleAndEnding.Initialize(config);

            // 한글 동적 폰트 아틀라스 깨짐(A5) 방지: UI 생성이 끝난 뒤 한 번에 예열하고
            // 아틀라스가 재구축되면 모든 텍스트 메시를 다시 만든다.
            var fontGuard = GetOrCreateChildComponent<FontAtlasGuard>("FontAtlasGuard");
            fontGuard.Initialize();

            // WebGL: 부팅 시에도 IndexedDB 동기화를 한 번 걸어 저장소 상태를 확정한다.
            SaveLoadManager.SyncFileSystem();
        }

        private GameConfig ResolveConfig()
        {
            if (gameConfig != null) return gameConfig;

            GameConfig loaded = Resources.Load<GameConfig>("DefaultGameConfig");
            if (loaded != null)
            {
                gameConfig = loaded;
                return gameConfig;
            }

            gameConfig = GameConfig.CreateRuntimeDefault();
            return gameConfig;
        }

        private static Camera EnsureCamera(GameConfig config)
        {
            Camera cam = Camera.main;
            if (cam == null) cam = FindAnyObjectByType<Camera>();

            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = config.groundColor;
            cam.fieldOfView = config.cameraFov;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = config.cameraFarClip;

            var urpCam = cam.GetComponent<UniversalAdditionalCameraData>();
            if (urpCam == null) urpCam = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
#if UNITY_WEBGL && !UNITY_EDITOR
            // WebGL 환경에서 Post-Processing으로 인한 3D 뷰포트 블랙스크린 방지
            urpCam.renderPostProcessing = false;
            // 톤매핑이 없는 경로에서는 HDR 클리핑이 곧 '새하얀 월드'가 되므로 LDR로 고정한다.
            cam.allowHDR = false;
#else
            urpCam.renderPostProcessing = true;
            cam.allowHDR = true;
#endif

            return cam;
        }

        private static Light EnsureLighting()
        {
            Light dirLight = null;
            Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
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
            dirLight.color = new Color(1f, 0.98f, 0.94f, 1f);
            // 과노출(E1) 수정: ambient(0.74/0.65/0.52)+directional(0.78) 합이 1을 크게 넘어
            // 지면 #C9D6C3·도로 #354052가 하이라이트로 날아갔다. 총 조도를 1 근처로 낮춘다.
            dirLight.intensity = Application.platform == RuntimePlatform.WebGLPlayer ? 0.82f : 0.92f;
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowStrength = 0.72f;
            dirLight.shadowBias = 0.04f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.34f, 0.38f, 0.45f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.30f, 0.33f, 0.39f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.26f, 0.31f, 1f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = false;
            return dirLight;
        }

        private Volume EnsureGlobalVolume()
        {
            Volume existing = FindAnyObjectByType<Volume>();
            if (existing == null)
            {
                var volGo = new GameObject("Global Volume");
                volGo.transform.SetParent(transform, false);
                existing = volGo.AddComponent<Volume>();
            }

            existing.isGlobal = true;
            existing.priority = 1f;

            // 런타임 사본 프로필을 생성해 디스크 에셋을 오염시키지 않고 Bloom/Vignette를 동적 제어
            VolumeProfile runtimeProfile = existing.sharedProfile != null
                ? Instantiate(existing.sharedProfile)
                : ScriptableObject.CreateInstance<VolumeProfile>();

            if (!runtimeProfile.TryGet(out Bloom bloom))
            {
                bloom = runtimeProfile.Add<Bloom>(true);
            }
            bloom.active = true;
            bloom.threshold.Override(1.10f);
            bloom.intensity.Override(0.16f);
            bloom.scatter.Override(0.60f);

            if (!runtimeProfile.TryGet(out Vignette vignette))
            {
                vignette = runtimeProfile.Add<Vignette>(true);
            }
            vignette.active = true;
            vignette.intensity.Override(0.14f);

            existing.profile = runtimeProfile;
            return existing;
        }

        private T GetOrCreateChildComponent<T>(string childName) where T : Component
        {
            T existing = GetComponentInChildren<T>();
            if (existing != null) return existing;

            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            return go.AddComponent<T>();
        }
    }
}
