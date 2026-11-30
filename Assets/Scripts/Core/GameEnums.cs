using System;

namespace OneSecondDelivery.Core
{
    public enum GamePhase
    {
        Neighborhood = 0,
        City = 1,
        National = 2,
        Global = 3
    }

    public enum VehicleTier
    {
        Walk = 0,
        Bicycle = 1,
        EBike = 2,
        Motorcycle = 3,
        Truck = 4,
        Trailer = 5,
        Train = 6,
        Ship = 7,
        Plane = 8,
        OrbitalRocket = 9
    }

    public enum SkillBranch
    {
        CoreEvolution = 0,
        AutomationAndRules = 1,
        FleetExpansion = 2,
        ActiveCursor = 3,
        EconomyAndFever = 4
    }

    public enum SkillIconKind
    {
        Coin = 0,
        Bolt = 1,
        Walk = 2,
        Bicycle = 3,
        Motorcycle = 4,
        Truck = 5,
        Train = 6,
        Ship = 7,
        Plane = 8,
        Rocket = 9,
        Aura = 10,
        Star = 11,
        SkillTree = 12,
        Gear = 13,
        Lock = 14,
        Check = 15,
        Drone = 16,
        Globe = 17,
        Hub = 18,
        Conveyor = 19
    }

    public enum SkillId
    {
        // Core Evolution Spine (Phase & Vehicle Progression)
        UnlockBicycle = 0,
        UnlockPhase2City = 1,
        UnlockEBike = 2,
        UnlockMotorcycle = 3,
        UnlockTruck = 4,
        UnlockPhase3National = 5,
        UnlockTrailer = 6,
        UnlockTrain = 7,
        UnlockPhase4Global = 8,
        UnlockShip = 9,
        UnlockPlane = 10,
        UnlockOrbitalRocket = 11,

        // Automation & Rule Breakers
        CarryCapacity = 12,
        ShortcutUnlock = 13,
        AiDispatch = 14,
        IgnoreTrafficLights = 15,
        ChainDrop = 16,
        DroneAssist = 17,
        AutoConveyor = 18,

        // Fleet & Volume Expansion
        HireNeighborhoodCourier = 19,
        CityFleetExpand = 20,
        TrainCarExpansion = 21,
        KtxExpress = 22,
        GlobalFleetExpand = 23,

        // Active Cursor & Hands-on Juice
        AuraRadiusUpgrade = 24,
        AuraBoostPower = 25,
        SweepShockwave = 26,
        GoldenVipBoost = 27,
        JetstreamMastery = 28,

        // Economy & Fever
        OrderSurge = 29,
        PremiumPricing = 30,
        FeverOverdrive = 31,
        ComboLimitBreak = 32
    }

    public static class NumberFormatter
    {
        private static readonly string[] Suffixes = { "", "K", "M", "B", "T", "Qa", "Qi", "Sx" };

        public static string FormatMoney(double value)
        {
            return "₩ " + FormatCompact(value);
        }

        public static string FormatDps(double value)
        {
            return FormatCompact(value) + "/s";
        }

        public static string FormatCompact(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return "0";
            }

            bool negative = value < 0;
            double abs = Math.Abs(value);

            if (abs < 1000d)
            {
                string raw = abs >= 100d ? Math.Floor(abs).ToString("N0") :
                             abs >= 10d ? abs.ToString("0.#") :
                             abs >= 1d ? abs.ToString("0.#") : "0";
                return negative ? "-" + raw : raw;
            }

            int tier = 0;
            while (abs >= 1000d && tier < Suffixes.Length - 1)
            {
                abs /= 1000d;
                tier++;
            }

            string num = abs >= 100d ? abs.ToString("0.0") :
                         abs >= 10d ? abs.ToString("0.00") :
                         abs.ToString("0.00");

            return (negative ? "-" : string.Empty) + num + Suffixes[tier];
        }

        public static string FormatTime(float seconds)
        {
            int total = Math.Max(0, (int)seconds);
            int mins = total / 60;
            int secs = total % 60;
            return $"{mins:00}:{secs:00}";
        }
    }
}
