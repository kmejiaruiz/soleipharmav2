using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class UserService
    {
        public List<User> GetUsers(User currentUser, string search = "", string branchFilter = "all", string roleFilter = "all", string statusFilter = "all")
        {
            var list = new List<User>();
            bool isSuperAdmin = currentUser.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;

            using var conn = DbConfig.GetConnection();
            var sql = new StringBuilder(@"
                SELECT id, username, COALESCE(email, '') AS email, COALESCE(name, '') AS name,
                       COALESCE(first_name, '') AS first_name, COALESCE(last_name, '') AS last_name,
                       role, branch, is_locked, COALESCE(status, 'active') AS status,
                       failed_login_attempts, created_at
                FROM users
                WHERE 1=1 ");

            if (!isSuperAdmin)
            {
                // Admin solo ve usuarios de su propia sucursal y no ve superadmins
                sql.Append(" AND branch = @myBranch AND role != 'superadmin' ");
            }
            else if (!string.IsNullOrWhiteSpace(branchFilter) && branchFilter != "all")
            {
                sql.Append(" AND branch = @branchFilter ");
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                sql.Append(" AND (username LIKE @q OR name LIKE @q OR first_name LIKE @q OR last_name LIKE @q OR email LIKE @q) ");
            }

            if (!string.IsNullOrWhiteSpace(roleFilter) && roleFilter != "all")
            {
                sql.Append(" AND role = @roleFilter ");
            }

            if (statusFilter == "locked")
            {
                sql.Append(" AND (is_locked = 1 OR status = 'locked') ");
            }
            else if (statusFilter == "active")
            {
                sql.Append(" AND is_locked = 0 AND status != 'locked' ");
            }

            sql.Append(" ORDER BY id DESC LIMIT 200;");

            using var cmd = new MySqlCommand(sql.ToString(), conn);
            if (!isSuperAdmin)
                cmd.Parameters.AddWithValue("@myBranch", currentUser.Branch ?? "");
            else if (!string.IsNullOrWhiteSpace(branchFilter) && branchFilter != "all")
                cmd.Parameters.AddWithValue("@branchFilter", branchFilter);

            if (!string.IsNullOrWhiteSpace(search))
                cmd.Parameters.AddWithValue("@q", $"%{search.Trim()}%");

            if (!string.IsNullOrWhiteSpace(roleFilter) && roleFilter != "all")
                cmd.Parameters.AddWithValue("@roleFilter", roleFilter);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new User
                {
                    Id = r.GetInt64("id"),
                    Username = r.GetString("username"),
                    Email = r.GetString("email"),
                    Name = r.GetString("name"),
                    FirstName = r.GetString("first_name"),
                    LastName = r.GetString("last_name"),
                    Role = r.GetString("role"),
                    Branch = r.IsDBNull(r.GetOrdinal("branch")) ? null : r.GetString("branch"),
                    IsLocked = r.GetBoolean("is_locked"),
                    Status = r.GetString("status"),
                    FailedLoginAttempts = r.GetInt32("failed_login_attempts"),
                    CreatedAt = r.IsDBNull(r.GetOrdinal("created_at")) ? null : r.GetDateTime("created_at")
                });
            }

            return list;
        }

        public string SuggestUsername(string firstName, string lastName)
        {
            string CleanFirstWord(string s)
            {
                string ascii = RemoveDiacritics(s.Trim().ToLowerInvariant());
                var parts = ascii.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                string firstWord = parts.Length > 0 ? parts[0] : "";
                return System.Text.RegularExpressions.Regex.Replace(firstWord, @"[^a-z0-9]", "");
            }

            string first = CleanFirstWord(firstName);
            string last = CleanFirstWord(lastName);

            if (string.IsNullOrEmpty(first) || string.IsNullOrEmpty(last))
                return "";

            string initial = first[0].ToString();

            using var conn = DbConfig.GetConnection();
            bool IsAvailable(string u)
            {
                using var cmd = new MySqlCommand("SELECT COUNT(*) FROM users WHERE username = @u OR email = @e;", conn);
                cmd.Parameters.AddWithValue("@u", u);
                cmd.Parameters.AddWithValue("@e", $"{u}@soleipharma.com");
                return Convert.ToInt64(cmd.ExecuteScalar()) == 0;
            }

            // 1. Primera letra del nombre + apellido (ej: jperez)
            string c1 = initial + last;
            if (IsAvailable(c1)) return c1;

            // 2. Si ya existe: nombre.apellido (ej: juan.perez)
            string c2 = $"{first}.{last}";
            if (IsAvailable(c2)) return c2;

            // 3. Fallback numérico (ej: jperez2, jperez3...)
            int suffix = 2;
            while (true)
            {
                string c3 = $"{c1}{suffix++}";
                if (IsAvailable(c3)) return c3;
            }
        }

        private static string RemoveDiacritics(string text)
        {
            var normalized = text.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (char c in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(c);
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        public (bool success, string message) CreateUser(
            User currentUser,
            string firstName,
            string lastName,
            string username,
            string email,
            string password,
            string role,
            string? branch)
        {
            bool isSuperAdmin = currentUser.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;

            if (!isSuperAdmin)
            {
                branch = currentUser.Branch;
                if (role.Equals("superadmin", StringComparison.OrdinalIgnoreCase))
                    return (false, "No tienes permisos para crear usuarios Superadmin.");
            }

            if (string.IsNullOrWhiteSpace(username))
                return (false, "El nombre de usuario es requerido.");
            if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
                return (false, "La contraseña debe tener al menos 6 caracteres.");
            if (role != "superadmin" && string.IsNullOrWhiteSpace(branch))
                return (false, "Debe seleccionar una sucursal.");

            if (string.IsNullOrWhiteSpace(email))
                email = $"{username.Trim()}@soleipharma.com";

            string fullName = $"{firstName.Trim()} {lastName.Trim()}".Trim();
            if (string.IsNullOrEmpty(fullName)) fullName = username.Trim();

            try
            {
                using var conn = DbConfig.GetConnection();

                // Validar unicidad de username y email
                using (var chk = new MySqlCommand("SELECT COUNT(*) FROM users WHERE username = @u;", conn))
                {
                    chk.Parameters.AddWithValue("@u", username.Trim());
                    if (Convert.ToInt64(chk.ExecuteScalar()) > 0)
                        return (false, $"El nombre de usuario '{username.Trim()}' ya está en uso.");
                }
                using (var chkE = new MySqlCommand("SELECT COUNT(*) FROM users WHERE email = @e;", conn))
                {
                    chkE.Parameters.AddWithValue("@e", email.Trim());
                    if (Convert.ToInt64(chkE.ExecuteScalar()) > 0)
                        return (false, $"El correo '{email.Trim()}' ya está registrado.");
                }

                string hash = HashPasswordForLaravel(password);

                string sql = @"
                    INSERT INTO users (
                        first_name, last_name, name, username, email, password,
                        role, branch, is_locked, status, failed_login_attempts,
                        created_at, updated_at
                    ) VALUES (
                        @fn, @ln, @name, @user, @email, @pass,
                        @role, @branch, 0, 'active', 0,
                        NOW(), NOW()
                    );";

                using var cmd = new MySqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@fn", string.IsNullOrWhiteSpace(firstName) ? (object)DBNull.Value : firstName.Trim());
                cmd.Parameters.AddWithValue("@ln", string.IsNullOrWhiteSpace(lastName) ? (object)DBNull.Value : lastName.Trim());
                cmd.Parameters.AddWithValue("@name", fullName);
                cmd.Parameters.AddWithValue("@user", username.Trim());
                cmd.Parameters.AddWithValue("@email", email.Trim());
                cmd.Parameters.AddWithValue("@pass", hash);
                cmd.Parameters.AddWithValue("@role", role);
                cmd.Parameters.AddWithValue("@branch", role == "superadmin" ? (object)DBNull.Value : branch!.Trim());
                cmd.ExecuteNonQuery();

                return (true, $"Usuario '{username.Trim()}' creado exitosamente.");
            }
            catch (Exception ex)
            {
                return (false, "Error al crear usuario: " + ex.Message);
            }
        }

        public (bool success, string message) UpdateUser(
            User currentUser,
            User targetUser,
            string role,
            string? branch,
            string? newPassword)
        {
            if (currentUser.Id == targetUser.Id)
                return (false, "No puedes editar tu propia cuenta desde este panel.");

            bool isSuperAdmin = currentUser.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;
            if (!isSuperAdmin)
            {
                if (!string.Equals(targetUser.Branch, currentUser.Branch, StringComparison.OrdinalIgnoreCase) ||
                    targetUser.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return (false, "No tienes permisos para modificar usuarios de otra sucursal o Superadmins.");
                }
                branch = currentUser.Branch;
                if (role.Equals("superadmin", StringComparison.OrdinalIgnoreCase))
                    return (false, "No tienes permisos para asignar rol Superadmin.");
            }

            if (!string.IsNullOrEmpty(newPassword) && newPassword.Length < 6)
                return (false, "La nueva contraseña debe tener al menos 6 caracteres.");
            if (role != "superadmin" && string.IsNullOrWhiteSpace(branch))
                return (false, "Debe seleccionar una sucursal.");

            try
            {
                using var conn = DbConfig.GetConnection();

                string passClause = !string.IsNullOrEmpty(newPassword) ? ", password = @pass" : "";
                string sql = $@"
                    UPDATE users
                    SET role = @role, branch = @branch, updated_at = NOW() {passClause}
                    WHERE id = @id;";

                using var cmd = new MySqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@role", role);
                cmd.Parameters.AddWithValue("@branch", role == "superadmin" ? (object)DBNull.Value : branch!.Trim());
                cmd.Parameters.AddWithValue("@id", targetUser.Id);

                if (!string.IsNullOrEmpty(newPassword))
                    cmd.Parameters.AddWithValue("@pass", HashPasswordForLaravel(newPassword));

                cmd.ExecuteNonQuery();
                return (true, $"Usuario '{targetUser.Username}' actualizado exitosamente.");
            }
            catch (Exception ex)
            {
                return (false, "Error al actualizar usuario: " + ex.Message);
            }
        }

        public (bool success, string message) ResetPassword(User currentUser, User targetUser, string newPassword)
        {
            if (currentUser.Id == targetUser.Id)
                return (false, "No puedes restablecer la contraseña de tu propia cuenta desde este panel.");

            bool isSuperAdmin = currentUser.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;
            if (!isSuperAdmin)
            {
                if (!string.Equals(targetUser.Branch, currentUser.Branch, StringComparison.OrdinalIgnoreCase))
                    return (false, $"No tienes autorización para restablecer contraseñas fuera de tu sucursal ({currentUser.Branch}).");
                if (targetUser.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true)
                    return (false, "No tienes autorización para restablecer la contraseña de un Superadmin.");
            }

            if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
                return (false, "La contraseña debe tener al menos 6 caracteres.");

            try
            {
                using var conn = DbConfig.GetConnection();
                string hash = HashPasswordForLaravel(newPassword);
                string sql = @"
                    UPDATE users
                    SET password = @pass, failed_login_attempts = 0, is_locked = 0, status = 'active', updated_at = NOW()
                    WHERE id = @id;";
                using var cmd = new MySqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@pass", hash);
                cmd.Parameters.AddWithValue("@id", targetUser.Id);
                cmd.ExecuteNonQuery();

                return (true, $"La contraseña de '{targetUser.Username}' fue restablecida exitosamente.");
            }
            catch (Exception ex)
            {
                return (false, "Error al restablecer contraseña: " + ex.Message);
            }
        }

        public (bool success, string message) ToggleLock(User currentUser, User targetUser)
        {
            if (currentUser.Id == targetUser.Id)
                return (false, "No puedes bloquear tu propia cuenta.");

            bool isSuperAdmin = currentUser.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;
            if (!isSuperAdmin)
            {
                if (!string.Equals(targetUser.Branch, currentUser.Branch, StringComparison.OrdinalIgnoreCase) ||
                    targetUser.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return (false, "No tienes permisos para modificar el estado de usuarios de otra sucursal o Superadmins.");
                }
            }

            bool newLock = !targetUser.IsLocked;
            try
            {
                using var conn = DbConfig.GetConnection();
                string sql = @"
                    UPDATE users
                    SET is_locked = @locked,
                        status = @status,
                        failed_login_attempts = CASE WHEN @locked = 0 THEN 0 ELSE failed_login_attempts END,
                        updated_at = NOW()
                    WHERE id = @id;";
                using var cmd = new MySqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@locked", newLock ? 1 : 0);
                cmd.Parameters.AddWithValue("@status", newLock ? "locked" : "active");
                cmd.Parameters.AddWithValue("@id", targetUser.Id);
                cmd.ExecuteNonQuery();

                return (true, $"Usuario '{targetUser.Username}' {(newLock ? "bloqueado" : "desbloqueado")} exitosamente.");
            }
            catch (Exception ex)
            {
                return (false, "Error al cambiar estado del usuario: " + ex.Message);
            }
        }
        private static string HashPasswordForLaravel(string password)
        {
            string hash = BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12);
            if (hash.StartsWith("$2a$") || hash.StartsWith("$2b$"))
                return "$2y$" + hash.Substring(4);
            return hash;
        }
    }
}
