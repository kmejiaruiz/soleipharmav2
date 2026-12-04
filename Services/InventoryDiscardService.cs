using System;
using System.Collections.Generic;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class InventoryDiscardService
    {
        public void EnsureTables()
        {
            using var conn = DbConfig.GetConnection();
            EnsureTables(conn);
        }

        public static void EnsureTables(MySqlConnection conn)
        {
            using var cmd1 = new MySqlCommand(@"
                CREATE TABLE IF NOT EXISTS inventory_discards (
                    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                    discard_number VARCHAR(40) NOT NULL,
                    branch VARCHAR(120) NOT NULL,
                    notes VARCHAR(500) NULL,
                    status VARCHAR(20) NOT NULL DEFAULT 'pendiente',
                    total_cost DECIMAL(12,2) NOT NULL DEFAULT 0,
                    created_by BIGINT UNSIGNED NOT NULL,
                    authorized_by BIGINT UNSIGNED NULL,
                    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    applied_at DATETIME NULL,
                    INDEX idx_id_branch_date (branch, created_at)
                );", conn);
            cmd1.ExecuteNonQuery();

            using var cmd2 = new MySqlCommand(@"
                CREATE TABLE IF NOT EXISTS inventory_discard_items (
                    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                    inventory_discard_id BIGINT UNSIGNED NOT NULL,
                    product_id BIGINT UNSIGNED NOT NULL,
                    quantity INT NOT NULL,
                    unit_cost DECIMAL(12,2) NOT NULL,
                    subtotal DECIMAL(12,2) NOT NULL,
                    item_reason VARCHAR(255) NOT NULL,
                    INDEX idx_idi_discard (inventory_discard_id)
                );", conn);
            cmd2.ExecuteNonQuery();
        }

        public (bool success, long discardId, string discardNumber, string message) SaveDraftDiscard(
            InventoryDiscardDto dto,
            User createdBy,
            User authorizedSuperAdmin)
        {
            if (authorizedSuperAdmin.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) != true)
                return (false, 0, "", "Solo el usuario Superadmin está autorizado para descartes de inventario.");
            if (dto.Items == null || dto.Items.Count == 0)
                return (false, 0, "", "Agregue al menos un producto para guardar el descarte.");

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
                    if (string.IsNullOrWhiteSpace(item.ItemReason))
                    {
                        trans.Rollback();
                        return (false, 0, "", $"Debe indicar el motivo de descarte para '{item.ProductName}'.");
                    }
                    totalCost += Math.Round(item.Quantity * item.UnitCost, 2);
                }

                long discardId = dto.Id;
                string discardNumber = dto.DiscardNumber;

                if (discardId > 0)
                {
                    using var chk = new MySqlCommand("SELECT status, discard_number FROM inventory_discards WHERE id = @id FOR UPDATE;", conn, trans);
                    chk.Parameters.AddWithValue("@id", discardId);
                    using var r = chk.ExecuteReader();
                    if (!r.Read())
                    {
                        trans.Rollback();
                        return (false, 0, "", "No se encontró el descarte guardado.");
                    }
                    if (!r.GetString("status").Equals("pendiente", StringComparison.OrdinalIgnoreCase))
                    {
                        trans.Rollback();
                        return (false, 0, "", "Este descarte ya fue aplicado y no se puede modificar.");
                    }
                    discardNumber = r.GetString("discard_number");
                }

                if (discardId <= 0)
                {
                    discardNumber = $"DES-{DateTime.Now:yyyyMMdd-HHmmss}";
                    using var cmdHdr = new MySqlCommand(@"
                        INSERT INTO inventory_discards (
                            discard_number, branch, notes, status, total_cost, created_by, authorized_by, created_at
                        ) VALUES (
                            @dnum, @branch, @notes, 'pendiente', @total, @cBy, @aBy, NOW()
                        );
                        SELECT LAST_INSERT_ID();", conn, trans);
                    cmdHdr.Parameters.AddWithValue("@dnum", discardNumber);
                    cmdHdr.Parameters.AddWithValue("@branch", dto.Branch);
                    cmdHdr.Parameters.AddWithValue("@notes", dto.Notes?.Trim() ?? "");
                    cmdHdr.Parameters.AddWithValue("@total", Math.Round(totalCost, 2));
                    cmdHdr.Parameters.AddWithValue("@cBy", createdBy.Id);
                    cmdHdr.Parameters.AddWithValue("@aBy", authorizedSuperAdmin.Id);
                    discardId = Convert.ToInt64(cmdHdr.ExecuteScalar());
                }
                else
                {
                    using var cmdUpd = new MySqlCommand(@"
                        UPDATE inventory_discards
                        SET notes = @notes, total_cost = @total, authorized_by = @aBy
                        WHERE id = @id;", conn, trans);
                    cmdUpd.Parameters.AddWithValue("@notes", dto.Notes?.Trim() ?? "");
                    cmdUpd.Parameters.AddWithValue("@total", Math.Round(totalCost, 2));
                    cmdUpd.Parameters.AddWithValue("@aBy", authorizedSuperAdmin.Id);
                    cmdUpd.Parameters.AddWithValue("@id", discardId);
                    cmdUpd.ExecuteNonQuery();

                    using var cmdDel = new MySqlCommand("DELETE FROM inventory_discard_items WHERE inventory_discard_id = @did;", conn, trans);
                    cmdDel.Parameters.AddWithValue("@did", discardId);
                    cmdDel.ExecuteNonQuery();
                }

                foreach (var item in dto.Items)
                {
                    using var cmdItem = new MySqlCommand(@"
                        INSERT INTO inventory_discard_items (
                            inventory_discard_id, product_id, quantity, unit_cost, subtotal, item_reason
                        ) VALUES (@did, @pid, @qty, @cost, @sub, @reason);", conn, trans);
                    cmdItem.Parameters.AddWithValue("@did", discardId);
                    cmdItem.Parameters.AddWithValue("@pid", item.ProductId);
                    cmdItem.Parameters.AddWithValue("@qty", item.Quantity);
                    cmdItem.Parameters.AddWithValue("@cost", Math.Round(item.UnitCost, 2));
                    cmdItem.Parameters.AddWithValue("@sub", Math.Round(item.Quantity * item.UnitCost, 2));
                    cmdItem.Parameters.AddWithValue("@reason", item.ItemReason.Trim());
                    cmdItem.ExecuteNonQuery();
                }

                trans.Commit();
                return (true, discardId, discardNumber, $"Descarte {discardNumber} guardado en estado PENDIENTE. Puede aplicarlo ahora o recuperarlo después.");
            }
            catch (Exception ex)
            {
                try { trans.Rollback(); } catch { }
                return (false, 0, "", DbConfig.FormatError(ex, "Error al guardar descarte"));
            }
        }

        public (bool success, string message) ApplyDiscard(
            long discardId,
            User appliedBy,
            User authorizedSuperAdmin)
        {
            if (authorizedSuperAdmin.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) != true)
                return (false, "Solo el usuario Superadmin está autorizado para aplicar descartes.");
            if (discardId <= 0)
                return (false, "Debe guardar el descarte antes de aplicarlo.");

            EnsureTables();
            using var conn = DbConfig.GetConnection();
            using var trans = conn.BeginTransaction();

            try
            {
                string branch;
                string status;
                string discardNumber;
                using (var chk = new MySqlCommand("SELECT branch, status, discard_number FROM inventory_discards WHERE id = @id FOR UPDATE;", conn, trans))
                {
                    chk.Parameters.AddWithValue("@id", discardId);
                    using var r = chk.ExecuteReader();
                    if (!r.Read())
                    {
                        trans.Rollback();
                        return (false, "No se encontró el descarte.");
                    }
                    branch = r.GetString("branch");
                    status = r.GetString("status");
                    discardNumber = r.GetString("discard_number");
                }

                if (!status.Equals("pendiente", StringComparison.OrdinalIgnoreCase))
                {
                    trans.Rollback();
                    return (false, "Este descarte ya fue aplicado anteriormente.");
                }

                var items = new List<InventoryDiscardItemDto>();
                using (var cmdItems = new MySqlCommand(@"
                    SELECT idi.product_id, COALESCE(p.name, CONCAT('Producto #', idi.product_id)) AS product_name,
                           idi.quantity, idi.item_reason, COALESCE(bps.stock, p.stock, 0) AS current_stock
                    FROM inventory_discard_items idi
                    LEFT JOIN products p ON p.id = idi.product_id
                    LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                    WHERE idi.inventory_discard_id = @did;", conn, trans))
                {
                    cmdItems.Parameters.AddWithValue("@branch", branch);
                    cmdItems.Parameters.AddWithValue("@did", discardId);
                    using var rI = cmdItems.ExecuteReader();
                    while (rI.Read())
                    {
                        items.Add(new InventoryDiscardItemDto
                        {
                            ProductId = rI.GetInt64("product_id"),
                            ProductName = rI.GetString("product_name"),
                            Quantity = rI.GetInt32("quantity"),
                            ItemReason = rI.GetString("item_reason"),
                            AvailableStock = Convert.ToInt32(rI["current_stock"])
                        });
                    }
                }

                if (items.Count == 0)
                {
                    trans.Rollback();
                    return (false, "El descarte no tiene productos.");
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

                    using (var cmdLog = new MySqlCommand(@"
                        INSERT INTO inventory_log (product_id, admin_id, admin_name, branch, change_type, previous_stock, new_stock, description, created_at)
                        VALUES (@pid, @aid, @aname, @branch, 'stock_decrease', @prev, @new, @desc, NOW());", conn, trans))
                    {
                        cmdLog.Parameters.AddWithValue("@pid", item.ProductId);
                        cmdLog.Parameters.AddWithValue("@aid", authorizedSuperAdmin.Id);
                        cmdLog.Parameters.AddWithValue("@aname", authorizedSuperAdmin.Username);
                        cmdLog.Parameters.AddWithValue("@branch", branch);
                        cmdLog.Parameters.AddWithValue("@prev", item.AvailableStock);
                        cmdLog.Parameters.AddWithValue("@new", Math.Max(0, item.AvailableStock - item.Quantity));
                        cmdLog.Parameters.AddWithValue("@desc", $"Descarte {discardNumber} ({item.ItemReason}). Descontado: {item.Quantity} uds.");
                        cmdLog.ExecuteNonQuery();
                    }

                    ProductBatchService.DeductFefo(
                        conn, trans, item.ProductId, branch, item.Quantity,
                        "DESCARTE_FEFO", "inventory_discard", discardId,
                        authorizedSuperAdmin.DisplayName,
                        $"Descarte {discardNumber}: {item.ItemReason}");
                }

                using (var cmdApply = new MySqlCommand(@"
                    UPDATE inventory_discards
                    SET status = 'aplicado', authorized_by = @aBy, applied_at = NOW()
                    WHERE id = @id;", conn, trans))
                {
                    cmdApply.Parameters.AddWithValue("@aBy", authorizedSuperAdmin.Id);
                    cmdApply.Parameters.AddWithValue("@id", discardId);
                    cmdApply.ExecuteNonQuery();
                }

                trans.Commit();
                return (true, $"Descarte {discardNumber} aplicado y descontado del inventario.");
            }
            catch (Exception ex)
            {
                try { trans.Rollback(); } catch { }
                return (false, DbConfig.FormatError(ex, "Error al aplicar descarte"));
            }
        }

        public List<InventoryDiscardDto> GetPendingDiscards(string branch)
        {
            EnsureTables();
            var list = new List<InventoryDiscardDto>();
            using var conn = DbConfig.GetConnection();

            string sql = @"
                SELECT d.id, d.discard_number, d.branch, COALESCE(d.notes, '') AS notes, d.status, d.total_cost,
                       d.created_by, COALESCE(uc.name, uc.username, '—') AS created_by_name,
                       d.authorized_by, COALESCE(ua.name, ua.username, '—') AS authorized_by_name,
                       d.created_at, d.applied_at
                FROM inventory_discards d
                LEFT JOIN users uc ON uc.id = d.created_by
                LEFT JOIN users ua ON ua.id = d.authorized_by
                WHERE d.branch = @branch AND d.status = 'pendiente'
                ORDER BY d.created_at DESC, d.id DESC;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                list.Add(MapHeader(r));
            return list;
        }

        public List<InventoryDiscardDto> GetDiscards(string branch, DateTime? dateFrom = null, DateTime? dateTo = null)
        {
            EnsureTables();
            var list = new List<InventoryDiscardDto>();
            using var conn = DbConfig.GetConnection();

            string dateClause = (dateFrom.HasValue && dateTo.HasValue)
                ? " AND DATE(d.created_at) BETWEEN @dFrom AND @dTo "
                : "";

            string sql = $@"
                SELECT d.id, d.discard_number, d.branch, COALESCE(d.notes, '') AS notes, d.status, d.total_cost,
                       d.created_by, COALESCE(uc.name, uc.username, '—') AS created_by_name,
                       d.authorized_by, COALESCE(ua.name, ua.username, '—') AS authorized_by_name,
                       d.created_at, d.applied_at
                FROM inventory_discards d
                LEFT JOIN users uc ON uc.id = d.created_by
                LEFT JOIN users ua ON ua.id = d.authorized_by
                WHERE d.branch = @branch {dateClause}
                ORDER BY d.created_at DESC, d.id DESC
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

        public InventoryDiscardDto? GetDiscardWithItems(long discardId)
        {
            EnsureTables();
            using var conn = DbConfig.GetConnection();

            InventoryDiscardDto? dto = null;
            string sqlHdr = @"
                SELECT d.id, d.discard_number, d.branch, COALESCE(d.notes, '') AS notes, d.status, d.total_cost,
                       d.created_by, COALESCE(uc.name, uc.username, '—') AS created_by_name,
                       d.authorized_by, COALESCE(ua.name, ua.username, '—') AS authorized_by_name,
                       d.created_at, d.applied_at
                FROM inventory_discards d
                LEFT JOIN users uc ON uc.id = d.created_by
                LEFT JOIN users ua ON ua.id = d.authorized_by
                WHERE d.id = @id
                LIMIT 1;";

            using (var cmd = new MySqlCommand(sqlHdr, conn))
            {
                cmd.Parameters.AddWithValue("@id", discardId);
                using var r = cmd.ExecuteReader();
                if (r.Read())
                    dto = MapHeader(r);
            }

            if (dto == null) return null;

            string sqlItems = @"
                SELECT idi.product_id, COALESCE(p.barcode, '—') AS barcode,
                       COALESCE(p.name, CONCAT('Producto #', idi.product_id)) AS product_name,
                       COALESCE(bps.stock, p.stock, 0) AS current_stock,
                       idi.quantity, idi.unit_cost, idi.item_reason
                FROM inventory_discard_items idi
                LEFT JOIN products p ON p.id = idi.product_id
                LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                WHERE idi.inventory_discard_id = @id
                ORDER BY idi.id ASC;";

            using (var cmdI = new MySqlCommand(sqlItems, conn))
            {
                cmdI.Parameters.AddWithValue("@id", discardId);
                cmdI.Parameters.AddWithValue("@branch", dto.Branch);
                using var rI = cmdI.ExecuteReader();
                while (rI.Read())
                {
                    dto.Items.Add(new InventoryDiscardItemDto
                    {
                        ProductId = rI.GetInt64("product_id"),
                        Barcode = rI.GetString("barcode"),
                        ProductName = rI.GetString("product_name"),
                        AvailableStock = Convert.ToInt32(rI["current_stock"]),
                        Quantity = rI.GetInt32("quantity"),
                        UnitCost = rI.GetDecimal("unit_cost"),
                        ItemReason = rI.GetString("item_reason")
                    });
                }
            }

            return dto;
        }

        private static InventoryDiscardDto MapHeader(MySqlDataReader r) => new()
        {
            Id = r.GetInt64("id"),
            DiscardNumber = r.GetString("discard_number"),
            Branch = r.GetString("branch"),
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
    }
}
