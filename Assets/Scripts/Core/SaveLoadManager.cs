using System;
using System.Collections.Generic;
using System.IO;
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
    public sealed class GameSaveData
    {
        public int version = 2;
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
    }

    /// <summary>
    /// JSON 기반 로컬 세이브/로드 관리자 (v2.0 환생·특허·정책·랜드마크 포함).
    /// </summary>
    public static class SaveLoadManager
    {
        private const string FileName = "one_second_delivery_save_v2.json";
        private const string LegacyV1FileName = "one_second_delivery_save_v1.json";

        public static string SaveFilePath => Path.Combine(Application.persistentDataPath, FileName);
        public static string LegacyV1FilePath => Path.Combine(Application.persistentDataPath, LegacyV1FileName);

        public static bool HasSaveFile()
        {
            return File.Exists(SaveFilePath) || File.Exists(LegacyV1FilePath);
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
        }

        public static bool TryLoad(out GameSaveData data)
        {
            if (TryLoadFile(SaveFilePath, out data)) return true;

            // v2로 파일명이 바뀌며 v1 세이브가 고아가 되던 문제: v1 파일을 읽어 v2로 승격한다.
            if (TryLoadFile(LegacyV1FilePath, out data))
            {
                data.version = 2;
                Save(data);
                Debug.Log("[SaveLoadManager] v1 세이브를 v2로 마이그레이션했습니다.");
                return true;
            }

            data = null;
            return false;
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
                if (File.Exists(LegacyV1FilePath))
                {
                    File.Delete(LegacyV1FilePath);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveLoadManager] 세이브 삭제 실패: {ex.Message}");
            }
        }
    }
}
