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

        public static string SaveFilePath => Path.Combine(Application.persistentDataPath, FileName);

        public static bool HasSaveFile()
        {
            return File.Exists(SaveFilePath);
        }

        public static void Save(GameSaveData data)
        {
            if (data == null) return;

            try
            {
                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(SaveFilePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveLoadManager] 저장 실패: {ex.Message}");
            }
        }

        public static bool TryLoad(out GameSaveData data)
        {
            data = null;
            if (!HasSaveFile()) return false;

            try
            {
                string json = File.ReadAllText(SaveFilePath);
                if (string.IsNullOrEmpty(json)) return false;

                data = JsonUtility.FromJson<GameSaveData>(json);
                return data != null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveLoadManager] 로드 실패: {ex.Message}");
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
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveLoadManager] 세이브 삭제 실패: {ex.Message}");
            }
        }
    }
}
