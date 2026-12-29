using SmartBins.Core.Modelos.Comunicacion;
using SmartBins.Core.Servicios.Comunicacion;
using Xunit;

namespace SmartBins.Core.Tests.Servicios.Comunicacion;

public sealed class ComunicacionSmartBinsFactoryTests
{
    private readonly ComunicacionSmartBinsFactory fabrica = new();

    [Fact]
    public void CrearConModoSimulada_DevuelveComunicacionSimulada()
    {
        using IComunicacionSmartBinsService comunicacion = fabrica.Crear(
            new ConfiguracionTransporteSmartBins(ModoTransporteSmartBins.Simulada));

        Assert.IsType<ComunicacionSimuladaService>(comunicacion);
    }

    [Fact]
    public void CrearConModoSerial_ConfiguraPuertoYBaudSinAbrirHardware()
    {
        using IComunicacionSmartBinsService comunicacion = fabrica.Crear(
            new ConfiguracionTransporteSmartBins(
                ModoTransporteSmartBins.Serial,
                "COM8",
                9600));

        ComunicacionSerialService serial = Assert.IsType<ComunicacionSerialService>(comunicacion);
        Assert.Equal("COM8", serial.NombrePuerto);
        Assert.Equal(9600, serial.BaudRate);
        Assert.False(serial.EstaConectado);
    }
}
