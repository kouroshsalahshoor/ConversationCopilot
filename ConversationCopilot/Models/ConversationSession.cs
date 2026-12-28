
namespace ConversationCopilot.Models;

public class ConversationSession
{
    public string ConversationType { get; set; } = "Arbetsintervju";

    public string CustomType { get; set; } = "";

    public string UserRole { get; set; } = "Kandidat";

    public string UserBackground { get; set; } = "";

    public List<GoalItem> Goals { get; set; } = new();

    // Senaste transkriptionen visas först i gränssnittet.
    public List<string> TranscriptSegments { get; set; } = new();

    // Strukturerad historik för samtalsförståelse.
    public List<ConversationSegment> ConversationHistory { get; set; } = new();

    public List<string> CurrentSuggestions { get; set; } = new();

    // AI:ns svarstid i sekunder för varje förslag.
    public double? SuggestionResponseTimeSeconds { get; set; }

    public bool IsListening { get; set; }

    public DateTime StartedAt { get; set; } = DateTime.Now;
}

public class ConversationSegment
{
    public string Text { get; set; } = "";

    public DateTime Timestamp { get; set; } = DateTime.Now;

    public SpeakerType Speaker { get; set; } = SpeakerType.Unknown;

    public SegmentType Type { get; set; } = SegmentType.Unknown;

    public bool IsAnalyzed { get; set; }
}

public enum SpeakerType
{
    Unknown,
    Interviewer,
    Candidate
}

public enum SegmentType
{
    Unknown,
    Question,
    Answer,
    Other
}

public class GoalItem
{
    public string Text { get; set; } = "";

    public bool IsCompleted { get; set; }
}
