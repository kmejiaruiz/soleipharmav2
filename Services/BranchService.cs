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
