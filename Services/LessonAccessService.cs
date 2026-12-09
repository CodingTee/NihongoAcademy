using Microsoft.EntityFrameworkCore;
using NihongoAcademy.Data;
using NihongoAcademy.Models;

namespace NihongoAcademy.Services
{
    // A lesson is reachable when every prerequisite is either mastered by the
    // learner or explicitly unlocked for them. Unlocks never create progress:
    // certificates, XP and mastery still come only from LessonProgress.
    public class LessonAccessService
    {
        private readonly ApplicationDbContext _context;

        public LessonAccessService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<HashSet<int>> GetPassedLessonIdsAsync(string userId)
        {
            var mastered = await _context.LessonProgress
                .Where(p => p.UserId == userId && p.FirstMasteryPassedDate.HasValue)
                .Select(p => p.LessonId)
                .ToListAsync();
            var unlocked = await _context.UserLessonUnlocks
                .Where(u => u.UserId == userId)
                .Select(u => u.LessonId)
                .ToListAsync();
            return mastered.Concat(unlocked).ToHashSet();
        }

        public async Task<bool> HasUnmetPrerequisitesAsync(string userId, int lessonId)
        {
            var prerequisiteIds = await _context.LessonPrerequisites
                .Where(p => p.LessonId == lessonId)
                .Select(p => p.PrerequisiteLessonId)
                .ToListAsync();
            if (prerequisiteIds.Count == 0) return false;

            var passed = await _context.LessonProgress
                .Where(p => p.UserId == userId && p.FirstMasteryPassedDate.HasValue && prerequisiteIds.Contains(p.LessonId))
                .Select(p => p.LessonId)
                .ToListAsync();
            var unlocked = await _context.UserLessonUnlocks
                .Where(u => u.UserId == userId && prerequisiteIds.Contains(u.LessonId))
                .Select(u => u.LessonId)
                .ToListAsync();
            var satisfied = passed.Concat(unlocked).ToHashSet();
            return prerequisiteIds.Any(id => !satisfied.Contains(id));
        }

        public async Task<List<string>> GetUnmetPrerequisiteTitlesAsync(string userId, int lessonId)
        {
            var rows = await _context.LessonPrerequisites
                .Where(p => p.LessonId == lessonId)
                .Select(p => new { p.PrerequisiteLessonId, Title = p.PrerequisiteLesson!.Title })
                .ToListAsync();
            if (rows.Count == 0) return new List<string>();

            var passed = await _context.LessonProgress
                .Where(p => p.UserId == userId && p.FirstMasteryPassedDate.HasValue)
                .Select(p => p.LessonId)
                .ToListAsync();
            var unlocked = await _context.UserLessonUnlocks
                .Where(u => u.UserId == userId)
                .Select(u => u.LessonId)
                .ToListAsync();
            var satisfied = passed.Concat(unlocked).ToHashSet();
            return rows.Where(r => !satisfied.Contains(r.PrerequisiteLessonId))
                .Select(r => r.Title).ToList();
        }

        // Opens the first published lesson of a category by marking that lesson's
        // prerequisites as passed. The entry lesson itself stays unmastered, so the
        // learner still has to complete it before the next lesson opens.
        public async Task UnlockStageEntranceAsync(string userId, string categoryName)
        {
            var gateIds = await GetGateLessonIdsAsync(categoryName);
            if (gateIds.Count == 0) return;

            var existing = await _context.UserLessonUnlocks
                .Where(u => u.UserId == userId && gateIds.Contains(u.LessonId))
                .Select(u => u.LessonId)
                .ToListAsync();
            var missing = gateIds.Except(existing).ToList();
            if (missing.Count == 0) return;

            foreach (var lessonId in missing)
                _context.UserLessonUnlocks.Add(new UserLessonUnlock
                {
                    UserId = userId,
                    LessonId = lessonId,
                    UnlockedDate = DateTime.UtcNow
                });
            await _context.SaveChangesAsync();
        }

        // The gate lessons are the prerequisites of a stage's entry lesson, i.e. the
        // last lessons of the stage before it.
        private async Task<List<int>> GetGateLessonIdsAsync(string categoryName)
        {
            var entryId = await _context.Lessons
                .Where(l => l.IsPublished && l.Category!.Name == categoryName)
                .OrderBy(l => l.DisplayOrder).ThenBy(l => l.Id)
                .Select(l => (int?)l.Id)
                .FirstOrDefaultAsync();
            if (!entryId.HasValue) return new List<int>();

            return await _context.LessonPrerequisites
                .Where(p => p.LessonId == entryId.Value)
                .Select(p => p.PrerequisiteLessonId)
                .ToListAsync();
        }
    }
}
