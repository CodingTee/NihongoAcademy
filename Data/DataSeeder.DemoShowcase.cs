using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NihongoAcademy.Models;

namespace NihongoAcademy.Data
{
    public static partial class DataSeeder
    {
        /// <summary>
        /// Builds a showcase profile for demo@nihongoacademy.com. It only writes source
        /// data (XP logs, attempts, posts, likes, flashcard reviews). XP totals, badges,
        /// streaks and the capstone are then computed by the real services at page time,
        /// so nothing here fakes a derived value. Safe to run repeatedly.
        /// </summary>
        internal static async Task SeedDemoShowcaseDataAsync(
            UserManager<IdentityUser> userManager, ApplicationDbContext context)
        {
            var demo = await userManager.FindByEmailAsync("demo@nihongoacademy.com");
            if (demo == null) return;
            var userId = demo.Id;
            var now = DateTime.UtcNow;

            await EnsureXpHistoryAsync(context, userId, now);
            await EnsureQuizAttemptsAsync(context, userId, now);
            await EnsureFlashcardStreakAsync(context, userId, now);
            await EnsureCommunityActivityAsync(context, userManager, userId, now);
            await EnsureA1CapstoneAsync(context, userId, now);
            await EnsureDemoUnlocksAsync(context, userId, now);

            await context.SaveChangesAsync();
        }

        // Demo learner starts at every stage's first lesson. Unlock rows point at
        // the prerequisite of each entry lesson, so no lesson is marked mastered
        // and the showcase can enter each module while certificates still come
        // from real progress.
        private static async Task EnsureDemoUnlocksAsync(
            ApplicationDbContext context, string userId, DateTime now)
        {
            var stageNames = new[] { "Katakana", "A1 Course", "Kanji", "A2 Course" };
            var entries = await context.Lessons
                .Where(l => l.IsPublished && stageNames.Contains(l.Category!.Name))
                .OrderBy(l => l.DisplayOrder).ThenBy(l => l.Id)
                .ToListAsync();
            var entryIds = entries.GroupBy(l => l.CategoryId).Select(g => g.First().Id).ToList();
            var gateIds = await context.LessonPrerequisites
                .Where(p => entryIds.Contains(p.LessonId))
                .Select(p => p.PrerequisiteLessonId)
                .Distinct()
                .ToListAsync();

            foreach (var gateId in gateIds)
            {
                if (!await context.UserLessonUnlocks.AnyAsync(u => u.UserId == userId && u.LessonId == gateId))
                {
                    context.UserLessonUnlocks.Add(new UserLessonUnlock
                    {
                        UserId = userId,
                        LessonId = gateId,
                        UnlockedDate = now
                    });
                }
            }
        }

        private static async Task EnsureXpHistoryAsync(
            ApplicationDbContext context, string userId, DateTime now)
        {
            if (await context.UserXpLogs.AnyAsync(log => log.UserId == userId)) return;

            var weekStart = now.Date.AddDays(-6);
            var entries = new (int Day, int Amount, string Source, string Description)[]
            {
                (0, 60, "lesson", "Completed Hiragana foundations"),
                (0, 40, "practice", "Mastery check passed"),
                (1, 75, "lesson", "Completed Katakana basics"),
                (2, 55, "quiz", "Vocabulary quiz score 92%"),
                (3, 70, "lesson", "A1 lesson mastered"),
                (4, 85, "practice", "Sentence builder drill"),
                (5, 90, "reading", "Graded reading mastered"),
                (6, 80, "quiz", "A1 can-do assessment 90%")
            };
            foreach (var (day, amount, source, description) in entries)
            {
                context.UserXpLogs.Add(new UserXpLog
                {
                    UserId = userId,
                    Amount = amount,
                    Source = source,
                    Description = description,
                    EarnedAt = weekStart.AddDays(day).AddHours(9)
                });
            }

            var total = entries.Sum(entry => entry.Amount);
            var profile = await context.UserProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            if (profile == null)
            {
                context.UserProfiles.Add(new UserProfile
                {
                    UserId = userId,
                    TotalXp = total,
                    CurrentLevel = "Conversational basics",
                    LearningGoal = "Everyday conversation",
                    AgeGroup = "18-24",
                    CreatedDate = now.AddDays(-30),
                    StartingPointLevel = "Conversational basics",
                    StartingPointSetDate = now.AddDays(-30)
                });
            }
            else
            {
                profile.TotalXp += total;
            }
        }

        private static async Task EnsureQuizAttemptsAsync(
            ApplicationDbContext context, string userId, DateTime now)
        {
            if (await context.QuizAttempts.AnyAsync(attempt => attempt.UserId == userId)) return;

            var quizzes = await context.Quizzes.OrderBy(quiz => quiz.Id).ToListAsync();
            var scores = new[] { 92, 88, 95 };
            for (var i = 0; i < scores.Length && i < quizzes.Count; i++)
            {
                var quiz = quizzes[i];
                context.QuizAttempts.Add(new QuizAttempt
                {
                    UserId = userId,
                    QuizId = quiz.Id,
                    TotalQuestions = 20,
                    CorrectAnswers = (int)Math.Round(20 * scores[i] / 100d),
                    ScorePercentage = scores[i],
                    IsPassed = true,
                    TimeTakenSeconds = 240 + i * 30,
                    AttemptDate = now.AddDays(-6 + i * 2).AddHours(10)
                });
            }
        }

        private static async Task EnsureFlashcardStreakAsync(
            ApplicationDbContext context, string userId, DateTime now)
        {
            // Seven distinct review days feed both the dashboard streak and Week Warrior.
            if (await context.FlashcardProgress.AnyAsync(progress => progress.UserId == userId)) return;
            var vocabularyIds = await context.Vocabulary.OrderBy(v => v.Id).Take(7)
                .Select(v => v.Id).ToListAsync();
            for (var i = 0; i < vocabularyIds.Count; i++)
            {
                context.FlashcardProgress.Add(new FlashcardProgress
                {
                    UserId = userId,
                    VocabularyId = vocabularyIds[i],
                    State = 3,
                    EaseFactor = 2.5,
                    Repetitions = 3,
                    IntervalDays = 4,
                    NextReview = now.AddDays(4),
                    LastReview = now.AddDays(-6 + i).AddHours(8),
                    CreatedDate = now.AddDays(-14)
                });
            }
        }

        private static async Task EnsureCommunityActivityAsync(
            ApplicationDbContext context, UserManager<IdentityUser> userManager,
            string userId, DateTime now)
        {
            var post = await context.CommunityPosts
                .FirstOrDefaultAsync(p => p.UserId == userId);
            if (post == null)
            {
                post = new CommunityPost
                {
                    UserId = userId,
                    Title = "My first 30 days with NihongoAcademy",
                    Content = "I finished the kana basics and started A1 this week. " +
                              "The sentence builder really helped me understand particle order. " +
                              "Next goal is the A1 can-do assessment!",
                    Category = CommunityCategory.Study,
                    FeedbackWanted = false,
                    CreatedDate = now.AddDays(-3).AddHours(11)
                };
                context.CommunityPosts.Add(post);
                await context.SaveChangesAsync();
            }

            var existingLikers = await context.CommunityLikes
                .Where(like => like.PostId == post.Id)
                .Select(like => like.UserId)
                .ToListAsync();
            var needed = 5 - existingLikers.Count;
            if (needed <= 0) return;

            var candidates = await userManager.Users
                .Where(user => user.Id != userId && !existingLikers.Contains(user.Id) && user.Email != null)
                .OrderBy(user => user.Id)
                .Take(needed)
                .ToListAsync();

            // A fresh install may only have the seed accounts. Add dedicated likers so
            // Heart Magnet can unlock without depending on opt-in community seeding.
            for (var i = 0; candidates.Count < needed; i++)
            {
                var email = $"showcase.peer{i + 1}@nihongoacademy.com";
                var existing = await userManager.FindByEmailAsync(email);
                if (existing == null)
                {
                    existing = new IdentityUser
                    {
                        UserName = email,
                        Email = email,
                        EmailConfirmed = true
                    };
                    var result = await userManager.CreateAsync(existing, "Showcase@123");
                    if (!result.Succeeded) break;
                }
                candidates.Add(existing);
            }

            foreach (var liker in candidates)
            {
                context.CommunityLikes.Add(new CommunityLike
                {
                    PostId = post.Id,
                    UserId = liker.Id,
                    CreatedDate = now.AddDays(-2).AddHours(12)
                });
            }
        }

        private static async Task EnsureA1CapstoneAsync(
            ApplicationDbContext context, string userId, DateTime now)
        {
            var a1LessonIds = await context.Lessons
                .Where(lesson => lesson.IsPublished &&
                                 lesson.Category!.Name == "A1 Course" &&
                                 lesson.Title.StartsWith("A1:"))
                .Select(lesson => lesson.Id)
                .ToListAsync();
            var stableIds = await context.LessonProgress
                .Where(progress => progress.UserId == userId && progress.StableMasteryDate != null)
                .Select(progress => progress.LessonId)
                .ToListAsync();
            var stableSet = stableIds.ToHashSet();

            foreach (var lessonId in a1LessonIds.Where(id => !stableSet.Contains(id)))
            {
                context.LessonProgress.Add(new LessonProgress
                {
                    UserId = userId,
                    LessonId = lessonId,
                    IsCompleted = true,
                    CompletionPercentage = 100,
                    StartedDate = now.AddDays(-13),
                    FirstMasteryPassedDate = now.AddDays(-11),
                    MasteryReviewDueDate = now.AddDays(-10),
                    CompletedDate = now.AddDays(-9),
                    StableMasteryDate = now.AddDays(-9),
                    IsAdminSimulated = true
                });
            }

            var finalQuiz = await context.Quizzes
                .FirstOrDefaultAsync(quiz => quiz.Title == "A1 Final Can-do Assessment");
            if (finalQuiz != null &&
                !await context.QuizAttempts.AnyAsync(a => a.UserId == userId && a.QuizId == finalQuiz.Id))
            {
                context.QuizAttempts.Add(new QuizAttempt
                {
                    UserId = userId,
                    QuizId = finalQuiz.Id,
                    TotalQuestions = 20,
                    CorrectAnswers = 18,
                    ScorePercentage = 90,
                    IsPassed = true,
                    TimeTakenSeconds = 300,
                    AttemptDate = now.AddDays(-5).AddHours(10)
                });
            }

            await EnsureListeningMasteryAsync(context, userId, now);
            await EnsureReadingMasteryAsync(context, userId, now);
            await EnsureOutputMasteryAsync(context, userId, now);
        }

        private static async Task EnsureListeningMasteryAsync(
            ApplicationDbContext context, string userId, DateTime now)
        {
            var tasks = await context.ListeningTasks.Where(task => task.Level == "A1")
                .Include(task => task.Questions).OrderBy(task => task.Id).Take(2).ToListAsync();
            foreach (var task in tasks)
            {
                var questionIds = task.Questions.Select(q => q.Id).Distinct().ToList();
                if (questionIds.Count == 0) continue;
                if (await context.ListeningAttempts.AnyAsync(a => a.UserId == userId && a.ListeningTaskId == task.Id)) continue;

                // Two correct rounds on two dates, alternating playback modes.
                for (var day = 0; day < 2; day++)
                {
                    var mode = day == 0 ? "slow" : "natural";
                    foreach (var questionId in questionIds)
                    {
                        context.ListeningAttempts.Add(new ListeningAttempt
                        {
                            UserId = userId,
                            ListeningTaskId = task.Id,
                            ListeningQuestionId = questionId,
                            Answer = "a",
                            PlaybackMode = mode,
                            IsCorrect = true,
                            AttemptedAt = now.AddDays(-4 + day).AddHours(10)
                        });
                    }
                }
            }
        }

        private static async Task EnsureReadingMasteryAsync(
            ApplicationDbContext context, string userId, DateTime now)
        {
            var passages = await context.ReadingPassages.Where(p => p.Level == "A1")
                .Include(p => p.Questions).OrderBy(p => p.Id).Take(2).ToListAsync();
            foreach (var passage in passages)
            {
                var questionIds = passage.Questions.Select(q => q.Id).Distinct().ToList();
                if (questionIds.Count == 0) continue;
                if (await context.ReadingAttempts.AnyAsync(a => a.UserId == userId && a.ReadingPassageId == passage.Id)) continue;

                for (var day = 0; day < 2; day++)
                {
                    foreach (var questionId in questionIds)
                    {
                        context.ReadingAttempts.Add(new ReadingAttempt
                        {
                            UserId = userId,
                            ReadingPassageId = passage.Id,
                            ReadingQuestionId = questionId,
                            Answer = "a",
                            IsCorrect = true,
                            AttemptedAt = now.AddDays(-3 + day).AddHours(11)
                        });
                    }
                }
            }
        }

        private static async Task EnsureOutputMasteryAsync(
            ApplicationDbContext context, string userId, DateTime now)
        {
            var writingTasks = await context.WritingTasks.Where(task => task.Level == "A1")
                .OrderBy(task => task.Id).Take(2).ToListAsync();
            foreach (var task in writingTasks)
            {
                if (await context.WritingSubmissions.AnyAsync(s => s.UserId == userId && s.WritingTaskId == task.Id)) continue;
                for (var day = 0; day < 2; day++)
                {
                    context.WritingSubmissions.Add(new WritingSubmission
                    {
                        UserId = userId,
                        WritingTaskId = task.Id,
                        Content = "私は毎日日本語を勉強しています。今日は買い物をしました。",
                        Score = 88 + day * 2,
                        IsPassing = true,
                        FeedbackJson = null,
                        SubmittedAt = now.AddDays(-3 + day).AddHours(12)
                    });
                }
            }

            var speakingTasks = await context.SpeakingTasks.Where(task => task.Level == "A1")
                .OrderBy(task => task.Id).Take(2).ToListAsync();
            foreach (var task in speakingTasks)
            {
                if (await context.SpeakingAttempts.AnyAsync(a => a.UserId == userId && a.SpeakingTaskId == task.Id)) continue;
                for (var day = 0; day < 2; day++)
                {
                    context.SpeakingAttempts.Add(new SpeakingAttempt
                    {
                        UserId = userId,
                        SpeakingTaskId = task.Id,
                        Transcript = "すみません、これはいくらですか。",
                        InputMode = "typed",
                        Score = 86 + day * 2,
                        IsPassing = true,
                        FeedbackJson = null,
                        AttemptedAt = now.AddDays(-3 + day).AddHours(13)
                    });
                }
            }
        }
    }
}
