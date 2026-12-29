namespace SmartBins.Core.Modelos.Comunicacion;

/// <summary>
/// Describe los slots físicos disponibles en un controlador. La interfaz usa
/// esta configuración para dibujar los slots sin presuponer una cantidad fija.
/// </summary>
public sealed class ConfiguracionEstacionSmartBins
{
    public int NumeroEstacion { get; init; }

    public string IdDispositivo { get; init; } = string.Empty;

    public IReadOnlyList<int> Slots { get; init; } = Array.Empty<int>();

    public bool ContieneSlot(int slot) => Slots.Contains(slot);
}
