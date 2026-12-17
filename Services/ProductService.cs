using System;
using System.Collections.Generic;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class ProductService
    {
        private static bool _schemaChecked = false;

        private static void EnsureSupplierSupport(MySqlConnection conn)
        {
            if (_schemaChecked) return;
            using var cmd = new MySqlCommand(@"
                CREATE TABLE IF NOT EXISTS supplier_catalog (
                    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                    supplier_id BIGINT UNSIGNED NOT NULL,
                    product_id BIGINT UNSIGNED NOT NULL,
                    cost_price DECIMAL(10,2) NULL,
                    created_at TIMESTAMP NULL DEFAULT CURRENT_TIMESTAMP,
                    updated_at TIMESTAMP NULL DEFAULT CURRENT_TIMESTAMP,
                    INDEX idx_sc_sup (supplier_id),
                    INDEX idx_sc_prod (product_id)
                );", conn);
            cmd.ExecuteNonQuery();

            EnsureColumn(conn, "products", "category", "VARCHAR(100) NULL");
            EnsureColumn(conn, "products", "brand", "VARCHAR(100) NULL");
            EnsureColumn(conn, "products", "purchase_unit", "VARCHAR(40) NULL DEFAULT 'Unidad'");
            EnsureColumn(conn, "products", "conversion_factor", "INT NOT NULL DEFAULT 1");
            _schemaChecked = true;
        }

        private static void EnsureColumn(MySqlConnection conn, string table, string column, string definition)
        {
            using var chk = new MySqlCommand(@"
                SELECT COUNT(*) FROM information_schema.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @tbl AND COLUMN_NAME = @col;", conn);
            chk.Parameters.AddWithValue("@tbl", table);
            chk.Parameters.AddWithValue("@col", column);
            if (Convert.ToInt64(chk.ExecuteScalar()) == 0)
            {
                using var alt = new MySqlCommand($"ALTER TABLE `{table}` ADD COLUMN `{column}` {definition};", conn);
                alt.ExecuteNonQuery();
            }
        }

        public static bool IsWildcardAll(string? query)
        {
            string t = (query ?? string.Empty).Trim();
            if (t.Length < 5) return false;
            foreach (char c in t)
            {
                if (c != '%') return false;
            }
            return true;
        }

        public List<Product> SearchProducts(string query, string branch, long? supplierId = null)
        {
            string trimmed = (query ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(trimmed)) return new List<Product>();

            bool wildcardAll = IsWildcardAll(trimmed);
            // Evitar que menos de 5 '%' disparen un LIKE '%%' accidental
            if (!wildcardAll && trimmed.All(c => c == '%'))
                return new List<Product>();

            var list = new List<Product>();
            using var conn = DbConfig.GetConnection();
            EnsureSupplierSupport(conn);

            string supFilter = supplierId.HasValue && supplierId.Value > 0
                ? " AND (p.supplier_id = @supId OR EXISTS (SELECT 1 FROM supplier_catalog scf WHERE scf.product_id = p.id AND scf.supplier_id = @supId)) "
                : "";
            string supJoin = supplierId.HasValue && supplierId.Value > 0
                ? " LEFT JOIN supplier_catalog sc ON sc.product_id = p.id AND sc.supplier_id = @supId "
                : "";
            string costExpr = supplierId.HasValue && supplierId.Value > 0
                ? " COALESCE(NULLIF(sc.cost_price, 0), p.cost) AS cost "
                : " p.cost ";

            string searchFilter = wildcardAll
                ? ""
                : " AND (p.barcode = @query OR p.name LIKE @likeQuery ESCAPE '!' OR p.category LIKE @likeQuery ESCAPE '!' OR p.brand LIKE @likeQuery ESCAPE '!') ";
            string limitClause = wildcardAll ? "" : " LIMIT 50 ";

            // Filtrar estrictamente por la sucursal actual para no mostrar duplicados de otras sucursales
            string sql = $@"
                SELECT p.id, p.name, p.description, p.price, {costExpr}, p.tax_percent, 
                       COALESCE(bps.stock, IF(p.branch IS NULL, 0, p.stock)) AS current_stock, 
                       p.barcode, p.branch, p.supplier_id, COALESCE(s.name, 'Sin Proveedor') AS supplier_name,
                       p.category, p.brand, COALESCE(p.purchase_unit, 'Unidad') AS purchase_unit, COALESCE(p.conversion_factor, 1) AS conversion_factor, p.available
                FROM products p
                LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                LEFT JOIN suppliers s ON s.id = p.supplier_id
                {supJoin}
                WHERE p.available = 1 
                  AND (p.branch = @branch OR (p.branch IS NULL AND NOT EXISTS (
                        SELECT 1 FROM products p2 
                        WHERE p2.name = p.name AND p2.branch = @branch
                  )))
                  {searchFilter}
                  {supFilter}
                ORDER BY (CASE WHEN p.branch = @branch THEN 0 ELSE 1 END) ASC, p.name ASC
                {limitClause}";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            if (!wildcardAll)
            {
                string escaped = trimmed.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_");
                cmd.Parameters.AddWithValue("@query", trimmed);
                cmd.Parameters.AddWithValue("@likeQuery", $"%{escaped}%");
            }
            if (supplierId.HasValue && supplierId.Value > 0)
                cmd.Parameters.AddWithValue("@supId", supplierId.Value);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                list.Add(MapProduct(reader));
            return list;
        }

        public Product? FindByBarcode(string barcode, string branch, long? supplierId = null)
        {
            using var conn = DbConfig.GetConnection();
            EnsureSupplierSupport(conn);

            string supFilter = supplierId.HasValue && supplierId.Value > 0
                ? " AND (p.supplier_id = @supId OR EXISTS (SELECT 1 FROM supplier_catalog scf WHERE scf.product_id = p.id AND scf.supplier_id = @supId)) "
                : "";
            string supJoin = supplierId.HasValue && supplierId.Value > 0
                ? " LEFT JOIN supplier_catalog sc ON sc.product_id = p.id AND sc.supplier_id = @supId "
                : "";
            string costExpr = supplierId.HasValue && supplierId.Value > 0
                ? " COALESCE(NULLIF(sc.cost_price, 0), p.cost) AS cost "
                : " p.cost ";

            string sql = $@"
                SELECT p.id, p.name, p.description, p.price, {costExpr}, p.tax_percent, 
                       COALESCE(bps.stock, IF(p.branch IS NULL, 0, p.stock)) AS current_stock, 
                       p.barcode, p.branch, p.supplier_id, COALESCE(s.name, 'Sin Proveedor') AS supplier_name,
                       p.category, p.brand, COALESCE(p.purchase_unit, 'Unidad') AS purchase_unit, COALESCE(p.conversion_factor, 1) AS conversion_factor, p.available
                FROM products p
                LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                LEFT JOIN suppliers s ON s.id = p.supplier_id
                {supJoin}
                WHERE p.available = 1
                  AND (p.branch = @branch OR (p.branch IS NULL AND NOT EXISTS (
                        SELECT 1 FROM products p2 
                        WHERE p2.barcode = p.barcode AND p2.branch = @branch
                  )))
                  AND p.barcode = @barcode
                  {supFilter}
                ORDER BY (CASE WHEN p.branch = @branch THEN 0 ELSE 1 END) ASC
                LIMIT 1";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            cmd.Parameters.AddWithValue("@barcode", barcode.Trim());
            if (supplierId.HasValue && supplierId.Value > 0)
                cmd.Parameters.AddWithValue("@supId", supplierId.Value);

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
                return MapProduct(reader);
            return null;
        }

        public List<Product> GetProductsForBranch(string branch, long? supplierId = null)
        {
            var list = new List<Product>();
            using var conn = DbConfig.GetConnection();
            EnsureSupplierSupport(conn);

            string supFilter = supplierId.HasValue && supplierId.Value > 0
                ? " AND (p.supplier_id = @supId OR EXISTS (SELECT 1 FROM supplier_catalog scf WHERE scf.product_id = p.id AND scf.supplier_id = @supId)) "
                : "";
            string supJoin = supplierId.HasValue && supplierId.Value > 0
                ? " LEFT JOIN supplier_catalog sc ON sc.product_id = p.id AND sc.supplier_id = @supId "
                : "";
            string costExpr = supplierId.HasValue && supplierId.Value > 0
                ? " COALESCE(NULLIF(sc.cost_price, 0), p.cost) AS cost "
                : " p.cost ";

            string sql = $@"
                SELECT p.id, p.name, p.description, p.price, {costExpr}, p.tax_percent, 
                       COALESCE(bps.stock, IF(p.branch IS NULL, 0, p.stock)) AS current_stock, 
                       p.barcode, p.branch, p.supplier_id, COALESCE(s.name, 'Sin Proveedor') AS supplier_name,
                       p.category, p.brand, COALESCE(p.purchase_unit, 'Unidad') AS purchase_unit, COALESCE(p.conversion_factor, 1) AS conversion_factor, p.available
                FROM products p
                LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                LEFT JOIN suppliers s ON s.id = p.supplier_id
                {supJoin}
                WHERE p.available = 1 
                  AND (p.branch = @branch OR (p.branch IS NULL AND NOT EXISTS (
                        SELECT 1 FROM products p2 
                        WHERE p2.name = p.name AND p2.branch = @branch
                  )))
                  {supFilter}
                ORDER BY p.name ASC";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            if (supplierId.HasValue && supplierId.Value > 0)
                cmd.Parameters.AddWithValue("@supId", supplierId.Value);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                list.Add(MapProduct(reader));
            return list;
        }

        private static Product MapProduct(MySqlDataReader reader) => new()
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
            SupplierId = reader.IsDBNull(reader.GetOrdinal("supplier_id")) ? null : reader.GetInt64("supplier_id"),
            SupplierName = reader.IsDBNull(reader.GetOrdinal("supplier_name")) ? "Sin Proveedor" : reader.GetString("supplier_name"),
            Category = reader.IsDBNull(reader.GetOrdinal("category")) ? null : reader.GetString("category"),
            Brand = reader.IsDBNull(reader.GetOrdinal("brand")) ? null : reader.GetString("brand"),
            PurchaseUnit = reader.IsDBNull(reader.GetOrdinal("purchase_unit")) ? "Unidad" : reader.GetString("purchase_unit"),
            ConversionFactor = Math.Max(1, reader.GetInt32("conversion_factor")),
            Available = reader.GetBoolean("available")
        };

        public (bool success, string message) UpdateProductPricing(
            long productId,
            string branch,
            decimal newCost,
            decimal newPrice,
            decimal newTaxPercent,
            long authorizedByUserId)
        {
            if (newCost < 0)
                return (false, "El costo no puede ser negativo.");
            if (newPrice <= 0)
                return (false, "El precio de venta debe ser mayor a C$ 0.00.");
            if (newTaxPercent < 0 || newTaxPercent > 100)
                return (false, "El porcentaje de IVA debe estar entre 0 y 100.");

            try
            {
                using var conn = DbConfig.GetConnection();

                using (var cmdTbl = new MySqlCommand(@"
                    CREATE TABLE IF NOT EXISTS price_change_logs (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        product_id BIGINT UNSIGNED NOT NULL,
                        branch VARCHAR(120) NOT NULL,
                        old_cost DECIMAL(12,2) NOT NULL,
                        new_cost DECIMAL(12,2) NOT NULL,
                        old_price DECIMAL(12,2) NOT NULL,
                        new_price DECIMAL(12,2) NOT NULL,
                        changed_by BIGINT UNSIGNED NOT NULL,
                        authorized_by BIGINT UNSIGNED NOT NULL,
                        created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                        INDEX idx_pcl_product (product_id, created_at)
                    );", conn))
                {
                    cmdTbl.ExecuteNonQuery();
                }

                using var trans = conn.BeginTransaction();

                decimal oldCost = 0m, oldPrice = 0m;
                using (var cmdSel = new MySqlCommand("SELECT cost, price FROM products WHERE id = @pid FOR UPDATE;", conn, trans))
                {
                    cmdSel.Parameters.AddWithValue("@pid", productId);
                    using var r = cmdSel.ExecuteReader();
                    if (!r.Read())
                    {
                        trans.Rollback();
                        return (false, "No se encontró el producto.");
                    }
                    oldCost = r.GetDecimal("cost");
                    oldPrice = r.GetDecimal("price");
                }

                using (var cmdUpd = new MySqlCommand(@"
                    UPDATE products
                    SET cost = @cost, price = @price, tax_percent = @tax, updated_at = NOW()
                    WHERE id = @pid;", conn, trans))
                {
                    cmdUpd.Parameters.AddWithValue("@cost", Math.Round(newCost, 2));
                    cmdUpd.Parameters.AddWithValue("@price", Math.Round(newPrice, 2));
                    cmdUpd.Parameters.AddWithValue("@tax", Math.Round(newTaxPercent, 2));
                    cmdUpd.Parameters.AddWithValue("@pid", productId);
                    cmdUpd.ExecuteNonQuery();
                }

                long changedBy = AuthService.CurrentUser?.Id ?? authorizedByUserId;
                using (var cmdLog = new MySqlCommand(@"
                    INSERT INTO price_change_logs (product_id, branch, old_cost, new_cost, old_price, new_price, changed_by, authorized_by, created_at)
                    VALUES (@pid, @branch, @oc, @nc, @op, @np, @cBy, @aBy, NOW());", conn, trans))
                {
                    cmdLog.Parameters.AddWithValue("@pid", productId);
                    cmdLog.Parameters.AddWithValue("@branch", branch);
                    cmdLog.Parameters.AddWithValue("@oc", oldCost);
                    cmdLog.Parameters.AddWithValue("@nc", Math.Round(newCost, 2));
                    cmdLog.Parameters.AddWithValue("@op", oldPrice);
                    cmdLog.Parameters.AddWithValue("@np", Math.Round(newPrice, 2));
                    cmdLog.Parameters.AddWithValue("@cBy", changedBy);
                    cmdLog.Parameters.AddWithValue("@aBy", authorizedByUserId);
                    cmdLog.ExecuteNonQuery();
                }

                trans.Commit();
                return (true, "Precio y costo actualizados correctamente.");
            }
            catch (Exception ex)
            {
                return (false, "Error al actualizar precios: " + ex.Message);
            }
        }
    }
}
