namespace NihongoAcademy.Services
{
    // One source of truth for what a reported level opens and where it points first.
    // Onboarding writes unlocks from this, the home page and the dashboard recommend from it.
    public static class LevelStartPlan
    {
        // Stages a level can open, in learning-path order. Hiragana is absent on purpose:
        // every learner practises it from lesson one.
        public static readonly string[] Stages = { "Katakana", "A1 Course", "Kanji", "A2 Course" };

        // The only level values the rest of the app understands. Anything else (legacy
        // rows such as "A1" or "JLPT N4") silently falls back to the very beginning.
        public static readonly string[] Levels =
        {
            "Absolute beginner", "Knows hiragana", "Conversational basics", "Intermediate or above"
        };

        public static bool IsKnownLevel(string? level) =>
            !string.IsNullOrWhiteSpace(level) && Levels.Contains(level);

        public static IReadOnlyList<string> EntranceStages(string? level) => level switch
        {
            "Knows hiragana" => new[] { "Katakana" },
            "Conversational basics" => new[] { "Katakana", "A1 Course", "Kanji" },
            "Intermediate or above" => Stages,
            _ => Array.Empty<string>()
        };

        // The module to point at first. A blank or unknown level means the very beginning.
        public static string PreferredCategory(string? level) => level switch
        {
            "Knows hiragana" => "Katakana",
            "Conversational basics" => "A1 Course",
            "Intermediate or above" => "A2 Course",
            _ => "Hiragana"
        };
    }
}
