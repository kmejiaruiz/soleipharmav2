using System;
using MySqlConnector;

namespace SoleipharmaWin.Database
{
    public static class DbConfig
    {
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
                error = ex.Message;
                return false;
            }
        }
    }
}
