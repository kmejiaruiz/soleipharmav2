using System;
using System.Collections.Generic;
using System.Text.Json;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class GoodsEntryService
    {
        public Dictionary<long, int> GetPreviouslyReceivedByOrder(long orderId)
        {
            var map = new Dictionary<long, int>();
            if (orderId <= 0) return map;

            using var conn = DbConfig.GetConnection();
            string sql = @"
                SELECT gei.product_id, COALESCE(SUM(gei.quantity_received), 0) AS total_received
                FROM goods_entry_items gei
                INNER JOIN goods_entries ge ON ge.id = gei.goods_entry_id
                WHERE ge.order_id = @order_id
                GROUP BY gei.product_id;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@order_id", orderId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                long pid = reader.GetInt64("product_id");
                int qty = Convert.ToInt32(reader["total_received"]);
                map[pid] = qty;
            }
            return map;
        }

        public (bool success, long entryId, long debitNoteId, string debitNoteType, decimal debitNoteAmount, string message) ProcessGoodsEntry(GoodsEntryDto entry, User authorizedAdmin)
        {
            if (entry.Items == null || entry.Items.Count == 0)
                return (false, 0, 0, "", 0, "No se agregaron productos a la entrada.");

            using var conn = DbConfig.GetConnection();
            PayablesService.EnsureSchema(conn);
            using var trans = conn.BeginTransaction();

            try
            {
                decimal ivaRate = 0.15m;

                // 1. Calcular totales del SISTEMA (con descuento por línea, descuento global e IVA por ítem)
                decimal rawSubtotal = 0m;
                decimal rawTax = 0m;
                foreach (var it in entry.Items)
                {
                    rawSubtotal += it.Subtotal;
                    rawTax += it.Tax;
                }
                decimal globalFactor = 1m - (Math.Clamp(entry.GlobalDiscountPercent, 0m, 100m) / 100m);
                decimal systemSubtotal = Math.Round(rawSubtotal * globalFactor, 2);
                decimal systemTax = Math.Round(rawTax * globalFactor, 2);
                decimal systemTotal = Math.Round(systemSubtotal + systemTax, 2);

                // 2. Totales de la FACTURA FÍSICA
                decimal invoiceSubtotal = Math.Round(entry.InvoiceSubtotal, 2);
                decimal invoiceTax = Math.Round(entry.InvoiceTax, 2);
                decimal invoiceTotal = Math.Round(invoiceSubtotal + invoiceTax, 2);

                long finalOrderId = entry.OrderId;

                // Si no tiene orderId asociado, crear el pedido respaldatorio
                if (finalOrderId <= 0)
                {
                    string orderSql = @"
                        INSERT INTO product_orders (
                            admin_id, admin_name, supplier_id, status, branch, applied_by, applied_at, order_date, created_at, updated_at
                        ) VALUES (
                            @admin_id, @admin_name, @supplier_id, 'received', @branch, @admin_id, NOW(), NOW(), NOW(), NOW()
                        );
                        SELECT LAST_INSERT_ID();";

                    using (var cmdOrder = new MySqlCommand(orderSql, conn, trans))
                    {
                        cmdOrder.Parameters.AddWithValue("@admin_id", authorizedAdmin.Id);
                        cmdOrder.Parameters.AddWithValue("@admin_name", authorizedAdmin.DisplayName);
                        cmdOrder.Parameters.AddWithValue("@supplier_id", entry.SupplierId);
                        cmdOrder.Parameters.AddWithValue("@branch", entry.Branch);
                        finalOrderId = Convert.ToInt64(cmdOrder.ExecuteScalar());
                    }

                    foreach (var it in entry.Items)
                    {
                        string pItemSql = @"
                            INSERT INTO product_order_items (order_id, product_id, quantity, price)
                            VALUES (@order_id, @product_id, @quantity, @price);";
                        using var cmdPItem = new MySqlCommand(pItemSql, conn, trans);
                        cmdPItem.Parameters.AddWithValue("@order_id", finalOrderId);
                        cmdPItem.Parameters.AddWithValue("@product_id", it.ProductId);
                        cmdPItem.Parameters.AddWithValue("@quantity", it.QuantityFactured);
                        cmdPItem.Parameters.AddWithValue("@price", it.UnitCost);
                        cmdPItem.ExecuteNonQuery();
                    }
                }
                else
                {
                    // Validar que no se repita el número de factura en recepciones parciales sobre el mismo pedido
                    using (var cmdInv = new MySqlCommand(@"
                        SELECT COUNT(*)
                        FROM goods_entries
                        WHERE order_id = @order_id
                          AND LOWER(TRIM(invoice_number)) = LOWER(TRIM(@invoice_number));", conn, trans))
                    {
                        cmdInv.Parameters.AddWithValue("@order_id", finalOrderId);
                        cmdInv.Parameters.AddWithValue("@invoice_number", entry.InvoiceNumber ?? "");
                        if (Convert.ToInt64(cmdInv.ExecuteScalar()) > 0)
                        {
                            trans.Rollback();
                            return (false, 0, 0, "", 0, $"La factura '{entry.InvoiceNumber}' ya fue registrada anteriormente para el Pedido #{finalOrderId}. Ingrese un número de factura diferente.");
                        }
                    }

                    // Marcar el pedido como 'in_transit' (si se mantiene en tránsito) o 'received' (cierre)
                    string nextOrderStatus = entry.KeepInTransit ? "in_transit" : "received";
                    string updOrderSql = "UPDATE product_orders SET status = @status, updated_at = NOW() WHERE id = @order_id;";
                    using var cmdUpdOrder = new MySqlCommand(updOrderSql, conn, trans);
                    cmdUpdOrder.Parameters.AddWithValue("@status", nextOrderStatus);
                    cmdUpdOrder.Parameters.AddWithValue("@order_id", finalOrderId);
                    cmdUpdOrder.ExecuteNonQuery();
                }

                // Cargar ítems originales del pedido y lo recibido previamente (para tránsito y detección de productos fuera de pedido)
                var originalOrderQtys = new Dictionary<long, int>();
                var prevReceivedMap = new Dictionary<long, int>();
                if (entry.OrderId > 0)
                {
                    using (var cmdOrig = new MySqlCommand(
                        "SELECT product_id, quantity FROM product_order_items WHERE order_id = @order_id;", conn, trans))
                    {
                        cmdOrig.Parameters.AddWithValue("@order_id", finalOrderId);
                        using var rOrig = cmdOrig.ExecuteReader();
                        while (rOrig.Read())
                        {
                            long pid = rOrig.GetInt64("product_id");
                            int q = rOrig.GetInt32("quantity");
                            originalOrderQtys[pid] = originalOrderQtys.TryGetValue(pid, out int cur) ? cur + q : q;
                        }
                    }

                    using (var cmdPrevRec = new MySqlCommand(@"
                        SELECT gei.product_id, COALESCE(SUM(gei.quantity_received), 0) AS total_received
                        FROM goods_entry_items gei
                        INNER JOIN goods_entries ge ON ge.id = gei.goods_entry_id
                        WHERE ge.order_id = @order_id
                        GROUP BY gei.product_id;", conn, trans))
                    {
                        cmdPrevRec.Parameters.AddWithValue("@order_id", finalOrderId);
                        using var rPrev = cmdPrevRec.ExecuteReader();
                        while (rPrev.Read())
                        {
                            prevReceivedMap[rPrev.GetInt64("product_id")] = Convert.ToInt32(rPrev["total_received"]);
                        }
                    }
                }

                bool isCredit = string.Equals(entry.PaymentCondition, "Crédito", StringComparison.OrdinalIgnoreCase);
                int creditDays = isCredit ? Math.Max(1, entry.CreditDays) : 0;
                DateTime? dueDate = isCredit ? (entry.DueDate ?? DateTime.Today.AddDays(creditDays)) : null;
                decimal initialPaid = isCredit ? 0m : systemTotal;
                string payStatus = isCredit ? "Pendiente" : "Pagada";

                // 3. Crear registro en goods_entries
                string entrySql = @"
                    INSERT INTO goods_entries (
                        order_id, invoice_number, supplier_id, branch,
                        invoice_subtotal, invoice_tax,
                        system_subtotal, system_tax, system_total,
                        iva_rate, notes, created_by, received_by,
                        payment_condition, credit_days, due_date, paid_amount, payment_status, global_discount_percent,
                        created_at, updated_at
                    ) VALUES (
                        @order_id, @invoice_number, @supplier_id, @branch,
                        @invoice_subtotal, @invoice_tax,
                        @system_subtotal, @system_tax, @system_total,
                        @iva_rate, @notes, @created_by, @received_by,
                        @payment_condition, @credit_days, @due_date, @paid_amount, @payment_status, @global_disc,
                        NOW(), NOW()
                    );
                    SELECT LAST_INSERT_ID();";

                long entryId;
                using (var cmd = new MySqlCommand(entrySql, conn, trans))
                {
                    cmd.Parameters.AddWithValue("@order_id", finalOrderId);
                    cmd.Parameters.AddWithValue("@invoice_number", entry.InvoiceNumber);
                    cmd.Parameters.AddWithValue("@supplier_id", entry.SupplierId);
                    cmd.Parameters.AddWithValue("@branch", entry.Branch);
                    cmd.Parameters.AddWithValue("@invoice_subtotal", invoiceSubtotal);
                    cmd.Parameters.AddWithValue("@invoice_tax", invoiceTax);
                    cmd.Parameters.AddWithValue("@system_subtotal", systemSubtotal);
                    cmd.Parameters.AddWithValue("@system_tax", systemTax);
                    cmd.Parameters.AddWithValue("@system_total", systemTotal);
                    cmd.Parameters.AddWithValue("@iva_rate", ivaRate);
                    cmd.Parameters.AddWithValue("@notes", entry.Notes ?? "");
                    cmd.Parameters.AddWithValue("@created_by", authorizedAdmin.Id);
                    cmd.Parameters.AddWithValue("@received_by", AuthService.CurrentUser?.Id ?? authorizedAdmin.Id);
                    cmd.Parameters.AddWithValue("@payment_condition", isCredit ? "Crédito" : "Contado");
                    cmd.Parameters.AddWithValue("@credit_days", creditDays);
                    cmd.Parameters.AddWithValue("@due_date", dueDate.HasValue ? dueDate.Value.Date : DBNull.Value);
                    cmd.Parameters.AddWithValue("@paid_amount", initialPaid);
                    cmd.Parameters.AddWithValue("@payment_status", payStatus);
                    cmd.Parameters.AddWithValue("@global_disc", Math.Clamp(entry.GlobalDiscountPercent, 0m, 100m));
                    entryId = Convert.ToInt64(cmd.ExecuteScalar());
                }

                // 4. Procesar ítems, actualizar stock y detectar excesos de cantidad
                var qtyExcessDetails = new List<object>();
                decimal qtyExtraCost = 0;

                foreach (var item in entry.Items)
                {
                    string itemSql = @"
                        INSERT INTO goods_entry_items (
                            goods_entry_id, product_id, quantity_ordered,
                            quantity_received, quantity_factured, quantity_bonus, discount_percent, unit_cost,
                            item_iva_rate, missing_reason
                        ) VALUES (
                            @goods_entry_id, @product_id, @qty_ordered,
                            @qty_received, @qty_factured, @qty_bonus, @disc_pct, @unit_cost,
                            @item_iva_rate, @missing_reason
                        );";

                    using (var cmdItem = new MySqlCommand(itemSql, conn, trans))
                    {
                        cmdItem.Parameters.AddWithValue("@goods_entry_id", entryId);
                        cmdItem.Parameters.AddWithValue("@product_id", item.ProductId);
                        cmdItem.Parameters.AddWithValue("@qty_ordered", item.QuantityOrdered);
                        cmdItem.Parameters.AddWithValue("@qty_received", item.QuantityReceived);
                        cmdItem.Parameters.AddWithValue("@qty_factured", item.QuantityFactured);
                        cmdItem.Parameters.AddWithValue("@qty_bonus", Math.Max(0, item.QuantityBonus));
                        cmdItem.Parameters.AddWithValue("@disc_pct", Math.Clamp(item.DiscountPercent, 0m, 100m));
                        cmdItem.Parameters.AddWithValue("@unit_cost", item.UnitCost);
                        cmdItem.Parameters.AddWithValue("@item_iva_rate", item.ItemIvaRate);
                        cmdItem.Parameters.AddWithValue("@missing_reason", item.MissingReason ?? "");
                        cmdItem.ExecuteNonQuery();
                    }

                    bool isOutsideOrder = (entry.OrderId > 0 && !originalOrderQtys.ContainsKey(item.ProductId)) || item.IsOutsideOrder;
                    int originalOrd = originalOrderQtys.TryGetValue(item.ProductId, out int oo) ? oo : item.QuantityOrdered;
                    int prevRec = prevReceivedMap.TryGetValue(item.ProductId, out int pr) ? pr : 0;
                    int remainingOrdered = isOutsideOrder ? 0 : Math.Max(0, originalOrd - prevRec);

                    // El producto fuera de pedido (azul) se excluye del inventario; para productos pedidos, el excedente sobre el saldo pendiente tampoco suma al inventario
                    int stockToCredit = 0;
                    if (!isOutsideOrder)
                    {
                        int baseReceived = (originalOrd > 0 && item.QuantityReceived > remainingOrdered)
                            ? remainingOrdered
                            : item.QuantityReceived;
                        stockToCredit = baseReceived + Math.Max(0, item.QuantityBonus);
                    }

                    if (stockToCredit > 0)
                    {
                        int prevStock = 0;
                        using (var cmdPrev = new MySqlCommand(@"
                            SELECT COALESCE(bps.stock, p.stock, 0)
                            FROM products p
                            LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                            WHERE p.id = @pid
                            LIMIT 1;", conn, trans))
                        {
                            cmdPrev.Parameters.AddWithValue("@branch", entry.Branch);
                            cmdPrev.Parameters.AddWithValue("@pid", item.ProductId);
                            object? pv = cmdPrev.ExecuteScalar();
                            if (pv != null && pv != DBNull.Value)
                                prevStock = Convert.ToInt32(pv);
                        }

                        decimal newCostWithIva = Math.Round(item.UnitCost * (1 + ivaRate), 2);

                        string updateProductSql = @"
                            UPDATE products 
                            SET stock = stock + @qty_rec,
                                cost = @unit_cost,
                                updated_at = NOW()
                            WHERE id = @pid;";

                        using (var cmdUpd = new MySqlCommand(updateProductSql, conn, trans))
                        {
                            cmdUpd.Parameters.AddWithValue("@qty_rec", stockToCredit);
                            cmdUpd.Parameters.AddWithValue("@unit_cost", newCostWithIva);
                            cmdUpd.Parameters.AddWithValue("@pid", item.ProductId);
                            cmdUpd.ExecuteNonQuery();
                        }

                        string updateBranchStockSql = @"
                            INSERT INTO branch_product_stock (product_id, branch, stock, created_at, updated_at)
                            VALUES (@pid, @branch, @qty_rec, NOW(), NOW())
                            ON DUPLICATE KEY UPDATE stock = stock + @qty_rec, updated_at = NOW();";

                        using (var cmdBStock = new MySqlCommand(updateBranchStockSql, conn, trans))
                        {
                            cmdBStock.Parameters.AddWithValue("@pid", item.ProductId);
                            cmdBStock.Parameters.AddWithValue("@branch", entry.Branch);
                            cmdBStock.Parameters.AddWithValue("@qty_rec", stockToCredit);
                            cmdBStock.ExecuteNonQuery();
                        }

                        string kardexSql = @"
                            INSERT INTO inventory_log (
                                product_id, admin_id, admin_name, branch, change_type,
                                previous_stock, new_stock, description, created_at
                            ) VALUES (
                                @pid, @aid, @aname, @branch, 'stock_increase',
                                @prev, @new, @desc, NOW()
                            );";
                        using (var cmdKdx = new MySqlCommand(kardexSql, conn, trans))
                        {
                            cmdKdx.Parameters.AddWithValue("@pid", item.ProductId);
                            cmdKdx.Parameters.AddWithValue("@aid", authorizedAdmin.Id);
                            cmdKdx.Parameters.AddWithValue("@aname", authorizedAdmin.Username);
                            cmdKdx.Parameters.AddWithValue("@branch", entry.Branch);
                            cmdKdx.Parameters.AddWithValue("@prev", prevStock);
                            cmdKdx.Parameters.AddWithValue("@new", prevStock + stockToCredit);
                            cmdKdx.Parameters.AddWithValue("@desc", $"Entrada de Mercadería #{entryId} (Factura: {entry.InvoiceNumber}, Pedido #{finalOrderId}). Ingresado: {stockToCredit} uds.");
                            cmdKdx.ExecuteNonQuery();
                        }

                        if (!string.IsNullOrWhiteSpace(item.BatchNumber))
                        {
                            ProductBatchService.RegisterBatch(
                                conn, trans, item.ProductId, entry.Branch,
                                item.BatchNumber!, item.ExpirationDate ?? DateTime.Today.AddYears(1),
                                stockToCredit, entryId, entry.SupplierId);
                        }
                    }

                    // Detectar producto fuera de pedido (azul) o EXCESO de cantidad sobre lo pendiente
                    if (isOutsideOrder && item.QuantityReceived > 0)
                    {
                        decimal itemRate = item.ItemIvaRate >= 0 ? item.ItemIvaRate : ivaRate;
                        decimal extraCostNoIva = item.QuantityReceived * item.EffectiveUnitCost;
                        decimal extraCostConIva = Math.Round(extraCostNoIva * (1 + itemRate), 2);
                        qtyExtraCost += extraCostConIva;

                        qtyExcessDetails.Add(new
                        {
                            product_id = item.ProductId,
                            product_name = item.ProductName + " [Fuera de Pedido]",
                            ordered_qty = 0,
                            received_qty = item.QuantityReceived,
                            excess_qty = item.QuantityReceived,
                            unit_cost = item.EffectiveUnitCost,
                            extra_cost = extraCostNoIva,
                            extra_cost_iva = extraCostConIva,
                            iva_rate = itemRate,
                            outside_order = true
                        });
                    }
                    else if (!isOutsideOrder && originalOrd > 0 && item.QuantityReceived > remainingOrdered)
                    {
                        int excessQty = item.QuantityReceived - remainingOrdered;
                        decimal extraCostNoIva = excessQty * item.EffectiveUnitCost;
                        decimal extraCostConIva = Math.Round(extraCostNoIva * (1 + ivaRate), 2);
                        qtyExtraCost += extraCostConIva;

                        qtyExcessDetails.Add(new
                        {
                            product_id = item.ProductId,
                            product_name = item.ProductName,
                            ordered_qty = remainingOrdered,
                            received_qty = item.QuantityReceived,
                            excess_qty = excessQty,
                            unit_cost = item.EffectiveUnitCost,
                            extra_cost = extraCostNoIva,
                            extra_cost_iva = extraCostConIva,
                            iva_rate = ivaRate,
                            outside_order = false
                        });
                    }
                }

                // 5. Directivas de Soleipharma para NOTAS DE DÉBITO
                bool hasCostDiff = invoiceTotal > systemTotal;        // Factura > Sistema
                bool hasQtyExcess = qtyExcessDetails.Count > 0;       // Exceso en cantidades recibidas

                long debitNoteId = 0;
                string noteType = "";
                decimal totalDebitAmount = 0;

                if (hasCostDiff || hasQtyExcess)
                {
                    decimal costDifference = hasCostDiff ? Math.Round(invoiceTotal - systemTotal, 2) : 0;
                    qtyExtraCost = Math.Round(qtyExtraCost, 2);
                    totalDebitAmount = Math.Round(costDifference + qtyExtraCost, 2);

                    if (hasCostDiff && hasQtyExcess)
                        noteType = "both";
                    else if (hasQtyExcess)
                        noteType = "quantities";
                    else
                        noteType = "costs";

                    string jsonDetails = qtyExcessDetails.Count > 0 ? JsonSerializer.Serialize(qtyExcessDetails) : "";

                    string debitSql = @"
                        INSERT INTO debit_notes (
                            goods_entry_id, order_id, supplier_id, type,
                            cost_difference, qty_extra_cost, total_amount, details,
                            created_by, created_at, updated_at
                        ) VALUES (
                            @goods_entry_id, @order_id, @supplier_id, @type,
                            @cost_diff, @qty_extra, @total_amount, @details,
                            @created_by, NOW(), NOW()
                        );
                        SELECT LAST_INSERT_ID();";

                    using (var cmdDebit = new MySqlCommand(debitSql, conn, trans))
                    {
                        cmdDebit.Parameters.AddWithValue("@goods_entry_id", entryId);
                        cmdDebit.Parameters.AddWithValue("@order_id", finalOrderId);
                        cmdDebit.Parameters.AddWithValue("@supplier_id", entry.SupplierId);
                        cmdDebit.Parameters.AddWithValue("@type", noteType);
                        cmdDebit.Parameters.AddWithValue("@cost_diff", costDifference);
                        cmdDebit.Parameters.AddWithValue("@qty_extra", qtyExtraCost);
                        cmdDebit.Parameters.AddWithValue("@total_amount", totalDebitAmount);
                        cmdDebit.Parameters.AddWithValue("@details", string.IsNullOrEmpty(jsonDetails) ? (object)DBNull.Value : jsonDetails);
                        cmdDebit.Parameters.AddWithValue("@created_by", authorizedAdmin.Id);
                        debitNoteId = Convert.ToInt64(cmdDebit.ExecuteScalar());
                    }
                }

                trans.Commit();

                string successMsg = $"Entrada #{entryId} de Pedido #{finalOrderId} autorizada por '{authorizedAdmin.DisplayName}' y guardada con éxito.";
                if (debitNoteId > 0)
                {
                    string tipoDesc = noteType switch
                    {
                        "both" => "Costos mayores y Exceso de Cantidades",
                        "quantities" => "Exceso de Cantidades recibidas",
                        _ => "Costos de factura mayores al sistema"
                    };
                    successMsg += $"\n\n📋 ¡ATENCIÓN! Se generó automáticamente la NOTA DE DÉBITO #{debitNoteId} ({noteType.ToUpper()}) por un total de C$ {totalDebitAmount:N2} por discrepancia en: {tipoDesc}.";
                }

                return (true, entryId, debitNoteId, noteType, totalDebitAmount, successMsg);
            }
            catch (Exception ex)
            {
                trans.Rollback();
                return (false, 0, 0, "", 0, "Error al registrar entrada: " + ex.Message);
            }
        }
        // ═══════════════════════════════════════════════════════════
        // Cargar una entrada histórica con todos sus datos para visualizar
        // ═══════════════════════════════════════════════════════════

        public (bool found, long entryId, long orderId, string invoiceNumber, string supplierName,
                string branch, DateTime date, string receivedBy, string authorizedBy,
                decimal subtotal, decimal tax, decimal total, decimal invoiceTotal,
                long debitNoteId, string debitNoteType, decimal debitNoteAmount,
                List<GoodsEntryItemDto> items) LoadEntryById(long entryId)
        {
            var items = new List<GoodsEntryItemDto>();
            try
            {
                using var conn = Database.DbConfig.GetConnection();

                // Cargar datos de la entrada
                string sql = @"
                    SELECT ge.id, ge.order_id, ge.invoice_number,
                           COALESCE(s.name, 'N/A') AS supplier_name,
                           ge.branch,
                           ge.system_subtotal, ge.system_tax, ge.system_total,
                           ROUND(ge.invoice_subtotal + ge.invoice_tax, 2) AS invoice_total,
                           COALESCE(u1.username, 'N/A') AS received_by,
                           COALESCE(u2.username, 'N/A') AS authorized_by,
                           ge.created_at
                    FROM goods_entries ge
                    LEFT JOIN suppliers s ON ge.supplier_id = s.id
                    LEFT JOIN users u1 ON ge.received_by = u1.id
                    LEFT JOIN users u2 ON ge.created_by = u2.id
                    WHERE ge.id = @id;";

                long orderId = 0;
                string invoiceNumber = "", supplierName = "", branch = "", receivedBy = "", authorizedBy = "";
                DateTime date = DateTime.Now;
                decimal subtotal = 0, tax = 0, total = 0, invoiceTotal = 0;

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", entryId);
                    using var reader = cmd.ExecuteReader();
                    if (!reader.Read())
                        return (false, 0, 0, "", "", "", DateTime.Now, "", "", 0, 0, 0, 0, 0, "", 0, items);

                    orderId = Convert.ToInt64(reader["order_id"]);
                    invoiceNumber = reader["invoice_number"]?.ToString() ?? "";
                    supplierName = reader["supplier_name"]?.ToString() ?? "";
                    branch = reader["branch"]?.ToString() ?? "";
                    receivedBy = reader["received_by"]?.ToString() ?? "";
                    authorizedBy = reader["authorized_by"]?.ToString() ?? "";
                    subtotal = Convert.ToDecimal(reader["system_subtotal"]);
                    tax = Convert.ToDecimal(reader["system_tax"]);
                    total = Convert.ToDecimal(reader["system_total"]);
                    invoiceTotal = reader["invoice_total"] != DBNull.Value ? Convert.ToDecimal(reader["invoice_total"]) : total;
                    date = Convert.ToDateTime(reader["created_at"]);
                }

                // Cargar ítems
                string itemsSql = @"
                    SELECT gei.product_id, COALESCE(p.barcode, '') AS barcode,
                           COALESCE(p.name, 'Producto') AS product_name,
                           gei.quantity_ordered, gei.quantity_factured,
                           gei.quantity_received, gei.unit_cost
                    FROM goods_entry_items gei
                    LEFT JOIN products p ON gei.product_id = p.id
                    WHERE gei.goods_entry_id = @eid;";

                using (var cmdItems = new MySqlCommand(itemsSql, conn))
                {
                    cmdItems.Parameters.AddWithValue("@eid", entryId);
                    using var rdr = cmdItems.ExecuteReader();
                    while (rdr.Read())
                    {
                        items.Add(new GoodsEntryItemDto
                        {
                            ProductId = Convert.ToInt64(rdr["product_id"]),
                            Barcode = rdr["barcode"]?.ToString() ?? "",
                            ProductName = rdr["product_name"]?.ToString() ?? "",
                            QuantityOrdered = Convert.ToInt32(rdr["quantity_ordered"]),
                            QuantityFactured = rdr["quantity_factured"] != DBNull.Value ? Convert.ToInt32(rdr["quantity_factured"]) : 0,
                            QuantityReceived = Convert.ToInt32(rdr["quantity_received"]),
                            UnitCost = Convert.ToDecimal(rdr["unit_cost"])
                        });
                    }
                }

                // Cargar nota de débito si existe
                long debitNoteId = 0;
                string debitNoteType = "";
                decimal debitNoteAmount = 0;

                string debitSql = @"
                    SELECT id, type, total_amount
                    FROM debit_notes
                    WHERE goods_entry_id = @eid
                    LIMIT 1;";

                using (var cmdDebit = new MySqlCommand(debitSql, conn))
                {
                    cmdDebit.Parameters.AddWithValue("@eid", entryId);
                    using var rdrDebit = cmdDebit.ExecuteReader();
                    if (rdrDebit.Read())
                    {
                        debitNoteId = Convert.ToInt64(rdrDebit["id"]);
                        debitNoteType = rdrDebit["type"]?.ToString() ?? "";
                        debitNoteAmount = Convert.ToDecimal(rdrDebit["total_amount"]);
                    }
                }

                return (true, entryId, orderId, invoiceNumber, supplierName, branch, date,
                        receivedBy, authorizedBy, subtotal, tax, total, invoiceTotal,
                        debitNoteId, debitNoteType, debitNoteAmount, items);
            }
            catch
            {
                return (false, 0, 0, "", "", "", DateTime.Now, "", "", 0, 0, 0, 0, 0, "", 0, items);
            }
        }

        // Cargar nota de débito completa
        public (bool found, long id, long orderId, string supplierName, string branch,
                decimal invoiceTotal, decimal systemTotal, string type, decimal costDiff,
                decimal qtyExtra, decimal totalAmount, string details, string createdBy, DateTime date) LoadDebitNote(long entryId)
        {
            try
            {
                using var conn = Database.DbConfig.GetConnection();
                string sql = @"
                    SELECT dn.id, dn.order_id, dn.type, dn.cost_difference, dn.qty_extra_cost,
                           dn.total_amount, COALESCE(dn.details, '') AS details,
                           COALESCE(s.name, 'N/A') AS supplier_name,
                           COALESCE(ge.branch, '') AS branch,
                           ROUND(ge.invoice_subtotal + ge.invoice_tax, 2) AS invoice_total,
                           ge.system_total,
                           COALESCE(u.username, 'N/A') AS created_by, dn.created_at
                    FROM debit_notes dn
                    LEFT JOIN goods_entries ge ON dn.goods_entry_id = ge.id
                    LEFT JOIN suppliers s ON dn.supplier_id = s.id
                    LEFT JOIN users u ON dn.created_by = u.id
                    WHERE dn.goods_entry_id = @eid
                    LIMIT 1;";

                using var cmd = new MySqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@eid", entryId);
                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    return (true,
                        Convert.ToInt64(reader["id"]),
                        Convert.ToInt64(reader["order_id"]),
                        reader["supplier_name"]?.ToString() ?? "",
                        reader["branch"]?.ToString() ?? "",
                        reader["invoice_total"] != DBNull.Value ? Convert.ToDecimal(reader["invoice_total"]) : 0,
                        reader["system_total"] != DBNull.Value ? Convert.ToDecimal(reader["system_total"]) : 0,
                        reader["type"]?.ToString() ?? "",
                        Convert.ToDecimal(reader["cost_difference"]),
                        Convert.ToDecimal(reader["qty_extra_cost"]),
                        Convert.ToDecimal(reader["total_amount"]),
                        reader["details"]?.ToString() ?? "",
                        reader["created_by"]?.ToString() ?? "",
                        Convert.ToDateTime(reader["created_at"]));
                }
                return (false, 0, 0, "", "", 0, 0, "", 0, 0, 0, "", "", DateTime.Now);
            }
            catch
            {
                return (false, 0, 0, "", "", 0, 0, "", 0, 0, 0, "", "", DateTime.Now);
            }
        }

        public (bool success, long bonusEntryId, string message) ProcessBonusEntry(
            long supplierId,
            string referenceNumber,
            string branch,
            string? notes,
            List<GoodsEntryItemDto> items,
            User authorizedAdmin)
        {
            if (items == null || items.Count == 0)
                return (false, 0, "No se agregaron productos bonificados.");

            using var conn = DbConfig.GetConnection();
            PayablesService.EnsureSchema(conn);
            using var trans = conn.BeginTransaction();

            try
            {
                int totalUnits = 0;
                foreach (var it in items)
                {
                    if (it.QuantityBonus <= 0)
                        return (false, 0, $"La cantidad bonificada de '{it.ProductName}' debe ser mayor a 0.");
                    totalUnits += it.QuantityBonus;
                }

                string refVal = string.IsNullOrWhiteSpace(referenceNumber)
                    ? $"BON-{DateTime.Now:yyyyMMddHHmmss}"
                    : referenceNumber.Trim();

                long bonusEntryId;
                using (var cmd = new MySqlCommand(@"
                    INSERT INTO bonus_entries (
                        reference_number, supplier_id, branch, total_units, notes, created_by, received_by, created_at
                    ) VALUES (
                        @ref, @sup_id, @branch, @total_units, @notes, @created_by, @received_by, NOW()
                    );
                    SELECT LAST_INSERT_ID();", conn, trans))
                {
                    cmd.Parameters.AddWithValue("@ref", refVal);
                    cmd.Parameters.AddWithValue("@sup_id", supplierId);
                    cmd.Parameters.AddWithValue("@branch", branch);
                    cmd.Parameters.AddWithValue("@total_units", totalUnits);
                    cmd.Parameters.AddWithValue("@notes", notes ?? "");
                    cmd.Parameters.AddWithValue("@created_by", authorizedAdmin.Id);
                    cmd.Parameters.AddWithValue("@received_by", AuthService.CurrentUser?.Id ?? authorizedAdmin.Id);
                    bonusEntryId = Convert.ToInt64(cmd.ExecuteScalar());
                }

                foreach (var item in items)
                {
                    using (var cmdItem = new MySqlCommand(@"
                        INSERT INTO bonus_entry_items (
                            bonus_entry_id, product_id, quantity_bonus, batch_number, expiration_date
                        ) VALUES (
                            @bid, @pid, @qty, @batch, @exp
                        );", conn, trans))
                    {
                        cmdItem.Parameters.AddWithValue("@bid", bonusEntryId);
                        cmdItem.Parameters.AddWithValue("@pid", item.ProductId);
                        cmdItem.Parameters.AddWithValue("@qty", item.QuantityBonus);
                        cmdItem.Parameters.AddWithValue("@batch", string.IsNullOrWhiteSpace(item.BatchNumber) ? DBNull.Value : item.BatchNumber.Trim());
                        cmdItem.Parameters.AddWithValue("@exp", item.ExpirationDate.HasValue ? item.ExpirationDate.Value.Date : DBNull.Value);
                        cmdItem.ExecuteNonQuery();
                    }

                    int prevStock = 0;
                    using (var cmdPrev = new MySqlCommand(@"
                        SELECT COALESCE(bps.stock, p.stock, 0)
                        FROM products p
                        LEFT JOIN branch_product_stock bps ON p.id = bps.product_id AND bps.branch = @branch
                        WHERE p.id = @pid
                        LIMIT 1;", conn, trans))
                    {
                        cmdPrev.Parameters.AddWithValue("@branch", branch);
                        cmdPrev.Parameters.AddWithValue("@pid", item.ProductId);
                        object? pv = cmdPrev.ExecuteScalar();
                        if (pv != null && pv != DBNull.Value)
                            prevStock = Convert.ToInt32(pv);
                    }

                    using (var cmdUpd = new MySqlCommand(
                        "UPDATE products SET stock = stock + @qty, updated_at = NOW() WHERE id = @pid;", conn, trans))
                    {
                        cmdUpd.Parameters.AddWithValue("@qty", item.QuantityBonus);
                        cmdUpd.Parameters.AddWithValue("@pid", item.ProductId);
                        cmdUpd.ExecuteNonQuery();
                    }

                    using (var cmdBStock = new MySqlCommand(@"
                        INSERT INTO branch_product_stock (product_id, branch, stock, created_at, updated_at)
                        VALUES (@pid, @branch, @qty, NOW(), NOW())
                        ON DUPLICATE KEY UPDATE stock = stock + @qty, updated_at = NOW();", conn, trans))
                    {
                        cmdBStock.Parameters.AddWithValue("@pid", item.ProductId);
                        cmdBStock.Parameters.AddWithValue("@branch", branch);
                        cmdBStock.Parameters.AddWithValue("@qty", item.QuantityBonus);
                        cmdBStock.ExecuteNonQuery();
                    }

                    using (var cmdKdx = new MySqlCommand(@"
                        INSERT INTO inventory_log (
                            product_id, admin_id, admin_name, branch, change_type,
                            previous_stock, new_stock, description, created_at
                        ) VALUES (
                            @pid, @aid, @aname, @branch, 'stock_increase',
                            @prev, @new, @desc, NOW()
                        );", conn, trans))
                    {
                        cmdKdx.Parameters.AddWithValue("@pid", item.ProductId);
                        cmdKdx.Parameters.AddWithValue("@aid", authorizedAdmin.Id);
                        cmdKdx.Parameters.AddWithValue("@aname", authorizedAdmin.Username);
                        cmdKdx.Parameters.AddWithValue("@branch", branch);
                        cmdKdx.Parameters.AddWithValue("@prev", prevStock);
                        cmdKdx.Parameters.AddWithValue("@new", prevStock + item.QuantityBonus);
                        cmdKdx.Parameters.AddWithValue("@desc", $"Entrada por Bonificación #{bonusEntryId} (Ref: {refVal}). Ingresado: {item.QuantityBonus} uds.");
                        cmdKdx.ExecuteNonQuery();
                    }

                    if (!string.IsNullOrWhiteSpace(item.BatchNumber))
                    {
                        ProductBatchService.RegisterBatch(
                            conn, trans, item.ProductId, branch,
                            item.BatchNumber!, item.ExpirationDate ?? DateTime.Today.AddYears(1),
                            item.QuantityBonus, 0, supplierId);
                    }
                }

                trans.Commit();
                return (true, bonusEntryId, $"Entrada por Bonificación #{bonusEntryId} ({totalUnits} uds.) registrada con éxito.");
            }
            catch (Exception ex)
            {
                trans.Rollback();
                return (false, 0, "Error al guardar entrada por bonificación: " + ex.Message);
            }
        }

        public (bool found, long id, string referenceNumber, string supplierName, string branch,
                DateTime date, string receivedBy, string authorizedBy, int totalUnits, string notes,
                List<GoodsEntryItemDto> items) LoadBonusEntryById(long bonusEntryId)
        {
            var items = new List<GoodsEntryItemDto>();
            try
            {
                using var conn = DbConfig.GetConnection();
                PayablesService.EnsureSchema(conn);

                string sql = @"
                    SELECT be.id, be.reference_number, COALESCE(s.name, 'N/A') AS supplier_name,
                           be.branch, be.created_at, be.total_units, COALESCE(be.notes, '') AS notes,
                           COALESCE(NULLIF(TRIM(ur.name), ''), ur.username, 'Usuario') AS received_by_name,
                           COALESCE(NULLIF(TRIM(ua.name), ''), ua.username, 'Admin') AS authorized_by_name
                    FROM bonus_entries be
                    LEFT JOIN suppliers s ON be.supplier_id = s.id
                    LEFT JOIN users ur ON be.received_by = ur.id
                    LEFT JOIN users ua ON be.created_by = ua.id
                    WHERE be.id = @id
                    LIMIT 1;";

                long id = 0;
                string refNum = "", supName = "", branch = "", recBy = "", authBy = "", notes = "";
                DateTime dt = DateTime.Now;
                int totalUnits = 0;

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", bonusEntryId);
                    using var r = cmd.ExecuteReader();
                    if (!r.Read())
                        return (false, 0, "", "", "", DateTime.Now, "", "", 0, "", items);

                    id = Convert.ToInt64(r["id"]);
                    refNum = r["reference_number"]?.ToString() ?? "";
                    supName = r["supplier_name"]?.ToString() ?? "";
                    branch = r["branch"]?.ToString() ?? "";
                    dt = Convert.ToDateTime(r["created_at"]);
                    totalUnits = Convert.ToInt32(r["total_units"]);
                    notes = r["notes"]?.ToString() ?? "";
                    recBy = r["received_by_name"]?.ToString() ?? "";
                    authBy = r["authorized_by_name"]?.ToString() ?? "";
                }

                string itemsSql = @"
                    SELECT bei.product_id, COALESCE(p.barcode, '') AS barcode,
                           COALESCE(p.name, CONCAT('Producto #', bei.product_id)) AS product_name,
                           bei.quantity_bonus, bei.batch_number, bei.expiration_date
                    FROM bonus_entry_items bei
                    LEFT JOIN products p ON bei.product_id = p.id
                    WHERE bei.bonus_entry_id = @bid;";

                using (var cmdIt = new MySqlCommand(itemsSql, conn))
                {
                    cmdIt.Parameters.AddWithValue("@bid", bonusEntryId);
                    using var ri = cmdIt.ExecuteReader();
                    while (ri.Read())
                    {
                        items.Add(new GoodsEntryItemDto
                        {
                            ProductId = Convert.ToInt64(ri["product_id"]),
                            Barcode = ri["barcode"]?.ToString() ?? "",
                            ProductName = ri["product_name"]?.ToString() ?? "",
                            QuantityBonus = Convert.ToInt32(ri["quantity_bonus"]),
                            BatchNumber = ri["batch_number"] == DBNull.Value ? null : ri["batch_number"].ToString(),
                            ExpirationDate = ri["expiration_date"] == DBNull.Value ? null : Convert.ToDateTime(ri["expiration_date"])
                        });
                    }
                }

                return (true, id, refNum, supName, branch, dt, recBy, authBy, totalUnits, notes, items);
            }
            catch
            {
                return (false, 0, "", "", "", DateTime.Now, "", "", 0, "", items);
            }
        }

        public List<(long ProductId, string ProductName, decimal OldCost, decimal NewCostWithIva, decimal CurrentPrice, decimal TaxPercent)> GetCostIncreases(
            string branch,
            List<GoodsEntryItemDto> items)
        {
            var increases = new List<(long, string, decimal, decimal, decimal, decimal)>();
            if (items == null || items.Count == 0) return increases;

            try
            {
                using var conn = DbConfig.GetConnection();
                foreach (var it in items)
                {
                    if (it.IsOutsideOrder || it.QuantityReceived <= 0) continue;
                    decimal newCostIva = Math.Round(it.EffectiveUnitCost * (1m + it.ItemIvaRate), 2);
                    using var cmd = new MySqlCommand(@"
                        SELECT p.cost, p.price, COALESCE(p.tax_percent, 15) AS tax_pct
                        FROM products p
                        WHERE p.id = @pid
                        LIMIT 1;", conn);
                    cmd.Parameters.AddWithValue("@pid", it.ProductId);
                    using var r = cmd.ExecuteReader();
                    if (r.Read())
                    {
                        decimal oldCost = r.IsDBNull(0) ? 0m : r.GetDecimal(0);
                        decimal curPrice = r.IsDBNull(1) ? 0m : r.GetDecimal(1);
                        decimal taxPct = r.IsDBNull(2) ? 15m : r.GetDecimal(2);
                        if (oldCost > 0 && newCostIva > oldCost + 0.01m)
                        {
                            increases.Add((it.ProductId, it.ProductName, oldCost, newCostIva, curPrice, taxPct));
                        }
                    }
                }
            }
            catch { }
            return increases;
        }
    }
}
