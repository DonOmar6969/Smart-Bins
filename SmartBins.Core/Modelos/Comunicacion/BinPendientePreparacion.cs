namespace SmartBins.Core.Modelos.Comunicacion;

/// <summary>
/// Identifica el bin escaneado que espera una detección física de slot.
/// </summary>
public sealed class BinPendientePreparacion
{
    public string Ensamble { get; init; } = string.Empty;

    public int NumeroEstacion { get; init; }

    public string BinId { get; init; } = string.Empty;

    public string NumeroParte { get; init; } = string.Empty;
}
