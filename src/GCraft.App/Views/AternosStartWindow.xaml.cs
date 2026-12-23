using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using GCraft.App.ViewModels;
using GCraft.Core.Catalog;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace GCraft.App.Views;

internal sealed class AternosStartPrompt(string dataRoot) : IAternosStartPrompt
{
    public async Task<AternosStartResult> WaitAsync(CatalogServer server, Func<CancellationToken, Task<bool>> waitForOnline,
        CancellationToken token)
    {
        await Task.Yield();
        token.ThrowIfCancellationRequested();
        var window = new AternosStartWindow(dataRoot, waitForOnline)
        {
            Owner = Application.Current.MainWindow
        };
        using var cancellation = token.Register(() => window.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (window.IsVisible) window.Close();
        })));
        window.ShowDialog();
        return window.Result;
    }
}

internal partial class AternosStartWindow : Window
{
    private const string PanelUrl = "https://aternos.org/server/";
    private const string BrowserHelp = "Para continuar con el inicio de sesión, abre Aternos en tu navegador.";
    private readonly CancellationTokenSource lifetime = new();
    private readonly string dataDirectory;
    private WebView2? web;
    private bool closed;

    internal AternosStartWindow(string dataRoot, Func<CancellationToken, Task<bool>> waitForOnline)
    {
        InitializeComponent();
        dataDirectory = Path.Combine(dataRoot, "Aternos");
        LoadPreference();
        Loaded += async (_, _) =>
        {
            var token = lifetime.Token;
            if (PreferBrowser.IsChecked == true)
            {
                CollapsePanel();
                OpenSystemPanel();
                await MonitorAsync(waitForOnline, token);
            }
            else
            {
                await Task.WhenAll(OpenEmbeddedPanelAsync(token), MonitorAsync(waitForOnline, token));
            }
        };
    }

    internal AternosStartResult Result { get; private set; } = AternosStartResult.Cancelled;

    private async Task MonitorAsync(Func<CancellationToken, Task<bool>> waitForOnline, CancellationToken token)
    {
        try
        {
            var ready = await waitForOnline(token);
            if (token.IsCancellationRequested) return;
            Result = ready ? AternosStartResult.Ready : AternosStartResult.TimedOut;
            Close();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private async Task OpenEmbeddedPanelAsync(CancellationToken token)
    {
        try
        {
            RequireLocalDirectory(dataDirectory);
            var userData = Path.Combine(dataDirectory, "WebView");
            RequireLocalDirectory(userData);
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: userData);
            if (token.IsCancellationRequested || BrowserFrame.Visibility != Visibility.Visible) return;

            var view = new WebView2();
            web = view;
            BrowserHost.Content = view;
            await view.EnsureCoreWebView2Async(environment);
            if (token.IsCancellationRequested || web != view) return;

            var browser = view.CoreWebView2;
            browser.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Dark;
            browser.Settings.AreHostObjectsAllowed = false;
            browser.Settings.IsWebMessageEnabled = false;
            browser.Settings.AreDevToolsEnabled = false;
            browser.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
            browser.DownloadStarting += (_, e) => e.Cancel = true;
            browser.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                Instructions.Text = BrowserHelp;
            };
            browser.NavigationStarting += (_, e) =>
            {
                if (IsPanelAddress(e.Uri)) return;
                e.Cancel = true;
                Instructions.Text = BrowserHelp;
            };
            browser.NavigationCompleted += (_, e) =>
            {
                if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                    Instructions.Text = "No se pudo cargar el panel integrado. Puedes abrirlo en el navegador.";
            };
            browser.ProcessFailed += (_, _) =>
                Instructions.Text = "El panel integrado dejó de responder. Puedes abrirlo en el navegador.";
            browser.Navigate(PanelUrl);
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or COMException or IOException or
            InvalidDataException or UnauthorizedAccessException or InvalidOperationException or Win32Exception or DllNotFoundException)
        {
            if (closed) return;
            ReleaseBrowser();
            CollapsePanel();
            Instructions.Text = "El panel integrado no está disponible. Abre Aternos en el navegador.";
        }
    }

    private static bool IsPanelAddress(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
        uri.IsDefaultPort && uri.UserInfo.Length == 0 && uri.IdnHost is "aternos.org" or "www.aternos.org";

    private void OpenExternalBrowser(object sender, RoutedEventArgs e) => OpenSystemPanel();

    private void OpenSystemPanel()
    {
        try
        {
            using var browser = Process.Start(new ProcessStartInfo(PanelUrl) { UseShellExecute = true });
            ReleaseBrowser();
            CollapsePanel();
            Instructions.Text = "Aternos se abrió en el navegador.";
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            Instructions.Text = "No se pudo abrir el navegador. Puedes visitar aternos.org y pulsar Iniciar.";
        }
    }

    private void CollapsePanel()
    {
        BrowserFrame.Visibility = Visibility.Collapsed;
        Width = 510;
        Height = MinHeight;
    }

    private void LoadPreference()
    {
        try
        {
            if (!Directory.Exists(dataDirectory)) return;
            RequireLocalDirectory(dataDirectory);
            var path = Path.Combine(dataDirectory, "open-in-browser");
            PreferBrowser.IsChecked = File.Exists(path) && !File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
    }

    private void SavePreference(object sender, RoutedEventArgs e)
    {
        try
        {
            RequireLocalDirectory(dataDirectory);
            var path = Path.Combine(dataDirectory, "open-in-browser");
            var exists = File.Exists(path);
            if (exists && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException();
            if (PreferBrowser.IsChecked == true)
            {
                if (!exists) File.Open(path, FileMode.CreateNew).Dispose();
            }
            else if (exists) File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Instructions.Text = "No se pudo guardar la preferencia de navegador.";
        }
    }

    private static void RequireLocalDirectory(string folder)
    {
        var directory = Directory.CreateDirectory(folder);
        if (directory.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException();
    }

    private void ReleaseBrowser()
    {
        if (web is not { } view) return;
        web = null;
        BrowserHost.Content = null;
        view.Dispose();
    }

    protected override void OnClosed(EventArgs e)
    {
        closed = true;
        lifetime.Cancel();
        ReleaseBrowser();
        lifetime.Dispose();
        base.OnClosed(e);
    }
}
