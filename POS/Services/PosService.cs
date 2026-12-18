using System;
using System.Collections.Generic;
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
        public decimal TaxPercent { get; set; } = 15m;
        public decimal LineTotal => Math.Round(Quantity * UnitPrice, 2);
        public decimal LineTax => TaxPercent > 0
            ? Math.Round(LineTotal - (LineTotal / (1m + (TaxPercent / 100m))), 2)
            : 0m;
        public decimal LineSubtotal => LineTotal - LineTax;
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
            List<PosCartItem> items)
        {
            if (items == null || items.Count == 0)
                return (false, 0, "No hay productos en el carrito.");

            decimal total = 0m;
            foreach (var it in items)
            {
                if (it.Quantity <= 0)
                    return (false, 0, $"Cantidad inválida para '{it.ProductName}'.");
                total += it.LineTotal;
            }
            total = Math.Round(total, 2);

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
                using (var cmdOrd = new MySqlCommand(@"
                    INSERT INTO orders (user_id, cash_session_id, branch, payment_method, cash_amount, card_amount, total, status, created_at)
                    VALUES (@uid, @sid, @branch, @pm, @cashAmt, @cardAmt, @total, 'completado', NOW());
                    SELECT LAST_INSERT_ID();", conn, tx))
                {
                    cmdOrd.Parameters.AddWithValue("@uid", cashierUserId);
                    cmdOrd.Parameters.AddWithValue("@sid", sessionId);
                    cmdOrd.Parameters.AddWithValue("@branch", branch);
                    cmdOrd.Parameters.AddWithValue("@pm", paymentMethod);
                    cmdOrd.Parameters.AddWithValue("@cashAmt", Math.Round(cashAmount, 2));
                    cmdOrd.Parameters.AddWithValue("@cardAmt", Math.Round(cardAmount, 2));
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
                        cmdIt.Parameters.AddWithValue("@price", Math.Round(it.UnitPrice, 2));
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
    }
}
