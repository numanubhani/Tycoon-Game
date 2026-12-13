using UnityEngine;

namespace BusinessEmpire.Employees
{
    /// <summary>One job type (e.g. Cashier): pay, how many can be hired, uniform colour. One asset per role.</summary>
    [CreateAssetMenu(menuName = "Business Empire/Employee Role", fileName = "Role_New")]
    public class EmployeeRoleDefinition : ScriptableObject
    {
        [SerializeField] EmployeeRole role;
        [SerializeField] string displayName = "Employee";
        [TextArea] [SerializeField] string description;
        [Tooltip("Average daily salary in cents; candidates ask more or less depending on skill.")]
        [SerializeField] long baseDailySalaryCents = 3000;
        [Tooltip("One-time fee paid when hiring (agency / paperwork), in cents.")]
        [SerializeField] long hiringFeeCents = 1000;
        [SerializeField] int maxPerStore = 1;
        [SerializeField] Color uniformColor = Color.white;

        public EmployeeRole Role => role;
        public string DisplayName => displayName;
        public string Description => description;
        public long BaseDailySalaryCents => baseDailySalaryCents;
        public long HiringFeeCents => hiringFeeCents;
        public int MaxPerStore => maxPerStore;
        public Color UniformColor => uniformColor;
    }
}
