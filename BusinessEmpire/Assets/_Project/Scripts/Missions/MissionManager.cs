using System;
using System.Collections.Generic;
using BusinessEmpire.Business;
using BusinessEmpire.Economy;
using BusinessEmpire.Inventory;
using UnityEngine;

namespace BusinessEmpire.Missions
{
    /// <summary>
    /// Three daily missions (from day 2, once the guide is done), each with a cash reward
    /// that goes into the store account as "other income". Targets grow with the day number.
    /// </summary>
    public class MissionManager : MonoBehaviour
    {
        readonly List<Mission> missions = new List<Mission>();

        BusinessAccount account;
        StoreInventory inventory;
        CleanlinessManager cleanliness;
        float checkTimer;

        public IReadOnlyList<Mission> Missions => missions;
        public event Action Changed;

        void Start()
        {
            account = FindAnyObjectByType<BusinessAccount>();
            inventory = FindAnyObjectByType<StoreInventory>();
            cleanliness = FindAnyObjectByType<CleanlinessManager>();
        }

        public void Clear()
        {
            missions.Clear();
            Changed?.Invoke();
        }

        public void Restore(List<Mission> saved)
        {
            missions.Clear();
            if (saved != null) missions.AddRange(saved);
            Changed?.Invoke();
        }

        /// <summary>Picks three missions for the day.</summary>
        public void GenerateForDay(int day)
        {
            missions.Clear();
            var kinds = new List<MissionKind> { MissionKind.ServeCustomers, MissionKind.EarnRevenue, MissionKind.SellCategory, MissionKind.KeepClean, MissionKind.FewMissedSales };
            for (int i = 0; i < 3 && kinds.Count > 0; i++)
            {
                int pick = UnityEngine.Random.Range(0, kinds.Count);
                missions.Add(Create(kinds[pick], day));
                kinds.RemoveAt(pick);
            }
            Changed?.Invoke();
        }

        Mission Create(MissionKind kind, int day)
        {
            switch (kind)
            {
                case MissionKind.ServeCustomers:
                {
                    int n = Mathf.Min(40 + day * 5, 150);
                    return new Mission { Kind = kind, Title = $"Serve {n} customers", Target = n, RewardCents = 2500 };
                }
                case MissionKind.EarnRevenue:
                {
                    long cents = Math.Min(30000 + day * 5000, 150000);
                    return new Mission { Kind = kind, Title = $"Take {Money.Format(cents)} in sales", Target = cents, RewardCents = 3500 };
                }
                case MissionKind.SellCategory:
                {
                    var cat = (ProductCategory)UnityEngine.Random.Range(0, Enum.GetValues(typeof(ProductCategory)).Length);
                    int n = 12 + day * 2;
                    return new Mission { Kind = kind, Title = $"Sell {n} {cat} items", Target = n, Category = cat, RewardCents = 2000 };
                }
                case MissionKind.KeepClean:
                    return new Mission { Kind = kind, Title = "Close with the store at least 80% clean", Target = 80, RewardCents = 1500 };
                default:
                    return new Mission { Kind = kind, Title = "Miss no more than 8 sales (keep shelves stocked)", Target = 8, RewardCents = 1500 };
            }
        }

        void Update()
        {
            if (missions.Count == 0 || account == null) return;
            checkTimer -= Time.deltaTime;
            if (checkTimer > 0f) return;
            checkTimer = 0.5f;

            bool changed = false;
            foreach (var m in missions)
            {
                if (m.Completed || m.Failed) continue;
                long before = m.Progress;
                m.Progress = CurrentValue(m);
                if (!m.CheckedAtClose && m.Progress >= m.Target) { Complete(m); changed = true; }
                else if (m.Progress != before) changed = true;
            }
            if (changed) Changed?.Invoke();
        }

        long CurrentValue(Mission m) => m.Kind switch
        {
            MissionKind.ServeCustomers => account.Today.SalesCount,
            MissionKind.EarnRevenue => account.Today.RevenueCents,
            MissionKind.SellCategory => inventory != null ? inventory.TakenToday(m.Category) : 0,
            MissionKind.KeepClean => cleanliness != null ? Mathf.RoundToInt(cleanliness.Cleanliness * 100f) : 100,
            _ => account.Today.MissedSales
        };

        /// <summary>Called at closing time: checks the end-of-day missions; unfinished ones fail.</summary>
        public void EvaluateAtClose()
        {
            foreach (var m in missions)
            {
                if (m.Completed || m.Failed) continue;
                m.Progress = CurrentValue(m);
                bool success = m.Kind switch
                {
                    MissionKind.KeepClean => m.Progress >= m.Target,
                    MissionKind.FewMissedSales => m.Progress <= m.Target,
                    _ => m.Progress >= m.Target
                };
                if (success) Complete(m); else m.Failed = true;
            }
            Changed?.Invoke();
        }

        void Complete(Mission m)
        {
            m.Completed = true;
            account.RecordOtherIncome(m.RewardCents, $"Mission reward: {m.Title}");
            account.Today.MissionsCompleted++;
        }

        /// <summary>"Serve 28 customers  12/28" with a tick when done.</summary>
        public static string Describe(Mission m)
        {
            string progress = m.Kind switch
            {
                MissionKind.EarnRevenue => $"{Money.Format(m.Progress)} / {Money.Format(m.Target)}",
                MissionKind.KeepClean => $"now {m.Progress}%",
                MissionKind.FewMissedSales => $"missed {m.Progress}",
                _ => $"{m.Progress}/{m.Target}"
            };
            string state = m.Completed ? "  [DONE +" + Money.Format(m.RewardCents) + "]" : m.Failed ? "  [failed]" : $"  (+{Money.Format(m.RewardCents)})";
            return $"{m.Title}   {progress}{state}";
        }
    }
}
