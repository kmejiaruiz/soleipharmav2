using System;
using System.IO;
using System.Net.Sockets;
using MySqlConnector;

namespace SoleipharmaWin.Database
{
    public static class DbConfig
    {
        public const string ConnectionErrorMessage = "No fue posible conectarse a la base de datos, favor consulte con el administrador del sistema";

        public static string CurrencySymbol =>
            string.IsNullOrWhiteSpace(AppConfig.Current.CurrencySymbol) ? "C$" : AppConfig.Current.CurrencySymbol;

        public static string Server { get; set; } = "127.0.0.1";
        public static uint Port { get; set; } = 3306;
        public static string Database { get; set; } = "soleipharmav2";
        public static string UserId { get; set; } = "root";
        public static string Password { get; set; } = "";

        public static string ConnectionString =>
            $"Server={Server};Port={Port};Database={Database};User ID={UserId};Password={Password};CharSet=utf8mb4;AllowZeroDateTime=True;";

        public static MySqlConnection GetConnection()
        {
            var conn = new MySqlConnection(ConnectionString);
            conn.Open();
            return conn;
        }

        public static bool IsConnectionException(Exception? ex)
        {
            while (ex != null)
            {
                if (ex is SocketException ||
                    ex is TimeoutException ||
                    ex is EndOfStreamException)
                {
                    return true;
                }

                if (ex is MySqlException mex)
                {
                    if (mex.Number == 0 || mex.Number == 1042 || mex.Number == 1043 ||
                        mex.Number == 2002 || mex.Number == 2003 || mex.Number == 2006 || mex.Number == 2013)
                    {
                        return true;
                    }
                }

                string msg = ex.Message ?? string.Empty;
                if (msg.Contains("Unable to connect", StringComparison.OrdinalIgnoreCase) ||
                    msg.Contains("Connection refused", StringComparison.OrdinalIgnoreCase) ||
                    msg.Contains("Connection must be valid and open", StringComparison.OrdinalIgnoreCase) ||
                    msg.Contains("Fatal error encountered", StringComparison.OrdinalIgnoreCase) ||
                    msg.Contains("Reading from the stream has failed", StringComparison.OrdinalIgnoreCase) ||
                    msg.Contains("Writing to the stream failed", StringComparison.OrdinalIgnoreCase) ||
                    msg.Contains("MySQL server has gone away", StringComparison.OrdinalIgnoreCase) ||
                    msg.Contains("Lost connection to MySQL", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                ex = ex.InnerException;
            }
            return false;
        }

        public static string FormatError(Exception ex, string prefix)
            => IsConnectionException(ex) ? ConnectionErrorMessage : $"{prefix}: {ex.Message}";

        public static bool TestConnection(out string error)
        {
            try
            {
                using var conn = GetConnection();
                error = string.Empty;
                return true;
            }
            catch (Exception ex)
            {
                error = IsConnectionException(ex) ? ConnectionErrorMessage : ex.Message;
                return false;
            }
        }
    }
}
