using System.Collections.ObjectModel;
using System.Configuration;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SmartBins.Core.Modelos.Comunicacion;
using SmartBins.Core.Servicios.Comunicacion;
using SmartBins.Preparacion.Datos;
using SmartBins.Preparacion.Modelos;

namespace SmartBins.Preparacion;

public partial class MainWindow : Window
{
    private readonly PreparacionDatos datos = new();
    private readonly ConfiguracionTransporteSmartBins configuracionTransporte;
    private readonly IComunicacionSmartBinsService comunicacion;
    private readonly ComunicacionSimuladaService? comunicacionSimulada;
    private readonly MapeoSmartBinsService mapeo;
    private readonly DetectorUbicacionSmartBinsService detector;
    private readonly PreparacionSmartBinsService preparado;
    private readonly ObservableCollection<SlotPreparacionVisual> slots = new();

    private List<ElementoPreparacion> plan = new();
    private List<EnsambleOpcion> modelos = new();
    private List<int> estacionesOrdenadas = new();
    private EnsambleOpcion? ensambleActivo;
    private ElementoPreparacion? elementoPendiente;
    private SlotPreparacionVisual? ultimoSlotSimulado;
    private int estacionActual;

    public Visibility VisibilidadControlesSimulacion =>
        configuracionTransporte.Modo == ModoTransporteSmartBins.Simulada
            ? Visibility.Visible
            : Visibility.Collapsed;

    public MainWindow()
    {
        InitializeComponent();

        configuracionTransporte = CargarConfiguracionTransporte();
        comunicacion = new ComunicacionSmartBinsFactory().Crear(configuracionTransporte);
        comunicacionSimulada = comunicacion as ComunicacionSimuladaService;
        DataContext = this;

        BtnReintentarComunicacion.Visibility =
            configuracionTransporte.Modo == ModoTransporteSmartBins.Serial
                ? Visibility.Visible
                : Visibility.Collapsed;

        string rutaAsignaciones = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SmartBins",
            "asignaciones-smart-bins.json");
        mapeo = new MapeoSmartBinsService(new ArchivoAsignacionesSmartBins(rutaAsignaciones));
        detector = new DetectorUbicacionSmartBinsService(
            comunicacion,
            new ProtocoloSmartBinsService(),
            mapeo);
        preparado = new PreparacionSmartBinsService(mapeo, detector);

        preparado.BinEscaneado += bin => EnLaInterfaz(() => MostrarBinPendiente(bin));
        preparado.UbicacionAsignada += asignacion => EnLaInterfaz(() => AplicarAsignacion(asignacion));
        preparado.BinPreparado += asignacion => EnLaInterfaz(() => AplicarBinPreparado(asignacion));
        preparado.UbicacionLiberada += asignacion => EnLaInterfaz(() => AplicarUbicacionLiberada(asignacion));
        preparado.ErrorPreparacion += error => EnLaInterfaz(() => MostrarEstado(error, true));
        comunicacion.ErrorComunicacion += Comunicacion_ErrorComunicacion;

        Loaded += MainWindow_Loaded;
        Closed += MainWindow_Closed;
    }

    private async void Preparacion_Click(object sender, RoutedEventArgs e)
    {
        AreaAdministracion.Visibility = Visibility.Collapsed;
        ContenidoPreparacion.Visibility = Visibility.Visible;
        if (PanelSeleccion.Visibility == Visibility.Visible) await CargarModelosAsync();
    }

    private void Inventario_Click(object sender, RoutedEventArgs e) =>
        NavegarAdministracion(new global::SmartBins.Vistas.InventarioVistaPagina());

    private void PreparacionesPendientes_Click(object sender, RoutedEventArgs e) =>
        NavegarAdministracion(new Vistas.PreparacionesPendientesPagina());

    private void Ensambles_Click(object sender, RoutedEventArgs e) =>
        NavegarAdministracion(new global::SmartBins.Vistas.EnsamblesVistaPagina());

    private void DisenoEstacion_Click(object sender, RoutedEventArgs e) =>
        NavegarAdministracion(new Vistas.DisenoEstacionPagina());

    private void NavegarAdministracion(Page pagina)
    {
        ContenidoPreparacion.Visibility = Visibility.Collapsed;
        AreaAdministracion.Visibility = Visibility.Visible;
        AreaAdministracion.Navigate(pagina);
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        ConectarComunicacion();

        await CargarModelosAsync();
    }

    private async Task CargarModelosAsync()
    {
        try
        {
            modelos = await datos.ObtenerEnsamblesAsync();
            AplicarFiltroModelos();
        }
        catch (Exception ex) { TxtError.Text = $"No fue posible cargar los modelos. {ex.Message}"; }
    }

    private void BuscarModelo_TextChanged(object sender, TextChangedEventArgs e) => AplicarFiltroModelos();

    private void AplicarFiltroModelos()
    {
        if (ListaModelos == null || TxtResultadosModelos == null) return;
        string busqueda = TxtBuscarModelo?.Text.Trim() ?? string.Empty;
        var coincidencias = modelos.Where(m =>
            m.Nombre.Contains(busqueda, StringComparison.OrdinalIgnoreCase) ||
            m.NumeroParte.Contains(busqueda, StringComparison.OrdinalIgnoreCase)).ToList();
        ListaModelos.ItemsSource = coincidencias;
        TxtResultadosModelos.Text = coincidencias.Count == 0
            ? (modelos.Count == 0 ? "No hay modelos registrados." : "No se encontraron modelos.")
            : $"{coincidencias.Count} modelo(s) encontrado(s). Selecciona uno para continuar.";
    }

    private void MainWindow_Closed(object? sender, EventArgs e)
    {
        preparado.Dispose();
        detector.Dispose();
        comunicacion.ErrorComunicacion -= Comunicacion_ErrorComunicacion;
        comunicacion.Dispose();
    }

    private static ConfiguracionTransporteSmartBins CargarConfiguracionTransporte() =>
        ConfiguracionTransporteSmartBins.DesdeValores(
            ConfigurationManager.AppSettings["SmartBins.Comunicacion.Modo"],
            ConfigurationManager.AppSettings["SmartBins.Comunicacion.PuertoSerial"],
            ConfigurationManager.AppSettings["SmartBins.Comunicacion.BaudRate"]);

    private void ReintentarComunicacion_Click(object sender, RoutedEventArgs e)
    {
        if (configuracionTransporte.Modo == ModoTransporteSmartBins.Serial)
            ConectarComunicacion();
    }

    private void ConectarComunicacion()
    {
        if (comunicacion.EstaConectado)
        {
            MostrarEstadoComunicacionConectada();
            return;
        }

        BtnReintentarComunicacion.IsEnabled = false;

        try
        {
            comunicacion.Conectar();
            MostrarEstadoComunicacionConectada();
        }
        catch (Exception ex)
        {
            MostrarEstadoComunicacionSinConexion(ex.Message);
        }
        finally
        {
            BtnReintentarComunicacion.IsEnabled = true;
        }
    }

    private void Comunicacion_ErrorComunicacion(Exception error) =>
        EnLaInterfaz(() => MostrarEstadoComunicacionSinConexion(error.Message));

    private void MostrarEstadoComunicacionConectada()
    {
        if (configuracionTransporte.Modo == ModoTransporteSmartBins.Simulada)
        {
            TxtEstadoComunicacion.Text = "●  SIMULACIÓN ACTIVA";
            TxtEstadoComunicacion.Foreground = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(38, 122, 70));
            return;
        }

        TxtEstadoComunicacion.Text =
            $"●  SERIAL CONECTADO · {configuracionTransporte.PuertoSerial} · {configuracionTransporte.BaudRate} BAUD";
        TxtEstadoComunicacion.Foreground = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(38, 122, 70));
    }

    private void MostrarEstadoComunicacionSinConexion(string detalle)
    {
        TxtEstadoComunicacion.Text =
            $"●  SERIAL SIN CONEXIÓN · {configuracionTransporte.PuertoSerial}";
        TxtEstadoComunicacion.Foreground = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(180, 35, 24));
        TxtError.Text =
            $"No fue posible conectar con {configuracionTransporte.PuertoSerial} a {configuracionTransporte.BaudRate} baudios. {detalle}";
    }

    private void ListaModelos_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ListaModelos.SelectedItem is not EnsambleOpcion ensamble)
        {
            TarjetaResumen.Visibility = Visibility.Collapsed;
            BtnComenzar.IsEnabled = false;
            TxtError.Text = string.Empty;
            return;
        }

        TxtResumenEnsamble.Text = $"Unidad de trabajo: {Valor(ensamble.UnidadTrabajo)}   ·   Estaciones configuradas: {ensamble.NumeroEstaciones}";
        TarjetaResumen.Visibility = Visibility.Visible;
        BtnComenzar.IsEnabled = ensamble.NumeroEstaciones > 0;
        TxtError.Text = ensamble.NumeroEstaciones > 0 ? string.Empty : "Este modelo aún no tiene estaciones asignadas.";
    }

    private async void BtnComenzar_Click(object sender, RoutedEventArgs e)
    {
        if (ListaModelos.SelectedItem is not EnsambleOpcion ensamble)
            return;

        BtnComenzar.IsEnabled = false;
        try
        {
            plan = await datos.CrearPlanAsync(ensamble.Nombre);
            if (plan.Count == 0)
                throw new InvalidOperationException("El modelo no contiene componentes para preparar.");

            var ventana = new Vistas.PreparacionVirtualVentana(ensamble, plan) { Owner = this };
            ventana.ShowDialog();
        }
        catch (Exception ex)
        {
            TxtError.Text = ex.Message;
        }
        finally
        {
            BtnComenzar.IsEnabled = true;
        }
    }

    private void ConfigurarEstacionesDesdeElPlan()
    {
        foreach (IGrouping<int, ElementoPreparacion> grupo in plan.GroupBy(x => x.Estacion))
        {
            ConfiguracionEstacionSmartBins configuracion =
                ObtenerConfiguracionEstacion(grupo.Key, grupo.Count());
            mapeo.ReemplazarConfiguracionEstacion(configuracion);
        }
    }

    private ConfiguracionEstacionSmartBins ObtenerConfiguracionEstacion(
        int numeroEstacion,
        int cantidadSlotsPredeterminada)
    {
        ConfiguracionEstacionSmartBins? configuracionFisica =
            LeerConfiguracionFisicaEstacion(numeroEstacion);
        if (configuracionFisica is not null)
            return configuracionFisica;

        ConfiguracionEstacionSmartBins? configuracionExistente = mapeo
            .ObtenerConfiguraciones()
            .SingleOrDefault(x => x.NumeroEstacion == numeroEstacion);
        if (configuracionExistente is not null)
            return configuracionExistente;

        if (configuracionTransporte.Modo == ModoTransporteSmartBins.Serial)
        {
            throw new InvalidOperationException(
                $"La estación {numeroEstacion} no tiene una configuración física. " +
                $"Defina SmartBins.Fisica.Estacion.{numeroEstacion}.Id y " +
                $"SmartBins.Fisica.Estacion.{numeroEstacion}.Slots en App.config antes de iniciar Preparado.");
        }

        return new ConfiguracionEstacionSmartBins
        {
            NumeroEstacion = numeroEstacion,
            IdDispositivo = $"ESP32-{numeroEstacion:D3}",
            Slots = Enumerable.Range(1, Math.Max(1, cantidadSlotsPredeterminada)).ToArray()
        };
    }

    private static ConfiguracionEstacionSmartBins? LeerConfiguracionFisicaEstacion(
        int numeroEstacion)
    {
        string prefijo = $"SmartBins.Fisica.Estacion.{numeroEstacion}";
        string? idDispositivo = ConfigurationManager.AppSettings[$"{prefijo}.Id"];
        string? slotsConfigurados = ConfigurationManager.AppSettings[$"{prefijo}.Slots"];

        if (string.IsNullOrWhiteSpace(idDispositivo) &&
            string.IsNullOrWhiteSpace(slotsConfigurados))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(idDispositivo) ||
            string.IsNullOrWhiteSpace(slotsConfigurados))
        {
            throw new InvalidOperationException(
                $"La configuración física de la estación {numeroEstacion} debe incluir Id y Slots.");
        }

        string[] valoresSlots = slotsConfigurados.Split(
            ',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (valoresSlots.Length == 0 ||
            valoresSlots.Any(x => !int.TryParse(x, out int slot) || slot < 1))
        {
            throw new InvalidOperationException(
                $"Los slots de la estación {numeroEstacion} deben ser enteros positivos separados por comas.");
        }

        return new ConfiguracionEstacionSmartBins
        {
            NumeroEstacion = numeroEstacion,
            IdDispositivo = idDispositivo.Trim(),
            Slots = valoresSlots.Select(int.Parse).Distinct().OrderBy(x => x).ToArray()
        };
    }

    private void ListaEstaciones_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ListaEstaciones.SelectedIndex < 0 || ListaEstaciones.SelectedIndex >= estacionesOrdenadas.Count)
            return;

        estacionActual = estacionesOrdenadas[ListaEstaciones.SelectedIndex];
        MostrarEstacionActual();
    }

    private void VerMesaVirtual_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var seleccion = new Vistas.SeleccionarDisenoVentana(estacionActual) { Owner = this };
            if (seleccion.ShowDialog() != true || seleccion.DisenoSeleccionado is not long disenoId) return;
            using var con = SmartBins.Datos.AlmacenamientoLocal.Abrir();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "SELECT Slot, X, Y, Ancho FROM DisenoMesaSlot WHERE DisenoId=$id ORDER BY Slot";
            cmd.Parameters.AddWithValue("$id", disenoId);
            using var reader = cmd.ExecuteReader();
            var vistaMesa = new Vistas.MesaEstacionControl();
            var mesa = vistaMesa.Mesa;
            while (reader.Read())
            {
                int numero = reader.GetInt32(0);
                var slot = slots.FirstOrDefault(s => s.Slot == numero);
                var texto = slot == null ? $"Slot {numero}\nNo configurado" : $"Slot {numero}\n{slot.BinTexto}\n{slot.ParteTexto}";
                var tarjeta = new Border { Width = reader.GetDouble(3) > 190 ? 220 : 165, Height = 115, Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(25, 35, 39)), BorderBrush = System.Windows.Media.Brushes.LightBlue, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = new TextBlock { Text = texto, Foreground = System.Windows.Media.Brushes.White, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(5) } };
                Canvas.SetLeft(tarjeta, Math.Clamp(reader.GetDouble(1), 0, mesa.Width - tarjeta.Width)); Canvas.SetTop(tarjeta, Math.Clamp(reader.GetDouble(2), 0, mesa.Height - tarjeta.Height)); mesa.Children.Add(tarjeta);
            }
            if (mesa.Children.Count == 0) { MessageBox.Show("Esta estación todavía no tiene un diseño guardado."); return; }
            var ventana = new Window { Title = $"Mesa virtual - estación {estacionActual}", Owner = this, Width = 960, Height = 600, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = vistaMesa } };
            ventana.ShowDialog();
        }
        catch (Exception ex) { MessageBox.Show($"No se pudo mostrar la mesa: {ex.Message}"); }
    }

    private void MostrarEstacionActual()
    {
        ConfiguracionEstacionSmartBins configuracion = mapeo.ObtenerConfiguraciones()
            .Single(x => x.NumeroEstacion == estacionActual);

        TxtTituloEstacion.Text = $"Preparar estación {estacionActual}";
        TxtDispositivo.Text = configuracion.IdDispositivo;
        TxtCantidadSlots.Text = configuracion.Slots.Count.ToString();
        TxtResumenSlots.Text = $"{configuracion.Slots.Count} slots configurados · {configuracion.Slots.Count(slot => mapeo.ObtenerAsignacion(configuracion.IdDispositivo, slot) is null)} disponibles";

        slots.Clear();
        foreach (int numeroSlot in configuracion.Slots)
        {
            var visual = new SlotPreparacionVisual
            {
                NumeroEstacion = configuracion.NumeroEstacion,
                IdDispositivo = configuracion.IdDispositivo,
                Slot = numeroSlot
            };
            AsignacionSmartBin? asignacion = mapeo.ObtenerAsignacion(configuracion.IdDispositivo, numeroSlot);
            if (asignacion is not null)
                visual.AplicarAsignacion(asignacion);
            slots.Add(visual);
        }
        ListaSlots.ItemsSource = slots;
        ListaComponentes.ItemsSource = new ObservableCollection<ElementoPreparacion>(plan.Where(x => x.Estacion == estacionActual));
        LimpiarBinPendienteVisual("Seleccione un material y escanee el código de barras del bin.");
    }

    private void AplicarConfiguracionEstacion_Click(object sender, RoutedEventArgs e)
    {
        if (estacionActual <= 0)
            return;

        if (mapeo.ObtenerAsignacionesDeEstacion(estacionActual).Count > 0)
        {
            MostrarEstado("La configuración física no puede cambiarse después de asignar un bin. Inicie una nueva preparación si hace falta.", true);
            return;
        }

        string idDispositivo = TxtDispositivo.Text.Trim();
        if (string.IsNullOrWhiteSpace(idDispositivo) ||
            !int.TryParse(TxtCantidadSlots.Text, out int cantidadSlots) ||
            cantidadSlots < 1)
        {
            MostrarEstado("Indique un identificador de dispositivo y una cantidad válida de slots físicos.", true);
            return;
        }

        try
        {
            mapeo.ReemplazarConfiguracionEstacion(new ConfiguracionEstacionSmartBins
            {
                NumeroEstacion = estacionActual,
                IdDispositivo = idDispositivo,
                Slots = Enumerable.Range(1, cantidadSlots).ToArray()
            });
            MostrarEstacionActual();
            MostrarEstado("Configuración física actualizada. Ya puede escanear bins.");
        }
        catch (Exception ex)
        {
            MostrarEstado(ex.Message, true);
        }
    }

    private void ListaComponentes_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ListaComponentes.SelectedItem is not ElementoPreparacion componente || preparado.BinPendiente is not null)
            return;

        TxtPartePendiente.Text = componente.NumeroParte;
        TxtBinPendiente.Text = string.IsNullOrWhiteSpace(componente.Bin) ? "Aún no escaneado" : componente.Bin;
        TxtEstadoPreparado.Text = componente.EstadoDescripcion;
    }

    private async void EscanearBin_Click(object sender, RoutedEventArgs e) => await EscanearBinActualAsync();

    private async void TxtCodigoBin_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        e.Handled = true;
        await EscanearBinActualAsync();
    }

    private async Task EscanearBinActualAsync()
    {
        if (ListaComponentes.SelectedItem is not ElementoPreparacion componente)
        {
            MostrarEstado("Seleccione primero el material que se va a cargar.", true);
            return;
        }

        if (preparado.BinPendiente is not null)
        {
            MostrarEstado("Hay un bin esperando detección. Conéctelo o use la simulación antes de escanear otro.", true);
            return;
        }

        string codigoBin = TxtCodigoBin.Text.Trim();
        if (!await datos.ExisteBinAsync(codigoBin))
        {
            MostrarEstado("El código de barras no corresponde a un bin registrado.", true);
            return;
        }

        try
        {
            elementoPendiente = componente;
            preparado.EscanearBin(new BinPendientePreparacion
            {
                Ensamble = ensambleActivo?.Nombre ?? string.Empty,
                NumeroEstacion = componente.Estacion,
                BinId = codigoBin,
                NumeroParte = componente.NumeroParte
            });
            TxtCodigoBin.Clear();
            TxtCodigoBin.Focus();
        }
        catch (Exception ex)
        {
            elementoPendiente = null;
            MostrarEstado(ex.Message, true);
        }
    }

    private async void SimularConexion_Click(object sender, RoutedEventArgs e)
    {
        ComunicacionSimuladaService? simulacion = comunicacionSimulada;
        if (simulacion is null)
            return;

        if (sender is not Button { Tag: SlotPreparacionVisual slot })
            return;

        if (preparado.BinPendiente is null)
        {
            MostrarEstado("Escanee un bin antes de simular la detección física.", true);
            return;
        }

        ultimoSlotSimulado = slot;
        await simulacion.SimularEventoAsync(new EventoSmartBin
        {
            Id = slot.IdDispositivo,
            Slot = slot.Slot,
            Hora = DateTime.Now.ToString("HH:mm:ss"),
            Evento = DetectorUbicacionSmartBinsService.EventoBinConectado
        });
    }

    private async void SimularDesconexion_Click(object sender, RoutedEventArgs e)
    {
        ComunicacionSimuladaService? simulacion = comunicacionSimulada;
        if (simulacion is null)
            return;

        if (ultimoSlotSimulado is null)
        {
            MostrarEstado("Aún no hay un slot simulado para desconectar.", true);
            return;
        }

        await simulacion.SimularEventoAsync(new EventoSmartBin
        {
            Id = ultimoSlotSimulado.IdDispositivo,
            Slot = ultimoSlotSimulado.Slot,
            Hora = DateTime.Now.ToString("HH:mm:ss"),
            Evento = DetectorUbicacionSmartBinsService.EventoBinDesconectado
        });
    }

    private void ConfirmarBin_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ElementoPreparacion elemento })
            return;

        if (elemento.Estado != "DETECTADO" || string.IsNullOrWhiteSpace(elemento.Bin))
        {
            MostrarEstado("Primero escanee el bin y espere la detección física del slot.", true);
            return;
        }

        try
        {
            preparado.ConfirmarPreparado(elemento.Bin);
        }
        catch (Exception ex)
        {
            MostrarEstado(ex.Message, true);
        }
    }

    private void AplicarAsignacion(AsignacionSmartBin asignacion)
    {
        ElementoPreparacion? elemento = elementoPendiente;
        if (elemento is null)
        {
            MostrarEstado($"Se detectó {asignacion.BinId} en Slot {asignacion.Slot}, pero no se encontró el material pendiente.", true);
            return;
        }

        foreach (ElementoPreparacion anterior in plan.Where(x =>
                     !ReferenceEquals(x, elemento) &&
                     string.Equals(x.Bin, asignacion.BinId, StringComparison.OrdinalIgnoreCase)))
        {
            anterior.LiberarUbicacion();
        }

        elemento.AplicarAsignacion(asignacion);
        slots.SingleOrDefault(x => x.IdDispositivo == asignacion.IdDispositivo && x.Slot == asignacion.Slot)
            ?.AplicarAsignacion(asignacion);
        elementoPendiente = null;
        MostrarEstado($"Bin detectado en {asignacion.IdDispositivo} · Slot {asignacion.Slot}. Confirme para dejarlo preparado.");
        ActualizarProgreso();
    }

    private void AplicarBinPreparado(AsignacionSmartBin asignacion)
    {
        ElementoPreparacion? elemento = plan.FirstOrDefault(x => string.Equals(x.Bin, asignacion.BinId, StringComparison.OrdinalIgnoreCase));
        elemento?.AplicarAsignacion(asignacion);
        slots.SingleOrDefault(x => x.IdDispositivo == asignacion.IdDispositivo && x.Slot == asignacion.Slot)
            ?.AplicarAsignacion(asignacion);
        MostrarEstado($"{asignacion.BinId} está preparado y disponible para Producción.");
        ActualizarProgreso();
    }

    private void AplicarUbicacionLiberada(AsignacionSmartBin asignacion)
    {
        ElementoPreparacion? elemento = plan.FirstOrDefault(x => string.Equals(x.Bin, asignacion.BinId, StringComparison.OrdinalIgnoreCase));
        elemento?.LiberarUbicacion();
        slots.SingleOrDefault(x => x.IdDispositivo == asignacion.IdDispositivo && x.Slot == asignacion.Slot)
            ?.Liberar();
        MostrarEstado($"Se liberó {asignacion.IdDispositivo} · Slot {asignacion.Slot}.");
        ActualizarProgreso();
    }

    private void MostrarBinPendiente(BinPendientePreparacion bin)
    {
        TxtBinPendiente.Text = bin.BinId;
        TxtPartePendiente.Text = bin.NumeroParte;
        TxtEstadoPreparado.Text = "Esperando detección física…";
    }

    private void LimpiarBinPendienteVisual(string estado)
    {
        TxtBinPendiente.Text = "Sin bin pendiente";
        TxtPartePendiente.Text = "Seleccione material";
        TxtEstadoPreparado.Text = estado;
    }

    private void MostrarEstado(string estado, bool esError = false)
    {
        TxtEstadoPreparado.Text = estado;
        TxtEstadoPreparado.Foreground = esError
            ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(180, 35, 24))
            : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 94, 184));
    }

    private void ActualizarProgreso()
    {
        int confirmados = plan.Count(x => x.Confirmado);
        BarraProgreso.Value = plan.Count == 0 ? 0 : confirmados * 100d / plan.Count;
        TxtProgreso.Text = $"{confirmados} de {plan.Count} bins preparados";
        BtnFinalizar.IsEnabled = plan.Count > 0 && confirmados == plan.Count;
    }

    private void BtnCambiar_Click(object sender, RoutedEventArgs e)
    {
        plan.Clear();
        slots.Clear();
        estacionesOrdenadas.Clear();
        elementoPendiente = null;
        ensambleActivo = null;
        PanelGuia.Visibility = Visibility.Collapsed;
        PanelSeleccion.Visibility = Visibility.Visible;
        ListaModelos.SelectedIndex = -1;
        TxtBuscarModelo.Text = string.Empty;
        _ = CargarModelosAsync();
        TarjetaResumen.Visibility = Visibility.Collapsed;
        BtnComenzar.IsEnabled = false;
    }

    private void BtnFinalizar_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            "Todas las estaciones están preparadas. El mapeo Bin + Parte + Estación + Dispositivo + Slot quedó disponible para Producción.",
            "Preparación completada",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void EnLaInterfaz(Action accion)
    {
        if (Dispatcher.CheckAccess())
            accion();
        else
            Dispatcher.BeginInvoke(accion);
    }

    private static string Valor(string valor) => string.IsNullOrWhiteSpace(valor) ? "No especificada" : valor;
}
