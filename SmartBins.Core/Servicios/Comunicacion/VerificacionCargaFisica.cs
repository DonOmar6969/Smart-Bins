namespace SmartBins.Core.Servicios.Comunicacion;

public sealed record MaterialPlanificado(string NumeroParte, int Slot);
public sealed record BinVerificado(string Codigo, string NumeroParte, int Slot);

/// <summary>Estado temporal para vincular un bin escaneado con un material planificado.</summary>
public sealed class VerificacionCargaFisica
{
    private readonly Dictionary<int, MaterialPlanificado> plan;
    private readonly Dictionary<int, BinVerificado> verificados = new();
    public MaterialPlanificado? MaterialSeleccionado { get; private set; }
    public string? BinPendiente { get; private set; }
    public int Total => plan.Count;
    public int TotalVerificados => verificados.Count;
    public bool Completa => plan.Count > 0 && verificados.Count == plan.Count;

    public VerificacionCargaFisica(IEnumerable<MaterialPlanificado> materiales)
    {
        var lista = materiales.ToList();
        if (lista.Count == 0 || lista.Any(m => string.IsNullOrWhiteSpace(m.NumeroParte) || m.Slot < 1) || lista.Select(m => m.Slot).Distinct().Count() != lista.Count)
            throw new ArgumentException("El plan debe contener materiales y slots válidos, sin slots duplicados.");
        plan = lista.ToDictionary(m => m.Slot);
    }

    public MaterialPlanificado SeleccionarSlot(int slot)
    {
        if (BinPendiente != null) throw new InvalidOperationException("Hay un bin pendiente de colocar.");
        if (!plan.TryGetValue(slot, out var material)) throw new InvalidOperationException("El slot no tiene material asignado.");
        if (verificados.ContainsKey(slot)) throw new InvalidOperationException("Este slot ya fue verificado.");
        return MaterialSeleccionado = material;
    }

    public void Escanear(string codigo)
    {
        if (MaterialSeleccionado == null) throw new InvalidOperationException("Selecciona primero el material o su slot.");
        if (BinPendiente != null) throw new InvalidOperationException("Hay un bin pendiente de colocar.");
        if (string.IsNullOrWhiteSpace(codigo)) throw new InvalidOperationException("Escanea un código de bin válido.");
        if (verificados.Values.Any(b => string.Equals(b.Codigo, codigo.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Este bin ya fue utilizado en esta carga.");
        BinPendiente = codigo.Trim();
    }

    public void DetectarColocacion(int slot)
    {
        if (MaterialSeleccionado == null || BinPendiente == null) throw new InvalidOperationException("Selecciona un material y escanea un bin antes de colocarlo.");
        if (slot != MaterialSeleccionado.Slot) throw new InvalidOperationException($"Slot incorrecto: se esperaba el slot {MaterialSeleccionado.Slot}.");
        verificados[slot] = new BinVerificado(BinPendiente, MaterialSeleccionado.NumeroParte, slot);
        BinPendiente = null; MaterialSeleccionado = null;
    }

    public BinVerificado? ObtenerVerificado(int slot) => verificados.GetValueOrDefault(slot);
    public void CancelarPendiente() { BinPendiente = null; MaterialSeleccionado = null; }
}
