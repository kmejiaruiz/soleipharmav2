using System;

namespace SoleipharmaWin.Models
{
    public class User
    {
        public long Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? Role { get; set; }
        public string? Branch { get; set; }
        public string PasswordHash { get; set; } = string.Empty;
        public bool IsLocked { get; set; }
        public string Status { get; set; } = "active";
        public int FailedLoginAttempts { get; set; }
        public DateTime? CreatedAt { get; set; }
        public string? AppPermissions { get; set; }

        public string DisplayName => !string.IsNullOrWhiteSpace(Name) ? Name : Username;

        public bool HasPermission(string key)
        {
            if (Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true)
                return true;
            if (string.IsNullOrWhiteSpace(AppPermissions))
                return true;

            var parts = AppPermissions.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var p in parts)
            {
                if (p.Equals(key, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            // Si se consulta una sub-clave (ej. "inventario.descartes"), permitir si tiene la clave padre ("inventario")
            // únicamente cuando no se definieron sub-claves específicas para ese padre.
            int dotIdx = key.IndexOf('.');
            if (dotIdx > 0)
            {
                string parent = key.Substring(0, dotIdx);
                string prefix = parent + ".";
                bool hasParent = false;
                bool hasAnyChild = false;
                foreach (var p in parts)
                {
                    if (p.Equals(parent, StringComparison.OrdinalIgnoreCase)) hasParent = true;
                    if (p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) hasAnyChild = true;
                }
                if (hasParent && !hasAnyChild) return true;
            }
            else
            {
                // Si se consulta una clave padre (ej. "inventario"), permitir si tiene al menos una sub-clave activa
                string prefix = key + ".";
                foreach (var p in parts)
                {
                    if (p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            return false;
        }
    }
}
