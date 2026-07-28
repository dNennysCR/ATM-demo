namespace ATM.Client.Services;

public class NotificationService
{
    public event Action<string, string>? OnNotify;

    public void Success(string message) => OnNotify?.Invoke("success", message);
    public void Error(string message) => OnNotify?.Invoke("error", message);
    public void Info(string message) => OnNotify?.Invoke("info", message);
}
