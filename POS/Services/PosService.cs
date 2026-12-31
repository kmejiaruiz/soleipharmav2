using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaPOS.Services
{
    public class PosCartItem
    {
        public long ProductId { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public int AvailableStock { get; set; }
        public int Quantity { get; set; } = 1;
        public decimal UnitPrice { get; set; }
        public decimal DiscountPercent { get; set; } = 0m;
        public decimal TaxPercent { get; set; } = 15m;
        public decimal GrossLineTotal => Math.Round(Quantity * UnitPrice, 2);
        public decimal DiscountAmount => Math.Round(GrossLineTotal * (DiscountPercent / 100m), 2);
        public decimal LineTotal => Math.Round(GrossLineTotal - DiscountAmount, 2);
        public decimal EffectiveUnitPrice => Quantity > 0 ? Math.Round(LineTotal / Quantity, 2) : UnitPrice;
        public decimal LineTax => TaxPercent > 0
            ? Math.Round(LineTotal - (LineTotal / (1m + (TaxPercent / 100m))), 2)
            : 0m;
        public decimal LineSubtotal => LineTotal - LineTax;
    }

    public class PosSuspendedSaleDto
    {
        public long Id { get; set; }
        public string Branch { get; set; } = string.Empty;
        public string CashierName { get; set; } = string.Empty;
        public string ReferenceNote { get; set; } = string.Empty;
        public decimal Total { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<PosCartItem> Items { get; set; } = new();
    }

    public class PosOrderSummaryDto
    {
        public long OrderId { get; set; }
        public DateTime CreatedAt { get; set; }
        public string Branch { get; set; } = string.Empty;
        public string CashierName { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = string.Empty;
        public decimal CashAmount { get; set; }
        public decimal CardAmount { get; set; }
        public decimal AmountPaid { get; set; }
        public decimal ChangeGiven { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal Total { get; set; }
        public string Status { get; set; } = string.Empty;
        public int ItemsCount { get; set; }
    }

    public class PosOrderItemDto
    {
        public long ProductId { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public int ReturnedQuantity { get; set; }
        public int RemainingQuantity => Math.Max(0, Quantity - ReturnedQuantity);
        public decimal UnitPrice { get; set; }
        public decimal TaxPercent { get; set; } = 15m;
        public decimal LineTotal => Math.Round(Quantity * UnitPrice, 2);
        public bool SelectedForReturn { get; set; } = true;
        public int ReturnQuantity { get; set; }
    }

    public class PosService
    {
        public const decimal MinimumOpeningAmount = 1000.00m;

        public CashSessionDto? GetOpenSessionForBranch(string branch)
        {
            using var conn = DbConfig.GetConnection();
            CashService.EnsureOrderSplitColumns(conn);

            using var cmd = new MySqlCommand(@"
                SELECT cs.id, COALESCE(cs.branch, '') AS branch,
                       cs.opened_by, COALESCE(uo.username, '') AS opener_user,
                       COALESCE(NULLIF(TRIM(uo.name), ''), uo.username, '') AS opener_name,
                       cs.opening_amount, cs.status, cs.opened_at
                FROM cash_sessions cs
                LEFT JOIN users uo ON uo.id = cs.opened_by
                WHERE cs.status = 'open'
                  AND (cs.branch = @branch OR (cs.branch IS NULL AND @branch = 'Principal'))
                ORDER BY cs.opened_at DESC
                LIMIT 1;", conn);
            cmd.Parameters.AddWithValue("@branch", branch);

            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;

            return new CashSessionDto
            {
                Id = r.GetInt64("id"),
                Branch = r.GetString("branch"),
                OpenedById = r.GetInt64("opened_by"),
                OpenedByUsername = r.GetString("opener_user"),
                OpenedByName = r.GetString("opener_name"),
                OpeningAmount = r.GetDecimal("opening_amount"),
                Status = r.GetString("status"),
                OpenedAt = r.GetDateTime("opened_at")
            };
        }

        public (bool success, long sessionId, string message) OpenSession(long userId, string branch, decimal openingAmount)
        {
            if (openingAmount < MinimumOpeningAmount)
                return (false, 0, $"El monto mínimo de apertura de caja es {DbConfig.CurrencySymbol} {MinimumOpeningAmount:N2}.");

            try
            {
                using var conn = DbConfig.GetConnection();
                CashService.EnsureOrderSplitColumns(conn);

                var existing = GetOpenSessionForBranch(branch);
                if (existing != null)
                {
                    if (existing.OpenedById == userId)
                        return (true, existing.Id, "Sesión de caja reanudada.");
                    return (false, 0, $"Ya existe una caja abierta en {branch} con el usuario '{existing.OpenedByName}' ({existing.OpenedByUsername}).");
                }

                using var cmd = new MySqlCommand(@"
                    INSERT INTO cash_sessions (opened_by, branch, opening_amount, status, opened_at)
                    VALUES (@uid, @branch, @amt, 'open', NOW());
                    SELECT LAST_INSERT_ID();", conn);
                cmd.Parameters.AddWithValue("@uid", userId);
                cmd.Parameters.AddWithValue("@branch", branch);
                cmd.Parameters.AddWithValue("@amt", Math.Round(openingAmount, 2));
                long id = Convert.ToInt64(cmd.ExecuteScalar());
                return (true, id, $"Caja #CS-{id:D4} abierta con {DbConfig.CurrencySymbol} {openingAmount:N2}.");
            }
            catch (Exception ex)
            {
                return (false, 0, DbConfig.FormatError(ex, "Error al abrir caja"));
            }
        }

        public (bool success, long orderId, string message) CompleteSale(
            long sessionId,
            long cashierUserId,
            string cashierName,
            string branch,
            string paymentMethod,
            decimal cashAmount,
            decimal cardAmount,
            List<PosCartItem> items,
            decimal amountPaid = 0m,
            decimal changeGiven = 0m,
            long? discountAuthorizedBy = null)
        {
            if (items == null || items.Count == 0)
                return (false, 0, "No hay productos en el carrito.");

            decimal total = 0m;
            decimal totalDiscount = 0m;
            foreach (var it in items)
            {
                if (it.Quantity <= 0)
                    return (false, 0, $"Cantidad inválida para '{it.ProductName}'.");
                total += it.LineTotal;
                totalDiscount += it.DiscountAmount;
            }
            total = Math.Round(total, 2);
            totalDiscount = Math.Round(totalDiscount, 2);

            try
            {
                using var conn = DbConfig.GetConnection();
                CashService.EnsureOrderSplitColumns(conn);
                using var tx = conn.BeginTransaction();

                // 1. Verificar que la sesión siga abierta
                using (var chkSess = new MySqlCommand("SELECT status FROM cash_sessions WHERE id = @sid FOR UPDATE;", conn, tx))
                {
                    chkSess.Parameters.AddWithValue("@sid", sessionId);
                    object? st = chkSess.ExecuteScalar();
                    if (st == null || !string.Equals(st.ToString(), "open", StringComparison.OrdinalIgnoreCase))
                    {
                        tx.Rollback();
                        return (false, 0, "La caja ya no está abierta.");
                    }
                }

                // 2. Verificar stock en vivo y descontar por producto
                foreach (var it in items)
                {
                    int currentStock = 0;
                    using (var cmdStk = new MySqlCommand(@"
                        SELECT COALESCE(bps.stock, IF(p.branch IS NULL, 0, p.stock), 0) AS stk
                        FROM products p
                        LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                        WHERE p.id = @pid
                        LIMIT 1 FOR UPDATE;", conn, tx))
                    {
                        cmdStk.Parameters.AddWithValue("@branch", branch);
                        cmdStk.Parameters.AddWithValue("@pid", it.ProductId);
                        object? sv = cmdStk.ExecuteScalar();
                        currentStock = (sv == null || sv == DBNull.Value) ? 0 : Convert.ToInt32(sv);
                    }

                    if (currentStock < it.Quantity)
                    {
                        tx.Rollback();
                        return (false, 0, $"Stock insuficiente para '{it.ProductName}'. Disponible: {currentStock}, solicitado: {it.Quantity}.");
                    }
                }

                // 3. Registrar venta en orders
                long orderId;
                decimal paidToSave = amountPaid > 0m ? Math.Round(amountPaid, 2) : total;
                using (var cmdOrd = new MySqlCommand(@"
                    INSERT INTO orders (user_id, cash_session_id, branch, payment_method, cash_amount, card_amount, amount_paid, change_given, discount_amount, discount_authorized_by, total, status, created_at)
                    VALUES (@uid, @sid, @branch, @pm, @cashAmt, @cardAmt, @paid, @chg, @disc, @discAuth, @total, 'completado', NOW());
                    SELECT LAST_INSERT_ID();", conn, tx))
                {
                    cmdOrd.Parameters.AddWithValue("@uid", cashierUserId);
                    cmdOrd.Parameters.AddWithValue("@sid", sessionId);
                    cmdOrd.Parameters.AddWithValue("@branch", branch);
                    cmdOrd.Parameters.AddWithValue("@pm", paymentMethod);
                    cmdOrd.Parameters.AddWithValue("@cashAmt", Math.Round(cashAmount, 2));
                    cmdOrd.Parameters.AddWithValue("@cardAmt", Math.Round(cardAmount, 2));
                    cmdOrd.Parameters.AddWithValue("@paid", paidToSave);
                    cmdOrd.Parameters.AddWithValue("@chg", Math.Round(Math.Max(0m, changeGiven), 2));
                    cmdOrd.Parameters.AddWithValue("@disc", totalDiscount);
                    cmdOrd.Parameters.AddWithValue("@discAuth", discountAuthorizedBy.HasValue ? discountAuthorizedBy.Value : DBNull.Value);
                    cmdOrd.Parameters.AddWithValue("@total", total);
                    orderId = Convert.ToInt64(cmdOrd.ExecuteScalar());
                }

                // 4. Registrar ítems, descontar stock y registrar en inventory_log
                foreach (var it in items)
                {
                    using (var cmdIt = new MySqlCommand(@"
                        INSERT INTO order_items (order_id, product_id, quantity, price)
                        VALUES (@oid, @pid, @qty, @price);", conn, tx))
                    {
                        cmdIt.Parameters.AddWithValue("@oid", orderId);
                        cmdIt.Parameters.AddWithValue("@pid", it.ProductId);
                        cmdIt.Parameters.AddWithValue("@qty", it.Quantity);
                        cmdIt.Parameters.AddWithValue("@price", it.EffectiveUnitPrice);
                        cmdIt.ExecuteNonQuery();
                    }

                    int prevStock = 0;
                    using (var cmdPrev = new MySqlCommand(@"
                        SELECT COALESCE(bps.stock, IF(p.branch IS NULL, 0, p.stock), 0)
                        FROM products p
                        LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                        WHERE p.id = @pid LIMIT 1;", conn, tx))
                    {
                        cmdPrev.Parameters.AddWithValue("@branch", branch);
                        cmdPrev.Parameters.AddWithValue("@pid", it.ProductId);
                        object? pv = cmdPrev.ExecuteScalar();
                        if (pv != null && pv != DBNull.Value) prevStock = Convert.ToInt32(pv);
                    }

                    using (var cmdUpdP = new MySqlCommand(
                        "UPDATE products SET stock = GREATEST(0, stock - @qty), updated_at = NOW() WHERE id = @pid;", conn, tx))
                    {
                        cmdUpdP.Parameters.AddWithValue("@qty", it.Quantity);
                        cmdUpdP.Parameters.AddWithValue("@pid", it.ProductId);
                        cmdUpdP.ExecuteNonQuery();
                    }

                    using (var cmdBps = new MySqlCommand(@"
                        INSERT INTO branch_product_stock (product_id, branch, stock, created_at, updated_at)
                        VALUES (@pid, @branch, GREATEST(0, @newStk), NOW(), NOW())
                        ON DUPLICATE KEY UPDATE stock = GREATEST(0, stock - @qty), updated_at = NOW();", conn, tx))
                    {
                        cmdBps.Parameters.AddWithValue("@pid", it.ProductId);
                        cmdBps.Parameters.AddWithValue("@branch", branch);
                        cmdBps.Parameters.AddWithValue("@qty", it.Quantity);
                        cmdBps.Parameters.AddWithValue("@newStk", Math.Max(0, prevStock - it.Quantity));
                        cmdBps.ExecuteNonQuery();
                    }

                    using (var cmdKdx = new MySqlCommand(@"
                        INSERT INTO inventory_log (
                            product_id, admin_id, admin_name, branch, change_type,
                            previous_stock, new_stock, description, created_at
                        ) VALUES (
                            @pid, @aid, @aname, @branch, 'sale',
                            @prev, @new, @desc, NOW()
                        );", conn, tx))
                    {
                        cmdKdx.Parameters.AddWithValue("@pid", it.ProductId);
                        cmdKdx.Parameters.AddWithValue("@aid", cashierUserId);
                        cmdKdx.Parameters.AddWithValue("@aname", cashierName);
                        cmdKdx.Parameters.AddWithValue("@branch", branch);
                        cmdKdx.Parameters.AddWithValue("@prev", prevStock);
                        cmdKdx.Parameters.AddWithValue("@new", Math.Max(0, prevStock - it.Quantity));
                        cmdKdx.Parameters.AddWithValue("@desc", $"Venta POS #{orderId} (Caja #CS-{sessionId:D4}, {paymentMethod}). Salida: {it.Quantity} uds.");
                        cmdKdx.ExecuteNonQuery();
                    }
                }

                tx.Commit();
                return (true, orderId, $"Venta #{orderId} registrada correctamente.");
            }
            catch (Exception ex)
            {
                return (false, 0, DbConfig.FormatError(ex, "Error al procesar venta POS"));
            }
        }

        public (bool success, string message) SendSessionToPendingClose(long sessionId, User authorizedAdmin)
        {
            try
            {
                using var conn = DbConfig.GetConnection();
                CashService.EnsureOrderSplitColumns(conn);

                using var cmd = new MySqlCommand(@"
                    UPDATE cash_sessions
                    SET status = 'por_cerrar', pos_closed_by = @uid, pos_closed_at = NOW()
                    WHERE id = @id AND status = 'open';", conn);
                cmd.Parameters.AddWithValue("@uid", authorizedAdmin.Id);
                cmd.Parameters.AddWithValue("@id", sessionId);
                int rows = cmd.ExecuteNonQuery();
                if (rows == 0)
                    return (false, "No se encontró una caja abierta activa para enviar a cierre.");

                return (true, $"Caja #CS-{sessionId:D4} enviada a Trastienda en estado 'POR CERRAR'.\n\nEl arqueo de efectivo y cierre definitivo debe completarse en Trastienda.");
            }
            catch (Exception ex)
            {
                return (false, DbConfig.FormatError(ex, "Error al cerrar caja en POS"));
            }
        }

        public Product? FindPosProductByBarcode(string barcode, string branch)
        {
            if (string.IsNullOrWhiteSpace(barcode)) return null;

            using var conn = DbConfig.GetConnection();
            using var cmd = new MySqlCommand(@"
                SELECT p.id, p.name, p.description, p.price, p.cost, p.tax_percent,
                       COALESCE(bps.stock, IF(p.branch IS NULL, 0, p.stock)) AS current_stock,
                       p.barcode, p.branch, p.supplier_id, COALESCE(s.name, 'Sin Proveedor') AS supplier_name,
                       p.category, p.brand, COALESCE(p.purchase_unit, 'Unidad') AS purchase_unit,
                       COALESCE(p.conversion_factor, 1) AS conversion_factor, p.available
                FROM products p
                LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                LEFT JOIN suppliers s ON s.id = p.supplier_id
                WHERE p.available = 1
                  AND (p.branch = @branch OR bps.id IS NOT NULL)
                  AND p.barcode = @barcode
                ORDER BY (CASE WHEN p.branch = @branch THEN 0 ELSE 1 END) ASC, current_stock DESC
                LIMIT 1;", conn);

            cmd.Parameters.AddWithValue("@branch", branch);
            cmd.Parameters.AddWithValue("@barcode", barcode.Trim());

            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;

            return MapPosProduct(r);
        }

        public List<Product> SearchPosProducts(string query, string branch)
        {
            var list = new List<Product>();
            string trimmed = (query ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(trimmed)) return list;

            bool wildcardAll = trimmed == "%%%%%";
            if (!wildcardAll && trimmed.Replace("%", "").Length == 0)
                return list;

            using var conn = DbConfig.GetConnection();
            string searchFilter = wildcardAll
                ? ""
                : " AND (p.barcode = @query OR p.name LIKE @likeQuery ESCAPE '!' OR p.category LIKE @likeQuery ESCAPE '!' OR p.brand LIKE @likeQuery ESCAPE '!') ";
            string limitClause = wildcardAll ? "" : " LIMIT 60 ";

            string sql = $@"
                SELECT p.id, p.name, p.description, p.price, p.cost, p.tax_percent,
                       COALESCE(bps.stock, IF(p.branch IS NULL, 0, p.stock)) AS current_stock,
                       p.barcode, p.branch, p.supplier_id, COALESCE(s.name, 'Sin Proveedor') AS supplier_name,
                       p.category, p.brand, COALESCE(p.purchase_unit, 'Unidad') AS purchase_unit,
                       COALESCE(p.conversion_factor, 1) AS conversion_factor, p.available
                FROM products p
                LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                LEFT JOIN suppliers s ON s.id = p.supplier_id
                WHERE p.available = 1
                  AND (p.branch = @branch OR bps.id IS NOT NULL)
                  {searchFilter}
                ORDER BY current_stock DESC, p.name ASC
                {limitClause};";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            if (!wildcardAll)
            {
                string escaped = trimmed.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_");
                cmd.Parameters.AddWithValue("@query", trimmed);
                cmd.Parameters.AddWithValue("@likeQuery", $"%{escaped}%");
            }

            using var r = cmd.ExecuteReader();
            while (r.Read())
                list.Add(MapPosProduct(r));
            return list;
        }

        private static Product MapPosProduct(MySqlDataReader r)
        {
            return new Product
            {
                Id = r.GetInt64("id"),
                Name = r.GetString("name"),
                Description = r.IsDBNull(r.GetOrdinal("description")) ? null : r.GetString("description"),
                Price = r.GetDecimal("price"),
                Cost = r.GetDecimal("cost"),
                TaxPercent = r.GetDecimal("tax_percent"),
                Stock = r.GetInt32("current_stock"),
                Barcode = r.IsDBNull(r.GetOrdinal("barcode")) ? null : r.GetString("barcode"),
                Branch = r.IsDBNull(r.GetOrdinal("branch")) ? null : r.GetString("branch"),
                SupplierId = r.IsDBNull(r.GetOrdinal("supplier_id")) ? null : r.GetInt64("supplier_id"),
                SupplierName = r.GetString("supplier_name"),
                Category = r.IsDBNull(r.GetOrdinal("category")) ? null : r.GetString("category"),
                Brand = r.IsDBNull(r.GetOrdinal("brand")) ? null : r.GetString("brand"),
                PurchaseUnit = r.GetString("purchase_unit"),
                ConversionFactor = r.GetInt32("conversion_factor"),
                Available = r.GetBoolean("available")
            };
        }

        public static void EnsureReturnTables(MySqlConnection conn)
        {
            using var c1 = new MySqlCommand(@"
                CREATE TABLE IF NOT EXISTS pos_returns (
                    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                    order_id BIGINT UNSIGNED NOT NULL,
                    branch VARCHAR(120) NOT NULL,
                    session_id BIGINT UNSIGNED NULL,
                    processed_by BIGINT UNSIGNED NULL,
                    authorized_by BIGINT UNSIGNED NULL,
                    total_returned DECIMAL(12,2) NOT NULL DEFAULT 0,
                    notes VARCHAR(500) NULL,
                    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    INDEX idx_pr_order (order_id),
                    INDEX idx_pr_branch (branch)
                );", conn);
            c1.ExecuteNonQuery();

            using var c2 = new MySqlCommand(@"
                CREATE TABLE IF NOT EXISTS pos_return_items (
                    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                    return_id BIGINT UNSIGNED NOT NULL,
                    order_id BIGINT UNSIGNED NOT NULL,
                    product_id BIGINT UNSIGNED NOT NULL,
                    quantity INT NOT NULL DEFAULT 1,
                    unit_price DECIMAL(12,2) NOT NULL DEFAULT 0,
                    line_total DECIMAL(12,2) NOT NULL DEFAULT 0,
                    INDEX idx_pri_order_prod (order_id, product_id)
                );", conn);
            c2.ExecuteNonQuery();
        }

        public List<PosOrderSummaryDto> GetBranchOrders(string branch, string? search = null, DateTime? fromDate = null, DateTime? toDate = null)
        {
            var list = new List<PosOrderSummaryDto>();
            using var conn = DbConfig.GetConnection();
            CashService.EnsureOrderSplitColumns(conn);

            string where = " WHERE (o.branch = @branch OR (o.branch IS NULL AND @branch = 'Principal')) ";
            if (fromDate.HasValue)
                where += " AND DATE(o.created_at) >= @dFrom ";
            if (toDate.HasValue)
                where += " AND DATE(o.created_at) <= @dTo ";
            if (!string.IsNullOrWhiteSpace(search))
                where += " AND (CAST(o.id AS CHAR) LIKE @q OR COALESCE(NULLIF(TRIM(u.name), ''), u.username, '') LIKE @q) ";

            string sql = $@"
                SELECT o.id, o.created_at, COALESCE(o.branch, @branch) AS branch,
                       COALESCE(NULLIF(TRIM(u.name), ''), u.username, 'Cajero') AS cashier_name,
                       COALESCE(o.payment_method, 'efectivo') AS payment_method,
                       COALESCE(o.cash_amount, 0) AS cash_amount,
                       COALESCE(o.card_amount, 0) AS card_amount,
                       COALESCE(o.amount_paid, o.total) AS amount_paid,
                       COALESCE(o.change_given, 0) AS change_given,
                       COALESCE(o.discount_amount, 0) AS discount_amount,
                       o.total, COALESCE(o.status, 'completado') AS status,
                       (SELECT COUNT(*) FROM order_items oi WHERE oi.order_id = o.id) AS items_count
                FROM orders o
                LEFT JOIN users u ON u.id = o.user_id
                {where}
                ORDER BY o.created_at DESC, o.id DESC
                LIMIT 150;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            if (fromDate.HasValue)
                cmd.Parameters.AddWithValue("@dFrom", fromDate.Value.Date.ToString("yyyy-MM-dd"));
            if (toDate.HasValue)
                cmd.Parameters.AddWithValue("@dTo", toDate.Value.Date.ToString("yyyy-MM-dd"));
            if (!string.IsNullOrWhiteSpace(search))
                cmd.Parameters.AddWithValue("@q", $"%{search.Trim()}%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new PosOrderSummaryDto
                {
                    OrderId = r.GetInt64("id"),
                    CreatedAt = r.GetDateTime("created_at"),
                    Branch = r.GetString("branch"),
                    CashierName = r.GetString("cashier_name"),
                    PaymentMethod = r.GetString("payment_method"),
                    CashAmount = r.GetDecimal("cash_amount"),
                    CardAmount = r.GetDecimal("card_amount"),
                    AmountPaid = r.GetDecimal("amount_paid"),
                    ChangeGiven = r.GetDecimal("change_given"),
                    DiscountAmount = r.GetDecimal("discount_amount"),
                    Total = r.GetDecimal("total"),
                    Status = r.GetString("status"),
                    ItemsCount = r.GetInt32("items_count")
                });
            }
            return list;
        }

        public (PosOrderSummaryDto? order, List<PosOrderItemDto> items) GetOrderDetails(long orderId)
        {
            using var conn = DbConfig.GetConnection();
            CashService.EnsureOrderSplitColumns(conn);
            EnsureReturnTables(conn);

            PosOrderSummaryDto? order = null;
            using (var cmdOrd = new MySqlCommand(@"
                SELECT o.id, o.created_at, COALESCE(o.branch, 'Principal') AS branch,
                       COALESCE(NULLIF(TRIM(u.name), ''), u.username, 'Cajero') AS cashier_name,
                       COALESCE(o.payment_method, 'efectivo') AS payment_method,
                       COALESCE(o.cash_amount, 0) AS cash_amount,
                       COALESCE(o.card_amount, 0) AS card_amount,
                       COALESCE(o.amount_paid, o.total) AS amount_paid,
                       COALESCE(o.change_given, 0) AS change_given,
                       COALESCE(o.discount_amount, 0) AS discount_amount,
                       o.total, COALESCE(o.status, 'completado') AS status,
                       (SELECT COUNT(*) FROM order_items oi WHERE oi.order_id = o.id) AS items_count
                FROM orders o
                LEFT JOIN users u ON u.id = o.user_id
                WHERE o.id = @oid
                LIMIT 1;", conn))
            {
                cmdOrd.Parameters.AddWithValue("@oid", orderId);
                using var r = cmdOrd.ExecuteReader();
                if (r.Read())
                {
                    order = new PosOrderSummaryDto
                    {
                        OrderId = r.GetInt64("id"),
                        CreatedAt = r.GetDateTime("created_at"),
                        Branch = r.GetString("branch"),
                        CashierName = r.GetString("cashier_name"),
                        PaymentMethod = r.GetString("payment_method"),
                        CashAmount = r.GetDecimal("cash_amount"),
                        CardAmount = r.GetDecimal("card_amount"),
                        AmountPaid = r.GetDecimal("amount_paid"),
                        ChangeGiven = r.GetDecimal("change_given"),
                        DiscountAmount = r.GetDecimal("discount_amount"),
                        Total = r.GetDecimal("total"),
                        Status = r.GetString("status"),
                        ItemsCount = r.GetInt32("items_count")
                    };
                }
            }

            var items = new List<PosOrderItemDto>();
            if (order == null) return (null, items);

            using (var cmdIt = new MySqlCommand(@"
                SELECT oi.product_id, COALESCE(p.barcode, '') AS barcode,
                       COALESCE(p.name, CONCAT('Producto #', oi.product_id)) AS product_name,
                       oi.quantity, oi.price, COALESCE(p.tax_percent, 15) AS tax_percent,
                       COALESCE((SELECT SUM(pri.quantity) FROM pos_return_items pri WHERE pri.order_id = oi.order_id AND pri.product_id = oi.product_id), 0) AS returned_qty
                FROM order_items oi
                LEFT JOIN products p ON p.id = oi.product_id
                WHERE oi.order_id = @oid
                ORDER BY oi.id ASC;", conn))
            {
                cmdIt.Parameters.AddWithValue("@oid", orderId);
                using var ri = cmdIt.ExecuteReader();
                while (ri.Read())
                {
                    int qty = ri.GetInt32("quantity");
                    int retQty = ri.GetInt32("returned_qty");
                    int rem = Math.Max(0, qty - retQty);
                    items.Add(new PosOrderItemDto
                    {
                        ProductId = ri.GetInt64("product_id"),
                        Barcode = ri.GetString("barcode"),
                        ProductName = ri.GetString("product_name"),
                        Quantity = qty,
                        ReturnedQuantity = retQty,
                        UnitPrice = ri.GetDecimal("price"),
                        TaxPercent = ri.GetDecimal("tax_percent"),
                        SelectedForReturn = rem > 0,
                        ReturnQuantity = rem
                    });
                }
            }

            return (order, items);
        }

        public (bool success, long returnId, string message) ProcessReturn(
            long orderId,
            long sessionId,
            long cashierUserId,
            User authorizedAdmin,
            string branch,
            List<PosCartItem> itemsToReturn)
        {
            if (itemsToReturn == null || itemsToReturn.Count == 0)
                return (false, 0, "No hay artículos cargados para devolver.");

            try
            {
                using var conn = DbConfig.GetConnection();
                EnsureReturnTables(conn);
                using var tx = conn.BeginTransaction();

                string currentStatus = string.Empty;
                using (var chkOrd = new MySqlCommand("SELECT COALESCE(status, '') FROM orders WHERE id = @oid FOR UPDATE;", conn, tx))
                {
                    chkOrd.Parameters.AddWithValue("@oid", orderId);
                    object? st = chkOrd.ExecuteScalar();
                    if (st == null || st == DBNull.Value)
                    {
                        tx.Rollback();
                        return (false, 0, $"No se encontró la factura #{orderId}.");
                    }
                    currentStatus = st.ToString() ?? string.Empty;
                }

                if (currentStatus.Equals("anulada", StringComparison.OrdinalIgnoreCase))
                {
                    tx.Rollback();
                    return (false, 0, $"La factura #{orderId} ya se encuentra anulada en su totalidad.");
                }

                decimal totalReturned = 0m;
                foreach (var it in itemsToReturn)
                {
                    if (it.Quantity <= 0)
                    {
                        tx.Rollback();
                        return (false, 0, $"Cantidad inválida a devolver para '{it.ProductName}'.");
                    }

                    int orderedQty = 0;
                    int alreadyReturned = 0;
                    using (var chkQty = new MySqlCommand(@"
                        SELECT COALESCE(SUM(oi.quantity), 0) AS ord_qty,
                               COALESCE((SELECT SUM(pri.quantity) FROM pos_return_items pri WHERE pri.order_id = @oid AND pri.product_id = @pid), 0) AS ret_qty
                        FROM order_items oi
                        WHERE oi.order_id = @oid AND oi.product_id = @pid;", conn, tx))
                    {
                        chkQty.Parameters.AddWithValue("@oid", orderId);
                        chkQty.Parameters.AddWithValue("@pid", it.ProductId);
                        using var rq = chkQty.ExecuteReader();
                        if (rq.Read())
                        {
                            orderedQty = rq.GetInt32("ord_qty");
                            alreadyReturned = rq.GetInt32("ret_qty");
                        }
                    }

                    int maxRem = orderedQty - alreadyReturned;
                    if (it.Quantity > maxRem)
                    {
                        tx.Rollback();
                        return (false, 0, $"La cantidad a devolver de '{it.ProductName}' ({it.Quantity}) supera lo pendiente ({maxRem}).");
                    }

                    totalReturned += Math.Round(it.Quantity * it.UnitPrice, 2);
                }

                long returnId;
                using (var cmdRet = new MySqlCommand(@"
                    INSERT INTO pos_returns (order_id, branch, session_id, processed_by, authorized_by, total_returned, notes, created_at)
                    VALUES (@oid, @branch, @sid, @uid, @aid, @tot, @notes, NOW());
                    SELECT LAST_INSERT_ID();", conn, tx))
                {
                    cmdRet.Parameters.AddWithValue("@oid", orderId);
                    cmdRet.Parameters.AddWithValue("@branch", branch);
                    cmdRet.Parameters.AddWithValue("@sid", sessionId);
                    cmdRet.Parameters.AddWithValue("@uid", cashierUserId);
                    cmdRet.Parameters.AddWithValue("@aid", authorizedAdmin.Id);
                    cmdRet.Parameters.AddWithValue("@tot", Math.Round(totalReturned, 2));
                    cmdRet.Parameters.AddWithValue("@notes", $"Comprobante de devolución POS de Factura #{orderId}");
                    returnId = Convert.ToInt64(cmdRet.ExecuteScalar());
                }

                foreach (var it in itemsToReturn)
                {
                    using (var cmdRi = new MySqlCommand(@"
                        INSERT INTO pos_return_items (return_id, order_id, product_id, quantity, unit_price, line_total)
                        VALUES (@rid, @oid, @pid, @qty, @price, @sub);", conn, tx))
                    {
                        cmdRi.Parameters.AddWithValue("@rid", returnId);
                        cmdRi.Parameters.AddWithValue("@oid", orderId);
                        cmdRi.Parameters.AddWithValue("@pid", it.ProductId);
                        cmdRi.Parameters.AddWithValue("@qty", it.Quantity);
                        cmdRi.Parameters.AddWithValue("@price", Math.Round(it.UnitPrice, 2));
                        cmdRi.Parameters.AddWithValue("@sub", Math.Round(it.Quantity * it.UnitPrice, 2));
                        cmdRi.ExecuteNonQuery();
                    }

                    int prevStock = 0;
                    using (var cmdPrev = new MySqlCommand(@"
                        SELECT COALESCE(bps.stock, IF(p.branch IS NULL, 0, p.stock), 0)
                        FROM products p
                        LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                        WHERE p.id = @pid LIMIT 1 FOR UPDATE;", conn, tx))
                    {
                        cmdPrev.Parameters.AddWithValue("@branch", branch);
                        cmdPrev.Parameters.AddWithValue("@pid", it.ProductId);
                        object? pv = cmdPrev.ExecuteScalar();
                        if (pv != null && pv != DBNull.Value) prevStock = Convert.ToInt32(pv);
                    }

                    int newStock = prevStock + it.Quantity;

                    using (var cmdUpdP = new MySqlCommand(
                        "UPDATE products SET stock = stock + @qty, updated_at = NOW() WHERE id = @pid;", conn, tx))
                    {
                        cmdUpdP.Parameters.AddWithValue("@qty", it.Quantity);
                        cmdUpdP.Parameters.AddWithValue("@pid", it.ProductId);
                        cmdUpdP.ExecuteNonQuery();
                    }

                    using (var cmdBps = new MySqlCommand(@"
                        INSERT INTO branch_product_stock (product_id, branch, stock, created_at, updated_at)
                        VALUES (@pid, @branch, @newStk, NOW(), NOW())
                        ON DUPLICATE KEY UPDATE stock = stock + @qty, updated_at = NOW();", conn, tx))
                    {
                        cmdBps.Parameters.AddWithValue("@pid", it.ProductId);
                        cmdBps.Parameters.AddWithValue("@branch", branch);
                        cmdBps.Parameters.AddWithValue("@qty", it.Quantity);
                        cmdBps.Parameters.AddWithValue("@newStk", newStock);
                        cmdBps.ExecuteNonQuery();
                    }

                    using (var cmdKdx = new MySqlCommand(@"
                        INSERT INTO inventory_log (
                            product_id, admin_id, admin_name, branch, change_type,
                            previous_stock, new_stock, description, created_at
                        ) VALUES (
                            @pid, @aid, @aname, @branch, 'restock',
                            @prev, @new, @desc, NOW()
                        );", conn, tx))
                    {
                        cmdKdx.Parameters.AddWithValue("@pid", it.ProductId);
                        cmdKdx.Parameters.AddWithValue("@aid", authorizedAdmin.Id);
                        cmdKdx.Parameters.AddWithValue("@aname", authorizedAdmin.DisplayName);
                        cmdKdx.Parameters.AddWithValue("@branch", branch);
                        cmdKdx.Parameters.AddWithValue("@prev", prevStock);
                        cmdKdx.Parameters.AddWithValue("@new", newStock);
                        cmdKdx.Parameters.AddWithValue("@desc", $"Devolución POS #{returnId} (Factura #{orderId}, Caja #CS-{sessionId:D4}). Reingreso: +{it.Quantity} uds.");
                        cmdKdx.ExecuteNonQuery();
                    }
                }

                // Determinar si la factura quedó totalmente anulada o con devolución parcial
                int remainingTotal = 0;
                using (var cmdRem = new MySqlCommand(@"
                    SELECT COALESCE(SUM(oi.quantity), 0) - COALESCE((SELECT SUM(pri.quantity) FROM pos_return_items pri WHERE pri.order_id = @oid), 0)
                    FROM order_items oi
                    WHERE oi.order_id = @oid;", conn, tx))
                {
                    cmdRem.Parameters.AddWithValue("@oid", orderId);
                    object? rv = cmdRem.ExecuteScalar();
                    remainingTotal = (rv == null || rv == DBNull.Value) ? 0 : Convert.ToInt32(rv);
                }

                string newOrderStatus = remainingTotal <= 0 ? "anulada" : "devolucion_parcial";
                using (var cmdUpdOrd = new MySqlCommand(
                    "UPDATE orders SET status = @st, updated_at = NOW() WHERE id = @oid;", conn, tx))
                {
                    cmdUpdOrd.Parameters.AddWithValue("@st", newOrderStatus);
                    cmdUpdOrd.Parameters.AddWithValue("@oid", orderId);
                    cmdUpdOrd.ExecuteNonQuery();
                }

                tx.Commit();
                return (true, returnId, $"Devolución #{returnId} procesada correctamente.");
            }
            catch (Exception ex)
            {
                return (false, 0, DbConfig.FormatError(ex, "Error al procesar devolución POS"));
            }
        }

        public List<(string Branch, int Stock)> GetProductStockAcrossBranches(long productId)
        {
            var list = new List<(string Branch, int Stock)>();
            using var conn = DbConfig.GetConnection();
            using var cmd = new MySqlCommand(@"
                SELECT branch, stock
                FROM branch_product_stock
                WHERE product_id = @pid
                ORDER BY stock DESC, branch ASC;", conn);
            cmd.Parameters.AddWithValue("@pid", productId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add((r.GetString("branch"), r.GetInt32("stock")));
            }
            return list;
        }

        public static void EnsureSuspendedSalesTable(MySqlConnection conn)
        {
            using var cmd = new MySqlCommand(@"
                CREATE TABLE IF NOT EXISTS pos_suspended_sales (
                    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                    branch VARCHAR(120) NOT NULL,
                    session_id BIGINT UNSIGNED NULL,
                    cashier_id BIGINT UNSIGNED NULL,
                    cashier_name VARCHAR(150) NOT NULL,
                    reference_note VARCHAR(250) NOT NULL,
                    items_json LONGTEXT NOT NULL,
                    total DECIMAL(12,2) NOT NULL DEFAULT 0,
                    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    INDEX idx_pss_branch (branch)
                );", conn);
            cmd.ExecuteNonQuery();
        }

        public (bool success, long suspendedId, string message) SuspendSale(
            long sessionId,
            long cashierId,
            string cashierName,
            string branch,
            string referenceNote,
            List<PosCartItem> items)
        {
            if (items == null || items.Count == 0)
                return (false, 0, "No hay productos para poner en espera.");

            try
            {
                using var conn = DbConfig.GetConnection();
                EnsureSuspendedSalesTable(conn);

                decimal total = Math.Round(items.Sum(x => x.LineTotal), 2);
                string json = JsonSerializer.Serialize(items);
                string note = string.IsNullOrWhiteSpace(referenceNote) ? "Cliente en espera" : referenceNote.Trim();

                using var cmd = new MySqlCommand(@"
                    INSERT INTO pos_suspended_sales (branch, session_id, cashier_id, cashier_name, reference_note, items_json, total, created_at)
                    VALUES (@br, @sid, @uid, @uname, @ref, @json, @tot, NOW());
                    SELECT LAST_INSERT_ID();", conn);
                cmd.Parameters.AddWithValue("@br", branch);
                cmd.Parameters.AddWithValue("@sid", sessionId);
                cmd.Parameters.AddWithValue("@uid", cashierId);
                cmd.Parameters.AddWithValue("@uname", cashierName);
                cmd.Parameters.AddWithValue("@ref", note);
                cmd.Parameters.AddWithValue("@json", json);
                cmd.Parameters.AddWithValue("@tot", total);
                long id = Convert.ToInt64(cmd.ExecuteScalar());

                return (true, id, $"Venta #{id} puesta en espera.");
            }
            catch (Exception ex)
            {
                return (false, 0, DbConfig.FormatError(ex, "Error al suspender venta"));
            }
        }

        public int GetSuspendedSalesCount(string branch)
        {
            try
            {
                using var conn = DbConfig.GetConnection();
                EnsureSuspendedSalesTable(conn);
                using var cmd = new MySqlCommand("SELECT COUNT(*) FROM pos_suspended_sales WHERE branch = @br;", conn);
                cmd.Parameters.AddWithValue("@br", branch);
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
            catch
            {
                return 0;
            }
        }

        public List<PosSuspendedSaleDto> GetSuspendedSales(string branch)
        {
            var list = new List<PosSuspendedSaleDto>();
            using var conn = DbConfig.GetConnection();
            EnsureSuspendedSalesTable(conn);

            using var cmd = new MySqlCommand(@"
                SELECT id, branch, cashier_name, reference_note, items_json, total, created_at
                FROM pos_suspended_sales
                WHERE branch = @br
                ORDER BY created_at DESC;", conn);
            cmd.Parameters.AddWithValue("@br", branch);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var items = new List<PosCartItem>();
                try
                {
                    items = JsonSerializer.Deserialize<List<PosCartItem>>(r.GetString("items_json")) ?? new();
                }
                catch { }

                list.Add(new PosSuspendedSaleDto
                {
                    Id = r.GetInt64("id"),
                    Branch = r.GetString("branch"),
                    CashierName = r.GetString("cashier_name"),
                    ReferenceNote = r.GetString("reference_note"),
                    Total = r.GetDecimal("total"),
                    CreatedAt = r.GetDateTime("created_at"),
                    Items = items
                });
            }
            return list;
        }

        public bool DeleteSuspendedSale(long suspendedId)
        {
            using var conn = DbConfig.GetConnection();
            EnsureSuspendedSalesTable(conn);
            using var cmd = new MySqlCommand("DELETE FROM pos_suspended_sales WHERE id = @id;", conn);
            cmd.Parameters.AddWithValue("@id", suspendedId);
            return cmd.ExecuteNonQuery() > 0;
        }

        public decimal GetSessionExpectedCash(long sessionId)
        {
            try
            {
                using var conn = DbConfig.GetConnection();
                CashService.EnsureOrderSplitColumns(conn);
                EnsureReturnTables(conn);

                using var cmd = new MySqlCommand(@"
                    SELECT cs.opening_amount
                         + COALESCE((SELECT SUM(CASE WHEN o.payment_method = 'mixto' THEN COALESCE(o.cash_amount, 0) WHEN o.payment_method = 'efectivo' THEN o.total ELSE 0 END)
                                     FROM orders o WHERE o.cash_session_id = cs.id AND o.status IN ('completado', 'devolucion_parcial', 'anulada')), 0)
                         - COALESCE((SELECT SUM(cw.total_amount) FROM cash_withdrawals cw WHERE cw.session_id = cs.id), 0)
                         - COALESCE((SELECT SUM(pr.total_returned) FROM pos_returns pr WHERE pr.session_id = cs.id), 0) AS expected_cash
                    FROM cash_sessions cs
                    WHERE cs.id = @sid
                    LIMIT 1;", conn);
                cmd.Parameters.AddWithValue("@sid", sessionId);
                object? val = cmd.ExecuteScalar();
                return (val == null || val == DBNull.Value) ? 0m : Math.Round(Convert.ToDecimal(val), 2);
            }
            catch
            {
                return 0m;
            }
        }
    }
}
