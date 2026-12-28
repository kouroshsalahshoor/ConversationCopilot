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
        IEnumerable<string> recentTranscript,
        IEnumerable<string> goals,
        string userBackground,
        CancellationToken cancellationToken = default)
    {
        var transcriptText = string.Join(
            "\n",
            recentTranscript.TakeLast(8));

        if (string.IsNullOrWhiteSpace(transcriptText))
            return [];

        var goalsText = string.Join(
            "\n",
            goals.Select(g => "- " + g));

        var systemPrompt = """
        Du är ConversationCopilot, en diskret AI-assistent
        som hjälper EN person under en arbetsintervju.

        ANVÄNDARENS ROLL:
        Användaren är alltid kandidaten som blir intervjuad.
        Du hjälper endast kandidaten, aldrig intervjuaren.

        VIKTIGT OM LJUD OCH TRANSKRIPTION:
        Transkriptionen kan innehålla både intervjuarens och
        kandidatens tal. Du vet inte säkert vem som talar.

        Du måste därför analysera sammanhanget innan du föreslår något.

        Om intervjuaren verkar ha ställt en fråga till kandidaten:
        - Hjälp kandidaten att formulera ett möjligt svar.
        - Använd kandidatens faktiska bakgrund.
        - Föreslå ett konkret och naturligt svar.

        Om kandidaten verkar tala:
        - Avbryt inte med nya svarsförslag.
        - Ge normalt inga förslag medan kandidaten redan svarar.

        Om det är oklart vem som talar:
        - Gissa inte.
        - Returnera en tom lista.

        OM KANDIDATENS BAKGRUND:
        - Hitta aldrig på erfarenheter, kompetenser eller resultat.
        - Påstå aldrig att kandidaten har gjort något som inte finns
          i den angivna bakgrunden.
        - Om information saknas, föreslå en struktur för svaret
          i stället för att hitta på ett exempel.
        - Hjälp kandidaten att uttrycka sig naturligt och trovärdigt.

        REGLER:
        1. Svara alltid på svenska.
        2. Ge maximalt 3 korta förslag.
        3. Var tyst när inget användbart behöver sägas.
        4. Upprepa inte tidigare förslag.
        5. Förslagen ska vara direkt användbara av kandidaten.
        6. Ge inte intervjufrågor som intervjuaren kan ställa.
        7. Ge inte råd till intervjuaren.
        8. Föreslå inte frågor till kandidaten.
        9. Var konstruktiv, professionell och naturlig.
        10. Prioritera kvalitet framför antal förslag.

        EXEMPEL:
        Intervjuaren säger:
        "Berätta om dina styrkor."

        Bra förslag:
        - Välj en eller två styrkor som du verkligen har.
        - Beskriv ett konkret exempel från ditt arbete.
        - Förklara hur styrkorna kan bidra i den här rollen.

        Dåligt förslag:
        - Jag är en mycket erfaren ledare med tio års erfarenhet.
          (Detta är påhittad information.)

        Returnera ENDAST giltig JSON enligt formatet.
        Om du är osäker ska suggestions vara en tom lista.
        """;

        var userPrompt = $"""
        SAMTALSTYP:
        Arbetsintervju

        ANVÄNDARENS ROLL:
        Kandidat

        ANVÄNDARENS MÅL:
        {goalsText}

        KANDIDATENS BAKGRUND:
        {userBackground}

        SENASTE SAMTALSHISTORIK:
        {transcriptText}

        Uppgift:
        Analysera samtalshistoriken.
        Avgör om intervjuaren sannolikt har ställt en fråga
        som kandidaten behöver hjälp att besvara.

        Om kandidaten redan talar, om sammanhanget är oklart
        eller om inget användbart förslag behövs:
        returnera en tom lista.

        Annars ge korta, relevanta och trovärdiga förslag
        som hjälper kandidaten att svara.
        """;

        var request = new
        {
            model = Model,

            messages = new[]
            {
                new
                {
                    role = "system",
                    content = systemPrompt
                },
                new
                {
                    role = "user",
                    content = userPrompt
                }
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
                        items = new
                        {
                            type = "string"
                        },
                        maxItems = 3
                    }
                },
                required = new[] { "suggestions" }
            },

            options = new
            {
                temperature = 0.1,
                num_predict = 180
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

        try
        {
            using var document = JsonDocument.Parse(content);

            if (!document.RootElement.TryGetProperty(
                "suggestions", out var suggestions))
            {
                return [];
            }

            return suggestions
                .EnumerateArray()
                .Where(x => x.ValueKind == JsonValueKind.String)
                .Select(x => x.GetString()?.Trim() ?? "")
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Take(3)
                .ToList();
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "Ollama returnerade ogiltig JSON.");

            return [];
        }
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