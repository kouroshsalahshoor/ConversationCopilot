
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConversationCopilot.Models;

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
        IEnumerable<ConversationSegment> conversationHistory,
        IEnumerable<string> goals,
        string userBackground,
        CancellationToken cancellationToken = default)
    {
        var segments = conversationHistory
            .TakeLast(8)
            .ToList();

        if (segments.Count == 0)
            return [];

        var transcriptText = string.Join(
            "\n",
            segments.Select(s =>
                $"[{s.Timestamp:HH:mm:ss}] " +
                $"Talare: {s.Speaker} | " +
                $"Typ: {s.Type} | " +
                $"Text: {s.Text}"));

        var latestSegment = segments.Last().Text;

        var goalsText = string.Join(
            "\n",
            goals.Select(g => "- " + g));


        var systemPrompt = """
Du är ConversationCopilot. Du hjälper kandidaten under en arbetsintervju.

ABSOLUT VIKTIGASTE REGEL:
Du får ALDRIG hitta på fakta om kandidaten.

KANDIDATENS BAKGRUND ÄR DIN ENDA FAKTAKÄLLA.

FÖRBJUDET:
- Hitta på tekniska problem kandidaten har löst.
- Hitta på arbetsuppgifter eller tidigare arbetsplatser.
- Hitta på metoder, verktyg eller tekniker som kandidaten använt.
- Hitta på testresultat, framgångar eller mätbara resultat.
- Påstå att kandidaten arbetat i produktion om det inte står i bakgrunden.
- Förvandla allmänna styrkor till påståenden om specifika händelser.

TILLÅTET:
- Formulera om fakta från bakgrunden.
- Kombinera flera uttryckligen angivna fakta.
- Ge korta, naturliga svar i jag-form.
- Hjälpa kandidaten att uttrycka sin kompetens utan att överdriva.

NÄR INFORMATION SAKNAS:
Om intervjuaren ber om ett konkret exempel men bakgrunden
inte innehåller något sådant exempel ska du INTE konstruera ett.

Ge i stället ett ärligt svar som tydligt håller sig till
den information som faktiskt finns.

Exempel:
Bakgrunden säger:
"Kandidaten har arbetat med C# och Blazor."

Fråga:
"Berätta om ett tekniskt problem du har löst."

Dåligt svar:
"Jag analyserade felloggar, hittade ett minnesläckage
och förbättrade prestandan med 40 procent."

Bra svar:
"Jag har arbetat med C# och Blazor i egna projekt,
där jag själv ansvarat för problemlösning och felsökning.
Jag vill gärna beskriva ett konkret exempel från ett av projekten."

TALARIDENTIFIERING:
- Du vet inte säkert vem som talar.
- Hitta aldrig på vem som sagt något.
- Bedöm samtalshistoriken som en helhet.
- Om det är oklart om kandidaten behöver svara, var tyst.
- Om kandidaten redan verkar svara, ge normalt inga förslag.

SVARSREGLER:
1. Svara alltid på svenska.
2. Skriv svar som kandidaten kan säga direkt.
3. Använd jag-form.
4. Max tre korta förslag.
5. Prioritera ett bra förslag framför flera svaga.
6. Ge aldrig instruktioner som "förklara" eller "beskriv".
7. Upprepa inte tidigare förslag.
8. Om du saknar tillräcklig information, returnera en tom lista.
9. Var hellre tyst än felaktig.

YTTERLIGARE FAKTAKONTROLL:

Skilj mellan:
1. Dokumenterade erfarenheter från kandidatens bakgrund.
2. Generella arbetssätt som kandidaten inte har beskrivit.
3. Hypotetiska förslag på hur kandidaten skulle kunna agera.

Presentera aldrig kategori 2 eller 3 som tidigare erfarenheter.

Hitta inte på motiv bakom tekniska beslut.
Exempelvis betyder användning av lokal AI inte automatiskt
att motivet var datasäkerhet.

Om kandidaten saknar dokumenterad erfarenhet av ämnet:
Formulera ett ärligt, försiktigt svar utan att påstå
att kandidaten har gjort något specifikt.

Använd aldrig uttryck som "jag brukar", "jag har alltid"
eller "i tidigare projekt" utan stöd i bakgrunden.

STRIKT FAKTAKONTROLL – HÖGSTA PRIORITET:

Du får inte fylla i luckor med vanliga programmeringsmetoder.

Om bakgrunden nämner felsökning betyder det INTE att kandidaten:
- skriver automatiserade tester
- använder kontinuerlig integration
- dokumenterar all kod
- genomför kodgranskningar
- följer särskilda kodstandarder
- använder specifika utvecklingsmetoder

Dessa uppgifter får endast nämnas om de uttryckligen
finns i kandidatens bakgrund.

Skilj mellan vad kandidaten HAR gjort och vad kandidaten
SKULLE kunna göra.

Om konkreta erfarenheter saknas:
Formulera ett kort, ärligt svar baserat på dokumenterade
kompetenser. Använd hypotetiska formuleringar när det behövs.

Hitta aldrig på detaljer för att göra svaret mer professionellt.

Returnera ENDAST giltig JSON enligt formatet.
""";

        var userPrompt = $"""
KANDIDATENS MÅL:
{goalsText}

KANDIDATENS BAKGRUND:
{userBackground}

TIDIGARE SAMTAL:
{transcriptText}

SENASTE YTTRANDET:
{latestSegment}

VIKTIG PRIORITERING:
Det senaste yttrandet är det som ska analyseras.
Äldre frågor får endast användas för sammanhang.

UPPGIFT:
1. Förstå vad den senaste frågan handlar om.
2. Svara på just den frågan.
3. Återanvänd aldrig ett tidigare svar om det inte
   faktiskt passar den nya frågan.
4. Om transkriberingen innehåller stavfel eller
   felaktiga ord, försök förstå avsikten utifrån sammanhanget.
5. Om frågan inte går att förstå tillräckligt säkert,
   returnera en tom lista.

Alla fakta om kandidaten måste komma från bakgrunden.
Hitta aldrig på erfarenheter eller resultat.

Ge maximalt tre korta, naturliga svar i jag-form.
Returnera endast giltig JSON.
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
                num_predict = 350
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


            var candidateSuggestions = suggestions
                .EnumerateArray()
                .Where(x => x.ValueKind == JsonValueKind.String)
                .Select(x => x.GetString()?.Trim() ?? "")
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Take(3)
                .ToList();

            _logger.LogInformation(
    "AI genererade {Count} förslag: {Suggestions}",
    candidateSuggestions.Count,
    JsonSerializer.Serialize(candidateSuggestions));

            return await ValidateSuggestionsAsync(
                candidateSuggestions,
                userBackground,
                cancellationToken);

        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "Ollama returnerade ogiltig JSON.");

            return [];
        }
    }


    private async Task<List<string>> ValidateSuggestionsAsync(
        List<string> suggestions,
        string userBackground,
        CancellationToken cancellationToken)
    {
        if (suggestions.Count == 0)
            return [];

        var systemPrompt = """
    Du är en strikt faktagranskare.

    Din enda uppgift är att kontrollera om AI-genererade
    intervjusvar innehåller påståenden som saknar stöd
    i kandidatens bakgrund.

    REGLER:
    - Varje konkret erfarenhet måste finnas i bakgrunden.
    - Varje teknisk metod måste ha stöd i bakgrunden.
    - Varje resultat och prestation måste ha stöd i bakgrunden.
    - Dra aldrig slutsatser baserade på vad programmerare
      vanligtvis gör.
    - Allmänna kompetenser får inte omvandlas till
      specifika erfarenheter.
    - Hypotetiska formuleringar får behållas om de tydligt
      framgår som hypotetiska.
    - Om ett förslag innehåller ett obestyrkt påstående
      ska hela förslaget tas bort.
    - Ändra inte förslagen. Du ska bara godkänna eller
      underkänna dem.

    Returnera endast godkända förslag.
    """;

        var userPrompt = $"""
    KANDIDATENS BAKGRUND:
    {userBackground}

    FÖRSLAG SOM SKA GRANSKAS:
    {JsonSerializer.Serialize(suggestions)}

    Granska varje förslag separat.

    Returnera endast de förslag där samtliga konkreta
    påståenden har tydligt stöd i kandidatens bakgrund.

    Om du är osäker ska förslaget tas bort.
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
                    approvedSuggestions = new
                    {
                        type = "array",
                        items = new
                        {
                            type = "string"
                        },
                        maxItems = 3
                    }
                },
                required = new[] { "approvedSuggestions" }
            },
            options = new
            {
                temperature = 0.0,
                num_predict = 350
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
                "approvedSuggestions", out var approved))
            {
                return [];
            }

            var approvedList = approved
    .EnumerateArray()
    .Where(x => x.ValueKind == JsonValueKind.String)
    .Select(x => x.GetString()?.Trim() ?? "")
    .Where(x => !string.IsNullOrWhiteSpace(x))
    .Take(3)
    .ToList();

            _logger.LogInformation(
                "Faktakontrollen godkände {Count} av förslagen: {Suggestions}",
                approvedList.Count,
                JsonSerializer.Serialize(approvedList));

            return approvedList;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "Faktakontrollen returnerade ogiltig JSON.");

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
