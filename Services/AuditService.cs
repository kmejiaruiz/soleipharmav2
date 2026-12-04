using System;
using System.Collections.Generic;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class AuditService
    {
        private static void EnsureGoodsEntryKardexBackfill(MySqlConnection conn)
        {
            try
            {
                // 1. Corregir change_type vacío ('') y eliminar posibles duplicados previos de entradas
                using (var cmdFixEnum = new MySqlCommand(@"
                    UPDATE inventory_log
                    SET change_type = 'stock_increase'
                    WHERE change_type = '' AND description LIKE 'Entrada de Mercadería%';", conn))
                {
                    cmdFixEnum.ExecuteNonQuery();
                }

                string dedupSql = @"
                    DELETE il1 FROM inventory_log il1
                    INNER JOIN inventory_log il2
                      ON il1.product_id = il2.product_id
                     AND COALESCE(il1.branch, '') = COALESCE(il2.branch, '')
                     AND il1.description = il2.description
                     AND il1.id > il2.id
                    WHERE il1.description LIKE 'Entrada de Mercadería%';";
                using (var cmdDedup = new MySqlCommand(dedupSql, conn))
                {
                    cmdDedup.ExecuteNonQuery();
                }

                // 2. Sincronizar al Kardex entradas históricas sin multiplicar filas (1 por gei.id)
                string sql = @"
                    INSERT INTO inventory_log (
                        product_id, admin_id, admin_name, branch, change_type,
                        previous_stock, new_stock, description, created_at
                    )
                    SELECT gei.product_id,
                           COALESCE(ge.received_by, ge.created_by, 1),
                           COALESCE(u.username, 'admin'),
                           ge.branch,
                           'stock_increase',
                           0,
                           LEAST(gei.quantity_received, COALESCE(SUM(poi.quantity), gei.quantity_received)),
                           CONCAT('Entrada de Mercadería #', ge.id, ' (Factura: ', COALESCE(ge.invoice_number, '—'), ', Pedido #', COALESCE(ge.order_id, 0), '). Ingresado: ', LEAST(gei.quantity_received, COALESCE(SUM(poi.quantity), gei.quantity_received)), ' uds.'),
                           ge.created_at
                    FROM goods_entry_items gei
                    INNER JOIN goods_entries ge ON ge.id = gei.goods_entry_id
                    LEFT JOIN users u ON u.id = COALESCE(ge.received_by, ge.created_by)
                    LEFT JOIN product_order_items poi ON poi.order_id = ge.order_id AND poi.product_id = gei.product_id
                    WHERE gei.quantity_received > 0
                      AND NOT EXISTS (
                          SELECT 1 FROM inventory_log il
                          WHERE il.product_id = gei.product_id
                            AND il.description LIKE CONCAT('Entrada de Mercadería #', ge.id, ' (%')
                      )
                    GROUP BY gei.id, gei.product_id, ge.received_by, ge.created_by, u.username, ge.branch, ge.id, ge.invoice_number, ge.order_id, gei.quantity_received, ge.created_at;";
                using var cmd = new MySqlCommand(sql, conn);
                cmd.ExecuteNonQuery();
            }
            catch
            {
                // Ignorar si alguna tabla aún no existe
            }
        }

        public List<InventoryLogDto> GetKardex(string branch, string search, DateTime dateFrom, DateTime dateTo)
        {
            var list = new List<InventoryLogDto>();
            using var conn = DbConfig.GetConnection();
            EnsureGoodsEntryKardexBackfill(conn);

            string searchClause = string.IsNullOrWhiteSpace(search)
                ? ""
                : " AND (p.name LIKE @q OR p.barcode LIKE @q OR il.description LIKE @q) ";

            string sql = $@"
                SELECT il.id, il.product_id, COALESCE(p.barcode, '—') AS barcode,
                       COALESCE(p.name, CONCAT('Producto #', il.product_id)) AS product_name,
                       COALESCE(il.branch, @branch) AS branch,
                       COALESCE(il.admin_name, 'Sistema') AS admin_name,
                       il.change_type, il.previous_stock, il.new_stock,
                       COALESCE(il.description, '') AS description, il.created_at
                FROM inventory_log il
                LEFT JOIN products p ON p.id = il.product_id
                WHERE (il.branch = @branch OR il.branch IS NULL)
                  AND DATE(il.created_at) BETWEEN @dFrom AND @dTo
                  {searchClause}
                ORDER BY il.created_at DESC, il.id DESC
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
                list.Add(new InventoryLogDto
                {
                    Id = r.GetInt64("id"),
                    ProductId = r.GetInt64("product_id"),
                    Barcode = r.GetString("barcode"),
                    ProductName = r.GetString("product_name"),
                    Branch = r.GetString("branch"),
                    AdminName = r.GetString("admin_name"),
                    ChangeType = r.GetString("change_type"),
                    PreviousStock = r.GetInt32("previous_stock"),
                    NewStock = r.GetInt32("new_stock"),
                    Description = r.GetString("description"),
                    CreatedAt = r.GetDateTime("created_at")
                });
            }
            return list;
        }

        public List<GoodsEntrySummaryDto> GetGoodsEntriesSummary(string branch, string search, DateTime dateFrom, DateTime dateTo)
        {
            var list = new List<GoodsEntrySummaryDto>();
            using var conn = DbConfig.GetConnection();

            string searchClause = string.IsNullOrWhiteSpace(search)
                ? ""
                : " AND (COALESCE(s.name, '') LIKE @q OR COALESCE(ge.invoice_number, '') LIKE @q OR CAST(ge.id AS CHAR) = @exact OR CAST(COALESCE(ge.order_id, 0) AS CHAR) = @exact) ";

            string sql = $@"
                SELECT ge.id, COALESCE(ge.order_id, 0) AS order_id,
                       COALESCE(ge.invoice_number, '—') AS invoice_number,
                       COALESCE(s.name, 'N/A') AS supplier_name,
                       ge.branch,
                       COALESCE(ge.system_subtotal, 0) AS system_subtotal,
                       COALESCE(ge.system_tax, 0) AS system_tax,
                       COALESCE(ge.system_total, 0) AS system_total,
                       COALESCE(u.username, 'N/A') AS admin_name,
                       ge.created_at
                FROM goods_entries ge
                LEFT JOIN suppliers s ON s.id = ge.supplier_id
                LEFT JOIN users u ON u.id = COALESCE(ge.received_by, ge.created_by)
                WHERE ge.branch = @branch
                  AND DATE(ge.created_at) BETWEEN @dFrom AND @dTo
                  {searchClause}
                ORDER BY ge.created_at DESC, ge.id DESC
                LIMIT 500;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            cmd.Parameters.AddWithValue("@dFrom", dateFrom.Date);
            cmd.Parameters.AddWithValue("@dTo", dateTo.Date);
            if (!string.IsNullOrWhiteSpace(search))
            {
                string trimmed = search.Trim().TrimStart('#');
                cmd.Parameters.AddWithValue("@q", $"%{trimmed}%");
                cmd.Parameters.AddWithValue("@exact", trimmed);
            }

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new GoodsEntrySummaryDto
                {
                    EntryId = r.GetInt64("id"),
                    OrderId = r.GetInt64("order_id"),
                    InvoiceNumber = r.GetString("invoice_number"),
                    SupplierName = r.GetString("supplier_name"),
                    Branch = r.GetString("branch"),
                    SystemSubtotal = r.GetDecimal("system_subtotal"),
                    SystemTax = r.GetDecimal("system_tax"),
                    SystemTotal = r.GetDecimal("system_total"),
                    AdminName = r.GetString("admin_name"),
                    CreatedAt = r.GetDateTime("created_at")
                });
            }

            return list;
        }

        public List<InventoryLogDto> GetGoodsEntryKardex(string branch, string search, DateTime dateFrom, DateTime dateTo)
        {
            var list = new List<InventoryLogDto>();
            using var conn = DbConfig.GetConnection();
            EnsureGoodsEntryKardexBackfill(conn);

            string searchClause = string.IsNullOrWhiteSpace(search)
                ? ""
                : " AND (p.name LIKE @q OR p.barcode LIKE @q OR il.description LIKE @q) ";

            string sql = $@"
                SELECT il.id, il.product_id, COALESCE(p.barcode, '—') AS barcode,
                       COALESCE(p.name, CONCAT('Producto #', il.product_id)) AS product_name,
                       COALESCE(il.branch, @branch) AS branch,
                       COALESCE(il.admin_name, 'Sistema') AS admin_name,
                       il.change_type, il.previous_stock, il.new_stock,
                       COALESCE(il.description, '') AS description, il.created_at
                FROM inventory_log il
                LEFT JOIN products p ON p.id = il.product_id
                WHERE (il.branch = @branch OR il.branch IS NULL)
                  AND il.description LIKE 'Entrada de Mercadería%'
                  AND DATE(il.created_at) BETWEEN @dFrom AND @dTo
                  {searchClause}
                ORDER BY il.created_at DESC, il.id DESC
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
                list.Add(new InventoryLogDto
                {
                    Id = r.GetInt64("id"),
                    ProductId = r.GetInt64("product_id"),
                    Barcode = r.GetString("barcode"),
                    ProductName = r.GetString("product_name"),
                    Branch = r.GetString("branch"),
                    AdminName = r.GetString("admin_name"),
                    ChangeType = r.GetString("change_type"),
                    PreviousStock = r.GetInt32("previous_stock"),
                    NewStock = r.GetInt32("new_stock"),
                    Description = r.GetString("description"),
                    CreatedAt = r.GetDateTime("created_at")
                });
            }
            return list;
        }

        public List<PriceChangeLogDto> GetPriceChangeLogs(string branch, DateTime dateFrom, DateTime dateTo)
        {
            var list = new List<PriceChangeLogDto>();
            using var conn = DbConfig.GetConnection();

            using (var chk = new MySqlCommand(@"
                SELECT COUNT(*) FROM information_schema.TABLES
                WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'price_change_logs';", conn))
            {
                if (Convert.ToInt64(chk.ExecuteScalar()) == 0)
                    return list;
            }

            string sql = @"
                SELECT pcl.id, pcl.product_id, COALESCE(p.barcode, '—') AS barcode,
                       COALESCE(p.name, CONCAT('Producto #', pcl.product_id)) AS product_name,
                       pcl.branch, pcl.old_cost, pcl.new_cost, pcl.old_price, pcl.new_price,
                       COALESCE(u.name, u.username, 'Superadmin') AS changed_by_name,
                       pcl.created_at
                FROM price_change_logs pcl
                LEFT JOIN products p ON p.id = pcl.product_id
                LEFT JOIN users u ON u.id = pcl.changed_by
                WHERE (@branch = '' OR pcl.branch = @branch)
                  AND DATE(pcl.created_at) BETWEEN @dFrom AND @dTo
                ORDER BY pcl.created_at DESC, pcl.id DESC
                LIMIT 300;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch ?? "");
            cmd.Parameters.AddWithValue("@dFrom", dateFrom.Date);
            cmd.Parameters.AddWithValue("@dTo", dateTo.Date);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new PriceChangeLogDto
                {
                    Id = r.GetInt64("id"),
                    ProductId = r.GetInt64("product_id"),
                    Barcode = r.GetString("barcode"),
                    ProductName = r.GetString("product_name"),
                    Branch = r.GetString("branch"),
                    OldCost = r.GetDecimal("old_cost"),
                    NewCost = r.GetDecimal("new_cost"),
                    OldPrice = r.GetDecimal("old_price"),
                    NewPrice = r.GetDecimal("new_price"),
                    ChangedByName = r.GetString("changed_by_name"),
                    CreatedAt = r.GetDateTime("created_at")
                });
            }
            return list;
        }

        public List<ActiveSessionDto> GetSessions(bool onlyActive = true)
        {
            var list = new List<ActiveSessionDto>();
            using var conn = DbConfig.GetConnection();

            using (var chk = new MySqlCommand(@"
                SELECT COUNT(*) FROM information_schema.TABLES
                WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'app_user_sessions';", conn))
            {
                if (Convert.ToInt64(chk.ExecuteScalar()) == 0)
                    return list;
            }

            string where = onlyActive ? " WHERE s.is_active = 1 " : "";
            string sql = $@"
                SELECT s.id, s.user_id, s.username, COALESCE(u.name, s.username) AS display_name,
                       COALESCE(u.role, '—') AS role, COALESCE(u.branch, '—') AS branch,
                       s.machine_name, s.process_id, s.is_active,
                       s.logged_in_at, s.logged_out_at, s.last_seen_at
                FROM app_user_sessions s
                LEFT JOIN users u ON u.id = s.user_id
                {where}
                ORDER BY s.is_active DESC, s.logged_in_at DESC
                LIMIT 200;";

            using var cmd = new MySqlCommand(sql, conn);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new ActiveSessionDto
                {
                    Id = r.GetInt64("id"),
                    UserId = r.GetInt64("user_id"),
                    Username = r.GetString("username"),
                    DisplayName = r.GetString("display_name"),
                    Role = r.GetString("role"),
                    Branch = r.GetString("branch"),
                    MachineName = r.GetString("machine_name"),
                    ProcessId = r.GetInt32("process_id"),
                    IsActive = r.GetBoolean("is_active"),
                    LoggedInAt = r.GetDateTime("logged_in_at"),
                    LoggedOutAt = r.IsDBNull(r.GetOrdinal("logged_out_at")) ? null : r.GetDateTime("logged_out_at"),
                    LastSeenAt = r.GetDateTime("last_seen_at")
                });
            }
            return list;
        }

        public (bool success, string message) ForceCloseSession(long sessionId)
        {
            try
            {
                using var conn = DbConfig.GetConnection();
                using var cmd = new MySqlCommand(@"
                    UPDATE app_user_sessions
                    SET is_active = 0, logged_out_at = NOW()
                    WHERE id = @id AND is_active = 1;", conn);
                cmd.Parameters.AddWithValue("@id", sessionId);
                int rows = cmd.ExecuteNonQuery();
                return rows > 0
                    ? (true, "Sesión cerrada remotamente. El usuario ya puede volver a iniciar sesión.")
                    : (false, "La sesión ya estaba cerrada.");
            }
            catch (Exception ex)
            {
                return (false, DbConfig.FormatError(ex, "Error al cerrar sesión"));
            }
        }

        public List<InventoryValuationDto> GetInventoryValuation(string branch, string search = "")
        {
            var list = new List<InventoryValuationDto>();
            using var conn = DbConfig.GetConnection();

            string searchClause = string.IsNullOrWhiteSpace(search)
                ? ""
                : " AND (p.name LIKE @q OR p.barcode LIKE @q) ";

            string sql = $@"
                SELECT p.id, COALESCE(p.barcode, '—') AS barcode, p.name,
                       COALESCE(bps.stock, p.stock) AS current_stock,
                       p.cost, p.price
                FROM products p
                LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                WHERE p.available = 1
                  AND (p.branch = @branch OR (p.branch IS NULL AND NOT EXISTS (
                        SELECT 1 FROM products p2 WHERE p2.name = p.name AND p2.branch = @branch
                  )))
                  {searchClause}
                ORDER BY p.name ASC;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            if (!string.IsNullOrWhiteSpace(search))
                cmd.Parameters.AddWithValue("@q", $"%{search.Trim()}%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new InventoryValuationDto
                {
                    ProductId = r.GetInt64("id"),
                    Barcode = r.GetString("barcode"),
                    ProductName = r.GetString("name"),
                    Branch = branch,
                    Stock = r.GetInt32("current_stock"),
                    UnitCost = r.GetDecimal("cost"),
                    UnitPrice = r.GetDecimal("price")
                });
            }
            return list;
        }
    }
}
