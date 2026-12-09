using System.ComponentModel.DataAnnotations;

namespace NihongoAcademy.Models
{
    // Grants entry to one lesson without marking it mastered. The learner still
    // has to complete that lesson's own practice before the next lesson opens.
    public class UserLessonUnlock
    {
        [Required]
        [StringLength(450)]
        public string UserId { get; set; } = string.Empty;

        public int LessonId { get; set; }

        public virtual Lesson? Lesson { get; set; }

        public DateTime UnlockedDate { get; set; } = DateTime.UtcNow;
    }
}
