using System.ComponentModel;
using GCraft.Core.Catalog;

namespace GCraft.App.ViewModels;

public sealed class ServerStatusCard
    : INotifyPropertyChanged
{
    private readonly CatalogServer server;
    private ServerStatus? status;
    private bool checking;

    internal ServerStatusCard(CatalogServer server) => this.server = server;

    public event PropertyChangedEventHandler? PropertyChanged;
    public bool IsChecking => checking;
    public bool IsOnline => status?.Availability == ServerAvailability.Online;
    public string Label => status switch
    {
        { Availability: ServerAvailability.Online, Players: >= 0 and var players, Capacity: > 0 and var capacity } =>
            $"En línea · {players}/{capacity}",
        { Availability: ServerAvailability.Online } => "En línea",
        { Availability: ServerAvailability.Offline } => "Desconectado",
        { Availability: ServerAvailability.NoResponse } => "Sin respuesta",
        _ => checking ? "Consultando…" : "Sin consultar"
    };

    internal bool Matches(CatalogServer other) => server.Port == other.Port &&
        server.MinecraftVersion == other.MinecraftVersion &&
        server.Host.Equals(other.Host, StringComparison.OrdinalIgnoreCase);

    internal void Begin()
    {
        checking = true;
        Changed();
    }

    internal void Complete(ServerStatus? result = null)
    {
        if (result is not null) status = result;
        checking = false;
        Changed();
    }

    private void Changed() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}
