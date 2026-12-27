using System;
using System.Collections.Generic;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class BranchTransferService
    {
        public List<BranchTransferDto> GetTransfers(string branch, string statusFilter = "all", DateTime? dateFrom = null, DateTime? dateTo = null)
        {
            var list = new List<BranchTransferDto>();
            using var conn = DbConfig.GetConnection();

            string sql = @"
                SELECT bt.id, bt.from_branch, bt.to_branch, bt.status, COALESCE(bt.notes, '') AS notes,
                       bt.created_by, COALESCE(u1.username, 'N/A') AS created_by_name,
                       bt.received_by, COALESCE(u2.username, '') AS received_by_name,
                       bt.created_at, bt.received_at
                FROM branch_transfers bt
                LEFT JOIN users u1 ON bt.created_by = u1.id
                LEFT JOIN users u2 ON bt.received_by = u2.id
                WHERE (bt.from_branch = @branch OR bt.to_branch = @branch) ";

            if (!string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "all")
            {
                sql += " AND bt.status = @status ";
            }

            if (dateFrom.HasValue && dateTo.HasValue)
            {
                sql += " AND DATE(bt.created_at) BETWEEN @dFrom AND @dTo ";
            }

            sql += " ORDER BY bt.id DESC LIMIT 200;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            if (!string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "all")
            {
                cmd.Parameters.AddWithValue("@status", statusFilter);
            }
            if (dateFrom.HasValue && dateTo.HasValue)
            {
                cmd.Parameters.AddWithValue("@dFrom", dateFrom.Value.Date);
                cmd.Parameters.AddWithValue("@dTo", dateTo.Value.Date);
            }

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new BranchTransferDto
                {
                    Id = r.GetInt64("id"),
                    FromBranch = r.GetString("from_branch"),
                    ToBranch = r.GetString("to_branch"),
                    Status = r.GetString("status"),
                    Notes = r.GetString("notes"),
                    CreatedBy = r.GetInt64("created_by"),
                    CreatedByName = r.GetString("created_by_name"),
                    ReceivedBy = r.IsDBNull(r.GetOrdinal("received_by")) ? null : r.GetInt64("received_by"),
                    ReceivedByName = r.GetString("received_by_name"),
                    CreatedAt = r.GetDateTime("created_at"),
                    ReceivedAt = r.IsDBNull(r.GetOrdinal("received_at")) ? null : r.GetDateTime("received_at")
                });
            }

            return list;
        }

        public List<BranchTransferDto> GetPendingTransfers(string? branch = null)
        {
            var list = new List<BranchTransferDto>();
            using var conn = DbConfig.GetConnection();

            string branchFilter = !string.IsNullOrWhiteSpace(branch)
                ? " AND (bt.from_branch = @branch OR bt.to_branch = @branch) "
                : "";

            string sql = $@"
                SELECT bt.id, bt.from_branch, bt.to_branch, bt.status, COALESCE(bt.notes, '') AS notes,
                       bt.created_by, COALESCE(u1.username, 'N/A') AS created_by_name,
                       bt.received_by, COALESCE(u2.username, '') AS received_by_name,
                       bt.created_at, bt.received_at
                FROM branch_transfers bt
                LEFT JOIN users u1 ON bt.created_by = u1.id
                LEFT JOIN users u2 ON bt.received_by = u2.id
                WHERE bt.status = 'pendiente'
                {branchFilter}
                ORDER BY bt.id DESC LIMIT 100;";

            using var cmd = new MySqlCommand(sql, conn);
            if (!string.IsNullOrWhiteSpace(branch))
                cmd.Parameters.AddWithValue("@branch", branch);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new BranchTransferDto
                {
                    Id = r.GetInt64("id"),
                    FromBranch = r.GetString("from_branch"),
                    ToBranch = r.GetString("to_branch"),
                    Status = r.GetString("status"),
                    Notes = r.GetString("notes"),
                    CreatedBy = r.GetInt64("created_by"),
                    CreatedByName = r.GetString("created_by_name"),
                    ReceivedBy = r.IsDBNull(r.GetOrdinal("received_by")) ? null : r.GetInt64("received_by"),
                    ReceivedByName = r.GetString("received_by_name"),
                    CreatedAt = r.GetDateTime("created_at"),
                    ReceivedAt = r.IsDBNull(r.GetOrdinal("received_at")) ? null : r.GetDateTime("received_at")
                });
            }
            return list;
        }

        public BranchTransferDto? GetTransferWithItems(long transferId)
        {
            using var conn = DbConfig.GetConnection();
            BranchTransferDto? dto = null;

            string sql = @"
                SELECT bt.id, bt.from_branch, bt.to_branch, bt.status, COALESCE(bt.notes, '') AS notes,
                       bt.created_by, COALESCE(u1.username, 'N/A') AS created_by_name,
                       bt.received_by, COALESCE(u2.username, '') AS received_by_name,
                       bt.created_at, bt.received_at
                FROM branch_transfers bt
                LEFT JOIN users u1 ON bt.created_by = u1.id
                LEFT JOIN users u2 ON bt.received_by = u2.id
                WHERE bt.id = @id;";

            using (var cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@id", transferId);
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    dto = new BranchTransferDto
                    {
                        Id = r.GetInt64("id"),
                        FromBranch = r.GetString("from_branch"),
                        ToBranch = r.GetString("to_branch"),
                        Status = r.GetString("status"),
                        Notes = r.GetString("notes"),
                        CreatedBy = r.GetInt64("created_by"),
                        CreatedByName = r.GetString("created_by_name"),
                        ReceivedBy = r.IsDBNull(r.GetOrdinal("received_by")) ? null : r.GetInt64("received_by"),
                        ReceivedByName = r.GetString("received_by_name"),
                        CreatedAt = r.GetDateTime("created_at"),
                        ReceivedAt = r.IsDBNull(r.GetOrdinal("received_at")) ? null : r.GetDateTime("received_at")
                    };
                }
            }

            if (dto == null) return null;

            string itemSql = @"
                SELECT bti.id, bti.transfer_id, bti.product_id,
                       COALESCE(p.barcode, '') AS barcode,
                       COALESCE(p.name, CONCAT('Producto #', bti.product_id)) AS product_name,
                       COALESCE(p.cost, 0) AS cost,
                       bti.quantity_sent, bti.quantity_received
                FROM branch_transfer_items bti
                LEFT JOIN products p ON bti.product_id = p.id
                WHERE bti.transfer_id = @tid;";

            using (var cmdItems = new MySqlCommand(itemSql, conn))
            {
                cmdItems.Parameters.AddWithValue("@tid", transferId);
                using var ri = cmdItems.ExecuteReader();
                while (ri.Read())
                {
                    dto.Items.Add(new BranchTransferItemDto
                    {
                        Id = ri.GetInt64("id"),
                        TransferId = ri.GetInt64("transfer_id"),
                        ProductId = ri.GetInt64("product_id"),
                        Barcode = ri.GetString("barcode"),
                        ProductName = ri.GetString("product_name"),
                        UnitCost = ri.GetDecimal("cost"),
                        QuantitySent = ri.GetInt32("quantity_sent"),
                        QuantityReceived = ri.IsDBNull(ri.GetOrdinal("quantity_received")) ? null : ri.GetInt32("quantity_received")
                    });
                }
            }

            return dto;
        }

        public (bool success, long transferId, string message) CreateTransfer(
            string fromBranch,
            string toBranch,
            string notes,
            List<(long productId, int quantity)> items,
            User authorizedAdmin)
        {
            if (string.IsNullOrWhiteSpace(fromBranch) || string.IsNullOrWhiteSpace(toBranch))
                return (false, 0, "Debe seleccionar sucursal de origen y destino.");
            if (fromBranch.Equals(toBranch, StringComparison.OrdinalIgnoreCase))
                return (false, 0, "La sucursal de destino debe ser distinta a la de origen.");
            if (items == null || items.Count == 0)
                return (false, 0, "Debe agregar al menos un producto al traslado.");

            using var conn = DbConfig.GetConnection();
            using var trans = conn.BeginTransaction();
            try
            {
                // 1. Verificar stock en origen (considerando branch_product_stock)
                foreach (var it in items)
                {
                    bool found = false;
                    string pName = string.Empty;
                    int stk = 0;

                    string chkSql = @"
                        SELECT p.name, COALESCE(bps.stock, IF(p.branch IS NULL, 0, p.stock), 0) AS current_stock
                        FROM products p
                        LEFT JOIN branch_product_stock bps ON bps.product_id = p.id AND bps.branch = @fromBranch
                        WHERE p.id = @pid
                        FOR UPDATE;";
                    using (var cmdChk = new MySqlCommand(chkSql, conn, trans))
                    {
                        cmdChk.Parameters.AddWithValue("@fromBranch", fromBranch);
                        cmdChk.Parameters.AddWithValue("@pid", it.productId);
                        using var r = cmdChk.ExecuteReader();
                        if (r.Read())
                        {
                            found = true;
                            pName = r.GetString("name");
                            stk = r.GetInt32("current_stock");
                        }
                    }

                    if (!found)
                    {
                        trans.Rollback();
                        return (false, 0, $"Producto #{it.productId} no encontrado.");
                    }
                    if (stk < it.quantity)
                    {
                        trans.Rollback();
                        return (false, 0, $"Stock insuficiente en {fromBranch} para '{pName}'. Disponible: {stk}, Solicitado: {it.quantity}.");
                    }
                }

                // 2. Insertar cabecera branch_transfers
                string insSql = @"
                    INSERT INTO branch_transfers (from_branch, to_branch, status, notes, created_by, created_at)
                    VALUES (@from_b, @to_b, 'pendiente', @notes, @created_by, NOW());
                    SELECT LAST_INSERT_ID();";

                long transferId;
                using (var cmdIns = new MySqlCommand(insSql, conn, trans))
                {
                    cmdIns.Parameters.AddWithValue("@from_b", fromBranch);
                    cmdIns.Parameters.AddWithValue("@to_b", toBranch);
                    cmdIns.Parameters.AddWithValue("@notes", string.IsNullOrWhiteSpace(notes) ? (object)DBNull.Value : notes.Trim());
                    cmdIns.Parameters.AddWithValue("@created_by", authorizedAdmin.Id);
                    transferId = Convert.ToInt64(cmdIns.ExecuteScalar());
                }

                // 3. Insertar ítems, descontar stock origen y registrar log
                foreach (var it in items)
                {
                    string insItemSql = @"
                        INSERT INTO branch_transfer_items (transfer_id, product_id, quantity_sent)
                        VALUES (@tid, @pid, @qty);";
                    using (var cmdItem = new MySqlCommand(insItemSql, conn, trans))
                    {
                        cmdItem.Parameters.AddWithValue("@tid", transferId);
                        cmdItem.Parameters.AddWithValue("@pid", it.productId);
                        cmdItem.Parameters.AddWithValue("@qty", it.quantity);
                        cmdItem.ExecuteNonQuery();
                    }

                    int prevStock = 0;
                    using (var cmdPrev = new MySqlCommand(@"
                        SELECT COALESCE(bps.stock, IF(p.branch IS NULL, 0, p.stock), 0)
                        FROM products p
                        LEFT JOIN branch_product_stock bps ON bps.product_id = p.id AND bps.branch = @fromBranch
                        WHERE p.id = @pid;", conn, trans))
                    {
                        cmdPrev.Parameters.AddWithValue("@fromBranch", fromBranch);
                        cmdPrev.Parameters.AddWithValue("@pid", it.productId);
                        prevStock = Convert.ToInt32(cmdPrev.ExecuteScalar());
                    }

                    using (var cmdDec = new MySqlCommand("UPDATE products SET stock = GREATEST(0, stock - @qty), updated_at = NOW() WHERE id = @pid;", conn, trans))
                    {
                        cmdDec.Parameters.AddWithValue("@qty", it.quantity);
                        cmdDec.Parameters.AddWithValue("@pid", it.productId);
                        cmdDec.ExecuteNonQuery();
                    }

                    // Sincronizar también branch_product_stock en origen
                    string syncOriginBps = @"
                        INSERT INTO branch_product_stock (product_id, branch, stock, created_at, updated_at)
                        VALUES (@pid, @branch, @newStock, NOW(), NOW())
                        ON DUPLICATE KEY UPDATE stock = @newStock, updated_at = NOW();";
                    using (var cmdBps = new MySqlCommand(syncOriginBps, conn, trans))
                    {
                        cmdBps.Parameters.AddWithValue("@pid", it.productId);
                        cmdBps.Parameters.AddWithValue("@branch", fromBranch);
                        cmdBps.Parameters.AddWithValue("@newStock", Math.Max(0, prevStock - it.quantity));
                        cmdBps.ExecuteNonQuery();
                    }

                    string logSql = @"
                        INSERT INTO inventory_log (product_id, admin_id, admin_name, branch, change_type, previous_stock, new_stock, description, created_at)
                        VALUES (@pid, @aid, @aname, @branch, 'stock_decrease', @prev, @new, @desc, NOW());";
                    using (var cmdLog = new MySqlCommand(logSql, conn, trans))
                    {
                        cmdLog.Parameters.AddWithValue("@pid", it.productId);
                        cmdLog.Parameters.AddWithValue("@aid", authorizedAdmin.Id);
                        cmdLog.Parameters.AddWithValue("@aname", authorizedAdmin.Username);
                        cmdLog.Parameters.AddWithValue("@branch", fromBranch);
                        cmdLog.Parameters.AddWithValue("@prev", prevStock);
                        cmdLog.Parameters.AddWithValue("@new", prevStock - it.quantity);
                        cmdLog.Parameters.AddWithValue("@desc", $"Envío por traslado #BT-{transferId:D4} hacia {toBranch}. Despachado: {it.quantity} uds.");
                        cmdLog.ExecuteNonQuery();
                    }

                    ProductBatchService.DeductFefo(
                        conn, trans, it.productId, fromBranch, it.quantity,
                        "TRASLADO_SALIENTE_FEFO", "branch_transfer", transferId,
                        authorizedAdmin.DisplayName,
                        $"Salida por traslado #BT-{transferId:D4} hacia {toBranch}");
                }

                trans.Commit();
                return (true, transferId, $"Traslado #BT-{transferId:D4} enviado desde {fromBranch} hacia {toBranch}.");
            }
            catch (Exception ex)
            {
                trans.Rollback();
                return (false, 0, "Error al crear traslado: " + ex.Message);
            }
        }

        public (bool success, bool hasShortage, string message) ReceiveTransfer(
            long transferId,
            List<(long itemId, int quantityReceived)> receivedItems,
            string receptionNotes,
            User authorizedAdmin)
        {
            using var conn = DbConfig.GetConnection();
            using var trans = conn.BeginTransaction();

            try
            {
                bool transferFound = false;
                string status = "", fromBranch = "", toBranch = "", existingNotes = "";
                using (var cmdT = new MySqlCommand("SELECT status, from_branch, to_branch, COALESCE(notes, '') AS notes FROM branch_transfers WHERE id = @id FOR UPDATE;", conn, trans))
                {
                    cmdT.Parameters.AddWithValue("@id", transferId);
                    using var r = cmdT.ExecuteReader();
                    if (r.Read())
                    {
                        transferFound = true;
                        status = r.GetString("status");
                        fromBranch = r.GetString("from_branch");
                        toBranch = r.GetString("to_branch");
                        existingNotes = r.GetString("notes");
                    }
                }

                if (!transferFound)
                {
                    trans.Rollback();
                    return (false, false, "Traslado no encontrado.");
                }

                if (status != "pendiente")
                {
                    trans.Rollback();
                    return (false, false, "Este traslado ya fue procesado anteriormente.");
                }

                // Validar permiso de sucursal destino para el usuario que autoriza
                bool isSuperAdmin = authorizedAdmin.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;
                if (!isSuperAdmin && !string.IsNullOrWhiteSpace(authorizedAdmin.Branch))
                {
                    if (!authorizedAdmin.Branch.Equals(toBranch, StringComparison.OrdinalIgnoreCase))
                    {
                        trans.Rollback();
                        return (false, false, $"Solo administradores de la sucursal destino ({toBranch}) o Superadmin pueden recibir este traslado.");
                    }
                }

                string finalNotes = existingNotes;
                if (!string.IsNullOrWhiteSpace(receptionNotes))
                {
                    finalNotes = string.IsNullOrWhiteSpace(finalNotes)
                        ? $"Nota Recepción: {receptionNotes.Trim()}"
                        : $"{finalNotes} | Nota Recepción: {receptionNotes.Trim()}";
                }

                using (var cmdUpd = new MySqlCommand("UPDATE branch_transfers SET status = 'recibido', received_by = @rby, received_at = NOW(), notes = @notes WHERE id = @id;", conn, trans))
                {
                    cmdUpd.Parameters.AddWithValue("@rby", authorizedAdmin.Id);
                    cmdUpd.Parameters.AddWithValue("@notes", string.IsNullOrWhiteSpace(finalNotes) ? (object)DBNull.Value : finalNotes);
                    cmdUpd.Parameters.AddWithValue("@id", transferId);
                    cmdUpd.ExecuteNonQuery();
                }

                bool hasShortage = false;

                foreach (var rec in receivedItems)
                {
                    long originProductId = 0;
                    int qtySent = 0;
                    using (var cmdGet = new MySqlCommand("SELECT product_id, quantity_sent FROM branch_transfer_items WHERE id = @iid;", conn, trans))
                    {
                        cmdGet.Parameters.AddWithValue("@iid", rec.itemId);
                        using var r = cmdGet.ExecuteReader();
                        if (r.Read())
                        {
                            originProductId = r.GetInt64("product_id");
                            qtySent = r.GetInt32("quantity_sent");
                        }
                    }

                    if (rec.quantityReceived < qtySent) hasShortage = true;

                    using (var cmdUpdItem = new MySqlCommand("UPDATE branch_transfer_items SET quantity_received = @qrec WHERE id = @iid;", conn, trans))
                    {
                        cmdUpdItem.Parameters.AddWithValue("@qrec", rec.quantityReceived);
                        cmdUpdItem.Parameters.AddWithValue("@iid", rec.itemId);
                        cmdUpdItem.ExecuteNonQuery();
                    }

                    if (rec.quantityReceived > 0 && originProductId > 0)
                    {
                        // Obtener datos del producto origen
                        string pName = "", pBarcode = "", pDesc = "", pImage = "";
                        decimal pPrice = 0, pCost = 0, pPurTax = 15, pUtil = 30, pTax = 15;
                        long? pCatId = null, pSupId = null;

                        using (var cmdOrig = new MySqlCommand(@"
                            SELECT name, COALESCE(barcode, '') AS barcode, COALESCE(description, '') AS description,
                                   COALESCE(image, '') AS image, price, cost,
                                   purchase_tax_percent, utility_percent, tax_percent,
                                   category_id, supplier_id
                            FROM products WHERE id = @pid;", conn, trans))
                        {
                            cmdOrig.Parameters.AddWithValue("@pid", originProductId);
                            using var ro = cmdOrig.ExecuteReader();
                            if (ro.Read())
                            {
                                pName = ro.GetString("name");
                                pBarcode = ro.GetString("barcode");
                                pDesc = ro.GetString("description");
                                pImage = ro.GetString("image");
                                pPrice = ro.GetDecimal("price");
                                pCost = ro.GetDecimal("cost");
                                pPurTax = ro.GetDecimal("purchase_tax_percent");
                                pUtil = ro.GetDecimal("utility_percent");
                                pTax = ro.GetDecimal("tax_percent");
                                pCatId = ro.IsDBNull(ro.GetOrdinal("category_id")) ? null : ro.GetInt64("category_id");
                                pSupId = ro.IsDBNull(ro.GetOrdinal("supplier_id")) ? null : ro.GetInt64("supplier_id");
                            }
                        }

                        // Buscar en sucursal destino por barcode o nombre
                        long destProductId = 0;
                        int destPrevStock = 0;

                        if (!string.IsNullOrWhiteSpace(pBarcode))
                        {
                            using var cmdDest = new MySqlCommand("SELECT id, stock FROM products WHERE branch = @b AND barcode = @bc LIMIT 1;", conn, trans);
                            cmdDest.Parameters.AddWithValue("@b", toBranch);
                            cmdDest.Parameters.AddWithValue("@bc", pBarcode);
                            using var rd = cmdDest.ExecuteReader();
                            if (rd.Read())
                            {
                                destProductId = rd.GetInt64("id");
                                destPrevStock = rd.GetInt32("stock");
                            }
                        }

                        if (destProductId == 0 && !string.IsNullOrWhiteSpace(pName))
                        {
                            using var cmdDest = new MySqlCommand("SELECT id, stock FROM products WHERE branch = @b AND name = @nm LIMIT 1;", conn, trans);
                            cmdDest.Parameters.AddWithValue("@b", toBranch);
                            cmdDest.Parameters.AddWithValue("@nm", pName);
                            using var rd = cmdDest.ExecuteReader();
                            if (rd.Read())
                            {
                                destProductId = rd.GetInt64("id");
                                destPrevStock = rd.GetInt32("stock");
                            }
                        }

                        // Clonar si no existe en destino
                        if (destProductId == 0)
                        {
                            // Evitar colisión de índice UNIQUE en barcode
                            object finalBarcode = DBNull.Value;
                            if (!string.IsNullOrWhiteSpace(pBarcode))
                            {
                                using var cmdChkBc = new MySqlCommand("SELECT COUNT(*) FROM products WHERE barcode = @bc;", conn, trans);
                                cmdChkBc.Parameters.AddWithValue("@bc", pBarcode);
                                long bcCount = Convert.ToInt64(cmdChkBc.ExecuteScalar());
                                if (bcCount == 0)
                                {
                                    finalBarcode = pBarcode;
                                }
                                else
                                {
                                    string suffix = new string(toBranch.Replace(" ", "").ToUpper().Take(3).ToArray());
                                    finalBarcode = $"{pBarcode}-{suffix}";
                                }
                            }

                            string cloneSql = @"
                                INSERT INTO products (
                                    name, barcode, description, image, price, cost,
                                    purchase_tax_percent, utility_percent, tax_percent,
                                    category_id, supplier_id, stock, branch, available,
                                    created_at, updated_at
                                ) VALUES (
                                    @name, @barcode, @desc, @img, @price, @cost,
                                    @ptax, @util, @tax,
                                    @cat_id, @sup_id, 0, @branch, 1,
                                    NOW(), NOW()
                                );
                                SELECT LAST_INSERT_ID();";
                            using var cmdClone = new MySqlCommand(cloneSql, conn, trans);
                            cmdClone.Parameters.AddWithValue("@name", pName);
                            cmdClone.Parameters.AddWithValue("@barcode", finalBarcode);
                            cmdClone.Parameters.AddWithValue("@desc", string.IsNullOrEmpty(pDesc) ? (object)DBNull.Value : pDesc);
                            cmdClone.Parameters.AddWithValue("@img", string.IsNullOrEmpty(pImage) ? (object)DBNull.Value : pImage);
                            cmdClone.Parameters.AddWithValue("@price", pPrice);
                            cmdClone.Parameters.AddWithValue("@cost", pCost);
                            cmdClone.Parameters.AddWithValue("@ptax", pPurTax);
                            cmdClone.Parameters.AddWithValue("@util", pUtil);
                            cmdClone.Parameters.AddWithValue("@tax", pTax);
                            cmdClone.Parameters.AddWithValue("@cat_id", pCatId.HasValue ? (object)pCatId.Value : DBNull.Value);
                            cmdClone.Parameters.AddWithValue("@sup_id", pSupId.HasValue ? (object)pSupId.Value : DBNull.Value);
                            cmdClone.Parameters.AddWithValue("@branch", toBranch);
                            destProductId = Convert.ToInt64(cmdClone.ExecuteScalar());
                            destPrevStock = 0;
                        }

                        // Sumar stock al producto en destino
                        using (var cmdInc = new MySqlCommand("UPDATE products SET stock = stock + @qty, updated_at = NOW() WHERE id = @pid;", conn, trans))
                        {
                            cmdInc.Parameters.AddWithValue("@qty", rec.quantityReceived);
                            cmdInc.Parameters.AddWithValue("@pid", destProductId);
                            cmdInc.ExecuteNonQuery();
                        }

                        // Sincronizar también branch_product_stock en destino
                        string syncDestBps = @"
                            INSERT INTO branch_product_stock (product_id, branch, stock, created_at, updated_at)
                            VALUES (@pid, @branch, @newStock, NOW(), NOW())
                            ON DUPLICATE KEY UPDATE stock = @newStock, updated_at = NOW();";
                        using (var cmdBps = new MySqlCommand(syncDestBps, conn, trans))
                        {
                            cmdBps.Parameters.AddWithValue("@pid", destProductId);
                            cmdBps.Parameters.AddWithValue("@branch", toBranch);
                            cmdBps.Parameters.AddWithValue("@newStock", destPrevStock + rec.quantityReceived);
                            cmdBps.ExecuteNonQuery();
                        }

                        string logSql = @"
                            INSERT INTO inventory_log (product_id, admin_id, admin_name, branch, change_type, previous_stock, new_stock, description, created_at)
                            VALUES (@pid, @aid, @aname, @branch, 'stock_increase', @prev, @new, @desc, NOW());";
                        using (var cmdLog = new MySqlCommand(logSql, conn, trans))
                        {
                            cmdLog.Parameters.AddWithValue("@pid", destProductId);
                            cmdLog.Parameters.AddWithValue("@aid", authorizedAdmin.Id);
                            cmdLog.Parameters.AddWithValue("@aname", authorizedAdmin.Username);
                            cmdLog.Parameters.AddWithValue("@branch", toBranch);
                            cmdLog.Parameters.AddWithValue("@prev", destPrevStock);
                            cmdLog.Parameters.AddWithValue("@new", destPrevStock + rec.quantityReceived);
                            cmdLog.Parameters.AddWithValue("@desc", $"Recepción de traslado #BT-{transferId:D4} desde {fromBranch}. Recibido: {rec.quantityReceived} uds.");
                            cmdLog.ExecuteNonQuery();
                        }
                    }
                }

                trans.Commit();
                string msg = hasShortage
                    ? $"Traslado #BT-{transferId:D4} recibido con FALTANTES en {toBranch}. Puede imprimir el Acta de Faltantes."
                    : $"Traslado #BT-{transferId:D4} recibido completo en {toBranch}.";

                return (true, hasShortage, msg);
            }
            catch (Exception ex)
            {
                trans.Rollback();
                return (false, false, "Error al recibir traslado: " + ex.Message);
            }
        }
    }
}
