using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

class Launcher
{
    static void Main()
    {
        Console.WriteLine("=========================================");
        Console.WriteLine("  Antigravity VPN Launcher & Diagnostics");
        Console.WriteLine("=========================================\n");

        // Шаг 1: Ручной выбор VPN-клиента из списка
        Console.WriteLine("[1/6] Выберите ваш VPN-клиент:");
        Console.WriteLine("      1. Hiddify");
        Console.WriteLine("      2. v2ray / v2rayN / xray");
        Console.WriteLine("      3. Happ");
        Console.WriteLine("      4. Clash / sing-box");
        Console.WriteLine("      5. Другой (ввести порт вручную)");

        int choice = 0;
        while (choice < 1 || choice > 5)
        {
            Console.Write("\n      Введите номер (1-5): ");
            int.TryParse(Console.ReadLine(), out choice);
            if (choice < 1 || choice > 5)
                Console.WriteLine("      [Ошибка] Введите число от 1 до 5.");
        }

        string selectedClient;
        int[] clientPorts;

        switch (choice)
        {
            case 1:
                selectedClient = "Hiddify";
                clientPorts = new[] { 12334, 2334 };
                break;
            case 2:
                selectedClient = "v2ray / v2rayN / xray";
                clientPorts = new[] { 10809, 10808 };
                break;
            case 3:
                selectedClient = "Happ";
                clientPorts = new[] { 12334, 10809, 2080 };
                break;
            case 4:
                selectedClient = "Clash / sing-box";
                clientPorts = new[] { 7890, 2080 };
                break;
            default:
                selectedClient = "Другой (ручной ввод)";
                clientPorts = Array.Empty<int>();
                break;
        }

        Console.WriteLine($"      [ОК] Выбран клиент: {selectedClient}\n");

        // Шаг 2: Определение локального HTTP-порта прокси
        Console.WriteLine("[2/6] Определение локального HTTP-порта прокси...");
        int? port = choice != 5 ? DetectLocalProxyPort(clientPorts) : null;

        if (port == null)
        {
            if (choice != 5)
                Console.WriteLine("      [Инфо] Автоматически определить порт не удалось.");

            Console.Write("      Введите локальный HTTP-порт вручную (например, 12334): ");
            if (int.TryParse(Console.ReadLine(), out int manualPort) && manualPort > 0 && manualPort <= 65535)
            {
                port = manualPort;
            }
            else
            {
                Console.WriteLine("[Ошибка] Введен некорректный порт. Работа остановлена.");
                WaitExit();
                return;
            }
        }

        string proxyUrl = $"http://127.0.0.1:{port}";
        Console.WriteLine($"      [ОК] Используемый прокси: {proxyUrl}\n");

        // Шаг 3: Завершение старых процессов Antigravity
        Console.WriteLine("[3/6] Проверка и закрытие старых процессов Antigravity / language_server...");
        KillExistingProcesses();

        // Шаг 4: Проверка внешнего IP и страны через прокси
        Console.WriteLine($"\n[4/6] Проверка региона прокси ({proxyUrl}) через ipinfo.io...");
        Console.WriteLine("      (Убедитесь, что в поле country указана поддерживаемая страна, например US)");
        RunProcess("curl.exe", $"-s --proxy {proxyUrl} --connect-timeout 10 https://ipinfo.io/json");
        Console.WriteLine("\n");

        // Шаг 5: PowerShell-диагностика и тест Google API
        Console.WriteLine("[5/6] PowerShell-диагностика и проверка Google API...");
        string psDiagnostic = """
            Write-Host "`n===== WINDOWS SYSTEM PROXY =====" -ForegroundColor Cyan
            Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings' |
            Select-Object ProxyEnable, ProxyServer, AutoConfigURL | Format-List

            Write-Host "`n===== WINHTTP PROXY =====" -ForegroundColor Cyan
            netsh winhttp show proxy

            Write-Host "`n===== GOOGLE HOSTS ENTRIES =====" -ForegroundColor Cyan
            Select-String -Path "$env:SystemRoot\System32\drivers\etc\hosts" -Pattern 'googleapis|cloudcode|geohide'
            """;

        string encodedCommand = Convert.ToBase64String(Encoding.Unicode.GetBytes(psDiagnostic));
        RunProcess("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -EncodedCommand {encodedCommand}");
        RunProcess("curl.exe", $"-I --proxy {proxyUrl} --connect-timeout 10 https://daily-cloudcode-pa.googleapis.com/");
        Console.WriteLine("      [ОК] Диагностика завершена.\n");

        // Шаг 6: Запуск Antigravity с принудительным прокси и отключением QUIC
        Console.WriteLine("[6/6] Запуск Antigravity с принудительным прокси...");
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string exePath = Path.Combine(localAppData, @"Programs\antigravity\Antigravity.exe");

        if (!File.Exists(exePath))
        {
            Console.WriteLine($"[Ошибка] Не найден файл запуска: {exePath}");
            WaitExit();
            return;
        }

        // Флаги Chromium/Electron для строгого туннелирования и блокировки утечек через UDP/QUIC
        string args = $"--proxy-server=\"{proxyUrl}\" --proxy-bypass-list=\"localhost;127.0.0.1;::1\" --disable-quic";

        var startInfo = new ProcessStartInfo
        {
            FileName = exePath,
            Arguments = args,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        // Задаём переменные в обоих регистрах (для Electron, Node.js и Go language_server)
        startInfo.Environment["HTTP_PROXY"] = proxyUrl;
        startInfo.Environment["HTTPS_PROXY"] = proxyUrl;
        startInfo.Environment["ALL_PROXY"] = proxyUrl;
        startInfo.Environment["http_proxy"] = proxyUrl;
        startInfo.Environment["https_proxy"] = proxyUrl;
        startInfo.Environment["all_proxy"] = proxyUrl;
        startInfo.Environment["NO_PROXY"] = "localhost,127.0.0.1,::1";
        startInfo.Environment["no_proxy"] = "localhost,127.0.0.1,::1";

        Console.WriteLine($"      Аргументы: {args}");
        using var appProcess = Process.Start(startInfo);
        if (appProcess != null)
        {
            appProcess.OutputDataReceived += (_, _) => { };
            appProcess.ErrorDataReceived += (_, _) => { };
            appProcess.BeginOutputReadLine();
            appProcess.BeginErrorReadLine();

            Console.WriteLine("\n[Успех] Antigravity запущен.");
            Console.WriteLine("[Инфо]  Скрипт работает в фоне. Окно закроется после выхода из Antigravity...");

            appProcess.WaitForExit();
            Console.WriteLine("\n[Инфо] Antigravity завершил работу.");
        }

        WaitExit();
    }

    static void KillExistingProcesses()
    {
        string[] targets = { "Antigravity", "language_server" };
        bool foundAny = false;

        foreach (var proc in Process.GetProcesses())
        {
            foreach (var target in targets)
            {
                if (proc.ProcessName.Contains(target, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        Console.WriteLine($"      -> Завершение процесса {proc.ProcessName} (PID: {proc.Id})...");
                        proc.Kill(entireProcessTree: true);
                        proc.WaitForExit(3000);
                        foundAny = true;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"      -> Не удалось завершить {proc.ProcessName}: {ex.Message}");
                    }
                }
            }
        }

        if (!foundAny)
            Console.WriteLine("      [ОК] Активных процессов не найдено.");
    }

    static int? DetectLocalProxyPort(int[] clientPorts)
    {
        Console.WriteLine("      -> Проверка системного прокси в реестре Windows...");
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings");
            if (key != null)
            {
                int proxyEnable = Convert.ToInt32(key.GetValue("ProxyEnable", 0));
                string proxyServer = key.GetValue("ProxyServer")?.ToString() ?? "";

                if (proxyEnable == 1 && !string.IsNullOrEmpty(proxyServer))
                {
                    Console.WriteLine($"      -> Системный прокси включен: {proxyServer}");
                    var match = Regex.Match(proxyServer, @"(?:127\.0\.0\.1|localhost):(\d+)");
                    if (match.Success && int.TryParse(match.Groups[1].Value, out int regPort))
                    {
                        Console.WriteLine($"      -> Порт найден в реестре: {regPort}");
                        return regPort;
                    }
                }
            }
        }
        catch { }

        Console.WriteLine("      -> Сканирование стандартных портов выбранного VPN...");
        foreach (int port in clientPorts)
        {
            Console.Write($"         Проверка порта {port}... ");
            if (IsPortOpen("127.0.0.1", port))
            {
                Console.WriteLine("ОТКРЫТ!");
                return port;
            }
            Console.WriteLine("закрыт");
        }

        return null;
    }

    static bool IsPortOpen(string host, int port)
    {
        try
        {
            using var client = new TcpClient();
            var result = client.BeginConnect(host, port, null, null);
            bool success = result.AsyncWaitHandle.WaitOne(TimeSpan.FromMilliseconds(200));
            if (!success) return false;
            client.EndConnect(result);
            return true;
        }
        catch
        {
            return false;
        }
    }

    static void RunProcess(string fileName, string arguments)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false
        };
        using var process = Process.Start(psi);
        process?.WaitForExit();
    }

    static void WaitExit()
    {
        Console.WriteLine("\nНажмите любую клавишу для выхода...");
        Console.ReadKey();
    }
}