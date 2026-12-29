using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SmartBins.Preparacion.Datos;
using SmartBins.Preparacion.Modelos;

namespace SmartBins.Preparacion.Vistas;

public partial class PreparacionVirtualVentana : Window
{
    private readonly string modelo;
    private readonly List<ElementoPreparacion> plan;
    private readonly PlanVirtualDatos virtualDatos = new();
    private EstacionVirtual? diseno;
    private List<AsignacionVirtual> asignaciones = new();
    private int estacion;

    public PreparacionVirtualVentana(EnsambleOpcion ensamble, List<ElementoPreparacion> elementos)
    {
        modelo = ensamble.Nombre; plan = elementos;
        InitializeComponent();
        TxtModelo.Text = $"Preparar modelo: {ensamble.Descripcion}";
        CmbEstacion.ItemsSource = plan.Select(p => p.Estacion).Distinct().OrderBy(n => n).ToList();
        CmbEstacion.SelectedIndex = 0;
    }

    private void Estacion_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (CmbEstacion.SelectedItem is not int numero) return;
        estacion = numero;
        try { Recargar(); }
        catch (Exception ex) { MostrarError(ex.Message); }
    }

    private void Recargar()
    {
        diseno = virtualDatos.ObtenerDisenoPreparado(modelo, estacion);
        asignaciones = virtualDatos.ObtenerAsignaciones(modelo, estacion);
        foreach (var item in plan.Where(p => p.Estacion == estacion))
        {
            item.Bin = ""; item.Slot = null; item.Estado = "Sin asignar"; item.Confirmado = false;
            var asignada = asignaciones.FirstOrDefault(a => a.Orden == item.Orden && a.NumeroParte == item.NumeroParte);
            if (asignada != null) { item.Slot = asignada.Slot; item.Estado = $"Slot {asignada.Slot}"; item.Confirmado = true; }
        }
        ListaMateriales.ItemsSource = plan.Where(p => p.Estacion == estacion).ToList();
        TxtDiseno.Text = diseno == null ? "Elige una estación virtual para comenzar." : $"{diseno.Linea} · Estación {diseno.Estacion} · Distribución {diseno.Distribucion}\n{diseno.Slots.Count} slots";
        TxtInstruccion.Text = diseno == null ? "Selecciona una estación virtual." : "Selecciona un componente y haz clic en un slot libre.";
        TxtEstado.Text = $"{asignaciones.Count} de {plan.Count(p => p.Estacion == estacion)} componentes asignados virtualmente.";
        if (asignaciones.Any(a => diseno == null || !diseno.Slots.Any(s => s.Numero == a.Slot) || !plan.Any(p => p.Estacion == estacion && p.Orden == a.Orden && p.NumeroParte == a.NumeroParte)))
            TxtEstado.Text += " Hay asignaciones que ya no coinciden con el diseño o el modelo; revísalas antes de continuar.";
        DibujarMesa();
    }

    private void ElegirDiseno_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var selector = new SeleccionarDisenoVentana { Owner = this };
            if (selector.ShowDialog() != true || selector.DisenoSeleccionado is not long id) return;
            var nuevo = virtualDatos.ObtenerDiseno(id);
            if (nuevo.Slots.Count == 0) { MessageBox.Show("El diseño no contiene slots. Agrega slots antes de utilizarlo."); return; }
            bool reemplazar = diseno != null && diseno.Id != id;
            if (reemplazar && asignaciones.Count > 0 && MessageBox.Show("Cambiar de diseño quitará las asignaciones virtuales de esta estación del modelo. ¿Continuar?", "Cambiar diseño", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            virtualDatos.ElegirDiseno(modelo, estacion, id, reemplazar);
            Recargar();
        }
        catch (Exception ex) { MostrarError(ex.Message); }
    }

    private void DibujarMesa()
    {
        if (diseno == null) { ContenidoMesa.Content = null; return; }
        var vista = new MesaEstacionControl();
        foreach (var slot in diseno.Slots)
        {
            var asignacion = asignaciones.FirstOrDefault(a => a.Slot == slot.Numero);
            double ancho = slot.Ancho > 190 ? 220 : 165;
            var boton = new Button { Width = ancho, Height = 115, Padding = new Thickness(8), Tag = slot.Numero,
                Background = asignacion == null ? new SolidColorBrush(Color.FromRgb(25,35,39)) : new SolidColorBrush(Color.FromRgb(24,83,68)),
                BorderBrush = Brushes.LightBlue,
                Content = new TextBlock { Text = asignacion == null ? $"Slot {slot.Numero}\nLibre" : $"Slot {slot.Numero}\n{asignacion.NumeroParte}", Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis } };
            boton.Click += Slot_Click;
            Canvas.SetLeft(boton, Math.Clamp(slot.X, 0, vista.Mesa.Width - ancho));
            Canvas.SetTop(boton, Math.Clamp(slot.Y, 0, vista.Mesa.Height - boton.Height)); vista.Mesa.Children.Add(boton);
        }
        ContenidoMesa.Content = vista;
    }

    private void Material_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ListaMateriales.SelectedItem is ElementoPreparacion componente && !componente.Confirmado)
            TxtEstado.Text = $"Selecciona el slot para {componente.NumeroParte}.";
    }

    private void Slot_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: int slot } || diseno == null) return;
        if (ListaMateriales.SelectedItem is not ElementoPreparacion componente) { MessageBox.Show("Selecciona primero un componente."); return; }
        if (componente.Confirmado) { MessageBox.Show("Este componente ya tiene una asignación. Quítala para cambiarla."); return; }
        if (string.IsNullOrWhiteSpace(componente.NumeroParte)) { MessageBox.Show("El componente no tiene número de parte. Corrígelo antes de prepararlo."); return; }
        if (asignaciones.Any(a => a.Slot == slot)) { MessageBox.Show("Este slot ya está ocupado en la preparación virtual."); return; }
        if (MessageBox.Show($"¿Asignar el componente {componente.NumeroParte} al slot {slot}?", "Confirmar asignación virtual", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            virtualDatos.GuardarAsignacion(modelo, estacion, diseno.Id, componente.Orden, componente.NumeroParte, slot);
            Recargar();
        }
        catch (Exception ex) { MostrarError(ex.Message); }
    }

    private void Quitar_Click(object sender, RoutedEventArgs e)
    {
        if (ListaMateriales.SelectedItem is not ElementoPreparacion componente || !componente.Confirmado) { MessageBox.Show("Selecciona un componente con asignación virtual."); return; }
        if (MessageBox.Show("¿Quitar la asignación virtual del componente?", "Quitar asignación", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        try { virtualDatos.QuitarAsignacion(modelo, estacion, componente.Orden); Recargar(); }
        catch (Exception ex) { MostrarError(ex.Message); }
    }

    private void SimularCarga_Click(object sender, RoutedEventArgs e)
    {
        if (diseno == null) { MessageBox.Show("Selecciona una estación virtual."); return; }
        var componentes = plan.Where(p => p.Estacion == estacion).ToList();
        if (componentes.Count == 0 || componentes.Any(p => !p.Confirmado) || asignaciones.Count != componentes.Count ||
            asignaciones.Any(a => !diseno.Slots.Any(s => s.Numero == a.Slot)))
        { MessageBox.Show("Completa y revisa las asignaciones virtuales de esta estación antes de simular la carga."); return; }
        try { new SimulacionCargaVentana(diseno, asignaciones) { Owner = this }.ShowDialog(); }
        catch (Exception ex) { MostrarError(ex.Message); }
    }

    private void MostrarError(string mensaje) => MessageBox.Show(mensaje, "Preparación virtual", MessageBoxButton.OK, MessageBoxImage.Warning);
    private void Cerrar_Click(object sender, RoutedEventArgs e) => Close();
}
