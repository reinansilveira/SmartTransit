namespace SmartTransit.Application.Tracking;

public sealed class TrackingOptions
{
    public const string Section = "Tracking";

    /// <summary>Posições aguardando gravação. Cheio, a API responde 503 (backpressure).</summary>
    public int QueueCapacity { get; set; } = 100_000;

    /// <summary>Máximo de posições gravadas de uma vez no banco.</summary>
    public int BatchSize { get; set; } = 1_000;

    /// <summary>Tempo máximo que uma posição espera na fila antes de o lote ser gravado.</summary>
    public TimeSpan FlushInterval { get; set; } = TimeSpan.FromMilliseconds(250);

    /// <summary>Posição mais velha que isso não aparece como "ao vivo" nem entra na previsão de chegada.</summary>
    public TimeSpan LivePositionMaxAge { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Janela usada para calcular a velocidade média da linha.</summary>
    public TimeSpan AverageSpeedWindow { get; set; } = TimeSpan.FromMinutes(15);
}
