using System;
using BusinessEmpire.Business;

namespace BusinessEmpire.Missions
{
    /// <summary>One daily goal with a cash reward.</summary>
    [Serializable]
    public class Mission
    {
        public MissionKind Kind;
        public string Title;
        public long Target;
        public long Progress;
        public long RewardCents;
        public bool Completed;
        public bool Failed;
        public ProductCategory Category;   // SellCategory only

        /// <summary>Checked when the store closes instead of as you go.</summary>
        public bool CheckedAtClose => Kind == MissionKind.KeepClean || Kind == MissionKind.FewMissedSales;
    }
}
