using System;

namespace BusinessEmpire.Employees
{
    /// <summary>
    /// A person: a job candidate or a hired employee. Skills are 1-5.
    /// Efficiency = work speed, CustomerService = how well they help customers,
    /// Reliability = how rarely they take unplanned breaks.
    /// </summary>
    [Serializable]
    public class EmployeeRecord
    {
        public int Id;
        public string Name;
        public EmployeeRole Role;
        public int Efficiency;
        public int CustomerService;
        public int Reliability;
        public int ExperienceYears;
        public long DailySalaryCents;
        public int DaysWorked;

        public float SkillAverage => (Efficiency + CustomerService + Reliability) / 3f;

        /// <summary>Work-speed multiplier: 0.8 (skill 1) to 1.6 (skill 5).</summary>
        public float SpeedFactor => 0.6f + 0.2f * Efficiency;
    }
}
