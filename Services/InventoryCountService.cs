using System;
using System.Collections.Generic;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class InventoryCountService
    {
        public (bool success, long countId, string message) SaveOrApplyCount(InventoryCountDto count, bool applyImmediately)
        {
            if (count.Items == null || count.Items.Count == 0)
                return (false, 0, "No hay productos en el conteo.");

            using var conn = DbConfig.GetConnection();
            using var trans = conn.BeginTransaction();

            try
            {
                string countNumber = string.IsNullOrWhiteSpace(count.CountNumber)
                    ? $"CNT-{DateTime.Now:yyyyMMdd-HHmmss}"
                    : count.CountNumber;

                int totalCounted = 0;
                int totalDiscrepancies = 0;
                decimal netCostDiff = 0;

                foreach (var it in count.Items)
                {
                    totalCounted++;
                    if (it.Difference != 0)
                    {
                        totalDiscrepancies++;
                        netCostDiff += it.TotalCostDiff;
                    }
                }

                string status = applyImmediately ? "aplicado" : "preliminar";

                string countSql = @"
                    INSERT INTO inventory_counts (
                        count_number, branch, status, notes,
                        created_by, applied_by,
                        total_items_counted, total_discrepancies,
                        net_cost_difference, applied_at,
                        created_at, updated_at
                    ) VALUES (
                        @count_number, @branch, @status, @notes,
                        @created_by, @applied_by,
                        @total_items_counted, @total_discrepancies,
                        @net_cost_difference, @applied_at,
                        NOW(), NOW()
                    );
                    SELECT LAST_INSERT_ID();";

                long countId;
                using (var cmd = new MySqlCommand(countSql, conn, trans))
                {
                    cmd.Parameters.AddWithValue("@count_number", countNumber);
                    cmd.Parameters.AddWithValue("@branch", count.Branch);
                    cmd.Parameters.AddWithValue("@status", status);
                    cmd.Parameters.AddWithValue("@notes", count.Notes ?? "");
                    cmd.Parameters.AddWithValue("@created_by", count.CreatedBy);
                    cmd.Parameters.AddWithValue("@applied_by", applyImmediately ? (object)count.CreatedBy : DBNull.Value);
                    cmd.Parameters.AddWithValue("@total_items_counted", totalCounted);
                    cmd.Parameters.AddWithValue("@total_discrepancies", totalDiscrepancies);
                    cmd.Parameters.AddWithValue("@net_cost_difference", netCostDiff);
                    cmd.Parameters.AddWithValue("@applied_at", applyImmediately ? (object)DateTime.Now : DBNull.Value);
                    countId = Convert.ToInt64(cmd.ExecuteScalar());
                }

                // Guardar items
                foreach (var item in count.Items)
                {
                    string itemSql = @"
                        INSERT INTO inventory_count_items (
                            inventory_count_id, product_id, system_stock,
                            counted_stock, difference, unit_cost, total_cost_diff,
                            notes, created_at, updated_at
                        ) VALUES (
                            @count_id, @pid, @sys_stock,
                            @cnt_stock, @diff, @cost, @total_cost_diff,
                            @notes, NOW(), NOW()
                        );";

                    using (var cmdItem = new MySqlCommand(itemSql, conn, trans))
                    {
                        cmdItem.Parameters.AddWithValue("@count_id", countId);
                        cmdItem.Parameters.AddWithValue("@pid", item.ProductId);
                        cmdItem.Parameters.AddWithValue("@sys_stock", item.SystemStock);
                        cmdItem.Parameters.AddWithValue("@cnt_stock", item.CountedStock);
                        cmdItem.Parameters.AddWithValue("@diff", item.Difference);
                        cmdItem.Parameters.AddWithValue("@cost", item.UnitCost);
                        cmdItem.Parameters.AddWithValue("@total_cost_diff", item.TotalCostDiff);
                        cmdItem.Parameters.AddWithValue("@notes", item.Notes ?? "");
                        cmdItem.ExecuteNonQuery();
                    }

                    // Si se aplica inmediatamente, actualizar el stock del sistema
                    if (applyImmediately)
                    {
                        // Actualizar products
                        string updateProdSql = "UPDATE products SET stock = @cnt_stock, updated_at = NOW() WHERE id = @pid";
                        using (var cmdUpd = new MySqlCommand(updateProdSql, conn, trans))
                        {
                            cmdUpd.Parameters.AddWithValue("@cnt_stock", item.CountedStock);
                            cmdUpd.Parameters.AddWithValue("@pid", item.ProductId);
                            cmdUpd.ExecuteNonQuery();
                        }

                        // Actualizar branch_product_stock
                        string updateBStockSql = @"
                            INSERT INTO branch_product_stock (product_id, branch, stock, created_at, updated_at)
                            VALUES (@pid, @branch, @cnt_stock, NOW(), NOW())
                            ON DUPLICATE KEY UPDATE stock = @cnt_stock, updated_at = NOW();";

                        using (var cmdBStock = new MySqlCommand(updateBStockSql, conn, trans))
                        {
                            cmdBStock.Parameters.AddWithValue("@pid", item.ProductId);
                            cmdBStock.Parameters.AddWithValue("@branch", count.Branch);
                            cmdBStock.Parameters.AddWithValue("@cnt_stock", item.CountedStock);
                            cmdBStock.ExecuteNonQuery();
                        }
                    }
                }

                trans.Commit();
                string msg = applyImmediately
                    ? $"Conteo #{countNumber} aplicado al inventario. Discrepancias corregidas: {totalDiscrepancies}. Diferencia neta: C$ {netCostDiff:N2}"
                    : $"Conteo #{countNumber} guardado como preliminar con {totalCounted} productos y {totalDiscrepancies} discrepancias.";
                return (true, countId, msg);
            }
            catch (Exception ex)
            {
                trans.Rollback();
                return (false, 0, "Error en conteo: " + ex.Message);
            }
        }
    }
}
