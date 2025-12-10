using System;

namespace SIMS.Data
{
    public class Enrollment
    {
        public int Id { get; set; }

        // Student who enrolled (Identity user id)
        public string StudentId { get; set; } = string.Empty;
        public ApplicationUser? Student { get; set; }

        // Course enrolled
        public int CourseId { get; set; }
        public Course? Course { get; set; }

        // Optional metadata
        public virtual ICollection<Grade> Grades { get; set; } = new List<Grade>();

        public DateTime EnrollmentDate { get; set; } = DateTime.Now;
        public string Status { get; set; } = "Active";

    }
}
