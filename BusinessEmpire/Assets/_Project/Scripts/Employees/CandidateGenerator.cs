using UnityEngine;

namespace BusinessEmpire.Employees
{
    /// <summary>Creates random job candidates with skills and a matching salary request.</summary>
    public static class CandidateGenerator
    {
        public static EmployeeRecord Create(EmployeeRoleDefinition role, int id)
        {
            string[] firstNames =
            {
                "Ali", "Ayesha", "Bilal", "Fatima", "Hamza", "Hina", "Usman", "Sana", "Omar", "Zara",
                "Ahmed", "Maryam", "Daniel", "Sara", "Imran", "Nadia", "Kamran", "Amna", "Farhan", "Iqra",
                "Saad", "Mehwish", "Junaid", "Rabia", "Yasir", "Laiba", "Noah", "Emma", "Adeel", "Komal"
            };
            string[] lastInitials = { "A.", "B.", "K.", "M.", "R.", "S.", "T.", "Z.", "H.", "Q." };

            int efficiency = RollSkill();
            int service = RollSkill();
            int reliability = RollSkill();
            var record = new EmployeeRecord
            {
                Id = id,
                Name = $"{firstNames[Random.Range(0, firstNames.Length)]} {lastInitials[Random.Range(0, lastInitials.Length)]}",
                Role = role.Role,
                Efficiency = efficiency,
                CustomerService = service,
                Reliability = reliability,
                ExperienceYears = Mathf.Clamp(Mathf.RoundToInt((efficiency + service) * 0.8f + Random.Range(-2, 3)), 0, 12)
            };

            // Skilled people ask more: 0.85x (all 1s) .. 1.45x (all 5s), rounded to 50c
            float multiplier = 0.7f + 0.15f * record.SkillAverage;
            long salary = (long)(role.BaseDailySalaryCents * multiplier);
            record.DailySalaryCents = (salary + 25) / 50 * 50;
            return record;
        }

        /// <summary>Mostly average people, a few stars and a few beginners.</summary>
        static int RollSkill()
        {
            float r = Random.value;
            if (r < 0.15f) return 1;
            if (r < 0.40f) return 2;
            if (r < 0.75f) return 3;
            if (r < 0.93f) return 4;
            return 5;
        }
    }
}
