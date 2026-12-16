
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ConversationCopilot.Services;

public class OllamaService
{
    private readonly HttpClient _http;
    private readonly ILogger<OllamaService> _logger;

    private const string Model = "qwen3:4b-instruct";

    public OllamaService(
        HttpClient http,
        ILogger<OllamaService> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<List<string>> GetSuggestionsAsync(
        string latestTranscript,
        IEnumerable<string> goals,
        string conversationType,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(latestTranscript))
            return [];

        var goalsText = string.Join(
            "\n",
            goals.Select(g => "- " + g));

        var systemPrompt = """
            Du är ConversationCopilot, en diskret och intelligent
            assistent som hjälper användaren under ett pågående samtal.

            Ditt uppdrag:
            Analysera den senaste transkriptionen, samtalstypen
            och användarens mål.

            Regler:
            1. Ge aldrig fler än 3 förslag.
            2. Varje förslag ska vara kort, naturligt och artigt.
            3. Svara alltid på svenska.
            4. Hitta inte på fakta om användaren.
            5. Upprepa inte sådant som redan sagts.
            6. Ge inga förslag om situationen inte kräver det.
            7. Om inget användbart behöver sägas, returnera en tom lista.
            8. Välj EN typ av förslag per svar:
               - Antingen möjliga svar/repliker.
               - Eller relevanta frågor användaren kan ställa.
            9. Försök hjälpa användaren att nå sina mål utan att
               samtalet känns onaturligt eller aggressivt.

            Returnera ENDAST giltig JSON enligt formatet:
            {
                "suggestions": ["Förslag 1", "Förslag 2"]
            }
            """;

        var userPrompt = $"""
            SAMTALSTYP:
            {conversationType}

            ANVÄNDARENS MÅL:
            {goalsText}

            SENASTE TRANSKRIPTION:
            {latestTranscript}

            Analysera situationen och föreslå vad användaren
            lämpligen kan säga eller fråga just nu.
            """;

        var request = new
        {
            model = Model,
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
            },
            stream = false,
            think = false,
            keep_alive = "10m",
            format = new
            {
                type = "object",
                properties = new
                {
                    suggestions = new
                    {
                        type = "array",
                        items = new { type = "string" },
                        maxItems = 3
                    }
                },
                required = new[] { "suggestions" }
            },
            options = new
            {
                temperature = 0.2,
                num_predict = 160
            }
        };

        using var response = await _http.PostAsJsonAsync(
            "api/chat",
            request,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        var result = await response.Content
            .ReadFromJsonAsync<OllamaResponse>(
                cancellationToken: cancellationToken);

        var content = result?.Message?.Content;

        if (string.IsNullOrWhiteSpace(content))
            return [];

        using var document = JsonDocument.Parse(content);

        if (!document.RootElement.TryGetProperty(
                "suggestions", out var suggestions))
            return [];

        return suggestions
            .EnumerateArray()
            .Where(x => x.ValueKind == JsonValueKind.String)
            .Select(x => x.GetString()?.Trim() ?? "")
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Take(3)
            .ToList();
    }

    private sealed class OllamaResponse
    {
        [JsonPropertyName("message")]
        public OllamaMessage? Message { get; set; }
    }

    private sealed class OllamaMessage
    {
        [JsonPropertyName("content")]
        public string? Content { get; set; }
    }
}
