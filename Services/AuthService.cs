using System;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class AuthService
    {
        public static User? CurrentUser { get; private set; }

        public (bool success, string message, User? user) Authenticate(string usernameOrEmail, string password)
        {
            if (string.IsNullOrWhiteSpace(usernameOrEmail) || string.IsNullOrWhiteSpace(password))
                return (false, "Por favor ingrese su usuario y contraseña.", null);

            try
            {
                using var conn = DbConfig.GetConnection();
                string sql = @"
                    SELECT id, username, email, name, role, branch, password, is_locked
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
                try
                {
                    valid = BCrypt.Net.BCrypt.Verify(password, hash);
                }
                catch
                {
                    // Por si la contraseña fue almacenada en texto plano para pruebas
                    valid = (password == hash);
                }

                if (!valid)
                {
                    return (false, "La contraseña ingresada es incorrecta.", null);
                }

                var user = new User
                {
                    Id = reader.GetInt64("id"),
                    Username = reader.GetString("username"),
                    Email = reader.GetString("email"),
                    Name = reader.IsDBNull(reader.GetOrdinal("name")) ? reader.GetString("username") : reader.GetString("name"),
                    Role = reader.IsDBNull(reader.GetOrdinal("role")) ? "cajero" : reader.GetString("role"),
                    Branch = reader.IsDBNull(reader.GetOrdinal("branch")) ? null : reader.GetString("branch"),
                    PasswordHash = hash,
                    IsLocked = isLocked
                };

                CurrentUser = user;
                return (true, "Autenticación exitosa.", user);
            }
            catch (MySqlException ex)
            {
                return (false, $"No se pudo conectar con la base de datos MySQL:\n{ex.Message}\n\nVerifique que MySQL esté iniciado en el Panel de XAMPP.", null);
            }
            catch (Exception ex)
            {
                return (false, $"Error al iniciar sesión: {ex.Message}", null);
            }
        }

        public static void Logout()
        {
            CurrentUser = null;
        }
    }
}
