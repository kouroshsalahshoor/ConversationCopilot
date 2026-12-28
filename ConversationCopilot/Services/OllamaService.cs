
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
        string userRole,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(latestTranscript))
            return [];

        var goalsText = string.Join(
            "\n",
            goals.Select(g => "- " + g));


        var systemPrompt = """
    Du är ConversationCopilot. Du hjälper ENDAST användaren.

    ABSOLUT REGEL:
    Alla förslag måste vara formulerade ur användarens perspektiv.
    Du får aldrig ge råd, repliker eller frågor som motparten
    kan använda.

    Användarens roll avgör vem du hjälper.
    Motpartens yttranden är endast information som du ska analysera.

    Exempel:
    Om användaren är kandidaten i en arbetsintervju:
    - Föreslå möjliga svar som kandidaten själv kan ge.
    - Föreslå frågor som kandidaten själv kan ställa.
    - Föreslå aldrig intervjufrågor.
    - Föreslå aldrig hur intervjuaren ska agera eller svara.

    Om användaren är intervjuaren:
    - Föreslå frågor som intervjuaren själv kan ställa.
    - Föreslå uppföljningar och relevanta kommentarer.
    - Föreslå aldrig vad kandidaten ska svara.

    Regler:
    1. Ge maximalt 3 korta och naturliga förslag.
    2. Svara alltid på svenska.
    3. Hitta inte på fakta.
    4. Upprepa inte sådant som redan sagts.
    5. Var tyst om inget användbart behöver sägas.
    6. Välj antingen möjliga repliker ELLER frågor i samma svar.
    7. Var konstruktiv och professionell.
    8. Om du är osäker på vad användaren själv kan säga eller fråga,
       returnera en tom lista.
    9. Varje förslag ska kunna användas direkt av användaren.

    Returnera ENDAST giltig JSON:
    {
        "suggestions": []
    }
    """;


        var userPrompt = $"""
    SAMTALSTYP:
    {conversationType}

    ANVÄNDARENS ROLL:
    {userRole}

    ANVÄNDARENS MÅL:
    {goalsText}

    SENASTE TRANSKRIPTION:
    {latestTranscript}

    Analysera situationen ur användarens perspektiv.
    Föreslå vad användaren själv lämpligen kan säga eller fråga just nu.
    Hjälp inte motparten.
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
