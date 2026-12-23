using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace GCraft.Publisher;

public partial class MainWindow : Window
{
    private readonly PublisherViewModel model;

    public MainWindow()
    {
        InitializeComponent();
        var workspace = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ZLauncherPublisher");
        model = new PublisherViewModel(AppContext.BaseDirectory, workspace);
        DataContext = model;
        model.ConfirmPublication = ConfirmPublication;
        Loaded += async (_, _) => await model.InitializeAsync();
        Closing += (_, e) =>
        {
            if (!model.IsBusy) return;
            model.CancelOnClose();
            e.Cancel = true;
        };
        Closed += (_, _) => model.CleanUp();
    }

    private bool ConfirmPublication(Publication plan)
    {
        if (plan.RemovedServerName is { } name)
        {
            return MessageBox.Show(this, $"¿Quitar {name} ({plan.Server}) del catálogo público de ZL?",
                "Publicar la retirada del servidor", MessageBoxButton.OKCancel, MessageBoxImage.Warning,
                MessageBoxResult.Cancel) == MessageBoxResult.OK;
        }

        return MessageBox.Show(this,
            "Los archivos de la vista previa serán públicos en GitHub. Confirma que puedes distribuirlos.",
            "Publicar en GCraft.Catalog", MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK;
    }

    private async void ChooseInstance(object sender, RoutedEventArgs args)
    {
        var picker = new OpenFolderDialog { Title = "Selecciona la carpeta minecraft", InitialDirectory = model.Instance };
        if (picker.ShowDialog(this) == true) await model.ChangeInstanceAsync(picker.FolderName);
    }

    private void ChooseKey(object sender, RoutedEventArgs args)
    {
        var picker = new OpenFileDialog
        {
            Title = "Selecciona la clave del catálogo",
            FileName = "publisher.dpapi",
            Filter = "Clave del catálogo (*.dpapi)|*.dpapi"
        };
        if (picker.ShowDialog(this) == true) model.SelectKey(picker.FileName);
    }

    private void Discard(object sender, RoutedEventArgs args) => model.Discard();
}
