using System;
using System.Collections.Generic;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class PayablesService
    {
        private static bool _schemaEnsured;

        public static void EnsureSchema(MySqlConnection conn)
        {
            if (_schemaEnsured) return;

            EnsureColumn(conn, "goods_entries", "payment_condition", "VARCHAR(20) NOT NULL DEFAULT 'Contado'");
            EnsureColumn(conn, "goods_entries", "credit_days", "INT NOT NULL DEFAULT 0");
            EnsureColumn(conn, "goods_entries", "due_date", "DATE NULL");
            EnsureColumn(conn, "goods_entries", "paid_amount", "DECIMAL(12,2) NOT NULL DEFAULT 0.00");
            EnsureColumn(conn, "goods_entries", "payment_status", "VARCHAR(20) NOT NULL DEFAULT 'Pagada'");
            EnsureColumn(conn, "goods_entries", "global_discount_percent", "DECIMAL(5,2) NOT NULL DEFAULT 0.00");
            EnsureColumn(conn, "goods_entry_items", "quantity_bonus", "INT NOT NULL DEFAULT 0");
            EnsureColumn(conn, "goods_entry_items", "discount_percent", "DECIMAL(5,2) NOT NULL DEFAULT 0.00");

            try
            {
                using var cmdEnum = new MySqlCommand(@"
                    ALTER TABLE product_orders
                    MODIFY COLUMN status ENUM('pending','applied','in_transit','received') NOT NULL DEFAULT 'pending';", conn);
                cmdEnum.ExecuteNonQuery();

                using var cmdFix = new MySqlCommand(@"
                    UPDATE product_orders
                    SET status = 'in_transit'
                    WHERE status = '' AND id IN (SELECT DISTINCT order_id FROM goods_entries);", conn);
                cmdFix.ExecuteNonQuery();
            }
            catch { }

            using (var cmd = new MySqlCommand(@"
                CREATE TABLE IF NOT EXISTS supplier_payments (
                    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                    goods_entry_id BIGINT UNSIGNED NOT NULL,
                    supplier_id BIGINT UNSIGNED NOT NULL,
                    branch VARCHAR(120) NOT NULL,
                    amount DECIMAL(12,2) NOT NULL,
                    payment_method VARCHAR(50) NOT NULL DEFAULT 'Efectivo',
                    reference VARCHAR(120) NULL,
                    notes VARCHAR(300) NULL,
                    paid_by BIGINT UNSIGNED NULL,
                    paid_by_name VARCHAR(150) NULL,
                    payment_date DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    INDEX idx_sp_entry (goods_entry_id),
                    INDEX idx_sp_sup (supplier_id)
                );", conn))
            {
                cmd.ExecuteNonQuery();
            }

            using (var cmd = new MySqlCommand(@"
                CREATE TABLE IF NOT EXISTS bonus_entries (
                    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                    reference_number VARCHAR(100) NOT NULL,
                    supplier_id BIGINT UNSIGNED NOT NULL,
                    branch VARCHAR(120) NOT NULL,
                    total_units INT NOT NULL DEFAULT 0,
                    notes VARCHAR(300) NULL,
                    created_by BIGINT UNSIGNED NULL,
                    received_by BIGINT UNSIGNED NULL,
                    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    INDEX idx_be_branch (branch),
                    INDEX idx_be_sup (supplier_id)
                );
                CREATE TABLE IF NOT EXISTS bonus_entry_items (
                    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                    bonus_entry_id BIGINT UNSIGNED NOT NULL,
                    product_id BIGINT UNSIGNED NOT NULL,
                    quantity_bonus INT NOT NULL DEFAULT 0,
                    batch_number VARCHAR(100) NULL,
                    expiration_date DATE NULL,
                    INDEX idx_bei_entry (bonus_entry_id)
                );", conn))
            {
                cmd.ExecuteNonQuery();
            }

            _schemaEnsured = true;
        }

        private static void EnsureColumn(MySqlConnection conn, string table, string col, string def)
        {
            using var chk = new MySqlCommand(@"
                SELECT COUNT(*) FROM information_schema.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @t AND COLUMN_NAME = @c;", conn);
            chk.Parameters.AddWithValue("@t", table);
            chk.Parameters.AddWithValue("@c", col);
            if (Convert.ToInt64(chk.ExecuteScalar()) == 0)
            {
                using var alt = new MySqlCommand($"ALTER TABLE `{table}` ADD COLUMN `{col}` {def};", conn);
                alt.ExecuteNonQuery();
            }
        }

        public List<SupplierPayableDto> GetPayables(
            string branch,
            long? supplierId = null,
            string statusFilter = "Todos",
            DateTime? fromDate = null,
            DateTime? toDate = null)
        {
            var list = new List<SupplierPayableDto>();
            using var conn = DbConfig.GetConnection();
            EnsureSchema(conn);

            string where = " WHERE ge.branch = @branch AND ge.payment_condition = 'Crédito' ";
            if (supplierId.HasValue && supplierId.Value > 0)
                where += " AND ge.supplier_id = @supId ";

            if (fromDate.HasValue && toDate.HasValue)
                where += " AND ge.created_at >= @fromDate AND ge.created_at <= @toDate ";

            if (statusFilter == "Pendiente")
                where += " AND ge.payment_status = 'Pendiente' ";
            else if (statusFilter == "Abonado")
                where += " AND ge.payment_status = 'Parcial' ";
            else if (statusFilter == "Liquidado" || statusFilter == "Pagadas")
                where += " AND ge.payment_status = 'Pagada' ";
            else if (statusFilter == "Pendiente / Abonado" || statusFilter == "Pendientes")
                where += " AND ge.payment_status IN ('Pendiente', 'Parcial') ";
            else if (statusFilter == "Vencidas")
                where += " AND ge.payment_status IN ('Pendiente', 'Parcial') AND ge.due_date IS NOT NULL AND ge.due_date < CURDATE() ";

            string sql = $@"
                SELECT ge.id, ge.order_id, COALESCE(ge.invoice_number, '') AS inv, ge.supplier_id,
                       COALESCE(s.name, 'Sin Proveedor') AS sup_name, ge.branch,
                       ge.created_at, ge.due_date, ge.credit_days,
                       ge.system_total, ge.paid_amount, ge.payment_status,
                       COALESCE(ge.notes, '') AS notes,
                       COALESCE(NULLIF(TRIM(uAuth.name), ''), uAuth.username, 'Admin') AS auth_name,
                       COALESCE(NULLIF(TRIM(uRec.name), ''), uRec.username, 'Usuario') AS rec_name
                FROM goods_entries ge
                LEFT JOIN suppliers s ON s.id = ge.supplier_id
                LEFT JOIN users uAuth ON uAuth.id = ge.created_by
                LEFT JOIN users uRec ON uRec.id = ge.received_by
                {where}
                ORDER BY
                    (CASE WHEN ge.payment_status = 'Pagada' THEN 1 ELSE 0 END) ASC,
                    ge.due_date ASC, ge.id DESC;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            if (supplierId.HasValue && supplierId.Value > 0)
                cmd.Parameters.AddWithValue("@supId", supplierId.Value);
            if (fromDate.HasValue && toDate.HasValue)
            {
                cmd.Parameters.AddWithValue("@fromDate", fromDate.Value.Date);
                cmd.Parameters.AddWithValue("@toDate", toDate.Value.Date.AddDays(1).AddSeconds(-1));
            }

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new SupplierPayableDto
                {
                    EntryId = r.GetInt64("id"),
                    OrderId = r.IsDBNull(r.GetOrdinal("order_id")) ? 0 : r.GetInt64("order_id"),
                    InvoiceNumber = r.GetString("inv"),
                    SupplierId = r.GetInt64("supplier_id"),
                    SupplierName = r.GetString("sup_name"),
                    Branch = r.GetString("branch"),
                    EntryDate = r.GetDateTime("created_at"),
                    DueDate = r.IsDBNull(r.GetOrdinal("due_date")) ? null : r.GetDateTime("due_date"),
                    CreditDays = r.GetInt32("credit_days"),
                    TotalAmount = r.GetDecimal("system_total"),
                    PaidAmount = r.GetDecimal("paid_amount"),
                    PaymentStatus = r.GetString("payment_status"),
                    Notes = r.GetString("notes"),
                    AuthorizedByName = r.GetString("auth_name"),
                    ReceivedByName = r.GetString("rec_name")
                });
            }
            return list;
        }

        public List<(long Id, long EntryId, string InvoiceNumber, string SupplierName, DateTime PaymentDate, decimal Amount, string Method, string Reference, string PaidByName, string Notes)> GetAllPaymentsHistory(
            string branch,
            long? supplierId = null,
            DateTime? fromDate = null,
            DateTime? toDate = null)
        {
            var list = new List<(long, long, string, string, DateTime, decimal, string, string, string, string)>();
            using var conn = DbConfig.GetConnection();
            EnsureSchema(conn);

            string where = " WHERE sp.branch = @branch ";
            if (supplierId.HasValue && supplierId.Value > 0)
                where += " AND sp.supplier_id = @supId ";
            if (fromDate.HasValue && toDate.HasValue)
                where += " AND sp.payment_date >= @fromDate AND sp.payment_date <= @toDate ";

            string sql = $@"
                SELECT sp.id, sp.goods_entry_id, COALESCE(ge.invoice_number, '') AS inv,
                       COALESCE(s.name, 'Sin Proveedor') AS sup_name,
                       sp.payment_date, sp.amount, sp.payment_method,
                       COALESCE(sp.reference, '') AS reference,
                       COALESCE(sp.paid_by_name, 'Admin') AS paid_by_name,
                       COALESCE(sp.notes, '') AS notes
                FROM supplier_payments sp
                LEFT JOIN goods_entries ge ON ge.id = sp.goods_entry_id
                LEFT JOIN suppliers s ON s.id = sp.supplier_id
                {where}
                ORDER BY sp.payment_date DESC, sp.id DESC
                LIMIT 300;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            if (supplierId.HasValue && supplierId.Value > 0)
                cmd.Parameters.AddWithValue("@supId", supplierId.Value);
            if (fromDate.HasValue && toDate.HasValue)
            {
                cmd.Parameters.AddWithValue("@fromDate", fromDate.Value.Date);
                cmd.Parameters.AddWithValue("@toDate", toDate.Value.Date.AddDays(1).AddSeconds(-1));
            }

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add((
                    r.GetInt64("id"),
                    r.GetInt64("goods_entry_id"),
                    r.GetString("inv"),
                    r.GetString("sup_name"),
                    r.GetDateTime("payment_date"),
                    r.GetDecimal("amount"),
                    r.GetString("payment_method"),
                    r.GetString("reference"),
                    r.GetString("paid_by_name"),
                    r.GetString("notes")
                ));
            }
            return list;
        }

        public List<SupplierPaymentDto> GetPaymentsForEntry(long goodsEntryId)
        {
            var list = new List<SupplierPaymentDto>();
            using var conn = DbConfig.GetConnection();
            EnsureSchema(conn);

            using var cmd = new MySqlCommand(@"
                SELECT id, goods_entry_id, amount, payment_method, COALESCE(reference, '') AS reference,
                       COALESCE(notes, '') AS notes, COALESCE(paid_by_name, 'Admin') AS paid_by_name, payment_date
                FROM supplier_payments
                WHERE goods_entry_id = @eid
                ORDER BY payment_date DESC, id DESC;", conn);
            cmd.Parameters.AddWithValue("@eid", goodsEntryId);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new SupplierPaymentDto
                {
                    Id = r.GetInt64("id"),
                    GoodsEntryId = r.GetInt64("goods_entry_id"),
                    Amount = r.GetDecimal("amount"),
                    PaymentMethod = r.GetString("payment_method"),
                    Reference = r.GetString("reference"),
                    Notes = r.GetString("notes"),
                    PaidByName = r.GetString("paid_by_name"),
                    PaymentDate = r.GetDateTime("payment_date")
                });
            }
            return list;
        }

        public (bool success, string message) RegisterPayment(
            long goodsEntryId,
            decimal amount,
            string paymentMethod,
            string reference,
            string notes,
            User authorizedAdmin)
        {
            if (amount <= 0)
                return (false, "El monto del abono debe ser mayor a 0.");

            try
            {
                using var conn = DbConfig.GetConnection();
                EnsureSchema(conn);
                using var trans = conn.BeginTransaction();

                long supplierId;
                string branch;
                decimal total;
                decimal paid;

                using (var chk = new MySqlCommand(@"
                    SELECT supplier_id, branch, system_total, paid_amount
                    FROM goods_entries WHERE id = @eid FOR UPDATE;", conn, trans))
                {
                    chk.Parameters.AddWithValue("@eid", goodsEntryId);
                    using var r = chk.ExecuteReader();
                    if (!r.Read())
                        return (false, "No se encontró la factura de entrada.");
                    supplierId = r.GetInt64("supplier_id");
                    branch = r.GetString("branch");
                    total = r.GetDecimal("system_total");
                    paid = r.GetDecimal("paid_amount");
                }

                decimal balance = Math.Max(0m, total - paid);
                if (balance <= 0)
                    return (false, "Esta factura ya está pagada en su totalidad.");
                if (amount > balance + 0.01m)
                    return (false, $"El abono ({DbConfig.CurrencySymbol} {amount:N2}) excede el saldo pendiente ({DbConfig.CurrencySymbol} {balance:N2}).");

                decimal newPaid = Math.Min(total, Math.Round(paid + amount, 2));
                string newStatus = (total - newPaid) <= 0.01m ? "Pagada" : "Parcial";
                if (newStatus == "Pagada") newPaid = total;

                using (var ins = new MySqlCommand(@"
                    INSERT INTO supplier_payments (
                        goods_entry_id, supplier_id, branch, amount, payment_method, reference, notes, paid_by, paid_by_name, payment_date, created_at
                    ) VALUES (
                        @eid, @supId, @branch, @amt, @method, @ref, @notes, @by, @byName, NOW(), NOW()
                    );", conn, trans))
                {
                    ins.Parameters.AddWithValue("@eid", goodsEntryId);
                    ins.Parameters.AddWithValue("@supId", supplierId);
                    ins.Parameters.AddWithValue("@branch", branch);
                    ins.Parameters.AddWithValue("@amt", Math.Round(amount, 2));
                    ins.Parameters.AddWithValue("@method", string.IsNullOrWhiteSpace(paymentMethod) ? "Efectivo" : paymentMethod.Trim());
                    ins.Parameters.AddWithValue("@ref", reference?.Trim() ?? "");
                    ins.Parameters.AddWithValue("@notes", notes?.Trim() ?? "");
                    ins.Parameters.AddWithValue("@by", authorizedAdmin.Id);
                    ins.Parameters.AddWithValue("@byName", authorizedAdmin.DisplayName);
                    ins.ExecuteNonQuery();
                }

                using (var upd = new MySqlCommand(@"
                    UPDATE goods_entries
                    SET paid_amount = @paid, payment_status = @status, updated_at = NOW()
                    WHERE id = @eid;", conn, trans))
                {
                    upd.Parameters.AddWithValue("@paid", newPaid);
                    upd.Parameters.AddWithValue("@status", newStatus);
                    upd.Parameters.AddWithValue("@eid", goodsEntryId);
                    upd.ExecuteNonQuery();
                }

                trans.Commit();
                return (true, newStatus == "Pagada"
                    ? "Factura liquidada completamente."
                    : $"Abono registrado. Nuevo saldo: {DbConfig.CurrencySymbol} {total - newPaid:N2}");
            }
            catch (Exception ex)
            {
                return (false, DbConfig.FormatError(ex, "Error al registrar abono"));
            }
        }

        public List<(long ReturnId, string ReturnNumber, DateTime Date, decimal TotalAmount, string Reason)> GetAvailableReturnCredits(long supplierId, string branch)
        {
            var list = new List<(long, string, DateTime, decimal, string)>();
            try
            {
                using var conn = DbConfig.GetConnection();
                EnsureSchema(conn);

                using var cmd = new MySqlCommand(@"
                    SELECT sr.id, COALESCE(sr.return_number, CONCAT('DEV-', sr.id)) AS rnum,
                           sr.created_at, COALESCE(sr.total_cost, 0) AS tot, COALESCE(sr.reason, '') AS reason
                    FROM supplier_returns sr
                    WHERE sr.supplier_id = @supId
                      AND sr.branch = @branch
                      AND COALESCE(sr.total_cost, 0) > 0
                      AND NOT EXISTS (
                          SELECT 1 FROM supplier_payments sp WHERE sp.reference = CONCAT('DEV-', sr.id)
                      )
                    ORDER BY sr.id DESC;", conn);
                cmd.Parameters.AddWithValue("@supId", supplierId);
                cmd.Parameters.AddWithValue("@branch", branch);

                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    list.Add((r.GetInt64(0), r.GetString(1), r.GetDateTime(2), r.GetDecimal(3), r.GetString(4)));
                }
            }
            catch
            {
                // Si la tabla supplier_returns aún no existe, devolver lista vacía
            }
            return list;
        }

        public (bool success, string message) ApplyReturnCredit(long goodsEntryId, long returnId, string returnNumber, decimal returnTotal, User authorizedAdmin)
        {
            if (returnTotal <= 0)
                return (false, "La devolución seleccionada no tiene monto válido.");

            try
            {
                using var conn = DbConfig.GetConnection();
                EnsureSchema(conn);
                using var chk = new MySqlCommand("SELECT system_total, paid_amount FROM goods_entries WHERE id = @eid LIMIT 1;", conn);
                chk.Parameters.AddWithValue("@eid", goodsEntryId);
                using var r = chk.ExecuteReader();
                if (!r.Read()) return (false, "No se encontró la factura.");
                decimal balance = Math.Max(0m, r.GetDecimal(0) - r.GetDecimal(1));
                r.Close();

                if (balance <= 0) return (false, "La factura ya está pagada.");
                decimal roundedReturn = Math.Round(returnTotal, 2);
                decimal roundedBalance = Math.Round(balance, 2);
                if (Math.Abs(roundedReturn - roundedBalance) > 0.01m)
                {
                    return (false, $"Rechazado por consistencia contable: el monto de la devolución ({DbConfig.CurrencySymbol} {roundedReturn:N2}) debe ser exactamente igual al saldo pendiente de la factura ({DbConfig.CurrencySymbol} {roundedBalance:N2}).");
                }

                return RegisterPayment(
                    goodsEntryId,
                    roundedBalance,
                    "Nota de Crédito / Devolución",
                    $"DEV-{returnId}",
                    $"Aplicación de devolución {returnNumber}",
                    authorizedAdmin);
            }
            catch (Exception ex)
            {
                return (false, DbConfig.FormatError(ex, "Error al aplicar devolución"));
            }
        }
    }
}
