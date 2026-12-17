using System;
using System.Collections.Generic;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class CatalogService
    {
        public static void EnsureMinStockColumn(MySqlConnection conn)
        {
            EnsureProductColumn(conn, "min_stock", "INT NOT NULL DEFAULT 5 AFTER stock");
            EnsureProductColumn(conn, "category", "VARCHAR(100) NULL");
            EnsureProductColumn(conn, "brand", "VARCHAR(100) NULL");
            EnsureProductColumn(conn, "purchase_unit", "VARCHAR(40) NULL DEFAULT 'Unidad'");
            EnsureProductColumn(conn, "conversion_factor", "INT NOT NULL DEFAULT 1");
        }

        private static void EnsureProductColumn(MySqlConnection conn, string column, string definition)
        {
            using var chk = new MySqlCommand(@"
                SELECT COUNT(*) FROM information_schema.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'products' AND COLUMN_NAME = @col;", conn);
            chk.Parameters.AddWithValue("@col", column);
            if (Convert.ToInt64(chk.ExecuteScalar()) == 0)
            {
                using var alt = new MySqlCommand($"ALTER TABLE products ADD COLUMN `{column}` {definition};", conn);
                alt.ExecuteNonQuery();
            }
        }

        public (bool success, long productId, string message) CreateProduct(
            string name,
            string? barcode,
            string? description,
            decimal cost,
            decimal price,
            decimal taxPercent,
            int minStock,
            int initialStock,
            string branch,
            long? supplierId = null,
            string? category = null,
            string? brand = null,
            string? purchaseUnit = null,
            int conversionFactor = 1,
            bool isGlobal = false)
        {
            if (string.IsNullOrWhiteSpace(name))
                return (false, 0, "El nombre del producto es obligatorio.");
            if (cost < 0 || price < 0)
                return (false, 0, "Costo y precio no pueden ser negativos.");

            try
            {
                using var conn = DbConfig.GetConnection();
                EnsureMinStockColumn(conn);

                if (!string.IsNullOrWhiteSpace(barcode))
                {
                    using var chkBc = new MySqlCommand(
                        "SELECT COUNT(*) FROM products WHERE barcode = @bc AND (branch = @branch OR branch IS NULL);", conn);
                    chkBc.Parameters.AddWithValue("@bc", barcode.Trim());
                    chkBc.Parameters.AddWithValue("@branch", branch);
                    if (Convert.ToInt64(chkBc.ExecuteScalar()) > 0)
                        return (false, 0, "Ya existe un producto con ese código de barras.");
                }

                using var trans = conn.BeginTransaction();
                long newId;
                using (var cmd = new MySqlCommand(@"
                    INSERT INTO products (name, description, price, cost, tax_percent, stock, min_stock, barcode, branch, supplier_id, category, brand, purchase_unit, conversion_factor, available, created_at, updated_at)
                    VALUES (@name, @desc, @price, @cost, @tax, @stock, @minStock, @bc, @branch, @supId, @cat, @brand, @punit, @cfac, 1, NOW(), NOW());
                    SELECT LAST_INSERT_ID();", conn, trans))
                {
                    cmd.Parameters.AddWithValue("@name", name.Trim());
                    cmd.Parameters.AddWithValue("@desc", string.IsNullOrWhiteSpace(description) ? DBNull.Value : description.Trim());
                    cmd.Parameters.AddWithValue("@price", Math.Round(price, 2));
                    cmd.Parameters.AddWithValue("@cost", Math.Round(cost, 2));
                    cmd.Parameters.AddWithValue("@tax", Math.Round(taxPercent, 2));
                    cmd.Parameters.AddWithValue("@stock", Math.Max(0, initialStock));
                    cmd.Parameters.AddWithValue("@minStock", Math.Max(0, minStock));
                    cmd.Parameters.AddWithValue("@bc", string.IsNullOrWhiteSpace(barcode) ? DBNull.Value : barcode.Trim());
                    cmd.Parameters.AddWithValue("@branch", isGlobal ? DBNull.Value : branch);
                    cmd.Parameters.AddWithValue("@supId", supplierId.HasValue && supplierId.Value > 0 ? supplierId.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@cat", string.IsNullOrWhiteSpace(category) ? DBNull.Value : category.Trim());
                    cmd.Parameters.AddWithValue("@brand", string.IsNullOrWhiteSpace(brand) ? DBNull.Value : brand.Trim());
                    cmd.Parameters.AddWithValue("@punit", string.IsNullOrWhiteSpace(purchaseUnit) ? "Unidad" : purchaseUnit.Trim());
                    cmd.Parameters.AddWithValue("@cfac", Math.Max(1, conversionFactor));
                    newId = Convert.ToInt64(cmd.ExecuteScalar());
                }

                if (supplierId.HasValue && supplierId.Value > 0)
                {
                    using var cmdLink = new MySqlCommand(@"
                        INSERT INTO supplier_catalog (supplier_id, product_id, cost_price, created_at, updated_at)
                        VALUES (@supId, @pid, @cost, NOW(), NOW());", conn, trans);
                    cmdLink.Parameters.AddWithValue("@supId", supplierId.Value);
                    cmdLink.Parameters.AddWithValue("@pid", newId);
                    cmdLink.Parameters.AddWithValue("@cost", Math.Round(cost, 2));
                    cmdLink.ExecuteNonQuery();
                }

                using (var cmdBps = new MySqlCommand(@"
                    INSERT INTO branch_product_stock (product_id, branch, stock, created_at, updated_at)
                    VALUES (@pid, @branch, @stock, NOW(), NOW())
                    ON DUPLICATE KEY UPDATE stock = @stock, updated_at = NOW();", conn, trans))
                {
                    cmdBps.Parameters.AddWithValue("@pid", newId);
                    cmdBps.Parameters.AddWithValue("@branch", branch);
                    cmdBps.Parameters.AddWithValue("@stock", Math.Max(0, initialStock));
                    cmdBps.ExecuteNonQuery();
                }

                trans.Commit();
                return (true, newId, "Producto creado correctamente.");
            }
            catch (Exception ex)
            {
                return (false, 0, DbConfig.FormatError(ex, "Error al crear producto"));
            }
        }

        public (bool success, string message) UpdateProductMetadata(
            long productId,
            string name,
            string? barcode,
            string? description,
            int minStock,
            long? supplierId = null,
            string? category = null,
            string? brand = null,
            string? purchaseUnit = null,
            int conversionFactor = 1,
            bool? isGlobal = null,
            string? currentBranch = null)
        {
            if (string.IsNullOrWhiteSpace(name))
                return (false, "El nombre del producto es obligatorio.");

            try
            {
                using var conn = DbConfig.GetConnection();
                EnsureMinStockColumn(conn);

                if (isGlobal == true)
                {
                    using var cmdBackup = new MySqlCommand(@"
                        INSERT IGNORE INTO branch_product_stock (product_id, branch, stock, created_at, updated_at)
                        SELECT id, branch, stock, NOW(), NOW()
                        FROM products
                        WHERE id = @pid AND branch IS NOT NULL AND branch <> '';", conn);
                    cmdBackup.Parameters.AddWithValue("@pid", productId);
                    cmdBackup.ExecuteNonQuery();
                }

                string branchClause = isGlobal.HasValue
                    ? (isGlobal.Value ? ", branch = NULL" : ", branch = @curBranch")
                    : "";

                using var cmd = new MySqlCommand($@"
                    UPDATE products
                    SET name = @name, barcode = @bc, description = @desc, min_stock = @minStock,
                        supplier_id = @supId, category = @cat, brand = @brand,
                        purchase_unit = @punit, conversion_factor = @cfac{branchClause}, updated_at = NOW()
                    WHERE id = @pid;", conn);
                cmd.Parameters.AddWithValue("@name", name.Trim());
                cmd.Parameters.AddWithValue("@bc", string.IsNullOrWhiteSpace(barcode) ? DBNull.Value : barcode.Trim());
                cmd.Parameters.AddWithValue("@desc", string.IsNullOrWhiteSpace(description) ? DBNull.Value : description.Trim());
                cmd.Parameters.AddWithValue("@minStock", Math.Max(0, minStock));
                cmd.Parameters.AddWithValue("@supId", supplierId.HasValue && supplierId.Value > 0 ? supplierId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@cat", string.IsNullOrWhiteSpace(category) ? DBNull.Value : category.Trim());
                cmd.Parameters.AddWithValue("@brand", string.IsNullOrWhiteSpace(brand) ? DBNull.Value : brand.Trim());
                cmd.Parameters.AddWithValue("@punit", string.IsNullOrWhiteSpace(purchaseUnit) ? "Unidad" : purchaseUnit.Trim());
                cmd.Parameters.AddWithValue("@cfac", Math.Max(1, conversionFactor));
                if (isGlobal == false)
                    cmd.Parameters.AddWithValue("@curBranch", string.IsNullOrWhiteSpace(currentBranch) ? "Principal" : currentBranch.Trim());
                cmd.Parameters.AddWithValue("@pid", productId);
                cmd.ExecuteNonQuery();

                if (supplierId.HasValue && supplierId.Value > 0)
                {
                    using var chk = new MySqlCommand(
                        "SELECT COUNT(*) FROM supplier_catalog WHERE supplier_id = @supId AND product_id = @pid;", conn);
                    chk.Parameters.AddWithValue("@supId", supplierId.Value);
                    chk.Parameters.AddWithValue("@pid", productId);
                    if (Convert.ToInt64(chk.ExecuteScalar()) == 0)
                    {
                        using var ins = new MySqlCommand(
                            "INSERT INTO supplier_catalog (supplier_id, product_id, cost_price, created_at, updated_at) SELECT @supId, id, cost, NOW(), NOW() FROM products WHERE id = @pid;",
                            conn);
                        ins.Parameters.AddWithValue("@supId", supplierId.Value);
                        ins.Parameters.AddWithValue("@pid", productId);
                        ins.ExecuteNonQuery();
                    }
                }

                return (true, "Datos del producto actualizados.");
            }
            catch (Exception ex)
            {
                return (false, DbConfig.FormatError(ex, "Error al actualizar producto"));
            }
        }

        public HashSet<long> GetLinkedProductIdsForSupplier(long supplierId)
        {
            var set = new HashSet<long>();
            using var conn = DbConfig.GetConnection();
            using var cmd = new MySqlCommand(@"
                SELECT id FROM products WHERE supplier_id = @supId
                UNION
                SELECT product_id FROM supplier_catalog WHERE supplier_id = @supId;", conn);
            cmd.Parameters.AddWithValue("@supId", supplierId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                set.Add(r.GetInt64(0));
            return set;
        }

        public Dictionary<long, decimal> GetSupplierCatalogCosts(long supplierId)
        {
            var map = new Dictionary<long, decimal>();
            using var conn = DbConfig.GetConnection();
            using var cmd = new MySqlCommand(@"
                SELECT product_id, COALESCE(cost_price, 0) AS cp
                FROM supplier_catalog
                WHERE supplier_id = @supId;", conn);
            cmd.Parameters.AddWithValue("@supId", supplierId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                map[r.GetInt64(0)] = r.GetDecimal(1);
            return map;
        }

        public (bool success, string message) SaveSupplierProductLinks(
            long supplierId,
            List<long> productIds,
            Dictionary<long, decimal>? supplierCosts = null)
        {
            try
            {
                using var conn = DbConfig.GetConnection();
                using var trans = conn.BeginTransaction();

                // Preservar costos previos si no se pasó un mapa nuevo
                var existingCosts = new Dictionary<long, decimal>();
                using (var cmdPrev = new MySqlCommand(
                    "SELECT product_id, COALESCE(cost_price, 0) FROM supplier_catalog WHERE supplier_id = @supId;", conn, trans))
                {
                    cmdPrev.Parameters.AddWithValue("@supId", supplierId);
                    using var rPrev = cmdPrev.ExecuteReader();
                    while (rPrev.Read())
                        existingCosts[rPrev.GetInt64(0)] = rPrev.GetDecimal(1);
                }

                using (var cmdDel = new MySqlCommand("DELETE FROM supplier_catalog WHERE supplier_id = @supId;", conn, trans))
                {
                    cmdDel.Parameters.AddWithValue("@supId", supplierId);
                    cmdDel.ExecuteNonQuery();
                }

                // Desasignar supplier_id en productos que ya no están enlazados a este proveedor
                using (var cmdClr = new MySqlCommand("UPDATE products SET supplier_id = NULL WHERE supplier_id = @supId;", conn, trans))
                {
                    cmdClr.Parameters.AddWithValue("@supId", supplierId);
                    cmdClr.ExecuteNonQuery();
                }

                foreach (long pid in productIds)
                {
                    decimal? customCost = null;
                    if (supplierCosts != null && supplierCosts.TryGetValue(pid, out decimal cNew) && cNew > 0)
                        customCost = Math.Round(cNew, 2);
                    else if (existingCosts.TryGetValue(pid, out decimal cOld) && cOld > 0)
                        customCost = Math.Round(cOld, 2);

                    if (customCost.HasValue)
                    {
                        using var cmdIns = new MySqlCommand(@"
                            INSERT INTO supplier_catalog (supplier_id, product_id, cost_price, created_at, updated_at)
                            VALUES (@supId, @pid, @cost, NOW(), NOW());", conn, trans);
                        cmdIns.Parameters.AddWithValue("@supId", supplierId);
                        cmdIns.Parameters.AddWithValue("@pid", pid);
                        cmdIns.Parameters.AddWithValue("@cost", customCost.Value);
                        cmdIns.ExecuteNonQuery();
                    }
                    else
                    {
                        using var cmdIns = new MySqlCommand(@"
                            INSERT INTO supplier_catalog (supplier_id, product_id, cost_price, created_at, updated_at)
                            SELECT @supId, id, cost, NOW(), NOW() FROM products WHERE id = @pid;", conn, trans);
                        cmdIns.Parameters.AddWithValue("@supId", supplierId);
                        cmdIns.Parameters.AddWithValue("@pid", pid);
                        cmdIns.ExecuteNonQuery();
                    }

                    using (var cmdUpd = new MySqlCommand(
                        "UPDATE products SET supplier_id = @supId WHERE id = @pid AND supplier_id IS NULL;", conn, trans))
                    {
                        cmdUpd.Parameters.AddWithValue("@supId", supplierId);
                        cmdUpd.Parameters.AddWithValue("@pid", pid);
                        cmdUpd.ExecuteNonQuery();
                    }
                }

                trans.Commit();
                return (true, $"Se enlazaron {productIds.Count} producto(s) al proveedor correctamente.");
            }
            catch (Exception ex)
            {
                return (false, DbConfig.FormatError(ex, "Error al enlazar productos con proveedor"));
            }
        }

        public Dictionary<long, int> GetMinStockMap()
        {
            var map = new Dictionary<long, int>();
            try
            {
                using var conn = DbConfig.GetConnection();
                EnsureMinStockColumn(conn);
                using var cmd = new MySqlCommand("SELECT id, COALESCE(min_stock, 5) AS ms FROM products;", conn);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                    map[r.GetInt64("id")] = r.GetInt32("ms");
            }
            catch { }
            return map;
        }

        public (bool success, int updatedCount, string message) ShareExistingProductsGlobally()
        {
            try
            {
                using var conn = DbConfig.GetConnection();
                using var trans = conn.BeginTransaction();

                // 1. Respaldar el stock actual de cada producto en su sucursal original dentro de branch_product_stock
                using (var cmdBackup = new MySqlCommand(@"
                    INSERT IGNORE INTO branch_product_stock (product_id, branch, stock, created_at, updated_at)
                    SELECT id, branch, stock, NOW(), NOW()
                    FROM products
                    WHERE branch IS NOT NULL AND branch <> '';", conn, trans))
                {
                    cmdBackup.ExecuteNonQuery();
                }

                // 2. Convertir los productos actuales a Catálogo Global (branch = NULL) sin clonar filas
                int affected;
                using (var cmdGlobal = new MySqlCommand(@"
                    UPDATE products
                    SET branch = NULL, updated_at = NOW()
                    WHERE branch IS NOT NULL AND branch <> '';", conn, trans))
                {
                    affected = cmdGlobal.ExecuteNonQuery();
                }

                trans.Commit();
                return (true, affected, affected > 0
                    ? $"Se compartieron {affected} producto(s) con todas las sucursales conservando el stock independiente de cada sucursal."
                    : "Todos los productos ya están configurados como Catálogo Global.");
            }
            catch (Exception ex)
            {
                return (false, 0, DbConfig.FormatError(ex, "Error al compartir catálogo"));
            }
        }

        public List<LowStockProductDto> GetLowStockProducts(string branch)
        {
            var list = new List<LowStockProductDto>();
            using var conn = DbConfig.GetConnection();
            EnsureMinStockColumn(conn);

            string sql = @"
                SELECT p.id, COALESCE(p.barcode, '—') AS barcode, p.name,
                       COALESCE(bps.stock, IF(p.branch IS NULL, 0, p.stock)) AS current_stock,
                       COALESCE(p.min_stock, 5) AS min_stock,
                       p.cost
                FROM products p
                LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                WHERE p.available = 1
                  AND (p.branch = @branch OR (p.branch IS NULL AND NOT EXISTS (
                        SELECT 1 FROM products p2 WHERE p2.name = p.name AND p2.branch = @branch
                  )))
                  AND COALESCE(bps.stock, IF(p.branch IS NULL, 0, p.stock)) <= COALESCE(p.min_stock, 5)
                ORDER BY (COALESCE(bps.stock, IF(p.branch IS NULL, 0, p.stock)) - COALESCE(p.min_stock, 5)) ASC, p.name ASC;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new LowStockProductDto
                {
                    ProductId = r.GetInt64("id"),
                    Barcode = r.GetString("barcode"),
                    ProductName = r.GetString("name"),
                    Branch = branch,
                    CurrentStock = r.GetInt32("current_stock"),
                    MinStock = r.GetInt32("min_stock"),
                    UnitCost = r.GetDecimal("cost")
                });
            }
            return list;
        }

        public (bool success, long orderId, string message) CreateSuggestedOrder(
            string branch,
            long supplierId,
            List<LowStockProductDto> items,
            User admin)
        {
            if (supplierId <= 0)
                return (false, 0, "Seleccione un proveedor válido.");
            if (items == null || items.Count == 0)
                return (false, 0, "No hay productos seleccionados para el pedido.");

            try
            {
                using var conn = DbConfig.GetConnection();
                using var trans = conn.BeginTransaction();

                long orderId;
                using (var cmdOrd = new MySqlCommand(@"
                    INSERT INTO product_orders (admin_id, admin_name, supplier_id, status, branch, order_date, created_at, updated_at)
                    VALUES (@aid, @aname, @supId, 'pending', @branch, NOW(), NOW(), NOW());
                    SELECT LAST_INSERT_ID();", conn, trans))
                {
                    cmdOrd.Parameters.AddWithValue("@aid", admin.Id);
                    cmdOrd.Parameters.AddWithValue("@aname", admin.DisplayName);
                    cmdOrd.Parameters.AddWithValue("@supId", supplierId);
                    cmdOrd.Parameters.AddWithValue("@branch", branch);
                    orderId = Convert.ToInt64(cmdOrd.ExecuteScalar());
                }

                foreach (var it in items)
                {
                    if (it.SuggestedQty <= 0) continue;
                    using var cmdIt = new MySqlCommand(@"
                        INSERT INTO product_order_items (order_id, product_id, quantity, price)
                        VALUES (@oid, @pid, @qty, @price);", conn, trans);
                    cmdIt.Parameters.AddWithValue("@oid", orderId);
                    cmdIt.Parameters.AddWithValue("@pid", it.ProductId);
                    cmdIt.Parameters.AddWithValue("@qty", it.SuggestedQty);
                    cmdIt.Parameters.AddWithValue("@price", it.UnitCost);
                    cmdIt.ExecuteNonQuery();
                }

                trans.Commit();
                return (true, orderId, $"Pedido sugerido #{orderId} creado en estado PENDIENTE.");
            }
            catch (Exception ex)
            {
                return (false, 0, DbConfig.FormatError(ex, "Error al crear pedido sugerido"));
            }
        }

        public (bool success, string message) SaveSupplier(Supplier s)
        {
            if (string.IsNullOrWhiteSpace(s.Name))
                return (false, "El nombre del proveedor es obligatorio.");

            try
            {
                using var conn = DbConfig.GetConnection();
                if (s.Id <= 0)
                {
                    using var cmd = new MySqlCommand(@"
                        INSERT INTO suppliers (name, contact_name, phone, email, address, notes, created_at, updated_at)
                        VALUES (@n, @c, @p, @e, @a, @no, NOW(), NOW());", conn);
                    cmd.Parameters.AddWithValue("@n", s.Name.Trim());
                    cmd.Parameters.AddWithValue("@c", (object?)s.ContactName?.Trim() ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@p", (object?)s.Phone?.Trim() ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@e", (object?)s.Email?.Trim() ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@a", (object?)s.Address?.Trim() ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@no", (object?)s.Notes?.Trim() ?? DBNull.Value);
                    cmd.ExecuteNonQuery();
                    return (true, "Proveedor registrado correctamente.");
                }
                else
                {
                    using var cmd = new MySqlCommand(@"
                        UPDATE suppliers
                        SET name = @n, contact_name = @c, phone = @p, email = @e, address = @a, notes = @no, updated_at = NOW()
                        WHERE id = @id;", conn);
                    cmd.Parameters.AddWithValue("@id", s.Id);
                    cmd.Parameters.AddWithValue("@n", s.Name.Trim());
                    cmd.Parameters.AddWithValue("@c", (object?)s.ContactName?.Trim() ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@p", (object?)s.Phone?.Trim() ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@e", (object?)s.Email?.Trim() ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@a", (object?)s.Address?.Trim() ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@no", (object?)s.Notes?.Trim() ?? DBNull.Value);
                    cmd.ExecuteNonQuery();
                    return (true, "Proveedor actualizado correctamente.");
                }
            }
            catch (Exception ex)
            {
                return (false, DbConfig.FormatError(ex, "Error al guardar proveedor"));
            }
        }
    }
}
