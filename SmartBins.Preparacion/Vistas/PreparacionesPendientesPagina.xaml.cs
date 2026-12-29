using System.Windows;
using System.Windows.Controls;
using SmartBins.Datos;
using SmartBins.Preparacion.Datos;

namespace SmartBins.Preparacion.Vistas;

public partial class PreparacionesPendientesPagina : Page
{
    private readonly PlanVirtualDatos datos = new();
    private readonly PreparacionDatos modelos = new();
    private sealed record VistaPreparacion(PreparacionPendiente Datos, string Estado)
    {
        public string Modelo => Datos.Modelo;
        public string Ubicacion => $"{Datos.Linea} · Estación {Datos.EstacionFisica} · Distribución {Datos.Distribucion} (estación del modelo {Datos.EstacionModelo})";
        public string FechaTexto => Datos.Actualizada.HasValue ? $"Actualizada: {Datos.Actualizada.Value.ToLocalTime():dd/MM/yyyy HH:mm}" : "Fecha anterior no disponible";
    }

    public PreparacionesPendientesPagina()
    {
        InitializeComponent();
        Loaded += async (_, _) => await CargarAsync();
    }

    private async void Actualizar_Click(object sender, RoutedEventArgs e) => await CargarAsync();

    private async void Eliminar_Click(object sender, RoutedEventArgs e)
    {
        if (ListaPreparaciones.SelectedItem is not VistaPreparacion vista) return;
        var p = vista.Datos;
        if (MessageBox.Show(
            $"¿Eliminar la preparación virtual del modelo '{p.Modelo}' para {p.Linea}, estación {p.EstacionFisica}, distribución {p.Distribucion}?\n\nSe quitarán sus asignaciones virtuales. El modelo y el diseño de estación se conservarán.",
            "Eliminar preparación", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try
        {
            datos.EliminarPreparacion(p.Modelo, p.EstacionModelo);
            await CargarAsync();
        }
        catch (Exception ex) { MessageBox.Show($"No se pudo eliminar la preparación: {ex.Message}"); }
    }

    private async Task CargarAsync()
    {
        try
        {
            using (var con = AlmacenamientoLocal.Abrir()) DisenosEstacionDatos.Preparar(con);
            var preparaciones = datos.ObtenerPreparacionesPendientes();
            var vistas = new List<VistaPreparacion>();
            foreach (var p in preparaciones)
            {
                var plan = (await modelos.CrearPlanAsync(p.Modelo)).Where(x => x.Estacion == p.EstacionModelo).ToList();
                var asignaciones = datos.ObtenerAsignaciones(p.Modelo, p.EstacionModelo);
                var diseno = datos.ObtenerDisenoPreparado(p.Modelo, p.EstacionModelo);
                int validas = asignaciones.Count(a => plan.Any(x => x.Orden == a.Orden && x.NumeroParte == a.NumeroParte) && diseno != null && diseno.Slots.Any(s => s.Numero == a.Slot));
                string estado = plan.Count > 0 && validas == plan.Count && asignaciones.Count == plan.Count
                    ? "Plan virtual completo · carga física pendiente"
                    : $"En preparación · {validas} de {plan.Count} materiales asignados";
                vistas.Add(new VistaPreparacion(p, estado));
            }
            ListaPreparaciones.ItemsSource = vistas;
            TxtConteo.Text = vistas.Count == 0 ? "No hay preparaciones guardadas." : $"{vistas.Count} preparación(es) guardada(s)";
            TxtDetalle.Text = "Selecciona una preparación"; GridMateriales.ItemsSource = null;
        }
        catch (Exception ex) { MessageBox.Show($"No se pudieron cargar las preparaciones: {ex.Message}"); }
    }

    private void Preparacion_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        BtnEliminar.IsEnabled = ListaPreparaciones.SelectedItem is VistaPreparacion;
        if (ListaPreparaciones.SelectedItem is not VistaPreparacion vista) { GridMateriales.ItemsSource = null; return; }
        try
        {
            var p = vista.Datos;
            var diseno = datos.ObtenerDisenoPreparado(p.Modelo, p.EstacionModelo);
            var asignaciones = datos.ObtenerAsignaciones(p.Modelo, p.EstacionModelo);
            TxtDetalle.Text = $"{p.Modelo} · {p.Linea} · Estación {p.EstacionFisica} · {p.Distribucion}";
            GridMateriales.ItemsSource = asignaciones.Select(a =>
            {
                var slot = diseno?.Slots.FirstOrDefault(s => s.Numero == a.Slot);
                return new { a.Slot, a.NumeroParte, Tamano = slot == null ? "No disponible" : slot.Ancho > 190 ? "Ancho" : "Estándar", Bin = "Por escanear" };
            }).ToList();
        }
        catch (Exception ex) { MessageBox.Show($"No se pudo mostrar el detalle: {ex.Message}"); }
    }
}
