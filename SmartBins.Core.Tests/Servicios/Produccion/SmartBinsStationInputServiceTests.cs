using SmartBins.Core.Modelos.Comunicacion;
using SmartBins.Core.Servicios.Comunicacion;
using SmartBins.Servicios.Produccion;
using Xunit;

namespace SmartBins.Core.Tests.Servicios.Produccion;

public sealed class SmartBinsStationInputServiceTests
{
    [Fact]
    public async Task BotonDeEstacion2Slot7_SoloSolicitaCompletarOperacionEnEstacion2()
    {
        using var entorno = new EntornoDePrueba();
        var completadas = new ContadoresDeEstacion();
        completadas.Suscribir(entorno);

        await entorno.SimularMensajeAsync("""
            {
                "id":"ESP32-002",
                "slot":7,
                "hora":"12:00:00",
                "evento":"BOTON_PRESIONADO"
            }
            """);

        Assert.Equal(0, completadas.Estacion1);
        Assert.Equal(1, completadas.Estacion2);
        Assert.Equal(0, completadas.Estacion3);
    }

    [Fact]
    public async Task BotonDeEsp32_001Slot1_SoloSolicitaCompletarOperacionEnEstacion1()
    {
        using var entorno = new EntornoDePrueba();
        var completadas = new ContadoresDeEstacion();
        completadas.Suscribir(entorno);

        await entorno.SimularMensajeAsync("""
            {
                "id":"ESP32-001",
                "slot":1,
                "hora":"12:00:00",
                "evento":"BOTON_PRESIONADO"
            }
            """);

        Assert.Equal(1, completadas.Estacion1);
        Assert.Equal(0, completadas.Estacion2);
        Assert.Equal(0, completadas.Estacion3);
    }

    [Fact]
    public async Task MismoEsp32SlotNoAsignado_NoSolicitaCompletarOperacion()
    {
        using var entorno = new EntornoDePrueba();
        var completadas = new ContadoresDeEstacion();
        completadas.Suscribir(entorno);

        await entorno.SimularMensajeAsync("""
            {
                "id":"ESP32-002",
                "slot":4,
                "hora":"12:00:00",
                "evento":"BOTON_PRESIONADO"
            }
            """);

        Assert.Equal(0, completadas.Estacion1);
        Assert.Equal(0, completadas.Estacion2);
        Assert.Equal(0, completadas.Estacion3);
    }

    [Fact]
    public async Task DispositivoNoRegistrado_NoSolicitaCompletarOperacionEnNingunaEstacion()
    {
        using var entorno = new EntornoDePrueba();
        var completadas = new ContadoresDeEstacion();
        completadas.Suscribir(entorno);

        await entorno.SimularMensajeAsync("""
            {
                "id":"ESP32-999",
                "slot":7,
                "hora":"12:00:00",
                "evento":"BOTON_PRESIONADO"
            }
            """);

        Assert.Equal(0, completadas.Estacion1);
        Assert.Equal(0, completadas.Estacion2);
        Assert.Equal(0, completadas.Estacion3);
    }

    [Fact]
    public async Task JsonInvalido_NoSolicitaCompletarOperacionNiPropagaExcepcion()
    {
        using var entorno = new EntornoDePrueba();
        var completadas = new ContadoresDeEstacion();
        completadas.Suscribir(entorno);

        var excepcion = await Record.ExceptionAsync(
            () => entorno.SimularMensajeAsync("{ json invalido"));

        Assert.Null(excepcion);

        Assert.Equal(0, completadas.Estacion1);
        Assert.Equal(0, completadas.Estacion2);
        Assert.Equal(0, completadas.Estacion3);
    }

    [Fact]
    public async Task SlotCero_NoSolicitaCompletarOperacion()
    {
        using var entorno = new EntornoDePrueba();
        var completadas = new ContadoresDeEstacion();
        completadas.Suscribir(entorno);

        await entorno.SimularMensajeAsync("""
            {
                "id":"ESP32-002",
                "slot":0,
                "hora":"12:00:00",
                "evento":"BOTON_PRESIONADO"
            }
            """);

        Assert.Equal(0, completadas.Estacion1);
        Assert.Equal(0, completadas.Estacion2);
        Assert.Equal(0, completadas.Estacion3);
    }

    [Fact]
    public async Task SlotMayorA12_NoSolicitaCompletarOperacion()
    {
        using var entorno = new EntornoDePrueba();
        var completadas = new ContadoresDeEstacion();
        completadas.Suscribir(entorno);

        await entorno.SimularMensajeAsync("""
            {
                "id":"ESP32-002",
                "slot":13,
                "hora":"12:00:00",
                "evento":"BOTON_PRESIONADO"
            }
            """);

        Assert.Equal(0, completadas.Estacion1);
        Assert.Equal(0, completadas.Estacion2);
        Assert.Equal(0, completadas.Estacion3);
    }

    [Fact]
    public async Task EventoDistintoDeBoton_SeExponeSinSolicitarCompletarOperacion()
    {
        using var entorno = new EntornoDePrueba();
        var completadas = new ContadoresDeEstacion();
        completadas.Suscribir(entorno);

        EventoSmartBin? eventoRecibido = null;

        entorno.Estacion2.EventoSmartBinRecibido +=
            evento => eventoRecibido = evento;

        await entorno.SimularMensajeAsync("""
            {
                "id":"ESP32-002",
                "slot":7,
                "hora":"12:00:00",
                "evento":"LECTURA_RFID"
            }
            """);

        Assert.NotNull(eventoRecibido);
        Assert.Equal("ESP32-002", eventoRecibido.Id);
        Assert.Equal(7, eventoRecibido.Slot);
        Assert.Equal("LECTURA_RFID", eventoRecibido.Evento);

        Assert.Equal(0, completadas.Estacion1);
        Assert.Equal(0, completadas.Estacion2);
        Assert.Equal(0, completadas.Estacion3);
    }

    [Fact]
    public async Task InstanciaDesechada_NoReaccionaAMensajesPosteriores()
    {
        using var entorno = new EntornoDePrueba();

        var completadasEstacion1 = 0;

        entorno.Estacion1.CompletarOperacionSolicitada +=
            (_, _) => completadasEstacion1++;

        entorno.Estacion1.Dispose();

        await entorno.SimularMensajeAsync("""
            {
                "id":"ESP32-001",
                "slot":1,
                "hora":"12:00:00",
                "evento":"BOTON_PRESIONADO"
            }
            """);

        Assert.Equal(0, completadasEstacion1);
    }

    [Fact]
    public async Task MismoEsp32PuedeTenerMultiplesSlotsEnMismaEstacion()
    {
        using var entorno = new EntornoDePrueba();

        var completadas = new ContadoresDeEstacion();
        completadas.Suscribir(entorno);

        await entorno.SimularMensajeAsync("""
            {
                "id":"ESP32-002",
                "slot":3,
                "hora":"12:00:00",
                "evento":"BOTON_PRESIONADO"
            }
            """);

        await entorno.SimularMensajeAsync("""
            {
                "id":"ESP32-002",
                "slot":7,
                "hora":"12:00:01",
                "evento":"BOTON_PRESIONADO"
            }
            """);

        Assert.Equal(0, completadas.Estacion1);
        Assert.Equal(2, completadas.Estacion2);
        Assert.Equal(0, completadas.Estacion3);
    }

    [Fact]
    public async Task BinEsperado_IgnoraBotonDeOtroSlotDeLaMismaEstacion()
    {
        using var entorno = new EntornoDePrueba();
        var completadas = new ContadoresDeEstacion();
        completadas.Suscribir(entorno);
        entorno.Estacion2.ConfigurarBinEsperado("PN-207");

        await entorno.SimularMensajeAsync("""
            {
                "id":"ESP32-002",
                "slot":3,
                "hora":"12:00:00",
                "evento":"BOTON_PRESIONADO"
            }
            """);

        await entorno.SimularMensajeAsync("""
            {
                "id":"ESP32-002",
                "slot":7,
                "hora":"12:00:01",
                "evento":"BOTON_PRESIONADO"
            }
            """);

        Assert.Equal(0, completadas.Estacion1);
        Assert.Equal(1, completadas.Estacion2);
        Assert.Equal(0, completadas.Estacion3);
    }

    [Fact]
    public async Task ModoEstricto_SinBinEsperado_IgnoraBotonFisico()
    {
        using var entorno = new EntornoDePrueba("ENS-A", modoEstricto: true);
        var completadas = new ContadoresDeEstacion();
        completadas.Suscribir(entorno);

        await entorno.SimularMensajeAsync("""
            { "id":"ESP32-002", "slot":7, "hora":"12:00:00", "evento":"BOTON_PRESIONADO" }
            """);

        Assert.Equal(0, completadas.Estacion2);
    }

    [Fact]
    public void ModoEstricto_SolicitudManual_NoCompletaLaOperacion()
    {
        using var entorno = new EntornoDePrueba("ENS-A", modoEstricto: true);
        var completadas = new ContadoresDeEstacion();
        completadas.Suscribir(entorno);
        entorno.Estacion2.ConfigurarBinEsperado("PN-207");

        entorno.Estacion2.SolicitarCompletarOperacion();

        Assert.Equal(0, completadas.Estacion2);
        Assert.False(entorno.Estacion2.PermiteEntradaManual);
    }

    [Fact]
    public async Task ModoEstricto_DosBotonesParaLaMismaOperacion_SoloCompletaUnaVez()
    {
        using var entorno = new EntornoDePrueba("ENS-A", modoEstricto: true);
        var completadas = new ContadoresDeEstacion();
        completadas.Suscribir(entorno);
        entorno.Estacion2.ConfigurarBinEsperado("PN-207");

        await Task.WhenAll(
            entorno.SimularMensajeAsync("""
                { "id":"ESP32-002", "slot":7, "hora":"12:00:00", "evento":"BOTON_PRESIONADO" }
                """),
            entorno.SimularMensajeAsync("""
                { "id":"ESP32-002", "slot":7, "hora":"12:00:00", "evento":"BOTON_PRESIONADO" }
                """));

        Assert.Equal(1, completadas.Estacion2);
    }

    [Fact]
    public async Task ModoEstricto_NuevaOperacion_RearmaLaConfirmacionFisica()
    {
        using var entorno = new EntornoDePrueba("ENS-A", modoEstricto: true);
        var completadas = new ContadoresDeEstacion();
        completadas.Suscribir(entorno);

        entorno.Estacion2.ConfigurarBinEsperado("PN-203");
        await entorno.SimularMensajeAsync("""
            { "id":"ESP32-002", "slot":3, "hora":"12:00:00", "evento":"BOTON_PRESIONADO" }
            """);

        entorno.Estacion2.ConfigurarBinEsperado("PN-207");
        await entorno.SimularMensajeAsync("""
            { "id":"ESP32-002", "slot":7, "hora":"12:00:01", "evento":"BOTON_PRESIONADO" }
            """);

        Assert.Equal(2, completadas.Estacion2);
    }

    [Fact]
    public async Task ErrorAlConfigurarNuevoBin_LimpiaElSlotAnteriorAutorizado()
    {
        using var entorno = new EntornoDePrueba("ENS-A", modoEstricto: true);
        var completadas = new ContadoresDeEstacion();
        completadas.Suscribir(entorno);
        entorno.Estacion2.ConfigurarBinEsperado("PN-203");

        Assert.Throws<InvalidOperationException>(
            () => entorno.Estacion2.ConfigurarBinEsperado("PN-INEXISTENTE"));
        Assert.Null(entorno.Estacion2.UbicacionEsperada);

        await entorno.SimularMensajeAsync("""
            { "id":"ESP32-002", "slot":3, "hora":"12:00:00", "evento":"BOTON_PRESIONADO" }
            """);

        Assert.Equal(0, completadas.Estacion2);
    }

    [Fact]
    public void ApagarSinBinEsperado_NoLanzaError()
    {
        using var entorno = new EntornoDePrueba();

        Exception? error = Record.Exception(() => entorno.Estacion2.ApagarLedBinEsperado());

        Assert.Null(error);
    }

    private sealed class EntornoDePrueba : IDisposable
    {
        private readonly ComunicacionSimuladaService comunicacion = new();

        public EntornoDePrueba(string? ensamble = null, bool modoEstricto = false)
        {
            var protocolo = new ProtocoloSmartBinsService();
            var mapeo = new MapeoSmartBinsService();

            mapeo.RegistrarAsignacion(new AsignacionSmartBin
            {
                Ensamble = "ENS-A",
                IdDispositivo = "ESP32-001",
                NumeroEstacion = 1,
                Slot = 1,
                BinId = "BIN-001",
                NumeroParte = "PN-001",
                Estado = EstadoPreparacionSmartBin.Preparado
            });

            mapeo.RegistrarAsignacion(new AsignacionSmartBin
            {
                Ensamble = "ENS-A",
                IdDispositivo = "ESP32-002",
                NumeroEstacion = 2,
                Slot = 3,
                BinId = "BIN-203",
                NumeroParte = "PN-203",
                Estado = EstadoPreparacionSmartBin.Preparado
            });

            mapeo.RegistrarAsignacion(new AsignacionSmartBin
            {
                Ensamble = "ENS-A",
                IdDispositivo = "ESP32-002",
                NumeroEstacion = 2,
                Slot = 7,
                BinId = "BIN-207",
                NumeroParte = "PN-207",
                Estado = EstadoPreparacionSmartBin.Preparado
            });

            mapeo.RegistrarAsignacion(new AsignacionSmartBin
            {
                Ensamble = "ENS-A",
                IdDispositivo = "ESP32-003",
                NumeroEstacion = 3,
                Slot = 1,
                BinId = "BIN-301",
                NumeroParte = "PN-301",
                Estado = EstadoPreparacionSmartBin.Preparado
            });

            Estacion1 = new SmartBinsStationInputService(
                comunicacion,
                protocolo,
                mapeo,
                1,
                ensamble,
                modoEstricto);

            Estacion2 = new SmartBinsStationInputService(
                comunicacion,
                protocolo,
                mapeo,
                2,
                ensamble,
                modoEstricto);

            Estacion3 = new SmartBinsStationInputService(
                comunicacion,
                protocolo,
                mapeo,
                3,
                ensamble,
                modoEstricto);

            comunicacion.Conectar();
        }

        public SmartBinsStationInputService Estacion1 { get; }

        public SmartBinsStationInputService Estacion2 { get; }

        public SmartBinsStationInputService Estacion3 { get; }

        public Task SimularMensajeAsync(string mensaje) =>
            comunicacion.SimularMensajeRecibido(
                mensaje,
                retrasoMs: 0);

        public void Dispose()
        {
            Estacion1.Dispose();
            Estacion2.Dispose();
            Estacion3.Dispose();

            comunicacion.Dispose();
        }
    }

    private sealed class ContadoresDeEstacion
    {
        public int Estacion1 { get; private set; }

        public int Estacion2 { get; private set; }

        public int Estacion3 { get; private set; }

        public void Suscribir(EntornoDePrueba entorno)
        {
            entorno.Estacion1.CompletarOperacionSolicitada +=
                (_, _) => Estacion1++;

            entorno.Estacion2.CompletarOperacionSolicitada +=
                (_, _) => Estacion2++;

            entorno.Estacion3.CompletarOperacionSolicitada +=
                (_, _) => Estacion3++;
        }
    }
}
