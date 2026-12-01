using System.Collections.Generic;
using UnityEngine;

namespace OneSecondDelivery.Core
{
    /// <summary>
    /// A-4 계약 체류 하한을 채우는 Phase별 계약 목표 1건.
    /// "대기"가 아니라 그 Phase의 기존 행동(스윕·허브 연결·피버·정산)으로 채운다.
    /// </summary>
    public sealed class PhaseContractObjective
    {
        public PhaseContractKind Kind { get; }
        public string Title { get; }
        public double Target { get; }
        public double Progress { get; private set; }

        public bool IsDone => Progress >= Target;
        public float Ratio => Target <= 0d ? 1f : Mathf.Clamp01((float)(Progress / Target));

        public PhaseContractObjective(PhaseContractKind kind, string title, double target)
        {
            Kind = kind;
            Title = title;
            Target = System.Math.Max(1d, target);
        }

        public void Add(double amount)
        {
            if (amount <= 0d || IsDone) return;
            Progress = System.Math.Min(Target, Progress + amount);
        }

        public void Restore(double progress)
        {
            Progress = System.Math.Min(System.Math.Max(progress, 0d), Target);
        }

        public void Reset()
        {
            Progress = 0d;
        }
    }

    /// <summary>
    /// 한 Phase의 계약 보드 6건 + 그 Phase 체류 시간.
    /// Phase 게이트(허가)는 "계약 6건 + 체류 9.5분"을 모두 채워야 구매할 수 있다.
    /// </summary>
    public sealed class PhaseContractBoard
    {
        public GamePhase Phase { get; }
        public float StaySeconds { get; private set; }
        public readonly List<PhaseContractObjective> Objectives = new List<PhaseContractObjective>();

        public int CompletedCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Objectives.Count; i++)
                {
                    if (Objectives[i].IsDone) n++;
                }
                return n;
            }
        }

        public int RequiredCount => Objectives.Count;

        public PhaseContractBoard(GamePhase phase)
        {
            Phase = phase;
            int idx = (int)phase;
            bool macro = phase != GamePhase.Neighborhood;

            // 계약 6건: 그 Phase에서 자연스럽게 하는 행동 + 목표 달성형 1건
            Objectives.Add(new PhaseContractObjective(
                PhaseContractKind.SweepCount,
                $"상자 더미 훑기 {24 + idx * 8}회",
                24 + idx * 8));
            Objectives.Add(new PhaseContractObjective(
                PhaseContractKind.ParcelCount,
                $"상자 {220 + idx * 180:N0}개 정산",
                220 + idx * 180));
            Objectives.Add(new PhaseContractObjective(
                PhaseContractKind.DeliveryCount,
                $"배달 {90 + idx * 45:N0}건 정산",
                90 + idx * 45));
            Objectives.Add(new PhaseContractObjective(
                PhaseContractKind.FeverCount,
                "네온 피버 2회 발동",
                2));
            Objectives.Add(new PhaseContractObjective(
                macro ? PhaseContractKind.HubLink : PhaseContractKind.GoldenVip,
                macro ? (phase == GamePhase.City ? "허브 2곳 신설" : "허브 1곳 추가 연결") : "황금 VIP 1건 완료",
                macro ? (phase == GamePhase.City ? 2 : 1) : 1));
            Objectives.Add(new PhaseContractObjective(
                PhaseContractKind.GoldenVip,
                "황금 VIP 특급 2건 완료",
                2));

            // Phase 1은 허브가 없어 5번 목표가 VIP로 대체되므로 중복을 정리한다.
            if (!macro)
            {
                Objectives[5] = new PhaseContractObjective(
                    PhaseContractKind.GoldenVip,
                    "황금 VIP 특급 3건 완료",
                    3);
            }
        }

        public void AddStay(float seconds)
        {
            if (seconds > 0f) StaySeconds += seconds;
        }

        public void RestoreStay(float seconds)
        {
            StaySeconds = Mathf.Max(0f, seconds);
        }

        public void Apply(PhaseContractKind kind, double amount)
        {
            for (int i = 0; i < Objectives.Count; i++)
            {
                if (Objectives[i].Kind == kind)
                {
                    Objectives[i].Add(amount);
                }
            }
        }

        public void ResetProgress(bool resetStay)
        {
            for (int i = 0; i < Objectives.Count; i++) Objectives[i].Reset();
            if (resetStay) StaySeconds = 0f;
        }
    }

    public sealed class ContractLadderEntry
    {
        public ContractLineKind Line { get; }
        public int Stage { get; }
        public string Title { get; }
        public string Objective { get; }
        public string Reward { get; }
        public double Target { get; }

        public double Progress { get; private set; }
        public bool IsComplete { get; private set; }

        public float Ratio => Target <= 0d ? 1f : Mathf.Clamp01((float)(Progress / Target));

        public ContractLadderEntry(ContractLineKind line, int stage, string title, string objective, string reward, double target)
        {
            Line = line;
            Stage = stage;
            Title = title;
            Objective = objective;
            Reward = reward;
            Target = System.Math.Max(1d, target);
        }

        public void Add(double amount)
        {
            if (IsComplete || amount <= 0d) return;
            Progress = System.Math.Min(Target, Progress + amount);
            if (Progress >= Target) IsComplete = true;
        }

        public void Restore(double progress, bool complete)
        {
            Progress = System.Math.Min(System.Math.Max(progress, 0d), Target);
            IsComplete = complete || Progress >= Target;
        }

        public void Reset()
        {
            Progress = 0d;
            IsComplete = false;
        }
    }

    /// <summary>
    /// D-4 계약 사다리 — 3라인 × 4단계 = 12계약(E안 트림).
    /// 완료한 계약 1건당 계약 인장(영구 수익 x1.04), 라인 4단계 완주 시 특허 포인트 +1.
    /// </summary>
    public static class ContractLadder
    {
        public const int StageCount = 4;
        public const int ContractCount = 12;

        private static readonly string[][] AlwaysTitles =
        {
            new[] { "상시 1: 동네 3분 200건", "상시 2: 도시 3분 600건", "상시 3: 전국 3분 1만 건", "상시 4: 대륙 3분 4만 건" },
            new[] { "상시 · 스킬 비용 -1% (영구)", "상시 · 스킬 비용 -2% (영구)", "상시 · 스킬 비용 -3% (영구)", "상시 · 스킬 비용 -4% (영구)" }
        };

        public static List<ContractLadderEntry> CreateEntries()
        {
            var list = new List<ContractLadderEntry>(ContractCount);

            // 상시 라인: 누적 정산 상자 수(Phase가 올라갈수록 요구량 상승) → 스킬 비용 -1% 누적
            double[] alwaysTargets = { 900d, 5200d, 48000d, 320000d };
            for (int i = 0; i < StageCount; i++)
            {
                list.Add(new ContractLadderEntry(
                    ContractLineKind.Always, i + 1,
                    AlwaysTitles[0][i],
                    $"누적 상자 {alwaysTargets[i]:N0}개 정산",
                    AlwaysTitles[1][i],
                    alwaysTargets[i]));
            }

            // 특급 라인: 90초 안에 VIP 3건 → 즉시 자금 = 현재 수익 x120초
            int[] expressTargets = { 3, 3, 3, 3 };
            string[] expressTitles = { "특급 1: 90초 안에 VIP 3건", "특급 2: 90초 안에 VIP 4건", "특급 3: 90초 안에 VIP 5건", "특급 4: 90초 안에 VIP 6건" };
            for (int i = 0; i < StageCount; i++)
            {
                list.Add(new ContractLadderEntry(
                    ContractLineKind.Express, i + 1,
                    expressTitles[i],
                    $"제한 시간 90초 안에 황금 VIP {expressTargets[i] + i}건 완료",
                    "즉시 자금 = 현재 수익 x120초",
                    expressTargets[i] + i));
            }

            // 대량 라인: 허브 물량을 한 번에 밀어내는 누적 대량 계약 → 특허 포인트(5단계 규칙을 12계약 트림에 맞춰 라인 완주 1pt)
            double[] bulkTargets = { 3000d, 12000d, 45000d, 150000d };
            string[] bulkTitles = { "대량 1: 허브 3곳 대량 계약", "대량 2: 허브 3곳 대량 계약 II", "대량 3: 허브 3곳 대량 계약 III", "대량 4: 허브 3곳 대량 계약 IV" };
            for (int i = 0; i < StageCount; i++)
            {
                list.Add(new ContractLadderEntry(
                    ContractLineKind.Bulk, i + 1,
                    bulkTitles[i],
                    $"허브 노선에서 상자 {bulkTargets[i]:N0}개 정산",
                    i == StageCount - 1 ? "특허 포인트 +1 · 계약 인장" : "계약 인장",
                    bulkTargets[i]));
            }

            return list;
        }
    }
}
