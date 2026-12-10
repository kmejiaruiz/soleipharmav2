using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace SoleipharmaWin.Database
{
    public class CurrencyOption
    {
        public string Code { get; set; } = "NIO";
        public string Symbol { get; set; } = "C$";
        public string DisplayName { get; set; } = "Córdoba Nicaragüense (C$ - NIO)";

        public override string ToString() => DisplayName;
    }

    public class AppSettings
    {
        public string DbServer { get; set; } = "127.0.0.1";
        public uint DbPort { get; set; } = 3306;
        public string DbName { get; set; } = "soleipharmav2";
        public string DbUser { get; set; } = "root";
        public string DbPassword { get; set; } = "";
        public string BranchName { get; set; } = "";
        public string CurrencyCode { get; set; } = "NIO";
        public string CurrencySymbol { get; set; } = "C$";
        public bool IsConfigured { get; set; } = false;
        public const string DefaultUpdateUrl = "https://github.com/kmejiaruiz/soleipharmav2/releases/latest/download/updates.json";
        public string UpdateSourceUrl { get; set; } = DefaultUpdateUrl;
        public bool AutoCheckUpdates { get; set; } = true;
        public string BusinessName { get; set; } = "SOLEIPHARMA";
        public string BusinessRuc { get; set; } = "";
        public string BusinessAsfc { get; set; } = "";
        public string BusinessPhone { get; set; } = "";
        public string BusinessAddress { get; set; } = "";
        public int InactivityLockMinutes { get; set; } = 15;
        public string BusinessType { get; set; } = "Farmacia";
        public bool EnableBatchesAndExpiry { get; set; } = true;
        public bool EnableBonusEntries { get; set; } = true;
        public string TaxName { get; set; } = "IVA";
        public decimal DefaultTaxPercent { get; set; } = 15m;
        public string BusinessLogoPath { get; set; } = "";
    }

    public static class BusinessProfileHelper
    {
        public static string[] GetUnitsForBusinessType(string? businessType)
        {
            return (businessType ?? "Farmacia") switch
            {
                "Comedor / Restaurante" => new[]
                {
                    "Unidad", "Libra (lb)", "Kilogramo (kg)", "Gramo (g)",
                    "Litro (L)", "Mililitro (ml)", "Docena (12)", "Galón", "Porción", "Caja", "Saco"
                },
                "Tienda de Ropa / Calzado" => new[]
                {
                    "Unidad", "Par", "Docena (12)", "Paquete", "Caja"
                },
                "Veterinaria" => new[]
                {
                    "Unidad", "Caja", "Frasco", "Blíster", "Saco",
                    "Kilogramo (kg)", "Libra (lb)", "Litro (L)", "Dosis"
                },
                "Tienda General / Ferretería" => new[]
                {
                    "Unidad", "Docena (12)", "Paquete", "Caja", "Metro (m)",
                    "Libra (lb)", "Kilogramo (kg)", "Litro (L)", "Galón", "Saco"
                },
                _ => new[]
                {
                    "Unidad", "Caja", "Blíster", "Frasco", "Sobre", "Tubo", "Ampolla", "Docena (12)"
                }
            };
        }

        public static int GetDefaultFactorForUnit(string? unitName)
        {
            if (string.IsNullOrWhiteSpace(unitName)) return 1;
            if (unitName.Contains("(12)", StringComparison.OrdinalIgnoreCase)) return 12;
            return 1;
        }
    }

    public static class AppConfig
    {
        private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

        public static AppSettings Current { get; private set; } = new();

        public static string ConfigDirectory =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SoleipharmaWin");

        public static string ConfigFilePath => Path.Combine(ConfigDirectory, "config.json");

        public static List<CurrencyOption> AvailableCurrencies { get; } = new()
        {
            new CurrencyOption { Code = "NIO", Symbol = "C$", DisplayName = "Córdoba Nicaragüense (C$ - NIO)" },
            new CurrencyOption { Code = "USD", Symbol = "$", DisplayName = "Dólar Estadounidense ($ - USD)" },
            new CurrencyOption { Code = "GTQ", Symbol = "Q", DisplayName = "Quetzal Guatemalteco (Q - GTQ)" },
            new CurrencyOption { Code = "HNL", Symbol = "L", DisplayName = "Lempira Hondureño (L - HNL)" },
            new CurrencyOption { Code = "CRC", Symbol = "₡", DisplayName = "Colón Costarricense (₡ - CRC)" },
            new CurrencyOption { Code = "MXN", Symbol = "MX$", DisplayName = "Peso Mexicano (MX$ - MXN)" },
            new CurrencyOption { Code = "EUR", Symbol = "€", DisplayName = "Euro (€ - EUR)" }
        };

        public static void Load()
        {
            try
            {
                string? pathToRead = File.Exists(ConfigFilePath)
                    ? ConfigFilePath
                    : Path.Combine(AppContext.BaseDirectory, "config.json");

                if (File.Exists(pathToRead))
                {
                    string json = File.ReadAllText(pathToRead);
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                    if (loaded != null)
                    {
                        Current = loaded;
                        if (string.IsNullOrWhiteSpace(Current.UpdateSourceUrl) ||
                            Current.UpdateSourceUrl.Trim().Equals("http://127.0.0.1/soleipharma-updates/updates.json", StringComparison.OrdinalIgnoreCase))
                        {
                            Current.UpdateSourceUrl = AppSettings.DefaultUpdateUrl;
                        }
                    }
                }
            }
            catch
            {
                // Si falla lectura, mantener valores predeterminados
            }

            ApplyToDbConfig();
        }

        public static void Save()
        {
            ApplyToDbConfig();
            Directory.CreateDirectory(ConfigDirectory);
            string json = JsonSerializer.Serialize(Current, JsonOpts);
            File.WriteAllText(ConfigFilePath, json);
        }

        public static void ApplyToDbConfig()
        {
            DbConfig.Server = string.IsNullOrWhiteSpace(Current.DbServer) ? "127.0.0.1" : Current.DbServer.Trim();
            DbConfig.Port = Current.DbPort == 0 ? 3306 : Current.DbPort;
            DbConfig.Database = string.IsNullOrWhiteSpace(Current.DbName) ? "soleipharmav2" : Current.DbName.Trim();
            DbConfig.UserId = string.IsNullOrWhiteSpace(Current.DbUser) ? "root" : Current.DbUser.Trim();
            DbConfig.Password = Current.DbPassword ?? "";
        }
    }
}
