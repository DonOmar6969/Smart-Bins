using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SmartBins.Core.Servicios.Comunicacion;
using SmartBins.Preparacion.Datos;

namespace SmartBins.Preparacion.Vistas;

public partial class SimulacionCargaVentana : Window
{
    private readonly EstacionVirtual diseno;
    private readonly List<AsignacionVirtual> asignaciones;
    private readonly VerificacionCargaFisica verificacion;
    private readonly PreparacionDatos datos = new();

    public SimulacionCargaVentana(EstacionVirtual estacion, List<AsignacionVirtual> bins)
    {
        diseno = estacion; asignaciones = bins;
        verificacion = new VerificacionCargaFisica(bins.Select(b => new MaterialPlanificado(b.NumeroParte, b.Slot)));
        InitializeComponent(); Dibujar(); Estado();
    }

    private async void Escanear_Click(object sender, RoutedEventArgs e) => await EscanearAsync();
    private async void Bin_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; await EscanearAsync(); } }
    private async Task EscanearAsync()
    {
        try
        {
            string codigo = TxtBin.Text.Trim();
            var material = verificacion.MaterialSeleccionado;
            if (material == null) throw new InvalidOperationException("Selecciona primero el material en la mesa.");
            if (!await datos.ExisteBinAsync(codigo)) throw new InvalidOperationException("El código no corresponde a un bin registrado.");
            if (verificacion.MaterialSeleccionado != material) return;
            verificacion.Escanear(codigo); TxtBin.Clear(); Dibujar(); Estado();
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Simulación", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void Slot_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: int slot }) return;
        try
        {
            if (verificacion.BinPendiente == null) verificacion.SeleccionarSlot(slot);
            else verificacion.DetectarColocacion(slot);
            Dibujar(); Estado(); TxtBin.Focus();
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Simulación", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void CancelarPendiente_Click(object sender, RoutedEventArgs e) { verificacion.CancelarPendiente(); Dibujar(); Estado(); }
    private void Estado() => TxtEstado.Text = verificacion.Completa
        ? "Simulación completada. No se confirmó ninguna colocación física ni se liberó Producción."
        : verificacion.MaterialSeleccionado is { } material
            ? verificacion.BinPendiente is { } bin
                ? $"SIMULACIÓN: coloca {bin} ({material.NumeroParte}) en el slot {material.Slot}. Verificados: {verificacion.TotalVerificados}/{verificacion.Total}."
                : $"SIMULACIÓN: escanea un bin para {material.NumeroParte} en el slot {material.Slot}."
            : $"SIMULACIÓN: selecciona el material en la mesa. Verificados: {verificacion.TotalVerificados}/{verificacion.Total}.";
    private void Dibujar()
    {
        var vista = new MesaEstacionControl();
        foreach (var slot in diseno.Slots)
        {
            var bin = asignaciones.FirstOrDefault(a => a.Slot == slot.Numero);
            bool pendiente = verificacion.MaterialSeleccionado?.Slot == slot.Numero;
            var verificado = verificacion.ObtenerVerificado(slot.Numero);
            double ancho = slot.Ancho > 190 ? 220 : 165;
            var boton = new Button { Width = ancho, Height = 115, Padding = new Thickness(8), Tag = slot.Numero,
                Background = pendiente ? new SolidColorBrush(Color.FromRgb(151, 104, 19)) : verificado != null ? new SolidColorBrush(Color.FromRgb(24, 83, 68)) : new SolidColorBrush(Color.FromRgb(25,35,39)),
                BorderBrush = Brushes.LightBlue,
                Content = new TextBlock { Text = bin == null ? $"Slot {slot.Numero}\nSin asignar" : $"Slot {slot.Numero}\n{bin.NumeroParte}\n{(verificado != null ? $"{verificado.Codigo} · SIMULADO" : "Pendiente")}", Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap } };
            boton.Click += Slot_Click;
            Canvas.SetLeft(boton, Math.Clamp(slot.X, 0, vista.Mesa.Width - ancho));
            Canvas.SetTop(boton, Math.Clamp(slot.Y, 0, vista.Mesa.Height - boton.Height)); vista.Mesa.Children.Add(boton);
        }
        ContenidoMesa.Content = vista;
    }
    private void Cerrar_Click(object sender, RoutedEventArgs e) => Close();
}
