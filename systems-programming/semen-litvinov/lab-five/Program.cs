#nullable disable
using System;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace RegistryInfo
{
    [SupportedOSPlatform("windows")]
    internal class Program
    {
        static void Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            // Реестр есть только в Windows
            if (!OperatingSystem.IsWindows())
            {
                Console.WriteLine("Программа работает только в Windows (нужен системный реестр).");
                return;
            }

            // Открываем раздел HKEY_LOCAL_MACHINE в 64-разрядном представлении,
            // чтобы 32-разрядная сборка не попадала в WOW6432Node
            using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            {
                ShowOs(hklm);
                ShowProcessor(hklm);
                ShowBoard(hklm);
            }

            Console.WriteLine();
            Console.WriteLine("Нажмите любую клавишу для выхода...");
            Console.ReadKey();
        }

        // ---------- Операционная система ----------
        static void ShowOs(RegistryKey hklm)
        {
            Console.WriteLine("=== Операционная система ===");

            // Ключ с информацией о текущей версии Windows
            using (RegistryKey key = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
            {
                if (key == null)
                {
                    Console.WriteLine("Ключ CurrentVersion не найден.");
                    return;
                }

                string name = Read(key, "ProductName");
                string build = Read(key, "CurrentBuildNumber");

                // В Windows 11 параметр ProductName часто содержит "Windows 10",
                // поэтому по номеру сборки (22000 и выше) исправляем название
                if (int.TryParse(build, out int buildNumber) && buildNumber >= 22000)
                    name = name.Replace("Windows 10", "Windows 11");

                // Версия вида 23H2 (в старых системах хранится в ReleaseId)
                string release = Read(key, "DisplayVersion");
                if (release == "не найдено")
                    release = Read(key, "ReleaseId");

                string major = Read(key, "CurrentMajorVersionNumber");
                string minor = Read(key, "CurrentMinorVersionNumber");
                string ubr = Read(key, "UBR");

                Console.WriteLine("Название ОС:    " + name);
                Console.WriteLine("Версия:         " + release);
                Console.WriteLine("Номер версии:   " + major + "." + minor + "." + build + "." + ubr);

                // Дата установки хранится как число секунд с 1 января 1970 года
                object installDate = key.GetValue("InstallDate");
                if (installDate != null)
                {
                    long seconds = Convert.ToInt64(installDate);
                    DateTime date = DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime;
                    Console.WriteLine("Дата установки: " + date);
                }
                else
                {
                    Console.WriteLine("Дата установки: не найдено");
                }
            }
            Console.WriteLine();
        }

        // ---------- Процессор ----------
        static void ShowProcessor(RegistryKey hklm)
        {
            Console.WriteLine("=== Процессор ===");

            // Подключ CentralProcessor содержит подключи 0, 1, 2... по одному на логический процессор
            using (RegistryKey cpus = hklm.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor"))
            {
                if (cpus == null)
                {
                    Console.WriteLine("Информация о процессоре не найдена.");
                    return;
                }

                // Данные берём из первого процессора (ключ "0")
                using (RegistryKey cpu = cpus.OpenSubKey("0"))
                {
                    Console.WriteLine("Название:       " + Read(cpu, "ProcessorNameString"));
                    Console.WriteLine("Производитель:  " + Read(cpu, "VendorIdentifier"));
                    Console.WriteLine("Описание:       " + Read(cpu, "Identifier"));
                    Console.WriteLine("Частота, МГц:   " + Read(cpu, "~MHz"));
                }

                Console.WriteLine("Логических процессоров: " + cpus.GetSubKeyNames().Length);
            }
            Console.WriteLine();
        }

        // ---------- Материнская плата ----------
        static void ShowBoard(RegistryKey hklm)
        {
            Console.WriteLine("=== Материнская плата и BIOS ===");

            using (RegistryKey bios = hklm.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS"))
            {
                if (bios == null)
                {
                    Console.WriteLine("Информация о материнской плате не найдена.");
                    return;
                }

                Console.WriteLine("Производитель платы: " + Read(bios, "BaseBoardManufacturer"));
                Console.WriteLine("Модель платы:        " + Read(bios, "BaseBoardProduct"));
                Console.WriteLine("Версия платы:        " + Read(bios, "BaseBoardVersion"));
                Console.WriteLine("Производитель ПК:    " + Read(bios, "SystemManufacturer"));
                Console.WriteLine("Модель ПК:           " + Read(bios, "SystemProductName"));
                Console.WriteLine("Производитель BIOS:  " + Read(bios, "BIOSVendor"));
                Console.WriteLine("Версия BIOS:         " + Read(bios, "BIOSVersion"));
                Console.WriteLine("Дата BIOS:           " + Read(bios, "BIOSReleaseDate"));
            }
            Console.WriteLine();
        }

        // Читает значение из ключа; если его нет, возвращает "не найдено" (без исключения)
        static string Read(RegistryKey key, string valueName)
        {
            if (key == null)
                return "не найдено";

            object value = key.GetValue(valueName);
            if (value == null)
                return "не найдено";

            return value.ToString().Trim();
        }
    }
}