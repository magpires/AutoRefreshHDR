namespace Shared.Services;

public static class UpdateShutdownSignal
{
    public static string GetEventName(int processId) => $"Local\\AutoRefreshHDR.UpdateShutdown.{processId}";
}
