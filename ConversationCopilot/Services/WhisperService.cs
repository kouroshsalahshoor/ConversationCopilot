using Whisper.net;

namespace ConversationCopilot.Services;

public class WhisperService : IAsyncDisposable
{
    private WhisperProcessor? _processor;
    private readonly string _modelPath;
    private readonly ILogger<WhisperService> _logger;

    public WhisperService(IWebHostEnvironment env, ILogger<WhisperService> logger)
    {
        _modelPath = Path.Combine(env.ContentRootPath, "WhisperModels", "ggml-base-q8_0.bin");
        //_modelPath = Path.Combine(env.ContentRootPath, "WhisperModels", "ggml-small-q8_0.bin");
        _logger = logger;
    }

    public async Task InitializeAsync()
    {
        if (_processor != null) return;

        if (!File.Exists(_modelPath))
        {
            throw new FileNotFoundException(
                $"Whisper-modellen saknas. Lägg ggml-small-q8_0.bin i mappen WhisperModels/. Sökväg: {_modelPath}");
        }

        var factory = WhisperFactory.FromPath(_modelPath);

        _processor = factory.CreateBuilder()
            .WithLanguage("sv")
            .WithThreads(4)               // bra för de flesta i7
            .Build();

        _logger.LogInformation("Whisper initialiserad med ggml-base-q8_0");
        //_logger.LogInformation("Whisper initialiserad med ggml-small-q8_0");
    }

    public async Task<string> TranscribeAsync(Stream audioStream)
    {
        if (_processor is null)
            await InitializeAsync();

        var sb = new System.Text.StringBuilder();

        await foreach (var segment in _processor!.ProcessAsync(audioStream))
        {
            sb.Append(segment.Text);
        }

        return sb.ToString().Trim();
    }

    public async ValueTask DisposeAsync()
    {
        if (_processor is not null)
        {
            await _processor.DisposeAsync();
            _processor = null;
        }
    }
}