using SmartBins.Core.Modelos.Comunicacion;

namespace SmartBins.Core.Servicios.Comunicacion;

/// <summary>
/// Orquesta el flujo de Preparado: bin escaneado → ubicación detectada →
/// confirmación. Mantiene la UI y el hardware fuera de la lógica de negocio.
/// </summary>
public sealed class PreparacionSmartBinsService : IDisposable
{
    private readonly MapeoSmartBinsService mapeo;
    private readonly IDetectorUbicacionBin detector;
    private bool desechado;

    public PreparacionSmartBinsService(
        MapeoSmartBinsService mapeo,
        IDetectorUbicacionBin detector)
    {
        this.mapeo = mapeo ?? throw new ArgumentNullException(nameof(mapeo));
        this.detector = detector ?? throw new ArgumentNullException(nameof(detector));
        detector.UbicacionDetectada += Detector_UbicacionDetectada;
        detector.UbicacionDesconectada += Detector_UbicacionDesconectada;
        detector.ErrorDetectandoUbicacion += Detector_ErrorDetectandoUbicacion;
    }

    public BinPendientePreparacion? BinPendiente { get; private set; }

    public event Action<BinPendientePreparacion>? BinEscaneado;

    public event Action<AsignacionSmartBin>? UbicacionAsignada;

    public event Action<AsignacionSmartBin>? BinPreparado;

    public event Action<AsignacionSmartBin>? UbicacionLiberada;

    public event Action<string>? ErrorPreparacion;

    public void EscanearBin(BinPendientePreparacion binPendiente)
    {
        ArgumentNullException.ThrowIfNull(binPendiente);

        if (string.IsNullOrWhiteSpace(binPendiente.BinId))
            throw new ArgumentException("Debe escanearse el código de barras del bin.", nameof(binPendiente));
        if (string.IsNullOrWhiteSpace(binPendiente.NumeroParte))
            throw new InvalidOperationException("Un bin sin número de parte no puede prepararse.");
        if (binPendiente.NumeroEstacion <= 0)
            throw new ArgumentOutOfRangeException(nameof(binPendiente), "La estación debe ser válida.");

        BinPendiente = new BinPendientePreparacion
        {
            Ensamble = binPendiente.Ensamble.Trim(),
            NumeroEstacion = binPendiente.NumeroEstacion,
            BinId = binPendiente.BinId.Trim(),
            NumeroParte = binPendiente.NumeroParte.Trim()
        };
        BinEscaneado?.Invoke(BinPendiente);
    }

    public AsignacionSmartBin ConfirmarPreparado(string binId)
    {
        AsignacionSmartBin asignacion = mapeo.MarcarPreparado(binId);
        BinPreparado?.Invoke(asignacion);
        return asignacion;
    }

    public void Dispose()
    {
        if (desechado)
            return;

        desechado = true;
        detector.UbicacionDetectada -= Detector_UbicacionDetectada;
        detector.UbicacionDesconectada -= Detector_UbicacionDesconectada;
        detector.ErrorDetectandoUbicacion -= Detector_ErrorDetectandoUbicacion;
        BinEscaneado = null;
        UbicacionAsignada = null;
        BinPreparado = null;
        UbicacionLiberada = null;
        ErrorPreparacion = null;
    }

    private void Detector_UbicacionDetectada(UbicacionFisicaSmartBin ubicacion)
    {
        if (desechado)
            return;

        BinPendientePreparacion? pendiente = BinPendiente;
        if (pendiente is null)
        {
            NotificarError("Se detectó un bin, pero no hay ningún código de barras pendiente de asociar.");
            return;
        }

        if (pendiente.NumeroEstacion != ubicacion.NumeroEstacion)
        {
            NotificarError(
                $"El bin {pendiente.BinId} pertenece a la estación {pendiente.NumeroEstacion}, " +
                $"pero se detectó en la estación {ubicacion.NumeroEstacion}.");
            return;
        }

        try
        {
            var asignacion = new AsignacionSmartBin
            {
                Ensamble = pendiente.Ensamble,
                BinId = pendiente.BinId,
                NumeroParte = pendiente.NumeroParte,
                NumeroEstacion = ubicacion.NumeroEstacion,
                IdDispositivo = ubicacion.IdDispositivo,
                Slot = ubicacion.Slot,
                Estado = EstadoPreparacionSmartBin.Detectado
            };

            mapeo.RegistrarAsignacion(asignacion);
            BinPendiente = null;
            UbicacionAsignada?.Invoke(mapeo.ObtenerAsignacionPorBin(asignacion.BinId)!);
        }
        catch (Exception ex)
        {
            NotificarError(ex.Message);
        }
    }

    private void Detector_UbicacionDesconectada(UbicacionFisicaSmartBin ubicacion)
    {
        if (desechado)
            return;

        AsignacionSmartBin? asignacion = mapeo.ObtenerAsignacion(ubicacion.IdDispositivo, ubicacion.Slot);
        if (asignacion is null)
            return;

        if (mapeo.LiberarUbicacion(ubicacion.IdDispositivo, ubicacion.Slot))
            UbicacionLiberada?.Invoke(asignacion);
    }

    private void Detector_ErrorDetectandoUbicacion(string error) => NotificarError(error);

    private void NotificarError(string error)
    {
        try
        {
            ErrorPreparacion?.Invoke(error);
        }
        catch
        {
            // El reporte visual de errores no debe romper el servicio.
        }
    }
}
