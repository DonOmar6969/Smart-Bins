using System.ComponentModel;
using System.Runtime.CompilerServices;
using SmartBins.Core.Modelos.Comunicacion;

namespace SmartBins.Preparacion.Modelos;

public sealed class EnsambleOpcion
{
    public string Nombre { get; init; } = string.Empty;
    public string NumeroParte { get; init; } = string.Empty;
    public string UnidadTrabajo { get; init; } = string.Empty;
    public int NumeroEstaciones { get; init; }
    public string Descripcion => string.IsNullOrWhiteSpace(NumeroParte)
        ? Nombre
        : $"{Nombre}  ·  {NumeroParte}";
}

/// <summary>
/// Una necesidad de material dentro del plan. El bin se llena al escanearlo,
/// porque su identidad no depende de la posición propuesta anteriormente.
/// </summary>
public sealed class ElementoPreparacion : INotifyPropertyChanged
{
    private string bin = string.Empty;
    private string idDispositivo = string.Empty;
    private int? slot;
    private string estado = "PENDIENTE";
    private bool confirmado;

    public int Estacion { get; init; }
    public int Orden { get; init; }
    public string Componente { get; init; } = string.Empty;
    public string NumeroParte { get; init; } = string.Empty;
    public string FotoRuta { get; init; } = string.Empty;
    public int Cantidad { get; init; }

    public string Bin
    {
        get => bin;
        set
        {
            if (bin == value) return;
            bin = value;
            NotificarCambio();
            NotificarCambio(nameof(BinTexto));
        }
    }

    public string IdDispositivo
    {
        get => idDispositivo;
        set
        {
            if (idDispositivo == value) return;
            idDispositivo = value;
            NotificarCambio();
            NotificarCambio(nameof(UbicacionTexto));
        }
    }

    public int? Slot
    {
        get => slot;
        set
        {
            if (slot == value) return;
            slot = value;
            NotificarCambio();
            NotificarCambio(nameof(UbicacionTexto));
        }
    }

    public string Estado
    {
        get => estado;
        set
        {
            if (estado == value) return;
            estado = value;
            NotificarCambio();
            NotificarCambio(nameof(EstadoDescripcion));
        }
    }

    public bool Confirmado
    {
        get => confirmado;
        set
        {
            if (confirmado == value) return;
            confirmado = value;
            NotificarCambio();
        }
    }

    public string Titulo => string.IsNullOrWhiteSpace(Bin) ? "BIN POR ESCANEAR" : Bin;
    public string Detalle => $"{Componente}  ·  PN {NumeroParte}";
    public string CantidadTexto => $"Cantidad: {Cantidad}";
    public string BinTexto => string.IsNullOrWhiteSpace(Bin) ? "Sin bin asignado" : Bin;
    public string UbicacionTexto => Slot.HasValue
        ? $"{IdDispositivo} · Slot {Slot}"
        : "Esperando detección física";
    public string EstadoDescripcion => Estado switch
    {
        "DETECTADO" => "Conexión detectada; falta confirmar",
        "PREPARADO" => "Listo para Producción",
        _ => "Seleccione este material y escanee el bin"
    };

    public void AplicarAsignacion(AsignacionSmartBin asignacion)
    {
        Bin = asignacion.BinId;
        IdDispositivo = asignacion.IdDispositivo;
        Slot = asignacion.Slot;
        Estado = asignacion.Estado == EstadoPreparacionSmartBin.Preparado ? "PREPARADO" : "DETECTADO";
        Confirmado = asignacion.Estado == EstadoPreparacionSmartBin.Preparado;
        NotificarCambio(nameof(Titulo));
    }

    public void LiberarUbicacion()
    {
        IdDispositivo = string.Empty;
        Slot = null;
        Estado = "PENDIENTE";
        Confirmado = false;
        NotificarCambio(nameof(Titulo));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void NotificarCambio([CallerMemberName] string? nombre = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nombre));
}

/// <summary>
/// Estado visual de un slot generado desde ConfiguracionEstacionSmartBins.
/// </summary>
public sealed class SlotPreparacionVisual : INotifyPropertyChanged
{
    private string bin = string.Empty;
    private string numeroParte = string.Empty;
    private string estado = "DISPONIBLE";

    public int NumeroEstacion { get; init; }
    public string IdDispositivo { get; init; } = string.Empty;
    public int Slot { get; init; }

    public string Bin
    {
        get => bin;
        private set { bin = value; NotificarCambio(); NotificarCambio(nameof(BinTexto)); }
    }

    public string NumeroParte
    {
        get => numeroParte;
        private set { numeroParte = value; NotificarCambio(); NotificarCambio(nameof(ParteTexto)); }
    }

    public string Estado
    {
        get => estado;
        private set { estado = value; NotificarCambio(); }
    }

    public string Titulo => $"SLOT {Slot}";
    public string BinTexto => string.IsNullOrWhiteSpace(Bin) ? "Disponible" : Bin;
    public string ParteTexto => string.IsNullOrWhiteSpace(NumeroParte) ? "Sin material asignado" : $"PN {NumeroParte}";
    public bool EstaDisponible => Estado == "DISPONIBLE";

    public void AplicarAsignacion(AsignacionSmartBin asignacion)
    {
        Bin = asignacion.BinId;
        NumeroParte = asignacion.NumeroParte;
        Estado = asignacion.Estado == EstadoPreparacionSmartBin.Preparado ? "PREPARADO" : "DETECTADO";
        NotificarCambio(nameof(EstaDisponible));
    }

    public void Liberar()
    {
        Bin = string.Empty;
        NumeroParte = string.Empty;
        Estado = "DISPONIBLE";
        NotificarCambio(nameof(EstaDisponible));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void NotificarCambio([CallerMemberName] string? nombre = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nombre));
}
