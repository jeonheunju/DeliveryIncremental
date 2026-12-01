using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace OneSecondDelivery.Core
{
    [Serializable]
    public sealed class SkillSaveEntry
    {
        public int skillId;
        public int level;
    }

    [Serializable]
    public sealed class MacroRouteSaveEntry
    {
        public int phase;
        public int fromHubId;
        public int toHubId;
    }

    [Serializable]
    public sealed class HubSpecializationSaveEntry
    {
        public int hubId;
        public int specialization;
    }

    [Serializable]
    public sealed class GameSaveData
    {
        public int version = 3;
        public double money;
        public double totalEarned;
        public double lifetimeEarned;
        public long totalDeliveries;
        public int maxCombo;
        public float elapsedPlayTime;
        public int highestPhase;
        public bool endingCompleted;
        public bool fastMode;
        public bool permanentDarkMode;
        public float bgmVolume = 0.45f;
        public float sfxVolume = 0.75f;
        public int onboardingStep;

        // v2.0 환생 & 신규 컨텐츠 상태
        public int rebirthCount;
        public int patentPoints;
        public int activePolicy;
        public int eventsCleared;
        public List<int> unlockedPerks = new List<int>();
        public List<int> landmarkLevels = new List<int>();

        public List<SkillSaveEntry> skills = new List<SkillSaveEntry>();
        public List<int> unlockedCityHubIds = new List<int>();
        public List<MacroRouteSaveEntry> routes = new List<MacroRouteSaveEntry>();

        // v3.0 E안 메타 상태 (특화 루트·각인·계약 사다리·Phase 계약·거점 특화)
        public int route;
        public bool routeRerollUsed;
        public List<int> engravingLevels = new List<int>();
        public int engravingSpentPoints;
        public int contractSeals;
        public int completedContracts;
        public int ladderCostDiscountSteps;
        public List<float> contractLadderProgress = new List<float>();
        public List<int> contractLadderCompleted = new List<int>();
        public List<float> phaseBoardStay = new List<float>();
        public List<float> phaseBoardProgress = new List<float>();
        public List<HubSpecializationSaveEntry> hubSpecializations = new List<HubSpecializationSaveEntry>();
    }

    /// <summary>
    /// JSON 기반 로컬 세이브/로드 관리자 (v3.0: 6단계 Phase·E안 메타 포함, v2/v1 자동 마이그레이션).
    /// </summary>
    public static class SaveLoadManager
    {
        private const string FileName = "one_second_delivery_save_v3.json";
        private const string LegacyV2FileName = "one_second_delivery_save_v2.json";
        private const string LegacyV1FileName = "one_second_delivery_save_v1.json";

        public static string SaveFilePath => Path.Combine(Application.persistentDataPath, FileName);
        public static string LegacyV2FilePath => Path.Combine(Application.persistentDataPath, LegacyV2FileName);
        public static string LegacyV1FilePath => Path.Combine(Application.persistentDataPath, LegacyV1FileName);

        /// <summary>
        /// WebGL: Application.persistentDataPath는 Emscripten IDBFS(IndexedDB)라서
        /// 파일을 쓴 뒤 JS_FileSystem_Sync()로 실제 브라우저 저장소에 반영해야 한다.
        /// 이 호출이 없으면 새로고침 시 세이브가 통째로 사라진다(치명 A1).
        /// </summary>
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void JS_FileSystem_Sync();
#endif

        public static void SyncFileSystem()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                JS_FileSystem_Sync();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveLoadManager] IndexedDB 동기화 실패: {ex.Message}");
            }
#endif
        }

        public static bool HasSaveFile()
        {
            return File.Exists(SaveFilePath) || File.Exists(LegacyV2FilePath) || File.Exists(LegacyV1FilePath);
        }

        public static void Save(GameSaveData data)
        {
            if (data == null) return;

            string json = null;
            try
            {
                // 임시 파일에 쓴 뒤 교체해, 저장 도중 종료돼도 기존 세이브가 깨지지 않게 한다.
                json = JsonUtility.ToJson(data, true);
                string tempPath = SaveFilePath + ".tmp";
                File.WriteAllText(tempPath, json);
                if (File.Exists(SaveFilePath))
                {
                    File.Delete(SaveFilePath);
                }
                File.Move(tempPath, SaveFilePath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveLoadManager] 원자적 저장 실패, 직접 저장으로 재시도: {ex.Message}");
                try
                {
                    if (!string.IsNullOrEmpty(json))
                    {
                        File.WriteAllText(SaveFilePath, json);
                    }
                }
                catch (Exception inner)
                {
                    Debug.LogWarning($"[SaveLoadManager] 저장 실패: {inner.Message}");
                }
            }
            finally
            {
                // 디스크(또는 WebGL IndexedDB)에 확실히 반영한다.
                SyncFileSystem();
            }
        }

        public static bool TryLoad(out GameSaveData data)
        {
            if (TryLoadFile(SaveFilePath, out data))
            {
                return true;
            }

            // v3로 파일명이 바뀌며 v2 세이브가 고아가 되던 문제: v2 파일을 읽어 v3로 승격한다.
            if (TryLoadFile(LegacyV2FilePath, out data))
            {
                data.version = 3;
                Save(data);
                Debug.Log("[SaveLoadManager] v2 세이브를 v3로 마이그레이션했습니다.");
                return true;
            }

            if (TryLoadFile(LegacyV1FilePath, out data))
            {
                data.version = 3;
                Save(data);
                Debug.Log("[SaveLoadManager] v1 세이브를 v3로 마이그레이션했습니다.");
                return true;
            }

            data = null;
            return false;
        }

        /// <summary>
        /// v2(4단계) → v3(6단계) 세이브 마이그레이션.
        /// GamePhase 중간 삽입으로 v2의 2(전국)/3(세계)은 v3의 3(전국)/5(세계)로 밀려났다.
        /// </summary>
        public static bool MigrateLegacyPhaseIndexes(GameSaveData data)
        {
            if (data == null || data.version >= 3) return false;
            data.highestPhase = RemapPhase(data.highestPhase);
            if (data.landmarkLevels != null && data.landmarkLevels.Count > 0)
            {
                var remapped = new int[6];
                for (int i = 0; i < data.landmarkLevels.Count && i < 4; i++)
                {
                    remapped[RemapPhase(i)] = data.landmarkLevels[i];
                }
                data.landmarkLevels.Clear();
                for (int i = 0; i < remapped.Length; i++) data.landmarkLevels.Add(remapped[i]);
            }
            if (data.routes != null)
            {
                for (int i = 0; i < data.routes.Count; i++)
                {
                    data.routes[i].phase = RemapPhase(data.routes[i].phase);
                }
            }
            data.version = 3;
            return true;
        }

        /// <summary>v2 Phase(0~3) → v3 Phase(0,1,3,5).</summary>
        public static int RemapPhase(int legacyPhase)
        {
            return legacyPhase switch
            {
                0 => 0,
                1 => 1,
                2 => 3,
                3 => 5,
                _ => 5
            };
        }

        private static bool TryLoadFile(string path, out GameSaveData data)
        {
            data = null;
            try
            {
                if (!File.Exists(path)) return false;
                string json = File.ReadAllText(path);
                if (string.IsNullOrEmpty(json)) return false;

                data = JsonUtility.FromJson<GameSaveData>(json);
                return data != null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveLoadManager] 로드 실패({path}): {ex.Message}");
                data = null;
                return false;
            }
        }

        public static void DeleteSave()
        {
            try
            {
                if (File.Exists(SaveFilePath))
                {
                    File.Delete(SaveFilePath);
                }
                if (File.Exists(LegacyV2FilePath))
                {
                    File.Delete(LegacyV2FilePath);
                }
                if (File.Exists(LegacyV1FilePath))
                {
                    File.Delete(LegacyV1FilePath);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveLoadManager] 세이브 삭제 실패: {ex.Message}");
            }
            finally
            {
                SyncFileSystem();
            }
        }
    }
}
