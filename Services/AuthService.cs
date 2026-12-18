using System;
using System.Collections.Generic;
using System.Diagnostics;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class AuthService
    {
        public static User? CurrentUser { get; private set; }
        public static string? CurrentSessionToken { get; private set; }

        private static void EnsureSessionTable(MySqlConnection conn)
        {
            using var cmd = new MySqlCommand(@"
                CREATE TABLE IF NOT EXISTS app_user_sessions (
                    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                    user_id BIGINT UNSIGNED NOT NULL,
                    username VARCHAR(120) NOT NULL,
                    session_token VARCHAR(64) NOT NULL,
                    machine_name VARCHAR(120) NOT NULL,
                    process_id INT NOT NULL,
                    is_active TINYINT(1) NOT NULL DEFAULT 1,
                    logged_in_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    logged_out_at DATETIME NULL,
                    last_seen_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    INDEX idx_aus_user_active (user_id, is_active),
                    INDEX idx_aus_token (session_token)
                );", conn);
            cmd.ExecuteNonQuery();
        }

        private static bool IsLocalProcessAlive(int pid)
        {
            try
            {
                using var proc = Process.GetProcessById(pid);
                return !proc.HasExited && proc.ProcessName.Contains("Soleipharma", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static bool _permColEnsured;

        public static void EnsurePermissionsColumn(MySqlConnection conn)
        {
            if (_permColEnsured) return;
            try
            {
                using var chk = new MySqlCommand(@"
                    SELECT COUNT(*) FROM information_schema.COLUMNS
                    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'users' AND COLUMN_NAME = 'app_permissions';", conn);
                if (Convert.ToInt64(chk.ExecuteScalar()) == 0)
                {
                    using var alt = new MySqlCommand("ALTER TABLE users ADD COLUMN app_permissions TEXT NULL;", conn);
                    alt.ExecuteNonQuery();
                }
                _permColEnsured = true;
            }
            catch { }
        }

        public (bool success, string message, User? user) Authenticate(string usernameOrEmail, string password, bool setCurrentUser = true)
        {
            if (string.IsNullOrWhiteSpace(usernameOrEmail) || string.IsNullOrWhiteSpace(password))
                return (false, "Por favor ingrese su usuario y contraseña.", null);

            try
            {
                using var conn = DbConfig.GetConnection();
                EnsurePermissionsColumn(conn);
                string sql = @"
                    SELECT id, username, email, name, role, branch, password, is_locked, app_permissions
                    FROM users
                    WHERE username = @login OR email = @login
                    LIMIT 1;";

                using var cmd = new MySqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@login", usernameOrEmail.Trim());

                using var reader = cmd.ExecuteReader();
                if (!reader.Read())
                {
                    return (false, "El usuario o correo electrónico no existe en el sistema.", null);
                }

                bool isLocked = !reader.IsDBNull(reader.GetOrdinal("is_locked")) && reader.GetBoolean("is_locked");
                if (isLocked)
                {
                    return (false, "Esta cuenta de usuario se encuentra bloqueada.", null);
                }

                string hash = reader.GetString("password");

                // Validar contraseña con BCrypt (algoritmo estándar de Laravel)
                bool valid = false;
                bool needsBcryptUpgrade = false;
                try
                {
                    valid = BCrypt.Net.BCrypt.Verify(password, hash);
                }
                catch
                {
                    // Por si la contraseña fue almacenada en texto plano para pruebas
                    valid = (password == hash);
                    needsBcryptUpgrade = valid;
                }

                if (!valid)
                {
                    return (false, "La contraseña ingresada es incorrecta.", null);
                }

                long userId = reader.GetInt64("id");
                var user = new User
                {
                    Id = userId,
                    Username = reader.GetString("username"),
                    Email = reader.GetString("email"),
                    Name = reader.IsDBNull(reader.GetOrdinal("name")) ? reader.GetString("username") : reader.GetString("name"),
                    Role = reader.IsDBNull(reader.GetOrdinal("role")) ? "cajero" : reader.GetString("role"),
                    Branch = reader.IsDBNull(reader.GetOrdinal("branch")) ? null : reader.GetString("branch"),
                    PasswordHash = hash,
                    IsLocked = isLocked,
                    AppPermissions = reader.IsDBNull(reader.GetOrdinal("app_permissions")) ? null : reader.GetString("app_permissions")
                };

                reader.Close();

                if (needsBcryptUpgrade)
                {
                    string newHash = BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12);
                    if (newHash.StartsWith("$2a$") || newHash.StartsWith("$2b$"))
                        newHash = "$2y$" + newHash.Substring(4);
                    using var upCmd = new MySqlCommand("UPDATE users SET password = @p WHERE id = @id;", conn);
                    upCmd.Parameters.AddWithValue("@p", newHash);
                    upCmd.Parameters.AddWithValue("@id", userId);
                    upCmd.ExecuteNonQuery();
                    user.PasswordHash = newHash;
                }

                if (setCurrentUser)
                {
                    EnsureSessionTable(conn);

                    bool isPosApp = string.Equals(AppConfig.AppFolderName, "SoleipharmaPOS", StringComparison.OrdinalIgnoreCase);

                    if (!isPosApp)
                    {
                        // Verificar si el usuario ya tiene una sesión activa en Trastienda
                        var staleIds = new List<long>();
                        bool hasActiveSession = false;

                        using (var chkCmd = new MySqlCommand(@"
                            SELECT id, machine_name, process_id, logged_in_at
                            FROM app_user_sessions
                            WHERE user_id = @uid AND is_active = 1
                            ORDER BY logged_in_at DESC;", conn))
                        {
                            chkCmd.Parameters.AddWithValue("@uid", userId);
                            using var sr = chkCmd.ExecuteReader();
                            while (sr.Read())
                            {
                                long sid = sr.GetInt64("id");
                                string machine = sr.GetString("machine_name");
                                int pid = sr.GetInt32("process_id");

                                // Si fue en esta misma máquina y el proceso ya murió, limpiar sesión huérfana
                                if (machine.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase) && !IsLocalProcessAlive(pid))
                                {
                                    staleIds.Add(sid);
                                }
                                else
                                {
                                    hasActiveSession = true;
                                }
                            }
                        }

                        foreach (long sid in staleIds)
                        {
                            using var closeStale = new MySqlCommand("UPDATE app_user_sessions SET is_active = 0, logged_out_at = NOW() WHERE id = @sid;", conn);
                            closeStale.Parameters.AddWithValue("@sid", sid);
                            closeStale.ExecuteNonQuery();
                        }

                        if (hasActiveSession)
                        {
                            return (false, "No puedes tener dos instancias de sistema abiertas.", null);
                        }

                        string token = Guid.NewGuid().ToString("N");
                        using var insSession = new MySqlCommand(@"
                            INSERT INTO app_user_sessions (user_id, username, session_token, machine_name, process_id, is_active, logged_in_at, last_seen_at)
                            VALUES (@uid, @uname, @tok, @mach, @pid, 1, NOW(), NOW());", conn);
                        insSession.Parameters.AddWithValue("@uid", userId);
                        insSession.Parameters.AddWithValue("@uname", user.Username);
                        insSession.Parameters.AddWithValue("@tok", token);
                        insSession.Parameters.AddWithValue("@mach", Environment.MachineName);
                        insSession.Parameters.AddWithValue("@pid", Environment.ProcessId);
                        insSession.ExecuteNonQuery();

                        CurrentSessionToken = token;
                    }
                    else
                    {
                        CurrentSessionToken = null;
                    }

                    CurrentUser = user;
                }
                return (true, "Autenticación exitosa.", user);
            }
            catch (MySqlException ex)
            {
                string msg = DbConfig.IsConnectionException(ex)
                    ? DbConfig.ConnectionErrorMessage
                    : $"Error de base de datos: {ex.Message}";
                return (false, msg, null);
            }
            catch (Exception ex)
            {
                string msg = DbConfig.IsConnectionException(ex)
                    ? DbConfig.ConnectionErrorMessage
                    : $"Error al iniciar sesión: {ex.Message}";
                return (false, msg, null);
            }
        }

        public static void Logout()
        {
            if (!string.IsNullOrEmpty(CurrentSessionToken))
            {
                try
                {
                    using var conn = DbConfig.GetConnection();
                    EnsureSessionTable(conn);
                    using var cmd = new MySqlCommand(@"
                        UPDATE app_user_sessions
                        SET is_active = 0, logged_out_at = NOW()
                        WHERE session_token = @tok AND is_active = 1;", conn);
                    cmd.Parameters.AddWithValue("@tok", CurrentSessionToken);
                    cmd.ExecuteNonQuery();
                }
                catch
                {
                    // No bloquear el cierre de la app si falló la red al salir
                }
            }

            CurrentSessionToken = null;
            CurrentUser = null;
        }

        public static bool IsCurrentSessionActive()
        {
            if (string.IsNullOrEmpty(CurrentSessionToken)) return true;
            try
            {
                using var conn = DbConfig.GetConnection();
                using var cmd = new MySqlCommand(
                    "SELECT is_active FROM app_user_sessions WHERE session_token = @tok LIMIT 1;", conn);
                cmd.Parameters.AddWithValue("@tok", CurrentSessionToken);
                object? res = cmd.ExecuteScalar();
                if (res == null || res == DBNull.Value) return false;

                bool active = Convert.ToInt32(res) == 1;
                if (active)
                {
                    using var upd = new MySqlCommand(
                        "UPDATE app_user_sessions SET last_seen_at = NOW() WHERE session_token = @tok;", conn);
                    upd.Parameters.AddWithValue("@tok", CurrentSessionToken);
                    upd.ExecuteNonQuery();
                }
                return active;
            }
            catch
            {
                // Ignorar errores transitorios de red para no cerrar por microcortes
                return true;
            }
        }

        public static bool VerifyCurrentUserPassword(string password)
        {
            if (CurrentUser == null || string.IsNullOrEmpty(password)) return false;
            try
            {
                using var conn = DbConfig.GetConnection();
                using var cmd = new MySqlCommand("SELECT password FROM users WHERE id = @id LIMIT 1;", conn);
                cmd.Parameters.AddWithValue("@id", CurrentUser.Id);
                string? hash = cmd.ExecuteScalar()?.ToString();
                if (string.IsNullOrEmpty(hash)) return false;
                if (hash.StartsWith("$2"))
                    return BCrypt.Net.BCrypt.Verify(password, hash.StartsWith("$2y$") ? "$2a$" + hash.Substring(4) : hash);
                return hash == password;
            }
            catch
            {
                return false;
            }
        }
    }
}
