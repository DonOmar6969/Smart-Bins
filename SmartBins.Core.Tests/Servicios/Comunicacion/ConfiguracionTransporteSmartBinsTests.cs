using SmartBins.Core.Modelos.Comunicacion;
using Xunit;

namespace SmartBins.Core.Tests.Servicios.Comunicacion;

public sealed class ConfiguracionTransporteSmartBinsTests
{
    [Fact]
    public void ValoresAusentes_UsaSimuladaCom3Y9600ComoValoresSeguros()
    {
        ConfiguracionTransporteSmartBins configuracion =
            ConfiguracionTransporteSmartBins.DesdeValores(null, null, null);

        Assert.Equal(ModoTransporteSmartBins.Simulada, configuracion.Modo);
        Assert.Equal("COM3", configuracion.PuertoSerial);
        Assert.Equal(9600, configuracion.BaudRate);
    }

    [Fact]
    public void ValoresSerialValidos_ConservaModoPuertoYBaudRate()
    {
        ConfiguracionTransporteSmartBins configuracion =
            ConfiguracionTransporteSmartBins.DesdeValores("Serial", "COM8", "9600");

        Assert.Equal(ModoTransporteSmartBins.Serial, configuracion.Modo);
        Assert.Equal("COM8", configuracion.PuertoSerial);
        Assert.Equal(9600, configuracion.BaudRate);
    }

    [Fact]
    public void ValoresInvalidos_VuelveAValoresSegurosSinCambiarAModoSerial()
    {
        ConfiguracionTransporteSmartBins configuracion =
            ConfiguracionTransporteSmartBins.DesdeValores("Desconocido", " ", "0");

        Assert.Equal(ModoTransporteSmartBins.Simulada, configuracion.Modo);
        Assert.Equal("COM3", configuracion.PuertoSerial);
        Assert.Equal(9600, configuracion.BaudRate);
    }
}
