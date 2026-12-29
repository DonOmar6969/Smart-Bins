using SmartBins.Core.Modelos.Comunicacion;
using SmartBins.Core.Servicios.Comunicacion;
using Xunit;

namespace SmartBins.Core.Tests.Servicios.Comunicacion;

public sealed class PreparacionSmartBinsServiceTests
{
    [Fact]
    public void BinEscaneadoYUbicacionDetectada_CreaAsignacionValida()
    {
        var detector = new DetectorPrueba();
        var mapeo = CrearMapeo(new ConfiguracionEstacionSmartBins
        {
            NumeroEstacion = 1,
            IdDispositivo = "ESP32-001",
            Slots = new[] { 1, 2, 3, 4, 5, 6 }
        });
        using var preparado = new PreparacionSmartBinsService(mapeo, detector);

        preparado.EscanearBin(new BinPendientePreparacion
        {
            Ensamble = "ENS-01",
            NumeroEstacion = 1,
            BinId = "BIN-0042",
            NumeroParte = "123456-001"
        });
        detector.Detectar(1, "ESP32-001", 3);

        AsignacionSmartBin? asignacion = mapeo.ObtenerAsignacion("ESP32-001", 3);
        Assert.NotNull(asignacion);
        Assert.Equal("BIN-0042", asignacion.BinId);
        Assert.Equal("123456-001", asignacion.NumeroParte);
        Assert.Equal(EstadoPreparacionSmartBin.Detectado, asignacion.Estado);
    }

    [Fact]
    public void MismoBinPuedeReasignarseAOtroSlot_YLiberaElAnterior()
    {
        var mapeo = CrearMapeo(Configuracion(1, "ESP32-001", 1, 2));
        mapeo.RegistrarAsignacion(Asignacion("BIN-0042", "PN-A", 1, "ESP32-001", 1));

        mapeo.RegistrarAsignacion(Asignacion("BIN-0042", "PN-A", 1, "ESP32-001", 2));

        Assert.Null(mapeo.ObtenerAsignacion("ESP32-001", 1));
        Assert.Equal("BIN-0042", mapeo.ObtenerAsignacion("ESP32-001", 2)?.BinId);
    }

    [Fact]
    public void DosBinsNoPuedenOcuparMismoDispositivoYSlot()
    {
        var mapeo = CrearMapeo(Configuracion(1, "ESP32-001", 1));
        mapeo.RegistrarAsignacion(Asignacion("BIN-001", "PN-A", 1, "ESP32-001", 1));

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            mapeo.RegistrarAsignacion(Asignacion("BIN-002", "PN-B", 1, "ESP32-001", 1)));

        Assert.Contains("ocupado", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("BIN-001", mapeo.ObtenerAsignacion("ESP32-001", 1)?.BinId);
    }

    [Fact]
    public void UnBinNoPuedePermanecerEnDosUbicaciones()
    {
        var mapeo = CrearMapeo(Configuracion(1, "ESP32-001", 1, 2));
        mapeo.RegistrarAsignacion(Asignacion("BIN-001", "PN-A", 1, "ESP32-001", 1));
        mapeo.RegistrarAsignacion(Asignacion("BIN-001", "PN-A", 1, "ESP32-001", 2));

        Assert.Single(mapeo.ObtenerAsignacionesDeEstacion(1));
    }

    [Fact]
    public void SlotNoConfigurado_NoCreaAsignacion()
    {
        var mapeo = CrearMapeo(Configuracion(1, "ESP32-001", 1, 2));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            mapeo.RegistrarAsignacion(Asignacion("BIN-001", "PN-A", 1, "ESP32-001", 3)));

        Assert.Empty(mapeo.ObtenerAsignacionesDeEstacion(1));
    }

    [Fact]
    public void DispositivoDesconocido_NoCreaAsignacion()
    {
        var mapeo = CrearMapeo(Configuracion(1, "ESP32-001", 1));

        Assert.Throws<InvalidOperationException>(() =>
            mapeo.RegistrarAsignacion(Asignacion("BIN-001", "PN-A", 1, "ESP32-999", 1)));

        Assert.Empty(mapeo.ObtenerAsignacionesDeEstacion(1));
    }

    [Fact]
    public void BinSinNumeroParte_NoPuedePrepararse()
    {
        var mapeo = CrearMapeo(Configuracion(1, "ESP32-001", 1));

        Assert.Throws<ArgumentException>(() =>
            mapeo.RegistrarAsignacion(Asignacion("BIN-001", string.Empty, 1, "ESP32-001", 1)));
    }

    [Fact]
    public void AsignacionPreparada_PuedeConsultarsePorProduccion()
    {
        var mapeo = CrearMapeo(Configuracion(2, "ESP32-002", 1, 2, 3));
        mapeo.RegistrarAsignacion(Asignacion("BIN-042", "123456-001", 2, "ESP32-002", 3));
        mapeo.MarcarPreparado("BIN-042");

        AsignacionSmartBin? ubicacion = mapeo.ObtenerAsignacionPreparada("123456-001", 2);

        Assert.NotNull(ubicacion);
        Assert.Equal("ESP32-002", ubicacion.IdDispositivo);
        Assert.Equal(3, ubicacion.Slot);
    }

    [Fact]
    public void AsignacionPreparada_DeOtroEnsamble_NoSeUsaEnProduccion()
    {
        var mapeo = new MapeoSmartBinsService();
        mapeo.RegistrarAsignacion(new AsignacionSmartBin
        {
            Ensamble = "ENS-A",
            IdDispositivo = "ESP32-001",
            NumeroEstacion = 1,
            Slot = 1,
            BinId = "BIN-A",
            NumeroParte = "PN-100",
            Estado = EstadoPreparacionSmartBin.Preparado
        });
        mapeo.RegistrarAsignacion(new AsignacionSmartBin
        {
            Ensamble = "ENS-B",
            IdDispositivo = "ESP32-001",
            NumeroEstacion = 1,
            Slot = 2,
            BinId = "BIN-B",
            NumeroParte = "PN-100",
            Estado = EstadoPreparacionSmartBin.Preparado
        });

        AsignacionSmartBin? asignacion = mapeo.ObtenerAsignacionPreparada(
            "PN-100",
            1,
            "ENS-A");

        Assert.NotNull(asignacion);
        Assert.Equal("BIN-A", asignacion.BinId);
    }

    [Fact]
    public void MismaLogicaFuncionaConEstacionFijaYMobile()
    {
        var mapeo = CrearMapeo(
            Configuracion(1, "ESP32-FIJA", Enumerable.Range(1, 6).ToArray()),
            Configuracion(2, "ESP32-MOBILE", Enumerable.Range(1, 12).ToArray()));

        mapeo.RegistrarAsignacion(Asignacion("BIN-F", "PN-F", 1, "ESP32-FIJA", 6));
        mapeo.RegistrarAsignacion(Asignacion("BIN-M", "PN-M", 2, "ESP32-MOBILE", 12));

        Assert.Equal("BIN-F", mapeo.ObtenerAsignacion("ESP32-FIJA", 6)?.BinId);
        Assert.Equal("BIN-M", mapeo.ObtenerAsignacion("ESP32-MOBILE", 12)?.BinId);
    }

    [Fact]
    public async Task UnMismoEsp32PuedeResolverSlotsDeEstacionesLogicasDistintas()
    {
        var comunicacion = new ComunicacionSimuladaService();
        comunicacion.Conectar();
        var mapeo = CrearMapeo(
            Configuracion(1, "ESP32-DOBLE", 1),
            Configuracion(2, "ESP32-DOBLE", 2));
        using var detector = new DetectorUbicacionSmartBinsService(
            comunicacion,
            new ProtocoloSmartBinsService(),
            mapeo);
        var ubicaciones = new List<UbicacionFisicaSmartBin>();
        detector.UbicacionDetectada += ubicaciones.Add;

        await comunicacion.SimularEventoAsync(new EventoSmartBin
        {
            Id = "ESP32-DOBLE",
            Slot = 1,
            Hora = "11:35:42",
            Evento = DetectorUbicacionSmartBinsService.EventoBinConectado
        });
        await comunicacion.SimularEventoAsync(new EventoSmartBin
        {
            Id = "ESP32-DOBLE",
            Slot = 2,
            Hora = "11:35:43",
            Evento = DetectorUbicacionSmartBinsService.EventoBinConectado
        });

        Assert.Collection(
            ubicaciones,
            ubicacion =>
            {
                Assert.Equal(1, ubicacion.NumeroEstacion);
                Assert.Equal(1, ubicacion.Slot);
            },
            ubicacion =>
            {
                Assert.Equal(2, ubicacion.NumeroEstacion);
                Assert.Equal(2, ubicacion.Slot);
            });
    }

    [Fact]
    public void EscaneoNoSolicitaSlotManual_UsaLaUbicacionDetectada()
    {
        var detector = new DetectorPrueba();
        var mapeo = CrearMapeo(Configuracion(1, "ESP32-001", 1, 2, 3, 4, 5, 6, 7));
        using var preparado = new PreparacionSmartBinsService(mapeo, detector);

        preparado.EscanearBin(new BinPendientePreparacion
        {
            NumeroEstacion = 1,
            BinId = "BIN-007",
            NumeroParte = "PN-007"
        });
        detector.Detectar(1, "ESP32-001", 7);

        Assert.Equal(7, mapeo.ObtenerAsignacionPorBin("BIN-007")?.Slot);
        Assert.Null(preparado.BinPendiente);
    }

    [Fact]
    public void DesconexionLiberaLaUbicacion()
    {
        var detector = new DetectorPrueba();
        var mapeo = CrearMapeo(Configuracion(1, "ESP32-001", 1));
        using var preparado = new PreparacionSmartBinsService(mapeo, detector);
        preparado.EscanearBin(new BinPendientePreparacion
        {
            NumeroEstacion = 1,
            BinId = "BIN-001",
            NumeroParte = "PN-001"
        });
        detector.Detectar(1, "ESP32-001", 1);

        detector.Desconectar(1, "ESP32-001", 1);

        Assert.Null(mapeo.ObtenerAsignacion("ESP32-001", 1));
    }

    [Fact]
    public void AlmacenReutilizable_ConservaElMapeoParaOtraInstancia()
    {
        var almacen = new AlmacenAsignacionesSmartBinsEnMemoria();
        var configuracion = Configuracion(1, "ESP32-001", 1);
        var preparado = CrearMapeo(configuracion, almacen);
        preparado.RegistrarAsignacion(Asignacion("BIN-001", "PN-001", 1, "ESP32-001", 1));
        preparado.MarcarPreparado("BIN-001");

        var produccion = CrearMapeo(configuracion, almacen);

        Assert.Equal("BIN-001", produccion.ObtenerAsignacionPreparada("PN-001", 1)?.BinId);
    }

    private static MapeoSmartBinsService CrearMapeo(params ConfiguracionEstacionSmartBins[] configuraciones) =>
        CrearMapeo(configuraciones, new AlmacenAsignacionesSmartBinsEnMemoria());

    private static MapeoSmartBinsService CrearMapeo(
        ConfiguracionEstacionSmartBins configuracion,
        IAlmacenAsignacionesSmartBins almacen) =>
        CrearMapeo(new[] { configuracion }, almacen);

    private static MapeoSmartBinsService CrearMapeo(
        IEnumerable<ConfiguracionEstacionSmartBins> configuraciones,
        IAlmacenAsignacionesSmartBins almacen) =>
        new(almacen, configuraciones);

    private static ConfiguracionEstacionSmartBins Configuracion(
        int estacion,
        string dispositivo,
        params int[] slots) => new()
        {
            NumeroEstacion = estacion,
            IdDispositivo = dispositivo,
            Slots = slots
        };

    private static AsignacionSmartBin Asignacion(
        string bin,
        string numeroParte,
        int estacion,
        string dispositivo,
        int slot) => new()
        {
            BinId = bin,
            NumeroParte = numeroParte,
            NumeroEstacion = estacion,
            IdDispositivo = dispositivo,
            Slot = slot
        };

    private sealed class DetectorPrueba : IDetectorUbicacionBin
    {
        public event Action<UbicacionFisicaSmartBin>? UbicacionDetectada;

        public event Action<UbicacionFisicaSmartBin>? UbicacionDesconectada;

        public event Action<string>? ErrorDetectandoUbicacion;

        public void Detectar(int estacion, string dispositivo, int slot) =>
            UbicacionDetectada?.Invoke(new UbicacionFisicaSmartBin
            {
                NumeroEstacion = estacion,
                IdDispositivo = dispositivo,
                Slot = slot
            });

        public void Desconectar(int estacion, string dispositivo, int slot) =>
            UbicacionDesconectada?.Invoke(new UbicacionFisicaSmartBin
            {
                NumeroEstacion = estacion,
                IdDispositivo = dispositivo,
                Slot = slot
            });
    }
}
