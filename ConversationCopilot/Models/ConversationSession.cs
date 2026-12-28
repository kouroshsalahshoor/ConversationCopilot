namespace ConversationCopilot.Models;

public class ConversationSession
{
    public string ConversationType { get; set; } = "Arbetsintervju";

    public string CustomType { get; set; } = "";

    public string UserRole { get; set; } = "Kandidat";

    public string UserBackground { get; set; } = "";

    public List<GoalItem> Goals { get; set; } = new();

    public List<string> TranscriptSegments { get; set; } = new();

    public List<string> CurrentSuggestions { get; set; } = new();

    public bool IsListening { get; set; }

    public DateTime StartedAt { get; set; } = DateTime.Now;
}

public class GoalItem
{
    public string Text { get; set; } = "";

    public bool IsCompleted { get; set; }
}