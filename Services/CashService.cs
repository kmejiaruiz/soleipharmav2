using System;
using System.Collections.Generic;
using System.Text.Json;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class CashService
    {
        public static readonly int[] Denominations = { 1000, 500, 200, 100, 50, 20, 10, 5, 1 };

        public static void EnsureOrderSplitColumns(MySqlConnection conn)
        {
            try
            {
                foreach (var col in new[] { ("cash_amount", "DECIMAL(12,2) NOT NULL DEFAULT 0"), ("card_amount", "DECIMAL(12,2) NOT NULL DEFAULT 0"), ("discount_amount", "DECIMAL(12,2) NOT NULL DEFAULT 0"), ("discount_authorized_by", "BIGINT UNSIGNED NULL"), ("pos_closed_by", "BIGINT UNSIGNED NULL"), ("pos_closed_at", "DATETIME NULL") })
                {
                    string tbl = col.Item1.StartsWith("pos_") ? "cash_sessions" : "orders";
                    using var chk = new MySqlCommand(@"
                        SELECT COUNT(*) FROM information_schema.COLUMNS
                        WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @t AND COLUMN_NAME = @c;", conn);
                    chk.Parameters.AddWithValue("@t", tbl);
                    chk.Parameters.AddWithValue("@c", col.Item1);
                    if (Convert.ToInt64(chk.ExecuteScalar()) == 0)
                    {
                        using var alt = new MySqlCommand($"ALTER TABLE `{tbl}` ADD COLUMN `{col.Item1}` {col.Item2};", conn);
                        alt.ExecuteNonQuery();
                    }
                }

                // Asegurar que cash_sessions.status soporte 'por_cerrar' (en BD antiguas era ENUM('open','closed'))
                using (var chkStatus = new MySqlCommand(@"
                    SELECT COLUMN_TYPE FROM information_schema.COLUMNS
                    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'cash_sessions' AND COLUMN_NAME = 'status';", conn))
                {
                    var colType = chkStatus.ExecuteScalar()?.ToString() ?? string.Empty;
                    if (colType.StartsWith("enum", StringComparison.OrdinalIgnoreCase) &&
                        !colType.Contains("por_cerrar", StringComparison.OrdinalIgnoreCase))
                    {
                        using var altStatus = new MySqlCommand(
                            "ALTER TABLE `cash_sessions` MODIFY COLUMN `status` VARCHAR(30) NOT NULL DEFAULT 'open';", conn);
                        altStatus.ExecuteNonQuery();
                    }
                }

                // Recuperar sesiones que quedaron con status vacío por el ENUM anterior
                using (var fixEmpty = new MySqlCommand(
                    "UPDATE cash_sessions SET status = 'por_cerrar' WHERE status = '' AND pos_closed_at IS NOT NULL;", conn))
                {
                    fixEmpty.ExecuteNonQuery();
                }

                // Asegurar tablas de devoluciones POS para consultas en Trastienda
                using (var cPr = new MySqlCommand(@"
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
                    );", conn))
                {
                    cPr.ExecuteNonQuery();
                }

                using (var cPri = new MySqlCommand(@"
                    CREATE TABLE IF NOT EXISTS pos_return_items (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        return_id BIGINT UNSIGNED NOT NULL,
                        order_id BIGINT UNSIGNED NOT NULL,
                        product_id BIGINT UNSIGNED NOT NULL,
                        quantity INT NOT NULL DEFAULT 1,
                        unit_price DECIMAL(12,2) NOT NULL DEFAULT 0,
                        line_total DECIMAL(12,2) NOT NULL DEFAULT 0,
                        INDEX idx_pri_order_prod (order_id, product_id)
                    );", conn))
                {
                    cPri.ExecuteNonQuery();
                }
            }
            catch { }
        }

        public static decimal GetUsdExchangeRate()
        {
            decimal fallback = AppConfig.Current.UsdExchangeRate > 0 ? AppConfig.Current.UsdExchangeRate : 36.62m;
            try
            {
                using var conn = DbConfig.GetConnection();
                using var crt = new MySqlCommand(@"
                    CREATE TABLE IF NOT EXISTS app_settings (
                        setting_key VARCHAR(80) PRIMARY KEY,
                        setting_value VARCHAR(255) NOT NULL,
                        updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
                    );", conn);
                crt.ExecuteNonQuery();

                using var cmd = new MySqlCommand(
                    "SELECT setting_value FROM app_settings WHERE setting_key = 'usd_exchange_rate' LIMIT 1;", conn);
                object? val = cmd.ExecuteScalar();
                if (val != null && val != DBNull.Value &&
                    decimal.TryParse(val.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal rate) &&
                    rate > 0)
                {
                    if (AppConfig.Current.UsdExchangeRate != rate)
                    {
                        AppConfig.Current.UsdExchangeRate = rate;
                        AppConfig.Save();
                    }
                    return rate;
                }
            }
            catch { }
            return fallback;
        }

        public static void SaveUsdExchangeRate(decimal rate)
        {
            decimal safeRate = rate > 0 ? Math.Round(rate, 4) : 36.62m;
            AppConfig.Current.UsdExchangeRate = safeRate;
            AppConfig.Save();

            try
            {
                using var conn = DbConfig.GetConnection();
                using var crt = new MySqlCommand(@"
                    CREATE TABLE IF NOT EXISTS app_settings (
                        setting_key VARCHAR(80) PRIMARY KEY,
                        setting_value VARCHAR(255) NOT NULL,
                        updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
                    );", conn);
                crt.ExecuteNonQuery();

                using var cmd = new MySqlCommand(@"
                    INSERT INTO app_settings (setting_key, setting_value)
                    VALUES ('usd_exchange_rate', @val)
                    ON DUPLICATE KEY UPDATE setting_value = @val;", conn);
                cmd.Parameters.AddWithValue("@val", safeRate.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture));
                cmd.ExecuteNonQuery();
            }
            catch { }
        }

        public static decimal GetPosMaxCashLimit()
        {
            decimal fallback = AppConfig.Current.PosMaxCashLimit > 0 ? AppConfig.Current.PosMaxCashLimit : 0m;
            try
            {
                using var conn = DbConfig.GetConnection();
                using var crt = new MySqlCommand(@"
                    CREATE TABLE IF NOT EXISTS app_settings (
                        setting_key VARCHAR(80) PRIMARY KEY,
                        setting_value VARCHAR(255) NOT NULL,
                        updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
                    );", conn);
                crt.ExecuteNonQuery();

                using var cmd = new MySqlCommand(
                    "SELECT setting_value FROM app_settings WHERE setting_key = 'pos_max_cash_limit' LIMIT 1;", conn);
                object? val = cmd.ExecuteScalar();
                if (val != null && val != DBNull.Value &&
                    decimal.TryParse(val.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal limit) &&
                    limit >= 0)
                {
                    if (AppConfig.Current.PosMaxCashLimit != limit)
                    {
                        AppConfig.Current.PosMaxCashLimit = limit;
                        AppConfig.Save();
                    }
                    return limit;
                }
            }
            catch { }
            return fallback;
        }

        public static void SavePosMaxCashLimit(decimal limit)
        {
            decimal safeLimit = limit > 0 ? Math.Round(limit, 2) : 0m;
            AppConfig.Current.PosMaxCashLimit = safeLimit;
            AppConfig.Save();

            try
            {
                using var conn = DbConfig.GetConnection();
                using var crt = new MySqlCommand(@"
                    CREATE TABLE IF NOT EXISTS app_settings (
                        setting_key VARCHAR(80) PRIMARY KEY,
                        setting_value VARCHAR(255) NOT NULL,
                        updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
                    );", conn);
                crt.ExecuteNonQuery();

                using var cmd = new MySqlCommand(@"
                    INSERT INTO app_settings (setting_key, setting_value)
                    VALUES ('pos_max_cash_limit', @val)
                    ON DUPLICATE KEY UPDATE setting_value = @val;", conn);
                cmd.Parameters.AddWithValue("@val", safeLimit.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                cmd.ExecuteNonQuery();
            }
            catch { }
        }

        public List<CashSessionDto> GetOpenSessions(string? branchFilter = null)
        {
            var list = new List<CashSessionDto>();
            using var conn = DbConfig.GetConnection();
            EnsureOrderSplitColumns(conn);

            bool filterBranch = !string.IsNullOrWhiteSpace(branchFilter) &&
                                !branchFilter.Equals("all", StringComparison.OrdinalIgnoreCase) &&
                                !branchFilter.Equals("Todas", StringComparison.OrdinalIgnoreCase);

            string branchClause = filterBranch ? " AND cs.branch = @branch " : "";

            string sql = $@"
                SELECT cs.id, COALESCE(cs.branch, '') AS branch,
                       cs.opened_by, COALESCE(uo.username, '') AS opener_user, COALESCE(uo.name, uo.username, '') AS opener_name,
                       cs.opening_amount, cs.status, cs.opened_at,
                       COALESCE((SELECT SUM(CASE WHEN o.payment_method = 'mixto' THEN COALESCE(o.cash_amount, 0) WHEN o.payment_method = 'efectivo' THEN o.total ELSE 0 END) FROM orders o WHERE o.cash_session_id = cs.id AND o.status IN ('completado', 'devolucion_parcial', 'anulada')), 0) AS cash_sales,
                       COALESCE((SELECT SUM(CASE WHEN o.payment_method = 'mixto' THEN COALESCE(o.card_amount, 0) WHEN o.payment_method = 'tarjeta' THEN o.total ELSE 0 END) FROM orders o WHERE o.cash_session_id = cs.id AND o.status IN ('completado', 'devolucion_parcial', 'anulada')), 0) AS card_sales,
                       COALESCE((SELECT SUM(o.total) FROM orders o WHERE o.cash_session_id = cs.id AND o.status IN ('completado', 'devolucion_parcial', 'anulada') AND o.payment_method = 'transferencia'), 0) AS transfer_sales,
                       COALESCE((SELECT COUNT(*) FROM orders o WHERE o.cash_session_id = cs.id AND o.status IN ('completado', 'devolucion_parcial', 'anulada')), 0) AS orders_count,
                       COALESCE((SELECT SUM(cw.total_amount) FROM cash_withdrawals cw WHERE cw.session_id = cs.id), 0) AS total_withdrawals,
                       COALESCE((SELECT SUM(pr.total_returned) FROM pos_returns pr WHERE pr.session_id = cs.id), 0) AS total_returns
                FROM cash_sessions cs
                LEFT JOIN users uo ON uo.id = cs.opened_by
                WHERE cs.status IN ('open', 'por_cerrar') {branchClause}
                ORDER BY (CASE WHEN cs.status = 'por_cerrar' THEN 0 ELSE 1 END) ASC, cs.opened_at DESC;";

            using var cmd = new MySqlCommand(sql, conn);
            if (filterBranch)
                cmd.Parameters.AddWithValue("@branch", branchFilter!.Trim());

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new CashSessionDto
                {
                    Id = r.GetInt64("id"),
                    Branch = r.GetString("branch"),
                    OpenedById = r.GetInt64("opened_by"),
                    OpenedByUsername = r.GetString("opener_user"),
                    OpenedByName = r.GetString("opener_name"),
                    OpeningAmount = r.GetDecimal("opening_amount"),
                    Status = r.GetString("status"),
                    OpenedAt = r.GetDateTime("opened_at"),
                    CashSales = r.GetDecimal("cash_sales"),
                    CardSales = r.GetDecimal("card_sales"),
                    TransferSales = r.GetDecimal("transfer_sales"),
                    OrdersCount = r.GetInt32("orders_count"),
                    TotalWithdrawals = r.GetDecimal("total_withdrawals"),
                    TotalReturns = r.GetDecimal("total_returns")
                });
            }

            return list;
        }

        public List<CashWithdrawalDto> GetSessionWithdrawals(long sessionId)
        {
            var list = new List<CashWithdrawalDto>();
            using var conn = DbConfig.GetConnection();

            string sql = @"
                SELECT cw.id, cw.session_id, cw.withdrawn_by,
                       COALESCE(u.username, '') AS withdrawer_user,
                       COALESCE(u.name, u.username, '') AS withdrawer_name,
                       cw.total_amount, cw.denominations, COALESCE(cw.reason, '') AS reason, cw.created_at
                FROM cash_withdrawals cw
                LEFT JOIN users u ON u.id = cw.withdrawn_by
                WHERE cw.session_id = @sid
                ORDER BY cw.id DESC;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@sid", sessionId);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new CashWithdrawalDto
                {
                    Id = r.GetInt64("id"),
                    SessionId = r.GetInt64("session_id"),
                    WithdrawnById = r.GetInt64("withdrawn_by"),
                    WithdrawnByUsername = r.GetString("withdrawer_user"),
                    WithdrawnByName = r.GetString("withdrawer_name"),
                    TotalAmount = r.GetDecimal("total_amount"),
                    DenominationsJson = r.IsDBNull(r.GetOrdinal("denominations")) ? null : r.GetString("denominations"),
                    Reason = r.GetString("reason"),
                    CreatedAt = r.GetDateTime("created_at")
                });
            }

            return list;
        }

        public List<CashierSalesSummaryDto> GetCashierClosingReport(string branch, DateTime dateFrom, DateTime dateTo)
        {
            var list = new List<CashierSalesSummaryDto>();
            using var conn = DbConfig.GetConnection();
            EnsureOrderSplitColumns(conn);

            bool filterBranch = !string.IsNullOrWhiteSpace(branch) &&
                                !branch.Equals("all", StringComparison.OrdinalIgnoreCase);

            string branchClause = filterBranch ? " AND cs.branch = @branch " : "";

            string sql = $@"
                SELECT
                    cs.id AS session_id,
                    cs.opened_by AS user_id,
                    COALESCE(u.username, '—') AS username,
                    COALESCE(NULLIF(TRIM(u.name), ''), u.username, '—') AS full_name,
                    COALESCE(cs.branch, u.branch, @branchParam) AS branch,
                    cs.status AS session_status,
                    cs.opening_amount,
                    COALESCE((SELECT COUNT(*) FROM orders o WHERE o.cash_session_id = cs.id AND o.status IN ('completado', 'devolucion_parcial', 'anulada')), 0) AS orders_count,
                    COALESCE((SELECT SUM(CASE WHEN o.payment_method = 'mixto' THEN COALESCE(o.cash_amount, 0) WHEN o.payment_method = 'efectivo' THEN o.total ELSE 0 END) FROM orders o WHERE o.cash_session_id = cs.id AND o.status IN ('completado', 'devolucion_parcial', 'anulada')), 0) AS cash_sales,
                    COALESCE((SELECT SUM(CASE WHEN o.payment_method = 'mixto' THEN COALESCE(o.card_amount, 0) WHEN o.payment_method = 'tarjeta' THEN o.total ELSE 0 END) FROM orders o WHERE o.cash_session_id = cs.id AND o.status IN ('completado', 'devolucion_parcial', 'anulada')), 0) AS card_sales,
                    COALESCE((SELECT SUM(o.total) FROM orders o WHERE o.cash_session_id = cs.id AND o.status IN ('completado', 'devolucion_parcial', 'anulada') AND o.payment_method = 'transferencia'), 0) AS transfer_sales,
                    COALESCE((SELECT SUM(cw.total_amount) FROM cash_withdrawals cw WHERE cw.session_id = cs.id), 0) AS total_withdrawals,
                    COALESCE((SELECT SUM(pr.total_returned) FROM pos_returns pr WHERE pr.session_id = cs.id), 0) AS total_returns
                FROM cash_sessions cs
                LEFT JOIN users u ON u.id = cs.opened_by
                WHERE (DATE(cs.opened_at) BETWEEN @dFrom AND @dTo OR (cs.closed_at IS NOT NULL AND DATE(cs.closed_at) BETWEEN @dFrom AND @dTo))
                  {branchClause}
                ORDER BY cs.id DESC;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@dFrom", dateFrom.Date);
            cmd.Parameters.AddWithValue("@dTo", dateTo.Date);
            cmd.Parameters.AddWithValue("@branchParam", branch ?? "");
            if (filterBranch)
                cmd.Parameters.AddWithValue("@branch", branch!.Trim());

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new CashierSalesSummaryDto
                {
                    UserId = r.GetInt64("user_id"),
                    Username = r.GetString("username"),
                    FullName = r.GetString("full_name"),
                    Branch = r.GetString("branch"),
                    OrdersCount = r.GetInt32("orders_count"),
                    CashSales = r.GetDecimal("cash_sales"),
                    CardSales = r.GetDecimal("card_sales"),
                    TransferSales = r.GetDecimal("transfer_sales"),
                    OpeningAmount = r.GetDecimal("opening_amount"),
                    TotalWithdrawals = r.GetDecimal("total_withdrawals"),
                    TotalReturns = r.GetDecimal("total_returns"),
                    LatestSessionId = r.GetInt64("session_id"),
                    SessionStatus = r.GetString("session_status")
                });
            }

            return list;
        }

        public List<CashierOrderDetailDto> GetCashierOrders(long userId, string branch, DateTime dateFrom, DateTime dateTo, long? sessionId = null)
        {
            var list = new List<CashierOrderDetailDto>();
            using var conn = DbConfig.GetConnection();

            bool filterBranch = !string.IsNullOrWhiteSpace(branch) &&
                                !branch.Equals("all", StringComparison.OrdinalIgnoreCase);

            string whereClause = sessionId.HasValue
                ? " WHERE o.cash_session_id = @sid AND o.status IN ('completado', 'devolucion_parcial', 'anulada') "
                : $" WHERE o.user_id = @uid AND o.status IN ('completado', 'devolucion_parcial', 'anulada') AND DATE(o.created_at) BETWEEN @dFrom AND @dTo {(filterBranch ? " AND o.branch = @branch " : "")} ";

            string sql = $@"
                SELECT o.id, o.created_at,
                       COALESCE(NULLIF(TRIM(o.client_name), ''), 'Consumidor Final') AS client_name,
                       COALESCE(o.payment_method, 'efectivo') AS payment_method,
                       COALESCE((SELECT SUM(oi.quantity) FROM order_items oi WHERE oi.order_id = o.id), 0) AS items_count,
                       o.total
                FROM orders o
                {whereClause}
                ORDER BY o.created_at DESC, o.id DESC;";

            using var cmd = new MySqlCommand(sql, conn);
            if (sessionId.HasValue)
            {
                cmd.Parameters.AddWithValue("@sid", sessionId.Value);
            }
            else
            {
                cmd.Parameters.AddWithValue("@uid", userId);
                cmd.Parameters.AddWithValue("@dFrom", dateFrom.Date);
                cmd.Parameters.AddWithValue("@dTo", dateTo.Date);
                if (filterBranch)
                    cmd.Parameters.AddWithValue("@branch", branch.Trim());
            }

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new CashierOrderDetailDto
                {
                    OrderId = r.GetInt64("id"),
                    CreatedAt = r.GetDateTime("created_at"),
                    ClientName = r.GetString("client_name"),
                    PaymentMethod = r.GetString("payment_method"),
                    ItemsCount = Convert.ToInt32(r["items_count"]),
                    Total = r.GetDecimal("total")
                });
            }

            return list;
        }

        public List<CashierOrderItemDto> GetOrderItems(long orderId)
        {
            var list = new List<CashierOrderItemDto>();
            using var conn = DbConfig.GetConnection();

            string sql = @"
                SELECT COALESCE(p.barcode, '—') AS barcode,
                       COALESCE(p.name, CONCAT('Producto #', oi.product_id)) AS product_name,
                       oi.quantity,
                       oi.price
                FROM order_items oi
                LEFT JOIN products p ON p.id = oi.product_id
                WHERE oi.order_id = @oid
                ORDER BY oi.id ASC;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@oid", orderId);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new CashierOrderItemDto
                {
                    Barcode = r.GetString("barcode"),
                    ProductName = r.GetString("product_name"),
                    Quantity = r.GetInt32("quantity"),
                    UnitPrice = r.GetDecimal("price")
                });
            }

            return list;
        }

        public void EnsureSubdepositTables()
        {
            using var conn = DbConfig.GetConnection();
            using var cmd = new MySqlCommand(@"
                CREATE TABLE IF NOT EXISTS cash_subdeposits (
                    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                    withdrawal_id BIGINT UNSIGNED NULL,
                    session_id BIGINT UNSIGNED NULL,
                    branch VARCHAR(120) NOT NULL,
                    amount DECIMAL(12,2) NOT NULL,
                    is_manual_adjustment TINYINT(1) NOT NULL DEFAULT 0,
                    is_applied TINYINT(1) NOT NULL DEFAULT 1,
                    justification VARCHAR(500) NULL,
                    applied_by BIGINT UNSIGNED NOT NULL,
                    authorized_by BIGINT UNSIGNED NULL,
                    applied_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    INDEX idx_subdep_branch_date (branch, applied_at),
                    INDEX idx_subdep_withdrawal (withdrawal_id)
                );", conn);
            cmd.ExecuteNonQuery();

            // Si la tabla ya existía sin la columna is_applied, agregarla
            using var chkCol = new MySqlCommand(@"
                SELECT COUNT(*)
                FROM information_schema.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_NAME = 'cash_subdeposits'
                  AND COLUMN_NAME = 'is_applied';", conn);
            if (Convert.ToInt64(chkCol.ExecuteScalar()) == 0)
            {
                using var alter = new MySqlCommand("ALTER TABLE cash_subdeposits ADD COLUMN is_applied TINYINT(1) NOT NULL DEFAULT 1 AFTER is_manual_adjustment;", conn);
                alter.ExecuteNonQuery();
            }
        }

        public List<SubdepositItemDto> GetSubdepositItems(string? branchFilter, DateTime dateFrom, DateTime dateTo, string statusFilter = "all")
        {
            EnsureSubdepositTables();
            var list = new List<SubdepositItemDto>();
            using var conn = DbConfig.GetConnection();

            bool filterBranch = !string.IsNullOrWhiteSpace(branchFilter) &&
                                !branchFilter.Equals("all", StringComparison.OrdinalIgnoreCase);

            string branchCsClause = filterBranch ? " AND cs.branch = @branch " : "";
            string branchSdClause = filterBranch ? " AND sd.branch = @branch " : "";

            string sql = $@"
                SELECT * FROM (
                    -- Retiros de caja (parciales en POS y de cierre de caja)
                    SELECT
                        sd.id AS subdeposit_id,
                        cw.id AS withdrawal_id,
                        cs.id AS session_id,
                        COALESCE(cs.branch, '') AS branch,
                        COALESCE(uo.username, '—') AS cashier_user,
                        COALESCE(uc.username, uw.username, '—') AS closed_by_user,
                        CONCAT('#RET-', LPAD(cw.id, 5, '0')) AS doc_label,
                        COALESCE(cw.reason, 'Retiro de caja') AS description,
                        cw.total_amount AS amount,
                        cw.created_at AS event_date,
                        CASE WHEN sd.id IS NOT NULL THEN 1 ELSE 0 END AS is_applied,
                        0 AS is_manual_adjustment
                    FROM cash_withdrawals cw
                    JOIN cash_sessions cs ON cs.id = cw.session_id
                    LEFT JOIN users uo ON uo.id = cs.opened_by
                    LEFT JOIN users uc ON uc.id = cs.closed_by
                    LEFT JOIN users uw ON uw.id = cw.withdrawn_by
                    LEFT JOIN cash_subdeposits sd ON sd.withdrawal_id = cw.id AND sd.is_manual_adjustment = 0
                    WHERE DATE(cw.created_at) BETWEEN @dFrom AND @dTo
                      {branchCsClause}

                    UNION ALL

                    -- Ajustes manuales de subdepósitos
                    SELECT
                        sd.id AS subdeposit_id,
                        sd.withdrawal_id,
                        sd.session_id,
                        sd.branch,
                        COALESCE(uo.username, '—') AS cashier_user,
                        COALESCE(uauth.username, uapp.username, '—') AS closed_by_user,
                        CONCAT('AJUSTE #', LPAD(sd.id, 4, '0')) AS doc_label,
                        COALESCE(sd.justification, 'Ajuste manual') AS description,
                        sd.amount AS amount,
                        sd.applied_at AS event_date,
                        sd.is_applied AS is_applied,
                        1 AS is_manual_adjustment
                    FROM cash_subdeposits sd
                    LEFT JOIN cash_sessions cs ON cs.id = sd.session_id
                    LEFT JOIN users uo ON uo.id = cs.opened_by
                    LEFT JOIN users uapp ON uapp.id = sd.applied_by
                    LEFT JOIN users uauth ON uauth.id = sd.authorized_by
                    WHERE sd.is_manual_adjustment = 1
                      AND DATE(sd.applied_at) BETWEEN @dFrom AND @dTo
                      {branchSdClause}
                ) AS t
                WHERE 1=1
                {(statusFilter == "pending" ? " AND t.is_applied = 0 " : (statusFilter == "applied" ? " AND t.is_applied = 1 " : ""))}
                ORDER BY t.event_date DESC, t.session_id DESC;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@dFrom", dateFrom.Date);
            cmd.Parameters.AddWithValue("@dTo", dateTo.Date);
            if (filterBranch)
                cmd.Parameters.AddWithValue("@branch", branchFilter!.Trim());

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new SubdepositItemDto
                {
                    SubdepositId = r.IsDBNull(r.GetOrdinal("subdeposit_id")) ? null : r.GetInt64("subdeposit_id"),
                    WithdrawalId = r.IsDBNull(r.GetOrdinal("withdrawal_id")) ? null : r.GetInt64("withdrawal_id"),
                    SessionId = r.IsDBNull(r.GetOrdinal("session_id")) ? null : r.GetInt64("session_id"),
                    Branch = r.GetString("branch"),
                    CashierUsername = r.GetString("cashier_user"),
                    ClosedByUsername = r.GetString("closed_by_user"),
                    DocumentLabel = r.GetString("doc_label"),
                    Description = r.GetString("description"),
                    Amount = r.GetDecimal("amount"),
                    EventDate = r.GetDateTime("event_date"),
                    IsApplied = r.GetInt32("is_applied") == 1,
                    IsManualAdjustment = r.GetInt32("is_manual_adjustment") == 1
                });
            }

            return list;
        }

        public decimal GetTotalAppliedSubdeposits(string? branchFilter, DateTime dateFrom, DateTime dateTo)
        {
            EnsureSubdepositTables();
            using var conn = DbConfig.GetConnection();
            bool filterBranch = !string.IsNullOrWhiteSpace(branchFilter) &&
                                !branchFilter.Equals("all", StringComparison.OrdinalIgnoreCase);

            string branchClause = filterBranch ? " AND branch = @branch " : "";
            string sql = $"SELECT COALESCE(SUM(amount), 0) FROM cash_subdeposits WHERE is_applied = 1 AND DATE(applied_at) BETWEEN @dFrom AND @dTo {branchClause};";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@dFrom", dateFrom.Date);
            cmd.Parameters.AddWithValue("@dTo", dateTo.Date);
            if (filterBranch)
                cmd.Parameters.AddWithValue("@branch", branchFilter!.Trim());

            return Convert.ToDecimal(cmd.ExecuteScalar());
        }

        public (bool success, string message) ApplySubdeposits(List<SubdepositItemDto> items, long appliedByUserId)
        {
            if (items.Count == 0)
                return (false, "Seleccione al menos un retiro pendiente para aplicar.");

            EnsureSubdepositTables();
            using var conn = DbConfig.GetConnection();
            using var tx = conn.BeginTransaction();

            try
            {
                int count = 0;
                foreach (var it in items)
                {
                    if (it.IsApplied) continue;

                    if (it.IsManualAdjustment && it.SubdepositId.HasValue)
                    {
                        using var upd = new MySqlCommand(@"
                            UPDATE cash_subdeposits
                            SET is_applied = 1, applied_by = @uid, applied_at = NOW()
                            WHERE id = @id AND is_applied = 0;", conn, tx);
                        upd.Parameters.AddWithValue("@uid", appliedByUserId);
                        upd.Parameters.AddWithValue("@id", it.SubdepositId.Value);
                        if (upd.ExecuteNonQuery() > 0) count++;
                        continue;
                    }

                    if (it.WithdrawalId == null) continue;

                    using (var chk = new MySqlCommand("SELECT COUNT(*) FROM cash_subdeposits WHERE withdrawal_id = @wid AND is_manual_adjustment = 0;", conn, tx))
                    {
                        chk.Parameters.AddWithValue("@wid", it.WithdrawalId.Value);
                        if (Convert.ToInt64(chk.ExecuteScalar()) > 0) continue;
                    }

                    using var ins = new MySqlCommand(@"
                        INSERT INTO cash_subdeposits (withdrawal_id, session_id, branch, amount, is_manual_adjustment, is_applied, justification, applied_by, applied_at)
                        VALUES (@wid, @sid, @branch, @amt, 0, 1, @just, @uid, NOW());", conn, tx);
                    ins.Parameters.AddWithValue("@wid", it.WithdrawalId.Value);
                    ins.Parameters.AddWithValue("@sid", it.SessionId.HasValue ? (object)it.SessionId.Value : DBNull.Value);
                    ins.Parameters.AddWithValue("@branch", it.Branch);
                    ins.Parameters.AddWithValue("@amt", it.Amount);
                    ins.Parameters.AddWithValue("@just", it.Description);
                    ins.Parameters.AddWithValue("@uid", appliedByUserId);
                    ins.ExecuteNonQuery();
                    count++;
                }

                tx.Commit();
                return (true, $"Se aplicaron {count} subdepósito(s) correctamente.");
            }
            catch (Exception ex)
            {
                try { tx.Rollback(); } catch { }
                return (false, "Error al aplicar subdepósitos: " + ex.Message);
            }
        }

        public (bool success, string message) CreateManualAdjustment(
            string branch,
            long? sessionId,
            long? withdrawalId,
            decimal amount,
            string justification,
            long appliedByUserId,
            long authorizedByUserId)
        {
            if (amount == 0)
                return (false, "El monto del ajuste no puede ser cero.");
            if (string.IsNullOrWhiteSpace(justification) || justification.Trim().Length < 5)
                return (false, "Debe ingresar una justificación detallada (mínimo 5 caracteres).");

            try
            {
                EnsureSubdepositTables();
                using var conn = DbConfig.GetConnection();
                using var cmd = new MySqlCommand(@"
                    INSERT INTO cash_subdeposits (withdrawal_id, session_id, branch, amount, is_manual_adjustment, is_applied, justification, applied_by, authorized_by, applied_at)
                    VALUES (@wid, @sid, @branch, @amt, 1, 0, @just, @appBy, @authBy, NOW());", conn);
                cmd.Parameters.AddWithValue("@wid", withdrawalId.HasValue ? (object)withdrawalId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@sid", sessionId.HasValue ? (object)sessionId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@branch", branch);
                cmd.Parameters.AddWithValue("@amt", Math.Round(amount, 2));
                cmd.Parameters.AddWithValue("@just", justification.Trim());
                cmd.Parameters.AddWithValue("@appBy", appliedByUserId);
                cmd.Parameters.AddWithValue("@authBy", authorizedByUserId);
                cmd.ExecuteNonQuery();

                return (true, $"Ajuste manual de C$ {amount:N2} registrado en estado PENDIENTE.");
            }
            catch (Exception ex)
            {
                return (false, "Error al registrar ajuste manual: " + ex.Message);
            }
        }

        public CashSessionDto? GetSessionById(long sessionId)
        {
            using var conn = DbConfig.GetConnection();
            EnsureOrderSplitColumns(conn);
            string sql = @"
                SELECT cs.id, COALESCE(cs.branch, '') AS branch,
                       cs.opened_by, COALESCE(uo.username, '') AS opener_user, COALESCE(uo.name, uo.username, '') AS opener_name,
                       cs.closed_by, COALESCE(uc.username, '') AS closer_user, COALESCE(uc.name, uc.username, '') AS closer_name,
                       cs.opening_amount, cs.status, cs.opened_at, cs.closed_at,
                       COALESCE((SELECT SUM(CASE WHEN o.payment_method = 'mixto' THEN COALESCE(o.cash_amount, 0) WHEN o.payment_method = 'efectivo' THEN o.total ELSE 0 END) FROM orders o WHERE o.cash_session_id = cs.id AND o.status IN ('completado', 'devolucion_parcial', 'anulada')), 0) AS cash_sales,
                       COALESCE((SELECT SUM(CASE WHEN o.payment_method = 'mixto' THEN COALESCE(o.card_amount, 0) WHEN o.payment_method = 'tarjeta' THEN o.total ELSE 0 END) FROM orders o WHERE o.cash_session_id = cs.id AND o.status IN ('completado', 'devolucion_parcial', 'anulada')), 0) AS card_sales,
                       COALESCE((SELECT SUM(o.total) FROM orders o WHERE o.cash_session_id = cs.id AND o.status IN ('completado', 'devolucion_parcial', 'anulada') AND o.payment_method = 'transferencia'), 0) AS transfer_sales,
                       COALESCE((SELECT COUNT(*) FROM orders o WHERE o.cash_session_id = cs.id AND o.status IN ('completado', 'devolucion_parcial', 'anulada')), 0) AS orders_count,
                       COALESCE((SELECT SUM(cw.total_amount) FROM cash_withdrawals cw WHERE cw.session_id = cs.id), 0) AS total_withdrawals,
                       COALESCE((SELECT SUM(pr.total_returned) FROM pos_returns pr WHERE pr.session_id = cs.id), 0) AS total_returns,
                       cc.counted_amount, cc.expected_amount, cc.difference, cc.denominations AS closing_denominations
                FROM cash_sessions cs
                LEFT JOIN users uo ON uo.id = cs.opened_by
                LEFT JOIN users uc ON uc.id = cs.closed_by
                LEFT JOIN cash_closing_counts cc ON cc.session_id = cs.id
                WHERE cs.id = @id
                LIMIT 1;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", sessionId);

            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;

            return new CashSessionDto
            {
                Id = r.GetInt64("id"),
                Branch = r.GetString("branch"),
                OpenedById = r.GetInt64("opened_by"),
                OpenedByUsername = r.GetString("opener_user"),
                OpenedByName = r.GetString("opener_name"),
                ClosedById = r.IsDBNull(r.GetOrdinal("closed_by")) ? null : r.GetInt64("closed_by"),
                ClosedByUsername = r.GetString("closer_user"),
                ClosedByName = r.GetString("closer_name"),
                OpeningAmount = r.GetDecimal("opening_amount"),
                Status = r.GetString("status"),
                OpenedAt = r.GetDateTime("opened_at"),
                ClosedAt = r.IsDBNull(r.GetOrdinal("closed_at")) ? null : r.GetDateTime("closed_at"),
                CashSales = r.GetDecimal("cash_sales"),
                CardSales = r.GetDecimal("card_sales"),
                TransferSales = r.GetDecimal("transfer_sales"),
                OrdersCount = r.GetInt32("orders_count"),
                TotalWithdrawals = r.GetDecimal("total_withdrawals"),
                TotalReturns = r.GetDecimal("total_returns"),
                ClosingCountedAmount = r.IsDBNull(r.GetOrdinal("counted_amount")) ? null : r.GetDecimal("counted_amount"),
                ClosingExpectedAmount = r.IsDBNull(r.GetOrdinal("expected_amount")) ? null : r.GetDecimal("expected_amount"),
                ClosingDifference = r.IsDBNull(r.GetOrdinal("difference")) ? null : r.GetDecimal("difference"),
                ClosingDenominationsJson = r.IsDBNull(r.GetOrdinal("closing_denominations")) ? null : r.GetString("closing_denominations")
            };
        }

        public (bool success, string message, long withdrawalId) RegisterWithdrawal(
            long sessionId,
            long withdrawnByUserId,
            decimal totalAmount,
            Dictionary<int, int> denominations,
            string reason)
        {
            if (totalAmount <= 0)
                return (false, "El monto a retirar debe ser mayor a C$ 0.00.", 0);
            if (string.IsNullOrWhiteSpace(reason))
                return (false, "Debe indicar el motivo del retiro.", 0);

            try
            {
                using var conn = DbConfig.GetConnection();
                string json = JsonSerializer.Serialize(denominations);

                string sql = @"
                    INSERT INTO cash_withdrawals (session_id, withdrawn_by, total_amount, denominations, reason, created_at, updated_at)
                    VALUES (@sid, @uid, @total, @denom, @reason, NOW(), NOW());
                    SELECT LAST_INSERT_ID();";

                using var cmd = new MySqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@sid", sessionId);
                cmd.Parameters.AddWithValue("@uid", withdrawnByUserId);
                cmd.Parameters.AddWithValue("@total", Math.Round(totalAmount, 2));
                cmd.Parameters.AddWithValue("@denom", json);
                cmd.Parameters.AddWithValue("@reason", reason.Trim());

                long id = Convert.ToInt64(cmd.ExecuteScalar());
                return (true, "Retiro registrado correctamente.", id);
            }
            catch (Exception ex)
            {
                return (false, "Error al registrar retiro: " + ex.Message, 0);
            }
        }

        public (bool success, string message, CashSessionDto? closedSession) CloseSessionAfterWithdrawal(
            long sessionId,
            long closedByUserId,
            decimal withdrawnNow,
            Dictionary<int, int> denominations)
        {
            using var conn = DbConfig.GetConnection();
            using var tx = conn.BeginTransaction();

            try
            {
                // Verificar sesión abierta
                decimal openingAmount;
                string status;
                using (var chk = new MySqlCommand("SELECT opening_amount, status FROM cash_sessions WHERE id = @id FOR UPDATE;", conn, tx))
                {
                    chk.Parameters.AddWithValue("@id", sessionId);
                    using var r = chk.ExecuteReader();
                    if (!r.Read())
                    {
                        tx.Rollback();
                        return (false, "No se encontró la sesión de caja.", null);
                    }
                    openingAmount = r.GetDecimal("opening_amount");
                    status = r.GetString("status");
                }

                if (!status.Equals("open", StringComparison.OrdinalIgnoreCase) &&
                    !status.Equals("por_cerrar", StringComparison.OrdinalIgnoreCase))
                {
                    tx.Rollback();
                    return (false, "Esta caja ya fue cerrada.", null);
                }

                decimal cashSales;
                using (var cmdSales = new MySqlCommand("SELECT COALESCE(SUM(CASE WHEN payment_method = 'mixto' THEN COALESCE(cash_amount, 0) WHEN payment_method = 'efectivo' THEN total ELSE 0 END), 0) FROM orders WHERE cash_session_id = @id AND status IN ('completado', 'devolucion_parcial', 'anulada');", conn, tx))
                {
                    cmdSales.Parameters.AddWithValue("@id", sessionId);
                    cashSales = Convert.ToDecimal(cmdSales.ExecuteScalar());
                }

                decimal totalWithdrawals;
                using (var cmdWith = new MySqlCommand("SELECT COALESCE(SUM(total_amount), 0) FROM cash_withdrawals WHERE session_id = @id;", conn, tx))
                {
                    cmdWith.Parameters.AddWithValue("@id", sessionId);
                    totalWithdrawals = Convert.ToDecimal(cmdWith.ExecuteScalar());
                }

                decimal totalReturns;
                using (var cmdRet = new MySqlCommand("SELECT COALESCE(SUM(total_returned), 0) FROM pos_returns WHERE session_id = @id;", conn, tx))
                {
                    cmdRet.Parameters.AddWithValue("@id", sessionId);
                    totalReturns = Convert.ToDecimal(cmdRet.ExecuteScalar());
                }

                // Al retirar el conteo físico en el cierre, lo esperado restante en gaveta es:
                // openingAmount + cashSales - totalWithdrawals - totalReturns (incluye devoluciones ingresadas en esta caja).
                decimal expectedRemaining = Math.Round(openingAmount + cashSales - totalWithdrawals - totalReturns, 2);
                decimal countedRemaining = 0m;
                decimal difference = Math.Round(countedRemaining - expectedRemaining, 2);
                string denomJson = JsonSerializer.Serialize(denominations);

                using (var cmdCount = new MySqlCommand(@"
                    INSERT INTO cash_closing_counts (session_id, counted_by, counted_amount, expected_amount, difference, denominations, created_at, updated_at)
                    VALUES (@sid, @uid, @counted, @expected, @diff, @denom, NOW(), NOW());", conn, tx))
                {
                    cmdCount.Parameters.AddWithValue("@sid", sessionId);
                    cmdCount.Parameters.AddWithValue("@uid", closedByUserId);
                    cmdCount.Parameters.AddWithValue("@counted", countedRemaining);
                    cmdCount.Parameters.AddWithValue("@expected", expectedRemaining);
                    cmdCount.Parameters.AddWithValue("@diff", difference);
                    cmdCount.Parameters.AddWithValue("@denom", denomJson);
                    cmdCount.ExecuteNonQuery();
                }

                using (var cmdClose = new MySqlCommand(@"
                    UPDATE cash_sessions
                    SET status = 'closed', closed_by = @uid, closed_at = NOW()
                    WHERE id = @id;", conn, tx))
                {
                    cmdClose.Parameters.AddWithValue("@uid", closedByUserId);
                    cmdClose.Parameters.AddWithValue("@id", sessionId);
                    cmdClose.ExecuteNonQuery();
                }

                tx.Commit();
                var closed = GetSessionById(sessionId);
                return (true, "Caja cerrada exitosamente.", closed);
            }
            catch (Exception ex)
            {
                try { tx.Rollback(); } catch { }
                return (false, "Error al cerrar caja: " + ex.Message, null);
            }
        }

        public List<PosReturnReportDto> GetPosReturnsReport(string? branchFilter, DateTime dateFrom, DateTime dateTo)
        {
            var list = new List<PosReturnReportDto>();
            using var conn = DbConfig.GetConnection();
            EnsureOrderSplitColumns(conn);

            bool filterBranch = !string.IsNullOrWhiteSpace(branchFilter) &&
                                !branchFilter.Equals("all", StringComparison.OrdinalIgnoreCase) &&
                                !branchFilter.Equals("Todas", StringComparison.OrdinalIgnoreCase);

            string branchClause = filterBranch ? " AND pr.branch = @branch " : "";
            string sql = $@"
                SELECT pr.id AS return_id,
                       pr.order_id,
                       o.created_at AS order_created_at,
                       COALESCE(o.status, '') AS order_status,
                       pr.session_id AS return_session_id,
                       o.cash_session_id AS original_session_id,
                       pr.branch,
                       COALESCE(NULLIF(TRIM(uc.name), ''), uc.username, 'Cajero') AS cashier_name,
                       COALESCE(NULLIF(TRIM(ua.name), ''), ua.username, 'Admin') AS authorized_by_name,
                       pr.total_returned,
                       COALESCE(pr.notes, '') AS notes,
                       pr.created_at,
                       COALESCE((
                           SELECT GROUP_CONCAT(CONCAT(pri.quantity, 'x ', COALESCE(p.name, CONCAT('#', pri.product_id))) SEPARATOR ' | ')
                           FROM pos_return_items pri
                           LEFT JOIN products p ON p.id = pri.product_id
                           WHERE pri.return_id = pr.id
                       ), '') AS items_summary
                FROM pos_returns pr
                LEFT JOIN orders o ON o.id = pr.order_id
                LEFT JOIN users uc ON uc.id = pr.processed_by
                LEFT JOIN users ua ON ua.id = pr.authorized_by
                WHERE DATE(pr.created_at) BETWEEN @dFrom AND @dTo
                  {branchClause}
                ORDER BY pr.created_at DESC, pr.id DESC;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@dFrom", dateFrom.Date);
            cmd.Parameters.AddWithValue("@dTo", dateTo.Date);
            if (filterBranch)
                cmd.Parameters.AddWithValue("@branch", branchFilter!.Trim());

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new PosReturnReportDto
                {
                    ReturnId = r.GetInt64("return_id"),
                    OrderId = r.GetInt64("order_id"),
                    OrderCreatedAt = r.IsDBNull(r.GetOrdinal("order_created_at")) ? null : r.GetDateTime("order_created_at"),
                    OrderStatus = r.GetString("order_status"),
                    ReturnSessionId = r.IsDBNull(r.GetOrdinal("return_session_id")) ? null : r.GetInt64("return_session_id"),
                    OriginalSessionId = r.IsDBNull(r.GetOrdinal("original_session_id")) ? null : r.GetInt64("original_session_id"),
                    Branch = r.GetString("branch"),
                    CashierName = r.GetString("cashier_name"),
                    AuthorizedByName = r.GetString("authorized_by_name"),
                    TotalReturned = r.GetDecimal("total_returned"),
                    Notes = r.GetString("notes"),
                    CreatedAt = r.GetDateTime("created_at"),
                    ItemsSummary = r.GetString("items_summary")
                });
            }
            return list;
        }

        public List<PosReturnReportDto> GetSessionReturns(long? sessionId, DateTime dateFrom, DateTime dateTo, string? branchFilter)
        {
            var list = new List<PosReturnReportDto>();
            using var conn = DbConfig.GetConnection();
            EnsureOrderSplitColumns(conn);

            string where = sessionId.HasValue
                ? " WHERE pr.session_id = @sid "
                : " WHERE DATE(pr.created_at) BETWEEN @dFrom AND @dTo " +
                  (!string.IsNullOrWhiteSpace(branchFilter) && !branchFilter.Equals("all", StringComparison.OrdinalIgnoreCase) && !branchFilter.Equals("Todas", StringComparison.OrdinalIgnoreCase)
                      ? " AND pr.branch = @branch "
                      : "");

            string sql = $@"
                SELECT pr.id AS return_id,
                       pr.order_id,
                       o.created_at AS order_created_at,
                       COALESCE(o.status, '') AS order_status,
                       pr.session_id AS return_session_id,
                       o.cash_session_id AS original_session_id,
                       pr.branch,
                       COALESCE(NULLIF(TRIM(uc.name), ''), uc.username, 'Cajero') AS cashier_name,
                       COALESCE(NULLIF(TRIM(ua.name), ''), ua.username, 'Admin') AS authorized_by_name,
                       pr.total_returned,
                       COALESCE(pr.notes, '') AS notes,
                       pr.created_at,
                       COALESCE((
                           SELECT GROUP_CONCAT(CONCAT(pri.quantity, 'x ', COALESCE(p.name, CONCAT('#', pri.product_id))) SEPARATOR ' | ')
                           FROM pos_return_items pri
                           LEFT JOIN products p ON p.id = pri.product_id
                           WHERE pri.return_id = pr.id
                       ), '') AS items_summary
                FROM pos_returns pr
                LEFT JOIN orders o ON o.id = pr.order_id
                LEFT JOIN users uc ON uc.id = pr.processed_by
                LEFT JOIN users ua ON ua.id = pr.authorized_by
                {where}
                ORDER BY pr.created_at DESC, pr.id DESC;";

            using var cmd = new MySqlCommand(sql, conn);
            if (sessionId.HasValue)
            {
                cmd.Parameters.AddWithValue("@sid", sessionId.Value);
            }
            else
            {
                cmd.Parameters.AddWithValue("@dFrom", dateFrom.Date);
                cmd.Parameters.AddWithValue("@dTo", dateTo.Date);
                if (!string.IsNullOrWhiteSpace(branchFilter) && !branchFilter.Equals("all", StringComparison.OrdinalIgnoreCase) && !branchFilter.Equals("Todas", StringComparison.OrdinalIgnoreCase))
                    cmd.Parameters.AddWithValue("@branch", branchFilter.Trim());
            }

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new PosReturnReportDto
                {
                    ReturnId = r.GetInt64("return_id"),
                    OrderId = r.GetInt64("order_id"),
                    OrderCreatedAt = r.IsDBNull(r.GetOrdinal("order_created_at")) ? null : r.GetDateTime("order_created_at"),
                    OrderStatus = r.GetString("order_status"),
                    ReturnSessionId = r.IsDBNull(r.GetOrdinal("return_session_id")) ? null : r.GetInt64("return_session_id"),
                    OriginalSessionId = r.IsDBNull(r.GetOrdinal("original_session_id")) ? null : r.GetInt64("original_session_id"),
                    Branch = r.GetString("branch"),
                    CashierName = r.GetString("cashier_name"),
                    AuthorizedByName = r.GetString("authorized_by_name"),
                    TotalReturned = r.GetDecimal("total_returned"),
                    Notes = r.GetString("notes"),
                    CreatedAt = r.GetDateTime("created_at"),
                    ItemsSummary = r.GetString("items_summary")
                });
            }
            return list;
        }

        public List<PosReturnItemDetailDto> GetPosReturnItems(long returnId)
        {
            var list = new List<PosReturnItemDetailDto>();
            using var conn = DbConfig.GetConnection();
            EnsureOrderSplitColumns(conn);

            using var cmd = new MySqlCommand(@"
                SELECT pri.product_id,
                       COALESCE(p.barcode, '') AS barcode,
                       COALESCE(p.name, CONCAT('Producto #', pri.product_id)) AS product_name,
                       pri.quantity,
                       pri.unit_price,
                       pri.line_total
                FROM pos_return_items pri
                LEFT JOIN products p ON p.id = pri.product_id
                WHERE pri.return_id = @rid
                ORDER BY pri.id ASC;", conn);
            cmd.Parameters.AddWithValue("@rid", returnId);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new PosReturnItemDetailDto
                {
                    ProductId = r.GetInt64("product_id"),
                    Barcode = r.GetString("barcode"),
                    ProductName = r.GetString("product_name"),
                    Quantity = r.GetInt32("quantity"),
                    UnitPrice = r.GetDecimal("unit_price"),
                    LineTotal = r.GetDecimal("line_total")
                });
            }
            return list;
        }

        public List<ProfitabilityRowDto> GetProfitabilityReport(string? branchFilter, DateTime dateFrom, DateTime dateTo, string? search = null)
        {
            var list = new List<ProfitabilityRowDto>();
            using var conn = DbConfig.GetConnection();
            EnsureOrderSplitColumns(conn);

            bool filterBranch = !string.IsNullOrWhiteSpace(branchFilter) &&
                                !branchFilter.Equals("all", StringComparison.OrdinalIgnoreCase) &&
                                !branchFilter.Equals("Todas", StringComparison.OrdinalIgnoreCase);

            string branchClause = filterBranch ? " AND COALESCE(o.branch, 'Principal') = @branch " : "";
            string searchClause = !string.IsNullOrWhiteSpace(search)
                ? " AND (p.name LIKE @q OR COALESCE(p.barcode, '') LIKE @q OR COALESCE(p.category, '') LIKE @q) "
                : "";

            string sql = $@"
                SELECT oi.product_id,
                       COALESCE(p.barcode, '') AS barcode,
                       COALESCE(p.name, CONCAT('Producto #', oi.product_id)) AS product_name,
                       COALESCE(NULLIF(TRIM(p.category), ''), 'Sin Categoría') AS category,
                       COALESCE(o.branch, 'Principal') AS branch,
                       COALESCE(p.cost, 0) AS unit_cost,
                       SUM(oi.quantity) AS qty_sold,
                       SUM(oi.quantity * oi.price) AS gross_sales,
                       COALESCE((
                           SELECT SUM(pri.quantity)
                           FROM pos_return_items pri
                           INNER JOIN pos_returns pr ON pr.id = pri.return_id
                           WHERE pri.product_id = oi.product_id
                             AND pr.branch = COALESCE(o.branch, 'Principal')
                             AND DATE(pr.created_at) BETWEEN @dFrom AND @dTo
                       ), 0) AS qty_returned,
                       COALESCE((
                           SELECT SUM(pri.line_total)
                           FROM pos_return_items pri
                           INNER JOIN pos_returns pr ON pr.id = pri.return_id
                           WHERE pri.product_id = oi.product_id
                             AND pr.branch = COALESCE(o.branch, 'Principal')
                             AND DATE(pr.created_at) BETWEEN @dFrom AND @dTo
                       ), 0) AS returned_amount
                FROM order_items oi
                INNER JOIN orders o ON o.id = oi.order_id
                LEFT JOIN products p ON p.id = oi.product_id
                WHERE DATE(o.created_at) BETWEEN @dFrom AND @dTo
                  AND o.status IN ('completado', 'devolucion_parcial', 'anulada')
                  {branchClause}
                  {searchClause}
                GROUP BY oi.product_id, p.barcode, p.name, p.category, COALESCE(o.branch, 'Principal'), p.cost
                ORDER BY (SUM(oi.quantity * oi.price) - COALESCE(p.cost, 0) * SUM(oi.quantity)) DESC, product_name ASC;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@dFrom", dateFrom.Date);
            cmd.Parameters.AddWithValue("@dTo", dateTo.Date);
            if (filterBranch)
                cmd.Parameters.AddWithValue("@branch", branchFilter!.Trim());
            if (!string.IsNullOrWhiteSpace(search))
                cmd.Parameters.AddWithValue("@q", $"%{search.Trim()}%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new ProfitabilityRowDto
                {
                    ProductId = r.GetInt64("product_id"),
                    Barcode = r.GetString("barcode"),
                    ProductName = r.GetString("product_name"),
                    Category = r.GetString("category"),
                    Branch = r.GetString("branch"),
                    UnitCost = r.GetDecimal("unit_cost"),
                    QtySold = r.GetInt32("qty_sold"),
                    GrossSalesAmount = r.GetDecimal("gross_sales"),
                    QtyReturned = r.GetInt32("qty_returned"),
                    ReturnedAmount = r.GetDecimal("returned_amount")
                });
            }
            return list;
        }
    }
}
