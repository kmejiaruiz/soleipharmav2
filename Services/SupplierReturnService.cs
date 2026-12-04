using System;
using System.Collections.Generic;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class SupplierReturnService
    {
        public void EnsureTables()
        {
            using var conn = DbConfig.GetConnection();
            using var cmd1 = new MySqlCommand(@"
                CREATE TABLE IF NOT EXISTS supplier_returns (
                    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                    return_number VARCHAR(40) NOT NULL,
                    supplier_id BIGINT UNSIGNED NOT NULL,
                    branch VARCHAR(120) NOT NULL,
                    reason VARCHAR(255) NOT NULL,
                    notes VARCHAR(500) NULL,
                    status VARCHAR(20) NOT NULL DEFAULT 'pendiente',
                    total_cost DECIMAL(12,2) NOT NULL DEFAULT 0,
                    created_by BIGINT UNSIGNED NOT NULL,
                    authorized_by BIGINT UNSIGNED NULL,
                    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    applied_at DATETIME NULL,
                    INDEX idx_sr_branch_date (branch, created_at)
                );", conn);
            cmd1.ExecuteNonQuery();

            // Si la tabla ya existía sin status/applied_at, agregarlas
            using (var chkSt = new MySqlCommand(@"
                SELECT COUNT(*) FROM information_schema.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'supplier_returns' AND COLUMN_NAME = 'status';", conn))
            {
                if (Convert.ToInt64(chkSt.ExecuteScalar()) == 0)
                {
                    using var alt1 = new MySqlCommand("ALTER TABLE supplier_returns ADD COLUMN status VARCHAR(20) NOT NULL DEFAULT 'aplicado' AFTER notes;", conn);
                    alt1.ExecuteNonQuery();
                }
            }
            using (var chkAp = new MySqlCommand(@"
                SELECT COUNT(*) FROM information_schema.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'supplier_returns' AND COLUMN_NAME = 'applied_at';", conn))
            {
                if (Convert.ToInt64(chkAp.ExecuteScalar()) == 0)
                {
                    using var alt2 = new MySqlCommand("ALTER TABLE supplier_returns ADD COLUMN applied_at DATETIME NULL AFTER created_at;", conn);
                    alt2.ExecuteNonQuery();
                }
            }

            using var cmd2 = new MySqlCommand(@"
                CREATE TABLE IF NOT EXISTS supplier_return_items (
                    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                    supplier_return_id BIGINT UNSIGNED NOT NULL,
                    product_id BIGINT UNSIGNED NOT NULL,
                    quantity INT NOT NULL,
                    unit_cost DECIMAL(12,2) NOT NULL,
                    subtotal DECIMAL(12,2) NOT NULL,
                    INDEX idx_sri_return (supplier_return_id)
                );", conn);
            cmd2.ExecuteNonQuery();
        }

        public (bool success, long returnId, string returnNumber, string message) SaveDraftReturn(
            SupplierReturnDto dto,
            User createdBy,
            User authorizedBy)
        {
            if (dto.SupplierId <= 0)
                return (false, 0, "", "Seleccione un proveedor válido.");
            if (dto.Items == null || dto.Items.Count == 0)
                return (false, 0, "", "Agregue al menos un producto para guardar.");
            if (string.IsNullOrWhiteSpace(dto.Reason))
                return (false, 0, "", "Indique el motivo de la devolución.");

            EnsureTables();
            using var conn = DbConfig.GetConnection();
            using var trans = conn.BeginTransaction();

            try
            {
                decimal totalCost = 0m;
                foreach (var item in dto.Items)
                {
                    if (item.Quantity <= 0)
                    {
                        trans.Rollback();
                        return (false, 0, "", $"Cantidad inválida para '{item.ProductName}'.");
                    }
                    totalCost += Math.Round(item.Quantity * item.UnitCost, 2);
                }

                long returnId = dto.Id;
                string returnNumber = dto.ReturnNumber;

                if (returnId > 0)
                {
                    using var chk = new MySqlCommand("SELECT status, return_number FROM supplier_returns WHERE id = @id FOR UPDATE;", conn, trans);
                    chk.Parameters.AddWithValue("@id", returnId);
                    using var r = chk.ExecuteReader();
                    if (!r.Read())
                    {
                        trans.Rollback();
                        return (false, 0, "", "No se encontró la devolución guardada.");
                    }
                    if (!r.GetString("status").Equals("pendiente", StringComparison.OrdinalIgnoreCase))
                    {
                        trans.Rollback();
                        return (false, 0, "", "Esta devolución ya fue aplicada y no se puede modificar.");
                    }
                    returnNumber = r.GetString("return_number");
                }

                if (returnId <= 0)
                {
                    returnNumber = $"DEV-{DateTime.Now:yyyyMMdd-HHmmss}";
                    using var cmdHdr = new MySqlCommand(@"
                        INSERT INTO supplier_returns (
                            return_number, supplier_id, branch, reason, notes, status, total_cost, created_by, authorized_by, created_at
                        ) VALUES (
                            @rnum, @supId, @branch, @reason, @notes, 'pendiente', @total, @cBy, @aBy, NOW()
                        );
                        SELECT LAST_INSERT_ID();", conn, trans);
                    cmdHdr.Parameters.AddWithValue("@rnum", returnNumber);
                    cmdHdr.Parameters.AddWithValue("@supId", dto.SupplierId);
                    cmdHdr.Parameters.AddWithValue("@branch", dto.Branch);
                    cmdHdr.Parameters.AddWithValue("@reason", dto.Reason.Trim());
                    cmdHdr.Parameters.AddWithValue("@notes", dto.Notes?.Trim() ?? "");
                    cmdHdr.Parameters.AddWithValue("@total", Math.Round(totalCost, 2));
                    cmdHdr.Parameters.AddWithValue("@cBy", createdBy.Id);
                    cmdHdr.Parameters.AddWithValue("@aBy", authorizedBy.Id);
                    returnId = Convert.ToInt64(cmdHdr.ExecuteScalar());
                }
                else
                {
                    using var cmdUpd = new MySqlCommand(@"
                        UPDATE supplier_returns
                        SET supplier_id = @supId, reason = @reason, notes = @notes, total_cost = @total, authorized_by = @aBy
                        WHERE id = @id;", conn, trans);
                    cmdUpd.Parameters.AddWithValue("@supId", dto.SupplierId);
                    cmdUpd.Parameters.AddWithValue("@reason", dto.Reason.Trim());
                    cmdUpd.Parameters.AddWithValue("@notes", dto.Notes?.Trim() ?? "");
                    cmdUpd.Parameters.AddWithValue("@total", Math.Round(totalCost, 2));
                    cmdUpd.Parameters.AddWithValue("@aBy", authorizedBy.Id);
                    cmdUpd.Parameters.AddWithValue("@id", returnId);
                    cmdUpd.ExecuteNonQuery();

                    using var cmdDel = new MySqlCommand("DELETE FROM supplier_return_items WHERE supplier_return_id = @rid;", conn, trans);
                    cmdDel.Parameters.AddWithValue("@rid", returnId);
                    cmdDel.ExecuteNonQuery();
                }

                foreach (var item in dto.Items)
                {
                    using var cmdItem = new MySqlCommand(@"
                        INSERT INTO supplier_return_items (supplier_return_id, product_id, quantity, unit_cost, subtotal)
                        VALUES (@rid, @pid, @qty, @cost, @sub);", conn, trans);
                    cmdItem.Parameters.AddWithValue("@rid", returnId);
                    cmdItem.Parameters.AddWithValue("@pid", item.ProductId);
                    cmdItem.Parameters.AddWithValue("@qty", item.Quantity);
                    cmdItem.Parameters.AddWithValue("@cost", Math.Round(item.UnitCost, 2));
                    cmdItem.Parameters.AddWithValue("@sub", Math.Round(item.Quantity * item.UnitCost, 2));
                    cmdItem.ExecuteNonQuery();
                }

                trans.Commit();
                return (true, returnId, returnNumber, $"Devolución {returnNumber} guardada en estado PENDIENTE. Puede aplicarla ahora o recuperarla después.");
            }
            catch (Exception ex)
            {
                try { trans.Rollback(); } catch { }
                return (false, 0, "", "Error al guardar devolución: " + ex.Message);
            }
        }

        public (bool success, string message) ApplyReturn(
            long returnId,
            User appliedBy,
            User authorizedBy)
        {
            if (returnId <= 0)
                return (false, "Debe guardar la devolución antes de aplicarla.");

            EnsureTables();
            using var conn = DbConfig.GetConnection();
            using var trans = conn.BeginTransaction();

            try
            {
                string branch;
                string status;
                string returnNumber;
                using (var chk = new MySqlCommand("SELECT branch, status, return_number FROM supplier_returns WHERE id = @id FOR UPDATE;", conn, trans))
                {
                    chk.Parameters.AddWithValue("@id", returnId);
                    using var r = chk.ExecuteReader();
                    if (!r.Read())
                    {
                        trans.Rollback();
                        return (false, "No se encontró la devolución.");
                    }
                    branch = r.GetString("branch");
                    status = r.GetString("status");
                    returnNumber = r.GetString("return_number");
                }

                if (!status.Equals("pendiente", StringComparison.OrdinalIgnoreCase))
                {
                    trans.Rollback();
                    return (false, "Esta devolución ya fue aplicada anteriormente.");
                }

                var items = new List<SupplierReturnItemDto>();
                using (var cmdItems = new MySqlCommand(@"
                    SELECT sri.product_id, COALESCE(p.name, CONCAT('Producto #', sri.product_id)) AS product_name,
                           sri.quantity, COALESCE(bps.stock, p.stock, 0) AS current_stock
                    FROM supplier_return_items sri
                    LEFT JOIN products p ON p.id = sri.product_id
                    LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                    WHERE sri.supplier_return_id = @rid;", conn, trans))
                {
                    cmdItems.Parameters.AddWithValue("@branch", branch);
                    cmdItems.Parameters.AddWithValue("@rid", returnId);
                    using var rI = cmdItems.ExecuteReader();
                    while (rI.Read())
                    {
                        items.Add(new SupplierReturnItemDto
                        {
                            ProductId = rI.GetInt64("product_id"),
                            ProductName = rI.GetString("product_name"),
                            Quantity = rI.GetInt32("quantity"),
                            AvailableStock = Convert.ToInt32(rI["current_stock"])
                        });
                    }
                }

                if (items.Count == 0)
                {
                    trans.Rollback();
                    return (false, "La devolución no tiene productos.");
                }

                foreach (var item in items)
                {
                    if (item.AvailableStock < item.Quantity)
                    {
                        trans.Rollback();
                        return (false, $"Stock insuficiente para '{item.ProductName}' en {branch}. Disponible: {item.AvailableStock}, Solicitado: {item.Quantity}.");
                    }

                    using (var cmdEnsureBStock = new MySqlCommand(@"
                        INSERT IGNORE INTO branch_product_stock (product_id, branch, stock, created_at, updated_at)
                        VALUES (@pid, @branch, @avail, NOW(), NOW());", conn, trans))
                    {
                        cmdEnsureBStock.Parameters.AddWithValue("@pid", item.ProductId);
                        cmdEnsureBStock.Parameters.AddWithValue("@branch", branch);
                        cmdEnsureBStock.Parameters.AddWithValue("@avail", item.AvailableStock);
                        cmdEnsureBStock.ExecuteNonQuery();
                    }

                    using (var cmdBStock = new MySqlCommand(@"
                        UPDATE branch_product_stock
                        SET stock = GREATEST(0, stock - @qty), updated_at = NOW()
                        WHERE product_id = @pid AND branch = @branch;", conn, trans))
                    {
                        cmdBStock.Parameters.AddWithValue("@pid", item.ProductId);
                        cmdBStock.Parameters.AddWithValue("@branch", branch);
                        cmdBStock.Parameters.AddWithValue("@qty", item.Quantity);
                        cmdBStock.ExecuteNonQuery();
                    }

                    using (var cmdUpdProd = new MySqlCommand(@"
                        UPDATE products
                        SET stock = GREATEST(0, stock - @qty), updated_at = NOW()
                        WHERE id = @pid;", conn, trans))
                    {
                        cmdUpdProd.Parameters.AddWithValue("@qty", item.Quantity);
                        cmdUpdProd.Parameters.AddWithValue("@pid", item.ProductId);
                        cmdUpdProd.ExecuteNonQuery();
                    }

                    ProductBatchService.DeductFefo(
                        conn, trans, item.ProductId, branch, item.Quantity,
                        "DEVOLUCION_FEFO", "supplier_return", returnId,
                        appliedBy.DisplayName,
                        $"Devolución a proveedor {returnNumber}");
                }

                using (var cmdApply = new MySqlCommand(@"
                    UPDATE supplier_returns
                    SET status = 'aplicado', authorized_by = @aBy, applied_at = NOW()
                    WHERE id = @id;", conn, trans))
                {
                    cmdApply.Parameters.AddWithValue("@aBy", authorizedBy.Id);
                    cmdApply.Parameters.AddWithValue("@id", returnId);
                    cmdApply.ExecuteNonQuery();
                }

                trans.Commit();
                return (true, $"Devolución {returnNumber} aplicada y descontada del inventario.");
            }
            catch (Exception ex)
            {
                try { trans.Rollback(); } catch { }
                return (false, "Error al aplicar devolución: " + ex.Message);
            }
        }

        public List<SupplierReturnDto> GetPendingReturns(string branch)
        {
            EnsureTables();
            var list = new List<SupplierReturnDto>();
            using var conn = DbConfig.GetConnection();

            string sql = @"
                SELECT sr.id, sr.return_number, sr.supplier_id, COALESCE(s.name, 'Proveedor') AS supplier_name,
                       sr.branch, sr.reason, COALESCE(sr.notes, '') AS notes, sr.status, sr.total_cost,
                       sr.created_by, COALESCE(uc.name, uc.username, '—') AS created_by_name,
                       sr.authorized_by, COALESCE(ua.name, ua.username, '—') AS authorized_by_name,
                       sr.created_at, sr.applied_at
                FROM supplier_returns sr
                LEFT JOIN suppliers s ON s.id = sr.supplier_id
                LEFT JOIN users uc ON uc.id = sr.created_by
                LEFT JOIN users ua ON ua.id = sr.authorized_by
                WHERE sr.branch = @branch AND sr.status = 'pendiente'
                ORDER BY sr.created_at DESC, sr.id DESC;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                list.Add(MapHeader(r));
            return list;
        }

        public (bool success, long returnId, string returnNumber, string message) ProcessReturn(
            SupplierReturnDto dto,
            User createdBy,
            User authorizedBy)
        {
            if (dto.SupplierId <= 0)
                return (false, 0, "", "Seleccione un proveedor válido.");
            if (dto.Items == null || dto.Items.Count == 0)
                return (false, 0, "", "Agregue al menos un producto para devolver.");
            if (string.IsNullOrWhiteSpace(dto.Reason))
                return (false, 0, "", "Indique el motivo de la devolución.");

            EnsureTables();
            using var conn = DbConfig.GetConnection();
            using var trans = conn.BeginTransaction();

            try
            {
                decimal totalCost = 0m;

                // Verificar stock disponible por sucursal para cada ítem
                foreach (var item in dto.Items)
                {
                    if (item.Quantity <= 0)
                    {
                        trans.Rollback();
                        return (false, 0, "", $"Cantidad inválida para '{item.ProductName}'.");
                    }

                    int available = 0;
                    using (var cmdChk = new MySqlCommand(@"
                        SELECT COALESCE(bps.stock, p.stock) AS current_stock
                        FROM products p
                        LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                        WHERE p.id = @pid
                        FOR UPDATE;", conn, trans))
                    {
                        cmdChk.Parameters.AddWithValue("@branch", dto.Branch);
                        cmdChk.Parameters.AddWithValue("@pid", item.ProductId);
                        object? val = cmdChk.ExecuteScalar();
                        if (val == null || val == DBNull.Value)
                        {
                            trans.Rollback();
                            return (false, 0, "", $"No se encontró el producto '{item.ProductName}'.");
                        }
                        available = Convert.ToInt32(val);
                    }

                    if (available < item.Quantity)
                    {
                        trans.Rollback();
                        return (false, 0, "", $"Stock insuficiente para '{item.ProductName}' en {dto.Branch}. Disponible: {available}, Solicitado: {item.Quantity}.");
                    }

                    totalCost += Math.Round(item.Quantity * item.UnitCost, 2);
                }

                string returnNumber = $"DEV-{DateTime.Now:yyyyMMdd-HHmmss}";

                long returnId;
                using (var cmdHdr = new MySqlCommand(@"
                    INSERT INTO supplier_returns (
                        return_number, supplier_id, branch, reason, notes, total_cost, created_by, authorized_by, created_at
                    ) VALUES (
                        @rnum, @supId, @branch, @reason, @notes, @total, @cBy, @aBy, NOW()
                    );
                    SELECT LAST_INSERT_ID();", conn, trans))
                {
                    cmdHdr.Parameters.AddWithValue("@rnum", returnNumber);
                    cmdHdr.Parameters.AddWithValue("@supId", dto.SupplierId);
                    cmdHdr.Parameters.AddWithValue("@branch", dto.Branch);
                    cmdHdr.Parameters.AddWithValue("@reason", dto.Reason.Trim());
                    cmdHdr.Parameters.AddWithValue("@notes", dto.Notes?.Trim() ?? "");
                    cmdHdr.Parameters.AddWithValue("@total", Math.Round(totalCost, 2));
                    cmdHdr.Parameters.AddWithValue("@cBy", createdBy.Id);
                    cmdHdr.Parameters.AddWithValue("@aBy", authorizedBy.Id);
                    returnId = Convert.ToInt64(cmdHdr.ExecuteScalar());
                }

                foreach (var item in dto.Items)
                {
                    using (var cmdItem = new MySqlCommand(@"
                        INSERT INTO supplier_return_items (supplier_return_id, product_id, quantity, unit_cost, subtotal)
                        VALUES (@rid, @pid, @qty, @cost, @sub);", conn, trans))
                    {
                        cmdItem.Parameters.AddWithValue("@rid", returnId);
                        cmdItem.Parameters.AddWithValue("@pid", item.ProductId);
                        cmdItem.Parameters.AddWithValue("@qty", item.Quantity);
                        cmdItem.Parameters.AddWithValue("@cost", Math.Round(item.UnitCost, 2));
                        cmdItem.Parameters.AddWithValue("@sub", Math.Round(item.Quantity * item.UnitCost, 2));
                        cmdItem.ExecuteNonQuery();
                    }

                    // Asegurar fila en branch_product_stock y descontar sin ambigüedad
                    using (var cmdEnsureBStock = new MySqlCommand(@"
                        INSERT IGNORE INTO branch_product_stock (product_id, branch, stock, created_at, updated_at)
                        VALUES (@pid, @branch, @avail, NOW(), NOW());", conn, trans))
                    {
                        cmdEnsureBStock.Parameters.AddWithValue("@pid", item.ProductId);
                        cmdEnsureBStock.Parameters.AddWithValue("@branch", dto.Branch);
                        cmdEnsureBStock.Parameters.AddWithValue("@avail", item.AvailableStock);
                        cmdEnsureBStock.ExecuteNonQuery();
                    }

                    using (var cmdBStock = new MySqlCommand(@"
                        UPDATE branch_product_stock
                        SET stock = GREATEST(0, stock - @qty), updated_at = NOW()
                        WHERE product_id = @pid AND branch = @branch;", conn, trans))
                    {
                        cmdBStock.Parameters.AddWithValue("@pid", item.ProductId);
                        cmdBStock.Parameters.AddWithValue("@branch", dto.Branch);
                        cmdBStock.Parameters.AddWithValue("@qty", item.Quantity);
                        cmdBStock.ExecuteNonQuery();
                    }

                    // Descontar de products.stock
                    using (var cmdUpdProd = new MySqlCommand(@"
                        UPDATE products
                        SET stock = GREATEST(0, stock - @qty), updated_at = NOW()
                        WHERE id = @pid;", conn, trans))
                    {
                        cmdUpdProd.Parameters.AddWithValue("@qty", item.Quantity);
                        cmdUpdProd.Parameters.AddWithValue("@pid", item.ProductId);
                        cmdUpdProd.ExecuteNonQuery();
                    }

                    ProductBatchService.DeductFefo(
                        conn, trans, item.ProductId, dto.Branch, item.Quantity,
                        "DEVOLUCION_FEFO", "supplier_return", returnId,
                        createdBy.DisplayName,
                        $"Devolución a proveedor {returnNumber}");
                }

                trans.Commit();
                return (true, returnId, returnNumber, $"Devolución {returnNumber} registrada y descontada del inventario.");
            }
            catch (Exception ex)
            {
                try { trans.Rollback(); } catch { }
                return (false, 0, "", "Error al procesar devolución: " + ex.Message);
            }
        }

        public List<SupplierReturnDto> GetReturns(string branch, DateTime? dateFrom = null, DateTime? dateTo = null)
        {
            EnsureTables();
            var list = new List<SupplierReturnDto>();
            using var conn = DbConfig.GetConnection();

            string dateClause = (dateFrom.HasValue && dateTo.HasValue)
                ? " AND DATE(sr.created_at) BETWEEN @dFrom AND @dTo "
                : "";

            string sql = $@"
                SELECT sr.id, sr.return_number, sr.supplier_id, COALESCE(s.name, 'Proveedor') AS supplier_name,
                       sr.branch, sr.reason, COALESCE(sr.notes, '') AS notes, sr.status, sr.total_cost,
                       sr.created_by, COALESCE(uc.name, uc.username, '—') AS created_by_name,
                       sr.authorized_by, COALESCE(ua.name, ua.username, '—') AS authorized_by_name,
                       sr.created_at, sr.applied_at
                FROM supplier_returns sr
                LEFT JOIN suppliers s ON s.id = sr.supplier_id
                LEFT JOIN users uc ON uc.id = sr.created_by
                LEFT JOIN users ua ON ua.id = sr.authorized_by
                WHERE sr.branch = @branch {dateClause}
                ORDER BY sr.created_at DESC, sr.id DESC
                LIMIT 200;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            if (dateFrom.HasValue && dateTo.HasValue)
            {
                cmd.Parameters.AddWithValue("@dFrom", dateFrom.Value.Date);
                cmd.Parameters.AddWithValue("@dTo", dateTo.Value.Date);
            }

            using var r = cmd.ExecuteReader();
            while (r.Read())
                list.Add(MapHeader(r));
            return list;
        }

        private static SupplierReturnDto MapHeader(MySqlDataReader r) => new()
        {
            Id = r.GetInt64("id"),
            ReturnNumber = r.GetString("return_number"),
            SupplierId = r.GetInt64("supplier_id"),
            SupplierName = r.GetString("supplier_name"),
            Branch = r.GetString("branch"),
            Reason = r.GetString("reason"),
            Notes = r.GetString("notes"),
            Status = r.GetString("status"),
            TotalCost = r.GetDecimal("total_cost"),
            CreatedById = r.GetInt64("created_by"),
            CreatedByName = r.GetString("created_by_name"),
            AuthorizedById = r.IsDBNull(r.GetOrdinal("authorized_by")) ? null : r.GetInt64("authorized_by"),
            AuthorizedByName = r.GetString("authorized_by_name"),
            CreatedAt = r.GetDateTime("created_at"),
            AppliedAt = r.IsDBNull(r.GetOrdinal("applied_at")) ? null : r.GetDateTime("applied_at")
        };

        public SupplierReturnDto? GetReturnWithItems(long returnId)
        {
            EnsureTables();
            using var conn = DbConfig.GetConnection();

            SupplierReturnDto? dto = null;
            string sqlHdr = @"
                SELECT sr.id, sr.return_number, sr.supplier_id, COALESCE(s.name, 'Proveedor') AS supplier_name,
                       sr.branch, sr.reason, COALESCE(sr.notes, '') AS notes, sr.status, sr.total_cost,
                       sr.created_by, COALESCE(uc.name, uc.username, '—') AS created_by_name,
                       sr.authorized_by, COALESCE(ua.name, ua.username, '—') AS authorized_by_name,
                       sr.created_at, sr.applied_at
                FROM supplier_returns sr
                LEFT JOIN suppliers s ON s.id = sr.supplier_id
                LEFT JOIN users uc ON uc.id = sr.created_by
                LEFT JOIN users ua ON ua.id = sr.authorized_by
                WHERE sr.id = @id
                LIMIT 1;";

            using (var cmd = new MySqlCommand(sqlHdr, conn))
            {
                cmd.Parameters.AddWithValue("@id", returnId);
                using var r = cmd.ExecuteReader();
                if (r.Read())
                    dto = MapHeader(r);
            }

            if (dto == null) return null;

            string sqlItems = @"
                SELECT sri.product_id, COALESCE(p.barcode, '—') AS barcode,
                       COALESCE(p.name, CONCAT('Producto #', sri.product_id)) AS product_name,
                       COALESCE(bps.stock, p.stock, 0) AS current_stock,
                       sri.quantity, sri.unit_cost
                FROM supplier_return_items sri
                LEFT JOIN products p ON p.id = sri.product_id
                LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                WHERE sri.supplier_return_id = @id
                ORDER BY sri.id ASC;";

            using (var cmdI = new MySqlCommand(sqlItems, conn))
            {
                cmdI.Parameters.AddWithValue("@id", returnId);
                cmdI.Parameters.AddWithValue("@branch", dto.Branch);
                using var rI = cmdI.ExecuteReader();
                while (rI.Read())
                {
                    dto.Items.Add(new SupplierReturnItemDto
                    {
                        ProductId = rI.GetInt64("product_id"),
                        Barcode = rI.GetString("barcode"),
                        ProductName = rI.GetString("product_name"),
                        AvailableStock = Convert.ToInt32(rI["current_stock"]),
                        Quantity = rI.GetInt32("quantity"),
                        UnitCost = rI.GetDecimal("unit_cost")
                    });
                }
            }

            return dto;
        }
    }
}
