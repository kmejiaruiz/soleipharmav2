using System;
using System.Collections.Generic;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class ProductBatchService
    {
        public static void EnsureTable(MySqlConnection conn, MySqlTransaction? trans = null)
        {
            using (var cmd = new MySqlCommand(@"
                CREATE TABLE IF NOT EXISTS product_batches (
                    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                    product_id BIGINT UNSIGNED NOT NULL,
                    branch VARCHAR(120) NOT NULL,
                    batch_number VARCHAR(80) NOT NULL,
                    expiration_date DATE NOT NULL,
                    quantity INT NOT NULL DEFAULT 0,
                    goods_entry_id BIGINT UNSIGNED NULL,
                    supplier_id BIGINT UNSIGNED NULL,
                    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    INDEX idx_pb_branch_exp (branch, expiration_date),
                    INDEX idx_pb_prod (product_id)
                );", conn, trans))
            {
                cmd.ExecuteNonQuery();
            }

            using (var cmdLog = new MySqlCommand(@"
                CREATE TABLE IF NOT EXISTS product_batch_logs (
                    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                    batch_id BIGINT UNSIGNED NOT NULL,
                    product_id BIGINT UNSIGNED NOT NULL,
                    branch VARCHAR(120) NOT NULL,
                    batch_number VARCHAR(80) NOT NULL,
                    movement_type VARCHAR(40) NOT NULL,
                    quantity_change INT NOT NULL,
                    previous_qty INT NOT NULL,
                    new_qty INT NOT NULL,
                    reference_type VARCHAR(40) NULL,
                    reference_id BIGINT UNSIGNED NULL,
                    performed_by VARCHAR(150) NOT NULL,
                    notes VARCHAR(500) NULL,
                    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    INDEX idx_pbl_branch_date (branch, created_at),
                    INDEX idx_pbl_prod (product_id)
                );", conn, trans))
            {
                cmdLog.ExecuteNonQuery();
            }
        }

        public static void RegisterBatch(
            MySqlConnection conn,
            MySqlTransaction? trans,
            long productId,
            string branch,
            string batchNumber,
            DateTime expirationDate,
            int quantity,
            long? goodsEntryId,
            long? supplierId)
        {
            if (quantity <= 0 || string.IsNullOrWhiteSpace(batchNumber)) return;
            EnsureTable(conn, trans);

            long batchId;
            using (var cmd = new MySqlCommand(@"
                INSERT INTO product_batches (
                    product_id, branch, batch_number, expiration_date, quantity, goods_entry_id, supplier_id, created_at
                ) VALUES (
                    @pid, @branch, @batch, @exp, @qty, @geId, @supId, NOW()
                );
                SELECT LAST_INSERT_ID();", conn, trans))
            {
                cmd.Parameters.AddWithValue("@pid", productId);
                cmd.Parameters.AddWithValue("@branch", branch);
                cmd.Parameters.AddWithValue("@batch", batchNumber.Trim());
                cmd.Parameters.AddWithValue("@exp", expirationDate.Date);
                cmd.Parameters.AddWithValue("@qty", quantity);
                cmd.Parameters.AddWithValue("@geId", goodsEntryId.HasValue && goodsEntryId.Value > 0 ? goodsEntryId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@supId", supplierId.HasValue && supplierId.Value > 0 ? supplierId.Value : DBNull.Value);
                batchId = Convert.ToInt64(cmd.ExecuteScalar());
            }

            InsertBatchLog(
                conn, trans, batchId, productId, branch, batchNumber.Trim(),
                "ENTRADA", quantity, 0, quantity,
                "goods_entry", goodsEntryId,
                AuthService.CurrentUser?.DisplayName ?? "Sistema",
                $"Ingreso de lote por Entrada de Mercadería (Vence {expirationDate:dd/MM/yyyy}).");
        }

        public static void DeductFefo(
            MySqlConnection conn,
            MySqlTransaction? trans,
            long productId,
            string branch,
            int qtyToDeduct,
            string movementType,
            string referenceType,
            long? referenceId,
            string performedBy,
            string notes)
        {
            if (qtyToDeduct <= 0) return;
            EnsureTable(conn, trans);

            var batches = new List<(long id, string batchNumber, DateTime exp, int qty)>();
            using (var cmdSel = new MySqlCommand(@"
                SELECT id, batch_number, expiration_date, quantity
                FROM product_batches
                WHERE product_id = @pid AND branch = @branch AND quantity > 0
                ORDER BY expiration_date ASC, id ASC
                FOR UPDATE;", conn, trans))
            {
                cmdSel.Parameters.AddWithValue("@pid", productId);
                cmdSel.Parameters.AddWithValue("@branch", branch);
                using var r = cmdSel.ExecuteReader();
                while (r.Read())
                {
                    batches.Add((
                        r.GetInt64("id"),
                        r.GetString("batch_number"),
                        r.GetDateTime("expiration_date"),
                        r.GetInt32("quantity")));
                }
            }

            int remaining = qtyToDeduct;
            foreach (var b in batches)
            {
                if (remaining <= 0) break;

                int take = Math.Min(remaining, b.qty);
                int newQty = b.qty - take;

                using (var cmdUpd = new MySqlCommand(
                    "UPDATE product_batches SET quantity = @nq WHERE id = @id;", conn, trans))
                {
                    cmdUpd.Parameters.AddWithValue("@nq", newQty);
                    cmdUpd.Parameters.AddWithValue("@id", b.id);
                    cmdUpd.ExecuteNonQuery();
                }

                InsertBatchLog(
                    conn, trans, b.id, productId, branch, b.batchNumber,
                    movementType, -take, b.qty, newQty,
                    referenceType, referenceId,
                    string.IsNullOrWhiteSpace(performedBy) ? "Sistema FEFO" : performedBy,
                    $"{notes} (Vence {b.exp:dd/MM/yyyy})");

                remaining -= take;
            }
        }

        public int ReconcileSalesFefo(string branch, string performedBy)
        {
            int reconciledMovements = 0;
            using var conn = DbConfig.GetConnection();
            EnsureTable(conn);

            // Detectar productos donde la suma de lotes activos supera el stock real de la sucursal
            var toReconcile = new List<(long productId, int batchSum, int actualStock)>();
            string sql = @"
                SELECT pb.product_id,
                       SUM(pb.quantity) AS batch_sum,
                       COALESCE(bps.stock, p.stock, 0) AS actual_stock
                FROM product_batches pb
                INNER JOIN products p ON p.id = pb.product_id
                LEFT JOIN branch_product_stock bps ON bps.product_id = pb.product_id AND bps.branch = pb.branch
                WHERE pb.branch = @branch AND pb.quantity > 0
                GROUP BY pb.product_id, bps.stock, p.stock
                HAVING SUM(pb.quantity) > COALESCE(bps.stock, p.stock, 0);";

            using (var cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@branch", branch);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    toReconcile.Add((
                        r.GetInt64("product_id"),
                        Convert.ToInt32(r["batch_sum"]),
                        Math.Max(0, Convert.ToInt32(r["actual_stock"]))));
                }
            }

            if (toReconcile.Count == 0) return 0;

            using var trans = conn.BeginTransaction();
            try
            {
                foreach (var item in toReconcile)
                {
                    int diff = item.batchSum - item.actualStock;
                    if (diff <= 0) continue;

                    DeductFefo(
                        conn, trans, item.productId, branch, diff,
                        "VENTA_FEFO", "pos_reconcile", null,
                        string.IsNullOrWhiteSpace(performedBy) ? "Sistema FEFO" : performedBy,
                        $"Descuento FEFO automático por salidas/ventas en piso de venta (Stock actual: {item.actualStock})");
                    reconciledMovements++;
                }
                trans.Commit();
            }
            catch
            {
                try { trans.Rollback(); } catch { }
            }

            return reconciledMovements;
        }

        private static void InsertBatchLog(
            MySqlConnection conn,
            MySqlTransaction? trans,
            long batchId,
            long productId,
            string branch,
            string batchNumber,
            string movementType,
            int quantityChange,
            int previousQty,
            int newQty,
            string? referenceType,
            long? referenceId,
            string performedBy,
            string notes)
        {
            using var cmd = new MySqlCommand(@"
                INSERT INTO product_batch_logs (
                    batch_id, product_id, branch, batch_number, movement_type,
                    quantity_change, previous_qty, new_qty,
                    reference_type, reference_id, performed_by, notes, created_at
                ) VALUES (
                    @bid, @pid, @branch, @batch, @mtype,
                    @qchg, @pqty, @nqty,
                    @rtype, @rid, @pby, @notes, NOW()
                );", conn, trans);
            cmd.Parameters.AddWithValue("@bid", batchId);
            cmd.Parameters.AddWithValue("@pid", productId);
            cmd.Parameters.AddWithValue("@branch", branch);
            cmd.Parameters.AddWithValue("@batch", batchNumber);
            cmd.Parameters.AddWithValue("@mtype", movementType);
            cmd.Parameters.AddWithValue("@qchg", quantityChange);
            cmd.Parameters.AddWithValue("@pqty", previousQty);
            cmd.Parameters.AddWithValue("@nqty", newQty);
            cmd.Parameters.AddWithValue("@rtype", string.IsNullOrWhiteSpace(referenceType) ? DBNull.Value : referenceType);
            cmd.Parameters.AddWithValue("@rid", referenceId.HasValue && referenceId.Value > 0 ? referenceId.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@pby", performedBy);
            cmd.Parameters.AddWithValue("@notes", notes);
            cmd.ExecuteNonQuery();
        }

        public List<ProductBatchDto> GetBatches(string branch, string filterMode = "all", int expiringDays = 90, string search = "")
        {
            var list = new List<ProductBatchDto>();
            using var conn = DbConfig.GetConnection();
            EnsureTable(conn);

            string whereFilter = filterMode switch
            {
                "expired" => " AND pb.expiration_date < CURDATE() ",
                "expiring" => $" AND pb.expiration_date >= CURDATE() AND pb.expiration_date <= DATE_ADD(CURDATE(), INTERVAL {Math.Max(1, expiringDays)} DAY) ",
                _ => ""
            };

            string searchClause = string.IsNullOrWhiteSpace(search)
                ? ""
                : " AND (p.name LIKE @q OR p.barcode LIKE @q OR pb.batch_number LIKE @q) ";

            string sql = $@"
                SELECT pb.id, pb.product_id, COALESCE(p.barcode, '—') AS barcode,
                       COALESCE(p.name, CONCAT('Producto #', pb.product_id)) AS product_name,
                       pb.branch, pb.batch_number, pb.expiration_date, pb.quantity,
                       pb.goods_entry_id, pb.supplier_id,
                       COALESCE(s.name, '—') AS supplier_name,
                       COALESCE(p.cost, 0) AS unit_cost,
                       pb.created_at
                FROM product_batches pb
                LEFT JOIN products p ON p.id = pb.product_id
                LEFT JOIN suppliers s ON s.id = pb.supplier_id
                WHERE pb.branch = @branch AND pb.quantity > 0 {whereFilter} {searchClause}
                ORDER BY pb.expiration_date ASC, pb.id DESC
                LIMIT 300;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            if (!string.IsNullOrWhiteSpace(search))
                cmd.Parameters.AddWithValue("@q", $"%{search.Trim()}%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new ProductBatchDto
                {
                    Id = r.GetInt64("id"),
                    ProductId = r.GetInt64("product_id"),
                    Barcode = r.GetString("barcode"),
                    ProductName = r.GetString("product_name"),
                    Branch = r.GetString("branch"),
                    BatchNumber = r.GetString("batch_number"),
                    ExpirationDate = r.GetDateTime("expiration_date"),
                    Quantity = r.GetInt32("quantity"),
                    GoodsEntryId = r.IsDBNull(r.GetOrdinal("goods_entry_id")) ? null : r.GetInt64("goods_entry_id"),
                    SupplierId = r.IsDBNull(r.GetOrdinal("supplier_id")) ? null : r.GetInt64("supplier_id"),
                    SupplierName = r.GetString("supplier_name"),
                    UnitCost = r.GetDecimal("unit_cost"),
                    CreatedAt = r.GetDateTime("created_at")
                });
            }

            return list;
        }

        public List<BatchAuditLogDto> GetBatchAuditLogs(string branch, DateTime dateFrom, DateTime dateTo, string search = "")
        {
            var list = new List<BatchAuditLogDto>();
            using var conn = DbConfig.GetConnection();
            EnsureTable(conn);

            string searchClause = string.IsNullOrWhiteSpace(search)
                ? ""
                : " AND (p.name LIKE @q OR p.barcode LIKE @q OR pbl.batch_number LIKE @q OR pbl.notes LIKE @q) ";

            string sql = $@"
                SELECT pbl.id, pbl.batch_id, pbl.product_id,
                       COALESCE(p.barcode, '—') AS barcode,
                       COALESCE(p.name, CONCAT('Producto #', pbl.product_id)) AS product_name,
                       pbl.branch, pbl.batch_number, pbl.movement_type,
                       pbl.quantity_change, pbl.previous_qty, pbl.new_qty,
                       COALESCE(pbl.reference_type, '') AS reference_type,
                       pbl.reference_id, pbl.performed_by,
                       COALESCE(pbl.notes, '') AS notes, pbl.created_at
                FROM product_batch_logs pbl
                LEFT JOIN products p ON p.id = pbl.product_id
                WHERE pbl.branch = @branch
                  AND DATE(pbl.created_at) BETWEEN @dFrom AND @dTo
                  {searchClause}
                ORDER BY pbl.created_at DESC, pbl.id DESC
                LIMIT 500;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            cmd.Parameters.AddWithValue("@dFrom", dateFrom.Date);
            cmd.Parameters.AddWithValue("@dTo", dateTo.Date);
            if (!string.IsNullOrWhiteSpace(search))
                cmd.Parameters.AddWithValue("@q", $"%{search.Trim()}%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new BatchAuditLogDto
                {
                    Id = r.GetInt64("id"),
                    BatchId = r.GetInt64("batch_id"),
                    ProductId = r.GetInt64("product_id"),
                    Barcode = r.GetString("barcode"),
                    ProductName = r.GetString("product_name"),
                    Branch = r.GetString("branch"),
                    BatchNumber = r.GetString("batch_number"),
                    MovementType = r.GetString("movement_type"),
                    QuantityChange = r.GetInt32("quantity_change"),
                    PreviousQty = r.GetInt32("previous_qty"),
                    NewQty = r.GetInt32("new_qty"),
                    ReferenceType = r.GetString("reference_type"),
                    ReferenceId = r.IsDBNull(r.GetOrdinal("reference_id")) ? null : r.GetInt64("reference_id"),
                    PerformedBy = r.GetString("performed_by"),
                    Notes = r.GetString("notes"),
                    CreatedAt = r.GetDateTime("created_at")
                });
            }

            return list;
        }
    }
}
