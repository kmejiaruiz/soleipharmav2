using System;
using System.Collections.Generic;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class BranchService
    {
        public List<Branch> GetAllBranches()
        {
            var list = new List<Branch>();
            try
            {
                using var conn = DbConfig.GetConnection();
                using var cmd = new MySqlCommand("SELECT id, name, address, phone FROM branches ORDER BY name ASC", conn);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    list.Add(new Branch
                    {
                        Id = reader.GetInt64("id"),
                        Name = reader.GetString("name"),
                        Address = reader.IsDBNull(reader.GetOrdinal("address")) ? null : reader.GetString("address"),
                        Phone = reader.IsDBNull(reader.GetOrdinal("phone")) ? null : reader.GetString("phone")
                    });
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Error al obtener sucursales: " + ex.Message);
            }
            return list;
        }

        public (bool success, string message) CreateBranch(string name, string? address, string? phone)
        {
            string clean = (name ?? "").Trim();
            if (string.IsNullOrWhiteSpace(clean))
                return (false, "El nombre de la sucursal es obligatorio.");

            try
            {
                using var conn = DbConfig.GetConnection();
                using (var chk = new MySqlCommand("SELECT COUNT(*) FROM branches WHERE LOWER(TRIM(name)) = LOWER(@n);", conn))
                {
                    chk.Parameters.AddWithValue("@n", clean);
                    if (Convert.ToInt64(chk.ExecuteScalar()) > 0)
                        return (false, $"Ya existe una sucursal llamada '{clean}'.");
                }

                using var cmd = new MySqlCommand(@"
                    INSERT INTO branches (name, address, phone, created_at, updated_at)
                    VALUES (@n, @a, @p, NOW(), NOW());", conn);
                cmd.Parameters.AddWithValue("@n", clean);
                cmd.Parameters.AddWithValue("@a", string.IsNullOrWhiteSpace(address) ? DBNull.Value : address.Trim());
                cmd.Parameters.AddWithValue("@p", string.IsNullOrWhiteSpace(phone) ? DBNull.Value : phone.Trim());
                cmd.ExecuteNonQuery();
                return (true, $"Sucursal '{clean}' creada correctamente.");
            }
            catch (Exception ex)
            {
                return (false, DbConfig.FormatError(ex, "Error al crear sucursal"));
            }
        }

        public (bool success, string message) UpdateBranch(long id, string name, string? address, string? phone)
        {
            string clean = (name ?? "").Trim();
            if (string.IsNullOrWhiteSpace(clean))
                return (false, "El nombre de la sucursal es obligatorio.");

            try
            {
                using var conn = DbConfig.GetConnection();
                using (var chk = new MySqlCommand("SELECT COUNT(*) FROM branches WHERE LOWER(TRIM(name)) = LOWER(@n) AND id <> @id;", conn))
                {
                    chk.Parameters.AddWithValue("@n", clean);
                    chk.Parameters.AddWithValue("@id", id);
                    if (Convert.ToInt64(chk.ExecuteScalar()) > 0)
                        return (false, $"Ya existe otra sucursal llamada '{clean}'.");
                }

                using var cmd = new MySqlCommand(@"
                    UPDATE branches
                    SET name = @n, address = @a, phone = @p, updated_at = NOW()
                    WHERE id = @id;", conn);
                cmd.Parameters.AddWithValue("@id", id);
                cmd.Parameters.AddWithValue("@n", clean);
                cmd.Parameters.AddWithValue("@a", string.IsNullOrWhiteSpace(address) ? DBNull.Value : address.Trim());
                cmd.Parameters.AddWithValue("@p", string.IsNullOrWhiteSpace(phone) ? DBNull.Value : phone.Trim());
                cmd.ExecuteNonQuery();
                return (true, $"Sucursal '{clean}' actualizada correctamente.");
            }
            catch (Exception ex)
            {
                return (false, DbConfig.FormatError(ex, "Error al actualizar sucursal"));
            }
        }

        public List<Supplier> GetAllSuppliers()
        {
            var list = new List<Supplier>();
            try
            {
                using var conn = DbConfig.GetConnection();
                using var cmd = new MySqlCommand("SELECT id, name, contact_name, phone, email, address, notes FROM suppliers ORDER BY name ASC", conn);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    list.Add(new Supplier
                    {
                        Id = reader.GetInt64("id"),
                        Name = reader.GetString("name"),
                        ContactName = reader.IsDBNull(reader.GetOrdinal("contact_name")) ? null : reader.GetString("contact_name"),
                        Phone = reader.IsDBNull(reader.GetOrdinal("phone")) ? null : reader.GetString("phone"),
                        Email = reader.IsDBNull(reader.GetOrdinal("email")) ? null : reader.GetString("email"),
                        Address = reader.IsDBNull(reader.GetOrdinal("address")) ? null : reader.GetString("address"),
                        Notes = reader.IsDBNull(reader.GetOrdinal("notes")) ? null : reader.GetString("notes")
                    });
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Error al obtener proveedores: " + ex.Message);
            }
            return list;
        }
    }
}
