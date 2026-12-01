using System.Collections.Generic;
using OneSecondDelivery.Core;
using UnityEngine;

namespace OneSecondDelivery.Visuals
{
    public sealed class VehicleRigHandles
    {
        public GameObject Root;
        public Transform BodyPivot;
        public readonly List<Transform> SpinningWheels = new List<Transform>();
        public readonly List<Transform> Drones = new List<Transform>();
        public readonly List<Transform> DroneRotors = new List<Transform>();
        public Transform GroundShadow;
        public Transform FlameCone;
    }

    /// <summary>
    /// 외부 3D 모델 없이 10종 탈것(도보→자전거→전기자전거→오토바이→트럭→트레일러→열차+객차→선박→비행기→궤도 로켓)을
    /// 세련된 미니어처 3D 컴포지트로 생성한다.
    /// </summary>
    public static class VehicleMeshFactory
    {
        public static VehicleRigHandles BuildVehicle(VehicleTier tier, Transform parent, GameConfig config)
        {
            var handles = new VehicleRigHandles();
            var root = new GameObject($"Vehicle_{tier}");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }
            handles.Root = root;

            var pivot = new GameObject("BodyPivot");
            pivot.transform.SetParent(root.transform, false);
            handles.BodyPivot = pivot.transform;

            switch (tier)
            {
                case VehicleTier.Walk:
                    BuildWalk(pivot.transform, config);
                    break;
                case VehicleTier.Bicycle:
                    BuildBicycle(pivot.transform, config, handles, isEBike: false);
                    break;
                case VehicleTier.EBike:
                    BuildBicycle(pivot.transform, config, handles, isEBike: true);
                    break;
                case VehicleTier.Motorcycle:
                    BuildMotorcycle(pivot.transform, config, handles);
                    break;
                case VehicleTier.Truck:
                    BuildTruck(pivot.transform, config, handles);
                    break;
                case VehicleTier.Trailer:
                    BuildTrailer(pivot.transform, config, handles);
                    break;
                case VehicleTier.Train:
                    BuildTrainLocomotive(pivot.transform, config, handles);
                    break;
                case VehicleTier.Ship:
                    BuildShip(pivot.transform, config);
                    break;
                case VehicleTier.Plane:
                    BuildPlane(root.transform, pivot.transform, config, handles);
                    break;
                case VehicleTier.OrbitalRocket:
                    BuildOrbitalRocket(pivot.transform, config, handles);
                    break;
                case VehicleTier.MetroVan:
                    BuildTruck(pivot.transform, config, handles);
                    break;
                case VehicleTier.MetroRail:
                case VehicleTier.IntlTrain:
                    BuildTrainLocomotive(pivot.transform, config, handles);
                    break;
                case VehicleTier.CoastalShip:
                    BuildShip(pivot.transform, config);
                    break;
            }

            return handles;
        }

        public static GameObject BuildTrainCar(Transform parent, GameConfig config, int carIndex)
        {
            var carRoot = new GameObject($"TrainCar_{carIndex}");
            if (parent != null)
            {
                carRoot.transform.SetParent(parent, false);
            }

            Color[] containerPalette =
            {
                config.phase3RedColor,
                config.mintPrimaryColor,
                config.phase2OrangeColor,
                config.phase4BlueColor
            };

            Material chassisMat = ProceduralVisuals.CreateLitMaterial(config.charcoalColor, 0.2f);
            Material containerMat = ProceduralVisuals.CreateLitMaterial(containerPalette[carIndex % containerPalette.Length], 0.25f);
            Material stripeMat = ProceduralVisuals.CreateEmissiveMaterial(Color.white, Color.white, 0.9f);

            CreatePart("Chassis", carRoot.transform, PrimitiveType.Cube, new Vector3(0f, 0.24f, 0f), new Vector3(0.74f, 0.16f, 1.55f), chassisMat);
            CreatePart("Container", carRoot.transform, PrimitiveType.Cube, new Vector3(0f, 0.62f, 0f), new Vector3(0.72f, 0.62f, 1.42f), containerMat);
            CreatePart("SideStripe", carRoot.transform, PrimitiveType.Cube, new Vector3(0f, 0.62f, 0f), new Vector3(0.74f, 0.08f, 1.38f), stripeMat);
            return carRoot;
        }

        private static void BuildWalk(Transform pivot, GameConfig config)
        {
            Material charcoal = ProceduralVisuals.CreateLitMaterial(config.charcoalColor, 0.16f);
            Material mint = ProceduralVisuals.CreateLitMaterial(config.mintPrimaryColor, 0.22f);
            Material vestMat = ProceduralVisuals.CreateLitMaterial(config.phase2OrangeColor, 0.25f);
            Material visorMat = ProceduralVisuals.CreateEmissiveMaterial(config.boostedRouteLineColor, config.boostedRouteLineColor, 1.3f);
            Material skin = ProceduralVisuals.CreateLitMaterial(new Color(0.98f, 0.87f, 0.78f, 1f), 0.12f);

            CreatePart("Torso", pivot, PrimitiveType.Capsule, new Vector3(0f, 0.48f, 0f), new Vector3(0.42f, 0.36f, 0.42f), charcoal);
            CreatePart("CourierVest", pivot, PrimitiveType.Cube, new Vector3(0f, 0.54f, 0.03f), new Vector3(0.46f, 0.30f, 0.44f), vestMat);
            CreatePart("Head", pivot, PrimitiveType.Sphere, new Vector3(0f, 0.92f, 0f), new Vector3(0.32f, 0.32f, 0.32f), skin);
            CreatePart("Helmet", pivot, PrimitiveType.Sphere, new Vector3(0f, 1.01f, 0f), new Vector3(0.38f, 0.24f, 0.38f), mint);
            CreatePart("Visor", pivot, PrimitiveType.Cube, new Vector3(0f, 0.96f, 0.16f), new Vector3(0.24f, 0.09f, 0.10f), visorMat);
            CreatePart("MintBackpack", pivot, PrimitiveType.Cube, new Vector3(0f, 0.58f, -0.27f), new Vector3(0.46f, 0.46f, 0.30f), mint);
            CreatePart("PackStripe", pivot, PrimitiveType.Cube, new Vector3(0f, 0.62f, -0.43f), new Vector3(0.40f, 0.08f, 0.03f), visorMat);
        }

        private static void BuildBicycle(Transform pivot, GameConfig config, VehicleRigHandles handles, bool isEBike)
        {
            Color accentColor = isEBike ? config.phase2OrangeColor : config.mintPrimaryColor;
            Material frameMat = ProceduralVisuals.CreateLitMaterial(config.charcoalColor, 0.20f);
            Material wheelMat = ProceduralVisuals.CreateLitMaterial(new Color(0.14f, 0.16f, 0.19f, 1f), 0.16f);
            Material accentMat = ProceduralVisuals.CreateLitMaterial(accentColor, 0.22f);
            Material headLightMat = ProceduralVisuals.CreateEmissiveMaterial(new Color(1f, 0.95f, 0.72f, 1f), new Color(1f, 0.90f, 0.55f, 1f), 2.1f);
            Material skinMat = ProceduralVisuals.CreateLitMaterial(new Color(0.98f, 0.87f, 0.78f, 1f), 0.12f);

            float wheelThick = isEBike ? 0.09f : 0.055f;
            var front = CreatePart("FrontWheel", pivot, PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0.42f), new Vector3(0.44f, wheelThick, 0.44f), wheelMat);
            front.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            handles.SpinningWheels.Add(front.transform);

            var rear = CreatePart("RearWheel", pivot, PrimitiveType.Cylinder, new Vector3(0f, 0.22f, -0.38f), new Vector3(0.44f, wheelThick, 0.44f), wheelMat);
            rear.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            handles.SpinningWheels.Add(rear.transform);

            CreatePart("FrameBar", pivot, PrimitiveType.Cube, new Vector3(0f, 0.36f, 0.02f), new Vector3(0.11f, 0.13f, 0.86f), frameMat);
            CreatePart("HandlePost", pivot, PrimitiveType.Cube, new Vector3(0f, 0.56f, 0.36f), new Vector3(0.08f, 0.40f, 0.08f), frameMat);
            CreatePart("HandleBar", pivot, PrimitiveType.Cube, new Vector3(0f, 0.74f, 0.36f), new Vector3(0.48f, 0.06f, 0.06f), frameMat);
            CreatePart("HeadLight", pivot, PrimitiveType.Sphere, new Vector3(0f, 0.68f, 0.44f), new Vector3(0.12f, 0.12f, 0.12f), headLightMat);

            if (isEBike)
            {
                Material batteryGlow = ProceduralVisuals.CreateEmissiveMaterial(config.boostedRouteLineColor, config.boostedRouteLineColor, 1.8f);
                CreatePart("BatteryPack", pivot, PrimitiveType.Cube, new Vector3(0f, 0.42f, 0.05f), new Vector3(0.18f, 0.16f, 0.38f), batteryGlow);
            }

            var torso = CreatePart("RiderTorso", pivot, PrimitiveType.Capsule, new Vector3(0f, 0.66f, 0.06f), new Vector3(0.36f, 0.30f, 0.36f), frameMat);
            torso.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
            CreatePart("RiderHead", pivot, PrimitiveType.Sphere, new Vector3(0f, 1.03f, 0.16f), new Vector3(0.28f, 0.28f, 0.28f), skinMat);
            CreatePart("RiderHelmet", pivot, PrimitiveType.Sphere, new Vector3(0f, 1.11f, 0.16f), new Vector3(0.34f, 0.22f, 0.34f), accentMat);
            CreatePart("RiderVisor", pivot, PrimitiveType.Cube, new Vector3(0f, 1.05f, 0.30f), new Vector3(0.22f, 0.08f, 0.09f), headLightMat);
            CreatePart("DeliveryBox", pivot, PrimitiveType.Cube, new Vector3(0f, 0.66f, -0.34f), new Vector3(0.60f, 0.50f, 0.56f), accentMat);
            CreatePart("BoxStripe", pivot, PrimitiveType.Cube, new Vector3(0f, 0.68f, -0.63f), new Vector3(0.50f, 0.09f, 0.03f), headLightMat);
        }

        private static void BuildMotorcycle(Transform pivot, GameConfig config, VehicleRigHandles handles)
        {
            Material bodyMat = ProceduralVisuals.CreateLitMaterial(config.phase2OrangeColor, 0.3f);
            Material darkMat = ProceduralVisuals.CreateLitMaterial(config.charcoalColor, 0.25f);
            Material wheelMat = ProceduralVisuals.CreateLitMaterial(new Color(0.12f, 0.13f, 0.16f, 1f), 0.2f);
            Material headLightMat = ProceduralVisuals.CreateEmissiveMaterial(Color.white, new Color(1f, 0.94f, 0.72f, 1f), 2.5f);
            Material glassMat = ProceduralVisuals.CreateLitMaterial(new Color(0.75f, 0.90f, 1f, 1f), 0.7f);

            var fw = CreatePart("FrontWheel", pivot, PrimitiveType.Cylinder, new Vector3(0f, 0.24f, 0.56f), new Vector3(0.48f, 0.12f, 0.48f), wheelMat);
            fw.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            handles.SpinningWheels.Add(fw.transform);

            var rw = CreatePart("RearWheel", pivot, PrimitiveType.Cylinder, new Vector3(0f, 0.24f, -0.52f), new Vector3(0.48f, 0.14f, 0.48f), wheelMat);
            rw.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            handles.SpinningWheels.Add(rw.transform);

            CreatePart("ScooterChassis", pivot, PrimitiveType.Cube, new Vector3(0f, 0.42f, 0.02f), new Vector3(0.42f, 0.34f, 1.18f), bodyMat);
            CreatePart("FrontShield", pivot, PrimitiveType.Cube, new Vector3(0f, 0.68f, 0.44f), new Vector3(0.44f, 0.46f, 0.24f), bodyMat);
            var ws = CreatePart("Windshield", pivot, PrimitiveType.Cube, new Vector3(0f, 0.98f, 0.44f), new Vector3(0.36f, 0.28f, 0.06f), glassMat);
            ws.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
            CreatePart("Headlight", pivot, PrimitiveType.Sphere, new Vector3(0f, 0.62f, 0.57f), new Vector3(0.18f, 0.16f, 0.12f), headLightMat);

            CreatePart("RiderTorso", pivot, PrimitiveType.Capsule, new Vector3(0f, 0.78f, 0.04f), new Vector3(0.38f, 0.32f, 0.38f), darkMat);
            CreatePart("RiderHelmet", pivot, PrimitiveType.Sphere, new Vector3(0f, 1.18f, 0.08f), new Vector3(0.34f, 0.34f, 0.34f), bodyMat);
            CreatePart("CargoCase", pivot, PrimitiveType.Cube, new Vector3(0f, 0.78f, -0.46f), new Vector3(0.64f, 0.54f, 0.58f), darkMat);
        }

        private static void BuildTruck(Transform pivot, GameConfig config, VehicleRigHandles handles)
        {
            Material cabMat = ProceduralVisuals.CreateLitMaterial(Color.white, 0.28f);
            Material cargoMat = ProceduralVisuals.CreateLitMaterial(config.phase2OrangeColor, 0.22f);
            Material darkMat = ProceduralVisuals.CreateLitMaterial(config.charcoalColor, 0.2f);
            Material glassMat = ProceduralVisuals.CreateLitMaterial(new Color(0.24f, 0.32f, 0.44f, 1f), 0.75f);
            Material headLightMat = ProceduralVisuals.CreateEmissiveMaterial(Color.white, new Color(1f, 0.95f, 0.75f, 1f), 2.5f);

            // 바퀴 4개
            float[] wx = { -0.46f, 0.46f };
            float[] wz = { 0.58f, -0.58f };
            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    var w = CreatePart($"Wheel_{ix}_{iz}", pivot, PrimitiveType.Cylinder, new Vector3(wx[ix], 0.24f, wz[iz]), new Vector3(0.46f, 0.11f, 0.46f), darkMat);
                    w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    handles.SpinningWheels.Add(w.transform);
                }
            }

            CreatePart("Chassis", pivot, PrimitiveType.Cube, new Vector3(0f, 0.30f, 0f), new Vector3(0.88f, 0.16f, 1.78f), darkMat);
            CreatePart("Cab", pivot, PrimitiveType.Cube, new Vector3(0f, 0.68f, 0.58f), new Vector3(0.86f, 0.64f, 0.60f), cabMat);
            CreatePart("Windshield", pivot, PrimitiveType.Cube, new Vector3(0f, 0.78f, 0.89f), new Vector3(0.74f, 0.28f, 0.04f), glassMat);
            CreatePart("HeadlightL", pivot, PrimitiveType.Cube, new Vector3(-0.30f, 0.50f, 0.89f), new Vector3(0.16f, 0.12f, 0.04f), headLightMat);
            CreatePart("HeadlightR", pivot, PrimitiveType.Cube, new Vector3(0.30f, 0.50f, 0.89f), new Vector3(0.16f, 0.12f, 0.04f), headLightMat);
            CreatePart("CargoBox", pivot, PrimitiveType.Cube, new Vector3(0f, 0.80f, -0.34f), new Vector3(0.92f, 0.86f, 1.16f), cargoMat);

            // 보조 드론 2대 (DroneAssist 스킬 해금 시 활성화)
            Material droneMat = ProceduralVisuals.CreateEmissiveMaterial(config.mintPrimaryColor, config.boostedRouteLineColor, 1.6f);
            for (int d = 0; d < 2; d++)
            {
                var drone = new GameObject($"AssistDrone_{d}");
                drone.transform.SetParent(pivot, false);
                drone.transform.localPosition = new Vector3(d == 0 ? -0.9f : 0.9f, 1.55f, 0f);
                CreatePart("DroneBody", drone.transform, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.32f, 0.16f, 0.32f), droneMat);
                var rotor = CreatePart("Rotor", drone.transform, PrimitiveType.Cube, new Vector3(0f, 0.11f, 0f), new Vector3(0.56f, 0.03f, 0.08f), cabMat);
                handles.Drones.Add(drone.transform);
                handles.DroneRotors.Add(rotor.transform);
                drone.SetActive(false);
            }
        }

        private static void BuildTrailer(Transform pivot, GameConfig config, VehicleRigHandles handles)
        {
            Material headMat = ProceduralVisuals.CreateLitMaterial(config.phase3RedColor, 0.30f);
            Material trailerMat = ProceduralVisuals.CreateLitMaterial(Color.white, 0.22f);
            Material stripeMat = ProceduralVisuals.CreateLitMaterial(config.phase3RedColor, 0.25f);
            Material darkMat = ProceduralVisuals.CreateLitMaterial(config.charcoalColor, 0.2f);
            Material headLightMat = ProceduralVisuals.CreateEmissiveMaterial(Color.white, new Color(1f, 0.95f, 0.78f, 1f), 2.5f);

            float[] wx = { -0.52f, 0.52f };
            float[] wz = { 1.05f, -0.25f, -1.10f };
            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 3; iz++)
                {
                    var w = CreatePart($"Wheel_{ix}_{iz}", pivot, PrimitiveType.Cylinder, new Vector3(wx[ix], 0.26f, wz[iz]), new Vector3(0.52f, 0.12f, 0.52f), darkMat);
                    w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    handles.SpinningWheels.Add(w.transform);
                }
            }

            CreatePart("Chassis", pivot, PrimitiveType.Cube, new Vector3(0f, 0.34f, -0.1f), new Vector3(0.96f, 0.18f, 2.90f), darkMat);
            CreatePart("TractorCab", pivot, PrimitiveType.Cube, new Vector3(0f, 0.82f, 1.02f), new Vector3(0.96f, 0.86f, 0.78f), headMat);
            CreatePart("HeadlightL", pivot, PrimitiveType.Cube, new Vector3(-0.34f, 0.56f, 1.42f), new Vector3(0.18f, 0.12f, 0.05f), headLightMat);
            CreatePart("HeadlightR", pivot, PrimitiveType.Cube, new Vector3(0.34f, 0.56f, 1.42f), new Vector3(0.18f, 0.12f, 0.05f), headLightMat);
            CreatePart("Container", pivot, PrimitiveType.Cube, new Vector3(0f, 0.96f, -0.52f), new Vector3(1.02f, 1.06f, 2.15f), trailerMat);
            CreatePart("ContainerStripe", pivot, PrimitiveType.Cube, new Vector3(0f, 0.96f, -0.52f), new Vector3(1.05f, 0.22f, 2.05f), stripeMat);
        }

        private static void BuildTrainLocomotive(Transform pivot, GameConfig config, VehicleRigHandles handles)
        {
            Material locoMat = ProceduralVisuals.CreateLitMaterial(config.phase3RedColor, 0.35f);
            Material darkMat = ProceduralVisuals.CreateLitMaterial(config.charcoalColor, 0.25f);
            Material glassMat = ProceduralVisuals.CreateLitMaterial(new Color(0.22f, 0.30f, 0.42f, 1f), 0.7f);
            Material beamMat = ProceduralVisuals.CreateEmissiveMaterial(Color.white, new Color(1f, 0.96f, 0.72f, 1f), 3.0f);

            CreatePart("Base", pivot, PrimitiveType.Cube, new Vector3(0f, 0.28f, 0f), new Vector3(0.84f, 0.24f, 2.10f), darkMat);
            CreatePart("Body", pivot, PrimitiveType.Cube, new Vector3(0f, 0.70f, -0.10f), new Vector3(0.80f, 0.64f, 1.78f), locoMat);
            var nose = CreatePart("AeroNose", pivot, PrimitiveType.Cube, new Vector3(0f, 0.58f, 0.92f), new Vector3(0.76f, 0.46f, 0.52f), locoMat);
            nose.transform.localRotation = Quaternion.Euler(22f, 0f, 0f);
            CreatePart("CabGlass", pivot, PrimitiveType.Cube, new Vector3(0f, 0.84f, 0.74f), new Vector3(0.68f, 0.24f, 0.22f), glassMat);
            CreatePart("TrainHeadlight", pivot, PrimitiveType.Sphere, new Vector3(0f, 0.52f, 1.15f), new Vector3(0.26f, 0.18f, 0.12f), beamMat);
        }

        private static void BuildShip(Transform pivot, GameConfig config)
        {
            Material hullMat = ProceduralVisuals.CreateLitMaterial(config.charcoalColor, 0.25f);
            Material deckMat = ProceduralVisuals.CreateLitMaterial(config.phase4BlueColor, 0.22f);
            Material bridgeMat = ProceduralVisuals.CreateLitMaterial(Color.white, 0.30f);
            Material c1 = ProceduralVisuals.CreateLitMaterial(config.phase3RedColor, 0.20f);
            Material c2 = ProceduralVisuals.CreateLitMaterial(config.phase2OrangeColor, 0.20f);
            Material c3 = ProceduralVisuals.CreateLitMaterial(config.mintPrimaryColor, 0.20f);

            CreatePart("HullMain", pivot, PrimitiveType.Cube, new Vector3(0f, 0.35f, -0.15f), new Vector3(1.18f, 0.52f, 2.70f), hullMat);
            var bow = CreatePart("HullBow", pivot, PrimitiveType.Cube, new Vector3(0f, 0.36f, 1.42f), new Vector3(0.82f, 0.50f, 0.82f), hullMat);
            bow.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            CreatePart("Deck", pivot, PrimitiveType.Cube, new Vector3(0f, 0.62f, -0.10f), new Vector3(1.08f, 0.08f, 2.50f), deckMat);
            CreatePart("BridgeTower", pivot, PrimitiveType.Cube, new Vector3(0f, 1.05f, -1.05f), new Vector3(0.86f, 0.82f, 0.45f), bridgeMat);

            // 갑판 위 컬러 컨테이너 스택
            CreatePart("Stack1", pivot, PrimitiveType.Cube, new Vector3(-0.24f, 0.84f, 0.45f), new Vector3(0.42f, 0.34f, 0.82f), c1);
            CreatePart("Stack2", pivot, PrimitiveType.Cube, new Vector3(0.24f, 0.84f, 0.45f), new Vector3(0.42f, 0.34f, 0.82f), c2);
            CreatePart("Stack3", pivot, PrimitiveType.Cube, new Vector3(-0.24f, 0.84f, -0.45f), new Vector3(0.42f, 0.34f, 0.82f), c3);
            CreatePart("Stack4", pivot, PrimitiveType.Cube, new Vector3(0.24f, 0.84f, -0.45f), new Vector3(0.42f, 0.34f, 0.82f), c1);
            CreatePart("StackTop", pivot, PrimitiveType.Cube, new Vector3(0f, 1.18f, 0.10f), new Vector3(0.54f, 0.32f, 0.90f), c2);
        }

        private static void BuildPlane(Transform root, Transform pivot, GameConfig config, VehicleRigHandles handles)
        {
            Material fuselageMat = ProceduralVisuals.CreateLitMaterial(Color.white, 0.40f);
            Material accentMat = ProceduralVisuals.CreateLitMaterial(config.phase4GoldColor, 0.35f);
            Material engineGlow = ProceduralVisuals.CreateEmissiveMaterial(config.phase4BlueColor, config.boostedRouteLineColor, 2.2f);

            var body = CreatePart("Fuselage", pivot, PrimitiveType.Capsule, new Vector3(0f, 0f, 0f), new Vector3(0.48f, 1.25f, 0.48f), fuselageMat);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var wingL = CreatePart("WingL", pivot, PrimitiveType.Cube, new Vector3(-0.92f, -0.02f, -0.08f), new Vector3(1.65f, 0.08f, 0.56f), fuselageMat);
            wingL.transform.localRotation = Quaternion.Euler(0f, 18f, 0f);

            var wingR = CreatePart("WingR", pivot, PrimitiveType.Cube, new Vector3(0.92f, -0.02f, -0.08f), new Vector3(1.65f, 0.08f, 0.56f), fuselageMat);
            wingR.transform.localRotation = Quaternion.Euler(0f, -18f, 0f);

            CreatePart("TailFin", pivot, PrimitiveType.Cube, new Vector3(0f, 0.42f, -0.96f), new Vector3(0.08f, 0.62f, 0.45f), accentMat);
            CreatePart("TailWing", pivot, PrimitiveType.Cube, new Vector3(0f, 0.12f, -0.96f), new Vector3(0.88f, 0.06f, 0.32f), accentMat);

            CreatePart("EngineL", pivot, PrimitiveType.Cylinder, new Vector3(-0.62f, -0.12f, 0.15f), new Vector3(0.22f, 0.28f, 0.22f), engineGlow)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePart("EngineR", pivot, PrimitiveType.Cylinder, new Vector3(0.62f, -0.12f, 0.15f), new Vector3(0.22f, 0.28f, 0.22f), engineGlow)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // 지면 그림자 쿼드 (비행기가 높아져도 바닥에 그림자 투영)
            Texture2D shadowTex = ProceduralVisuals.CreateCircleDotTexture(64, false);
            var shadowGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadowGo.name = "PlaneGroundShadow";
            shadowGo.transform.SetParent(root, false);
            shadowGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            shadowGo.transform.localScale = Vector3.one * 1.9f;
            DestroySafe(shadowGo.GetComponent<Collider>());
            shadowGo.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateSpriteMaterial(new Color(0.1f, 0.13f, 0.18f, 0.24f), shadowTex);
            handles.GroundShadow = shadowGo.transform;
        }

        private static void BuildOrbitalRocket(Transform pivot, GameConfig config, VehicleRigHandles handles)
        {
            Material hullMat = ProceduralVisuals.CreateLitMaterial(Color.white, 0.45f);
            Material goldMat = ProceduralVisuals.CreateEmissiveMaterial(config.phase4GoldColor, config.phase4GoldColor, 1.4f);
            Material flameMat = ProceduralVisuals.CreateEmissiveMaterial(new Color(1f, 0.55f, 0.1f, 1f), new Color(1f, 0.72f, 0.18f, 1f), 4.0f);

            CreatePart("RocketBody", pivot, PrimitiveType.Cylinder, new Vector3(0f, 1.15f, 0f), new Vector3(0.62f, 1.1f, 0.62f), hullMat);
            CreatePart("NoseCone", pivot, PrimitiveType.Sphere, new Vector3(0f, 2.35f, 0f), new Vector3(0.62f, 0.95f, 0.62f), goldMat);
            for (int f = 0; f < 4; f++)
            {
                float angle = f * 90f;
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                var fin = CreatePart($"Fin_{f}", pivot, PrimitiveType.Cube, dir * 0.42f + new Vector3(0f, 0.35f, 0f), new Vector3(0.08f, 0.65f, 0.38f), goldMat);
                fin.transform.localRotation = Quaternion.Euler(0f, angle, 0f);
            }

            var flame = CreatePart("ThrusterFlame", pivot, PrimitiveType.Sphere, new Vector3(0f, -0.35f, 0f), new Vector3(0.55f, 1.35f, 0.55f), flameMat);
            handles.FlameCone = flame.transform;
        }

        private static GameObject CreatePart(
            string name,
            Transform parent,
            PrimitiveType primitive,
            Vector3 localPos,
            Vector3 localScale,
            Material material)
        {
            var go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            DestroySafe(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
