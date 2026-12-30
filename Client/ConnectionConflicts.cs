using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Windows;
using Microsoft.Win32;

namespace BlankLink.Client;

public partial class MainWindow
{
    private bool checkingConflicts;

    private async void CheckStartupConflicts(object? sender, EventArgs args)
    {
        if (closing || Busy || !IsActive || !IsVisible || WindowState==WindowState.Minimized) return;
        try { await ResolveConflicts(true); }
        catch (Exception) { SetStatus("Не удалось проверить сетевые программы. Повторите запуск профиля.",true); }
    }

    private static bool HasTunnelOrProxy()
    {
        using var settings = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings");
        if (settings?.GetValue("ProxyEnable") is 1 && settings.GetValue("ProxyServer") is string proxy &&
            (proxy.Contains("127.0.0.1:") || proxy.Contains("localhost:",StringComparison.OrdinalIgnoreCase))) return true;
        string[] markers = ["Wintun","WireGuard","TAP-Windows","OpenVPN","sing-box","Happ","Amnezia"];
        return NetworkInterface.GetAllNetworkInterfaces().Any(adapter =>
            adapter.OperationalStatus==OperationalStatus.Up &&
            markers.Any(marker => (adapter.Name+" "+adapter.Description).Contains(marker,StringComparison.OrdinalIgnoreCase)));
    }

    private async Task ResolveConflicts(bool startup)
    {
        if (checkingConflicts) return;
        checkingConflicts=true;
        try
        {
            var names=new List<string>{"winws","winws2"};
            if (startup && HasTunnelOrProxy())
                names.AddRange(["Happ","AmneziaVPN","WireGuard","openvpn-gui","v2rayN","nekoray","sing-box"]);
            using var self=Process.GetCurrentProcess();
            foreach (string name in names)
            {
                bool module=name is "winws" or "winws2";
                var matches=Process.GetProcessesByName(name);
                try
                {
                    foreach (var other in matches)
                    {
                        if (closing || !IsVisible) return;
                        if (other.Id==engine.Pid) continue;
                        try
                        {
                            if (other.HasExited || other.SessionId!=self.SessionId) continue;
                            // Keep the handle open across the prompt so a reused PID cannot be targeted.
                            _=other.SafeHandle;
                            string? path=other.MainModule?.FileName;
                            if (path==null || !System.IO.Path.GetFileNameWithoutExtension(path).Equals(name,StringComparison.OrdinalIgnoreCase)) continue;
                            bool force=module && other.MainWindowHandle==IntPtr.Zero;
                            if (!module && other.MainWindowHandle==IntPtr.Zero)
                            {
                                SetStatus($"Возможен конфликт с {name}. Проверьте подключение VPN в трее.",true);
                                continue;
                            }
                            string reason=module ? "Второй сетевой модуль блокирует запуск профиля." :
                                "Обнаружен туннель или локальный прокси. Этот клиент может влиять на маршрутизацию. Закрытие окна может оставить VPN включённым.";
                            string action=force?"Принудительно завершить этот процесс?":"Запросить закрытие окна программы?";
                            var answer=MessageBox.Show(this,$"{reason}\n\n{path}\nPID {other.Id}\n\n{action} Соединение может прерваться.",
                                "Возможный конфликт подключения",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No);
                            if (answer!=MessageBoxResult.Yes || other.HasExited) continue;
                            if (force) other.Kill();
                            else if (!other.CloseMainWindow())
                            {
                                SetStatus($"Закройте {name} вручную.",true);
                                continue;
                            }
                            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(3));
                            try { await other.WaitForExitAsync(timeout.Token); }
                            catch(OperationCanceledException) { SetStatus($"{name} продолжает работать. Проверьте значок в трее.",true); }
                        }
                        catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
                        { SetStatus($"Проверьте {name} вручную. Процесс недоступен или уже закрыт.",true); }
                    }
                }
                finally { foreach(var match in matches) match.Dispose(); }
            }
        }
        finally { checkingConflicts=false; }
    }
}
