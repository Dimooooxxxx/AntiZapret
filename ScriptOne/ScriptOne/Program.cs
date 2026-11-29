using System;
using System.IO;

class Patcher
{
    static void Main()
    {
        Console.WriteLine("=========================================");
        Console.WriteLine("  Antigravity language_server.exe Patcher");
        Console.WriteLine("=========================================\n");

        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string targetPath = Path.Combine(localAppData, @"Programs\antigravity\resources\bin\language_server.exe");
        string backupPath = targetPath + ".bak";

        Console.WriteLine($"Целевой файл: {targetPath}\n");
        Console.WriteLine("Выберите действие:");
        Console.WriteLine("  1. Пропатчить language_server.exe");
        Console.WriteLine("  2. Откатить language_server.exe (восстановить из .bak)");

        int choice = 0;
        while (choice != 1 && choice != 2)
        {
            Console.Write("\nВведите номер (1 или 2): ");
            int.TryParse(Console.ReadLine(), out choice);
            if (choice != 1 && choice != 2)
                Console.WriteLine("[Ошибка] Введите 1 или 2.");
        }

        Console.WriteLine();

        if (choice == 1)
            ApplyPatch(targetPath, backupPath);
        else
            RevertPatch(targetPath, backupPath);

        WaitExit();
    }

    static void ApplyPatch(string targetPath, string backupPath)
    {
        Console.WriteLine("[1/5] Проверка существования файла...");
        if (!File.Exists(targetPath))
        {
            Console.WriteLine($"[Ошибка] Файл не найден: {targetPath}");
            return;
        }
        Console.WriteLine("      [ОК] Файл найден.");

        // Сигнатура: 80 78 08 00 74 ?? 48 8B ?? 24 ?? 48 89 ?? 60 (null = wildcard ??)
        byte?[] pattern = {
            0x80, 0x78, 0x08, 0x00, 0x74, null,
            0x48, 0x8B, null, 0x24, null, 0x48, 0x89, null, 0x60
        };

        // Заменяемые байты (первые 6 байт паттерна)
        byte[] replacement = { 0xC6, 0x40, 0x08, 0x01, 0x90, 0x90 };

        try
        {
            Console.WriteLine("[2/5] Чтение файла в память...");
            byte[] fileBytes = File.ReadAllBytes(targetPath);
            Console.WriteLine($"      [ОК] Прочитано {fileBytes.Length:N0} байт.");

            Console.WriteLine("[3/5] Поиск сигнатуры байтов...");
            int matchIndex = FindPattern(fileBytes, pattern);

            if (matchIndex == -1)
            {
                Console.WriteLine("[Инфо] Сигнатура не найдена. Возможно, файл уже пропатчен или версия изменилась.");
                return;
            }
            Console.WriteLine($"      [ОК] Сигнатура найдена по смещению: 0x{matchIndex:X}");

            Console.WriteLine("[4/5] Проверка и создание резервной копии (.bak)...");
            if (!File.Exists(backupPath))
            {
                File.Copy(targetPath, backupPath);
                Console.WriteLine($"      [ОК] Резервная копия создана: {backupPath}");
            }
            else
            {
                Console.WriteLine($"      [Инфо] Резервная копия уже существует: {backupPath}");
            }

            Console.WriteLine("[5/5] Замена байтов и сохранение файла...");
            Array.Copy(replacement, 0, fileBytes, matchIndex, replacement.Length);
            File.WriteAllBytes(targetPath, fileBytes);

            Console.WriteLine($"\n[Успех] Файл успешно пропатчен (смещение 0x{matchIndex:X}).");
        }
        catch (IOException ex)
        {
            Console.WriteLine($"\n[Ошибка доступа] Закройте Antigravity и language_server.exe перед запуском.\nДетали: {ex.Message}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n[Ошибка] {ex.Message}");
        }
    }

    static void RevertPatch(string targetPath, string backupPath)
    {
        Console.WriteLine("[1/2] Поиск резервной копии (.bak)...");
        if (!File.Exists(backupPath))
        {
            Console.WriteLine($"[Ошибка] Резервная копия не найдена: {backupPath}");
            Console.WriteLine("         Откат невозможен — сначала нужно хотя бы раз применить патч.");
            return;
        }
        Console.WriteLine($"      [ОК] Резервная копия найдена: {backupPath}");

        try
        {
            Console.WriteLine("[2/2] Восстановление оригинального language_server.exe...");
            File.Copy(backupPath, targetPath, overwrite: true);
            Console.WriteLine("\n[Успех] Оригинальный файл language_server.exe восстановлен.");
        }
        catch (IOException ex)
        {
            Console.WriteLine($"\n[Ошибка доступа] Закройте Antigravity и language_server.exe перед откатом.\nДетали: {ex.Message}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n[Ошибка] {ex.Message}");
        }
    }

    static int FindPattern(byte[] data, byte?[] pattern)
    {
        for (int i = 0; i <= data.Length - pattern.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < pattern.Length; j++)
            {
                if (pattern[j].HasValue && data[i + j] != pattern[j].Value)
                {
                    match = false;
                    break;
                }
            }
            if (match) return i;
        }
        return -1;
    }

    static void WaitExit()
    {
        Console.WriteLine("\nНажмите любую клавишу для выхода...");
        Console.ReadKey();
    }
}