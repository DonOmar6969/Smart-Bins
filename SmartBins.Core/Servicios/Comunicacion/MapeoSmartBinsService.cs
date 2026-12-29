using SmartBins.Core.Modelos.Comunicacion;

namespace SmartBins.Core.Servicios.Comunicacion;

/// <summary>
/// Fuente de verdad para la relación temporal bin ↔ estación ↔ controlador ↔ slot.
/// No contiene detalles de WPF, serial, MQTT ni del tipo físico de workstation.
/// </summary>
public sealed class MapeoSmartBinsService
{
    private readonly object sincronizacion = new();
    private readonly IAlmacenAsignacionesSmartBins almacen;
    private readonly List<AsignacionSmartBin> asignaciones;
    // Un mismo ESP32 puede exponer slots para más de una estación lógica. Por
    // ello la configuración se conserva por estación y slot, no sólo por id.
    private readonly List<ConfiguracionEstacionSmartBins> configuraciones = new();

    public MapeoSmartBinsService(
        IAlmacenAsignacionesSmartBins? almacen = null,
        IEnumerable<ConfiguracionEstacionSmartBins>? configuracionesIniciales = null)
    {
        this.almacen = almacen ?? new AlmacenAsignacionesSmartBinsEnMemoria();
        asignaciones = this.almacen.Cargar().Select(Copiar).ToList();

        if (configuracionesIniciales is null)
            return;

        foreach (ConfiguracionEstacionSmartBins configuracion in configuracionesIniciales)
            ConfigurarEstacion(configuracion);
    }

    /// <summary>
    /// Da de alta o actualiza los slots válidos de un controlador. Las estaciones
    /// fijas y móviles usan exactamente el mismo modelo.
    /// </summary>
    public void ConfigurarEstacion(ConfiguracionEstacionSmartBins configuracion)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        ValidarConfiguracion(configuracion);

        ConfiguracionEstacionSmartBins normalizada = Normalizar(configuracion);

        lock (sincronizacion)
        {
            int indiceExistente = configuraciones.FindIndex(x =>
                x.NumeroEstacion == normalizada.NumeroEstacion &&
                string.Equals(x.IdDispositivo, normalizada.IdDispositivo, StringComparison.OrdinalIgnoreCase));
            ConfiguracionEstacionSmartBins? existente = indiceExistente >= 0
                ? configuraciones[indiceExistente]
                : null;

            if (indiceExistente >= 0)
                configuraciones.RemoveAt(indiceExistente);

            try
            {
                ValidarSlotsNoSuperpuestos(normalizada);
                configuraciones.Add(normalizada);
            }
            catch
            {
                if (existente is not null)
                    configuraciones.Insert(indiceExistente, existente);

                throw;
            }
        }
    }

    /// <summary>
    /// Configura el controlador principal de una estación. Es útil durante el
    /// preparado inicial, donde una estación tiene un ESP32 pero su cantidad de
    /// slots puede cambiar sin depender de la forma física de la workstation.
    /// </summary>
    public void ReemplazarConfiguracionEstacion(ConfiguracionEstacionSmartBins configuracion)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        ValidarConfiguracion(configuracion);

        ConfiguracionEstacionSmartBins normalizada = Normalizar(configuracion);

        lock (sincronizacion)
        {
            List<ConfiguracionEstacionSmartBins> anteriores = configuraciones
                .Where(x => x.NumeroEstacion == normalizada.NumeroEstacion)
                .ToList();
            configuraciones.RemoveAll(x => x.NumeroEstacion == normalizada.NumeroEstacion);

            try
            {
                ValidarSlotsNoSuperpuestos(normalizada);
                configuraciones.Add(normalizada);
            }
            catch
            {
                configuraciones.AddRange(anteriores);
                throw;
            }
        }
    }

    public IReadOnlyList<ConfiguracionEstacionSmartBins> ObtenerConfiguraciones()
    {
        lock (sincronizacion)
        {
            return configuraciones
                .OrderBy(x => x.NumeroEstacion)
                .ThenBy(x => x.IdDispositivo, StringComparer.OrdinalIgnoreCase)
                .Select(Copiar)
                .ToArray();
        }
    }

    public ConfiguracionEstacionSmartBins? ObtenerConfiguracion(string idDispositivo)
    {
        if (string.IsNullOrWhiteSpace(idDispositivo))
            return null;

        lock (sincronizacion)
        {
            List<ConfiguracionEstacionSmartBins> coincidencias = configuraciones
                .Where(x => string.Equals(x.IdDispositivo, idDispositivo.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();
            return coincidencias.Count == 1 ? Copiar(coincidencias[0]) : null;
        }
    }

    /// <summary>
    /// Busca la estación lógica que posee un slot de un dispositivo. Esta es la
    /// resolución que deben usar los eventos físicos cuando un ESP32 comparte
    /// sus slots entre estaciones distintas.
    /// </summary>
    public ConfiguracionEstacionSmartBins? ObtenerConfiguracion(string idDispositivo, int slot)
    {
        if (string.IsNullOrWhiteSpace(idDispositivo) || slot < 1)
            return null;

        lock (sincronizacion)
        {
            ConfiguracionEstacionSmartBins? configuracion = configuraciones.FirstOrDefault(x =>
                string.Equals(x.IdDispositivo, idDispositivo.Trim(), StringComparison.OrdinalIgnoreCase) &&
                x.ContieneSlot(slot));
            return configuracion is null ? null : Copiar(configuracion);
        }
    }

    /// <summary>
    /// Crea una asignación detectada. Reasignar el mismo bin libera su posición
    /// anterior; ocupar una ubicación de otro bin produce un conflicto explícito.
    /// </summary>
    public void RegistrarAsignacion(AsignacionSmartBin asignacion)
    {
        ArgumentNullException.ThrowIfNull(asignacion);
        ValidarAsignacion(asignacion);

        lock (sincronizacion)
        {
            ValidarUbicacion(asignacion.NumeroEstacion, asignacion.IdDispositivo, asignacion.Slot);

            AsignacionSmartBin? ocupante = asignaciones.FirstOrDefault(x =>
                EsMismaUbicacion(x, asignacion.IdDispositivo, asignacion.Slot));

            if (ocupante is not null &&
                !string.Equals(ocupante.BinId, asignacion.BinId, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"El slot {asignacion.Slot} de {asignacion.IdDispositivo} ya está ocupado por {ocupante.BinId}.");
            }

            // Un bin sólo puede tener una ubicación; por eso se elimina primero
            // cualquier ubicación anterior de ese mismo código de barras.
            asignaciones.RemoveAll(x => string.Equals(
                x.BinId,
                asignacion.BinId,
                StringComparison.OrdinalIgnoreCase));

            AsignacionSmartBin copia = Copiar(asignacion);
            copia.IdDispositivo = copia.IdDispositivo.Trim();
            copia.BinId = copia.BinId.Trim();
            copia.NumeroParte = copia.NumeroParte.Trim();
            copia.Ensamble = copia.Ensamble.Trim();
            copia.FechaActualizacion = DateTimeOffset.UtcNow;
            asignaciones.Add(copia);
            Persistir();
        }
    }

    public AsignacionSmartBin MarcarPreparado(string binId)
    {
        if (string.IsNullOrWhiteSpace(binId))
            throw new ArgumentException("El código de barras del bin es obligatorio.", nameof(binId));

        lock (sincronizacion)
        {
            AsignacionSmartBin asignacion = asignaciones.FirstOrDefault(x => string.Equals(
                    x.BinId,
                    binId,
                    StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"No existe una ubicación detectada para {binId}.");

            if (string.IsNullOrWhiteSpace(asignacion.NumeroParte))
                throw new InvalidOperationException("Un bin sin número de parte no puede quedar preparado.");

            ValidarUbicacion(asignacion.NumeroEstacion, asignacion.IdDispositivo, asignacion.Slot);
            asignacion.Estado = EstadoPreparacionSmartBin.Preparado;
            asignacion.FechaActualizacion = DateTimeOffset.UtcNow;
            Persistir();
            return Copiar(asignacion);
        }
    }

    public bool LiberarUbicacion(string idDispositivo, int slot)
    {
        if (string.IsNullOrWhiteSpace(idDispositivo) || slot < 1)
            return false;

        lock (sincronizacion)
        {
            int eliminadas = asignaciones.RemoveAll(x => EsMismaUbicacion(x, idDispositivo, slot));
            if (eliminadas > 0)
                Persistir();
            return eliminadas > 0;
        }
    }

    public void LimpiarAsignacionesDeEstaciones(IEnumerable<int> numerosEstacion)
    {
        ArgumentNullException.ThrowIfNull(numerosEstacion);
        HashSet<int> estaciones = numerosEstacion.Where(x => x > 0).ToHashSet();
        if (estaciones.Count == 0)
            return;

        lock (sincronizacion)
        {
            int eliminadas = asignaciones.RemoveAll(x => estaciones.Contains(x.NumeroEstacion));
            if (eliminadas > 0)
                Persistir();
        }
    }

    public AsignacionSmartBin? ObtenerAsignacion(string idDispositivo, int slot)
    {
        if (string.IsNullOrWhiteSpace(idDispositivo) || slot < 1)
            return null;

        lock (sincronizacion)
        {
            AsignacionSmartBin? asignacion = asignaciones.FirstOrDefault(x =>
                EsMismaUbicacion(x, idDispositivo, slot));
            return asignacion is null ? null : Copiar(asignacion);
        }
    }

    public AsignacionSmartBin? ObtenerAsignacionPorBin(string binId)
    {
        if (string.IsNullOrWhiteSpace(binId))
            return null;

        lock (sincronizacion)
        {
            AsignacionSmartBin? asignacion = asignaciones.FirstOrDefault(x => string.Equals(
                x.BinId,
                binId,
                StringComparison.OrdinalIgnoreCase));
            return asignacion is null ? null : Copiar(asignacion);
        }
    }

    /// <summary>
    /// Resuelve el bin preparado que Producción necesita encender. Si dos bins
    /// preparados contienen la misma parte en la misma estación, se informa la
    /// ambigüedad en vez de elegir uno arbitrariamente.
    /// </summary>
    public AsignacionSmartBin? ObtenerAsignacionPreparada(
        string numeroParte,
        int? numeroEstacion = null,
        string? ensamble = null)
    {
        if (string.IsNullOrWhiteSpace(numeroParte))
            return null;

        lock (sincronizacion)
        {
            List<AsignacionSmartBin> candidatas = asignaciones.Where(x =>
                    x.Estado == EstadoPreparacionSmartBin.Preparado &&
                    string.Equals(x.NumeroParte, numeroParte, StringComparison.OrdinalIgnoreCase) &&
                    (!numeroEstacion.HasValue || x.NumeroEstacion == numeroEstacion.Value) &&
                    (string.IsNullOrWhiteSpace(ensamble) ||
                     string.Equals(x.Ensamble, ensamble, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            if (candidatas.Count > 1)
            {
                throw new InvalidOperationException(
                    $"Hay más de un bin preparado para la parte {numeroParte}" +
                    (numeroEstacion.HasValue ? $" en la estación {numeroEstacion}" : string.Empty) +
                    (string.IsNullOrWhiteSpace(ensamble) ? "." : $" del ensamble {ensamble}."));
            }

            return candidatas.Count == 1 ? Copiar(candidatas[0]) : null;
        }
    }

    public IReadOnlyList<AsignacionSmartBin> ObtenerAsignacionesDeEstacion(int numeroEstacion)
    {
        lock (sincronizacion)
        {
            return asignaciones.Where(x => x.NumeroEstacion == numeroEstacion)
                .OrderBy(x => x.IdDispositivo, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Slot)
                .Select(Copiar)
                .ToArray();
        }
    }

    public bool PerteneceAEstacion(string idDispositivo, int slot, int numeroEstacion)
    {
        AsignacionSmartBin? asignacion = ObtenerAsignacion(idDispositivo, slot);
        return asignacion is not null && asignacion.NumeroEstacion == numeroEstacion;
    }

    private void ValidarUbicacion(int numeroEstacion, string idDispositivo, int slot)
    {
        if (numeroEstacion <= 0)
            throw new ArgumentOutOfRangeException(nameof(numeroEstacion), "El número de estación debe ser mayor que cero.");
        if (string.IsNullOrWhiteSpace(idDispositivo))
            throw new ArgumentException("El identificador del dispositivo es obligatorio.", nameof(idDispositivo));
        if (slot < 1)
            throw new ArgumentOutOfRangeException(nameof(slot), "El slot debe ser mayor que cero.");

        // Mantiene compatibilidad con mapas existentes. En cuanto la estación se
        // configura explícitamente, el dispositivo y cada slot se validan.
        if (configuraciones.Count == 0)
            return;

        List<ConfiguracionEstacionSmartBins> configuracionesDelDispositivo = configuraciones
            .Where(x => string.Equals(x.IdDispositivo, idDispositivo.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (configuracionesDelDispositivo.Count == 0)
        {
            throw new InvalidOperationException($"El dispositivo {idDispositivo} no está configurado.");
        }

        ConfiguracionEstacionSmartBins? configuracion = configuracionesDelDispositivo
            .FirstOrDefault(x => x.ContieneSlot(slot));
        if (configuracion is null)
        {
            throw new ArgumentOutOfRangeException(nameof(slot),
                $"El slot {slot} no está configurado para {idDispositivo}.");
        }

        if (configuracion.NumeroEstacion != numeroEstacion)
        {
            throw new InvalidOperationException(
                $"El dispositivo {idDispositivo} no pertenece a la estación {numeroEstacion}.");
        }
    }

    private static void ValidarAsignacion(AsignacionSmartBin asignacion)
    {
        if (string.IsNullOrWhiteSpace(asignacion.BinId))
            throw new ArgumentException("La asignación debe indicar el bin escaneado.", nameof(asignacion));
        if (string.IsNullOrWhiteSpace(asignacion.NumeroParte))
            throw new ArgumentException("La asignación debe indicar el número de parte.", nameof(asignacion));
    }

    private static void ValidarConfiguracion(ConfiguracionEstacionSmartBins configuracion)
    {
        if (configuracion.NumeroEstacion <= 0)
            throw new ArgumentOutOfRangeException(nameof(configuracion), "La estación debe ser mayor que cero.");
        if (string.IsNullOrWhiteSpace(configuracion.IdDispositivo))
            throw new ArgumentException("El identificador del dispositivo es obligatorio.", nameof(configuracion));
        if (configuracion.Slots.Count == 0 || configuracion.Slots.Any(x => x < 1))
            throw new ArgumentException("La configuración debe contener slots positivos.", nameof(configuracion));
    }

    private void ValidarSlotsNoSuperpuestos(ConfiguracionEstacionSmartBins configuracion)
    {
        ConfiguracionEstacionSmartBins? conflicto = configuraciones.FirstOrDefault(x =>
            string.Equals(x.IdDispositivo, configuracion.IdDispositivo, StringComparison.OrdinalIgnoreCase) &&
            x.Slots.Intersect(configuracion.Slots).Any());
        if (conflicto is null)
            return;

        string slotsCompartidos = string.Join(", ", conflicto.Slots.Intersect(configuracion.Slots).OrderBy(x => x));
        throw new InvalidOperationException(
            $"El dispositivo {configuracion.IdDispositivo} ya asigna el slot {slotsCompartidos} " +
            $"a la estación {conflicto.NumeroEstacion}.");
    }

    private static ConfiguracionEstacionSmartBins Normalizar(ConfiguracionEstacionSmartBins configuracion) => new()
    {
        NumeroEstacion = configuracion.NumeroEstacion,
        IdDispositivo = configuracion.IdDispositivo.Trim(),
        Slots = configuracion.Slots.Distinct().OrderBy(x => x).ToArray()
    };

    private static bool EsMismaUbicacion(AsignacionSmartBin asignacion, string idDispositivo, int slot) =>
        string.Equals(asignacion.IdDispositivo, idDispositivo, StringComparison.OrdinalIgnoreCase) &&
        asignacion.Slot == slot;

    private void Persistir() => almacen.Guardar(asignaciones.Select(Copiar).ToArray());

    internal static AsignacionSmartBin Copiar(AsignacionSmartBin origen) => new()
    {
        Ensamble = origen.Ensamble,
        IdDispositivo = origen.IdDispositivo,
        NumeroEstacion = origen.NumeroEstacion,
        BinId = origen.BinId,
        NumeroParte = origen.NumeroParte,
        Slot = origen.Slot,
        Estado = origen.Estado,
        FechaActualizacion = origen.FechaActualizacion
    };

    private static ConfiguracionEstacionSmartBins Copiar(ConfiguracionEstacionSmartBins origen) => new()
    {
        NumeroEstacion = origen.NumeroEstacion,
        IdDispositivo = origen.IdDispositivo,
        Slots = origen.Slots.ToArray()
    };
}
