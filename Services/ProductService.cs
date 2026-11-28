using System;
using System.Collections.Generic;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class ProductService
    {
        public List<Product> SearchProducts(string query, string branch)
        {
            var list = new List<Product>();
            using var conn = DbConfig.GetConnection();

            // Filtrar estrictamente por la sucursal actual para no mostrar duplicados de otras sucursales
            string sql = @"
                SELECT p.id, p.name, p.description, p.price, p.cost, p.tax_percent, 
                       COALESCE(bps.stock, p.stock) AS current_stock, 
                       p.barcode, p.branch, p.available
                FROM products p
                LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                WHERE p.available = 1 
                  AND (p.branch = @branch OR (p.branch IS NULL AND NOT EXISTS (
                        SELECT 1 FROM products p2 
                        WHERE p2.name = p.name AND p2.branch = @branch
                  )))
                  AND (p.barcode = @query OR p.name LIKE @likeQuery)
                ORDER BY (CASE WHEN p.branch = @branch THEN 0 ELSE 1 END) ASC, p.name ASC
                LIMIT 50";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            cmd.Parameters.AddWithValue("@query", query.Trim());
            cmd.Parameters.AddWithValue("@likeQuery", $"%{query.Trim()}%");

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new Product
                {
                    Id = reader.GetInt64("id"),
                    Name = reader.GetString("name"),
                    Description = reader.IsDBNull(reader.GetOrdinal("description")) ? null : reader.GetString("description"),
                    Price = reader.GetDecimal("price"),
                    Cost = reader.GetDecimal("cost"),
                    TaxPercent = reader.GetDecimal("tax_percent"),
                    Stock = reader.GetInt32("current_stock"),
                    Barcode = reader.IsDBNull(reader.GetOrdinal("barcode")) ? null : reader.GetString("barcode"),
                    Branch = reader.IsDBNull(reader.GetOrdinal("branch")) ? null : reader.GetString("branch"),
                    Available = reader.GetBoolean("available")
                });
            }
            return list;
        }

        public Product? FindByBarcode(string barcode, string branch)
        {
            using var conn = DbConfig.GetConnection();
            string sql = @"
                SELECT p.id, p.name, p.description, p.price, p.cost, p.tax_percent, 
                       COALESCE(bps.stock, p.stock) AS current_stock, 
                       p.barcode, p.branch, p.available
                FROM products p
                LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                WHERE p.available = 1
                  AND (p.branch = @branch OR (p.branch IS NULL AND NOT EXISTS (
                        SELECT 1 FROM products p2 
                        WHERE p2.barcode = p.barcode AND p2.branch = @branch
                  )))
                  AND p.barcode = @barcode
                ORDER BY (CASE WHEN p.branch = @branch THEN 0 ELSE 1 END) ASC
                LIMIT 1";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            cmd.Parameters.AddWithValue("@barcode", barcode.Trim());

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return new Product
                {
                    Id = reader.GetInt64("id"),
                    Name = reader.GetString("name"),
                    Description = reader.IsDBNull(reader.GetOrdinal("description")) ? null : reader.GetString("description"),
                    Price = reader.GetDecimal("price"),
                    Cost = reader.GetDecimal("cost"),
                    TaxPercent = reader.GetDecimal("tax_percent"),
                    Stock = reader.GetInt32("current_stock"),
                    Barcode = reader.IsDBNull(reader.GetOrdinal("barcode")) ? null : reader.GetString("barcode"),
                    Branch = reader.IsDBNull(reader.GetOrdinal("branch")) ? null : reader.GetString("branch"),
                    Available = reader.GetBoolean("available")
                };
            }
            return null;
        }

        public List<Product> GetProductsForBranch(string branch)
        {
            var list = new List<Product>();
            using var conn = DbConfig.GetConnection();
            string sql = @"
                SELECT p.id, p.name, p.description, p.price, p.cost, p.tax_percent, 
                       COALESCE(bps.stock, p.stock) AS current_stock, 
                       p.barcode, p.branch, p.available
                FROM products p
                LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                WHERE p.available = 1 
                  AND (p.branch = @branch OR (p.branch IS NULL AND NOT EXISTS (
                        SELECT 1 FROM products p2 
                        WHERE p2.name = p.name AND p2.branch = @branch
                  )))
                ORDER BY p.name ASC";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new Product
                {
                    Id = reader.GetInt64("id"),
                    Name = reader.GetString("name"),
                    Description = reader.IsDBNull(reader.GetOrdinal("description")) ? null : reader.GetString("description"),
                    Price = reader.GetDecimal("price"),
                    Cost = reader.GetDecimal("cost"),
                    TaxPercent = reader.GetDecimal("tax_percent"),
                    Stock = reader.GetInt32("current_stock"),
                    Barcode = reader.IsDBNull(reader.GetOrdinal("barcode")) ? null : reader.GetString("barcode"),
                    Branch = reader.IsDBNull(reader.GetOrdinal("branch")) ? null : reader.GetString("branch"),
                    Available = reader.GetBoolean("available")
                });
            }
            return list;
        }
    }
}
