using System;
using System.Collections.Generic;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class ProductOrderService
    {
        public (bool success, long orderId, string message) CreateOrder(ProductOrderDto order, User admin)
        {
            if (order.Items == null || order.Items.Count == 0)
                return (false, 0, "Debe agregar al menos un producto al pedido.");

            using var conn = DbConfig.GetConnection();
            using var trans = conn.BeginTransaction();

            try
            {
                string sql = @"
                    INSERT INTO product_orders (
                        admin_id, admin_name, supplier_id, status, branch, order_date, created_at, updated_at
                    ) VALUES (
                        @admin_id, @admin_name, @supplier_id, 'pending', @branch, NOW(), NOW(), NOW()
                    );
                    SELECT LAST_INSERT_ID();";

                long orderId;
                using (var cmd = new MySqlCommand(sql, conn, trans))
                {
                    cmd.Parameters.AddWithValue("@admin_id", admin.Id);
                    cmd.Parameters.AddWithValue("@admin_name", admin.DisplayName);
                    cmd.Parameters.AddWithValue("@supplier_id", order.SupplierId);
                    cmd.Parameters.AddWithValue("@branch", order.Branch);
                    orderId = Convert.ToInt64(cmd.ExecuteScalar());
                }

                foreach (var item in order.Items)
                {
                    string itemSql = @"
                        INSERT INTO product_order_items (order_id, product_id, quantity, price)
                        VALUES (@order_id, @product_id, @quantity, @price);";

                    using var cmdItem = new MySqlCommand(itemSql, conn, trans);
                    cmdItem.Parameters.AddWithValue("@order_id", orderId);
                    cmdItem.Parameters.AddWithValue("@product_id", item.ProductId);
                    cmdItem.Parameters.AddWithValue("@quantity", item.Quantity);
                    cmdItem.Parameters.AddWithValue("@price", item.Price);
                    cmdItem.ExecuteNonQuery();
                }

                trans.Commit();
                return (true, orderId, $"Pedido #{orderId} creado correctamente para la sucursal '{order.Branch}' en estado PENDIENTE.");
            }
            catch (Exception ex)
            {
                trans.Rollback();
                return (false, 0, "Error al crear pedido: " + ex.Message);
            }
        }

        public (bool success, string message) ApplyOrder(long orderId, User admin)
        {
            using var conn = DbConfig.GetConnection();
            using var trans = conn.BeginTransaction();

            try
            {
                string checkSql = "SELECT status, branch FROM product_orders WHERE id = @id FOR UPDATE;";
                using (var cmdCheck = new MySqlCommand(checkSql, conn, trans))
                {
                    cmdCheck.Parameters.AddWithValue("@id", orderId);
                    using var reader = cmdCheck.ExecuteReader();
                    if (!reader.Read())
                    {
                        return (false, $"El pedido #{orderId} no existe.");
                    }
                    var status = reader.GetString("status");
                    if (status != "pending")
                    {
                        return (false, $"El pedido #{orderId} no está pendiente (estado actual: {status}).");
                    }
                }

                string updateSql = @"
                    UPDATE product_orders 
                    SET status = 'applied',
                        applied_by = @admin_id,
                        applied_at = NOW(),
                        updated_at = NOW()
                    WHERE id = @id;";

                using (var cmdUpd = new MySqlCommand(updateSql, conn, trans))
                {
                    cmdUpd.Parameters.AddWithValue("@admin_id", admin.Id);
                    cmdUpd.Parameters.AddWithValue("@id", orderId);
                    cmdUpd.ExecuteNonQuery();
                }

                trans.Commit();
                return (true, $"Pedido #{orderId} APLICADO con éxito por {admin.DisplayName}. Ya está listo para dar entrada de mercadería.");
            }
            catch (Exception ex)
            {
                trans.Rollback();
                return (false, "Error al aplicar pedido: " + ex.Message);
            }
        }

        public List<ProductOrderDto> GetOrders(string branch, string statusFilter = "all", DateTime? dateFrom = null, DateTime? dateTo = null)
        {
            var list = new List<ProductOrderDto>();
            using var conn = DbConfig.GetConnection();
            PayablesService.EnsureSchema(conn);

            string dateClause = (dateFrom.HasValue && dateTo.HasValue)
                ? " AND DATE(po.order_date) BETWEEN @dFrom AND @dTo "
                : "";

            string sql = $@"
                SELECT po.id, po.admin_id, po.admin_name, po.supplier_id, s.name AS supplier_name,
                       po.status, po.branch, po.order_date, po.applied_at, po.applied_by, u.name AS applied_by_name
                FROM product_orders po
                LEFT JOIN suppliers s ON po.supplier_id = s.id
                LEFT JOIN users u ON po.applied_by = u.id
                WHERE (po.branch = @branch OR (po.branch IS NULL AND @branch = 'Principal'))
                  AND (@status = 'all' OR po.status = @status)
                  {dateClause}
                ORDER BY po.id DESC
                LIMIT 200;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            cmd.Parameters.AddWithValue("@status", statusFilter);
            if (dateFrom.HasValue && dateTo.HasValue)
            {
                cmd.Parameters.AddWithValue("@dFrom", dateFrom.Value.Date);
                cmd.Parameters.AddWithValue("@dTo", dateTo.Value.Date);
            }

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new ProductOrderDto
                {
                    Id = reader.GetInt64("id"),
                    AdminId = reader.IsDBNull(reader.GetOrdinal("admin_id")) ? null : reader.GetInt64("admin_id"),
                    AdminName = reader.IsDBNull(reader.GetOrdinal("admin_name")) ? null : reader.GetString("admin_name"),
                    SupplierId = reader.GetInt64("supplier_id"),
                    SupplierName = reader.IsDBNull(reader.GetOrdinal("supplier_name")) ? "Proveedor #" + reader.GetInt64("supplier_id") : reader.GetString("supplier_name"),
                    Status = reader.GetString("status"),
                    Branch = reader.IsDBNull(reader.GetOrdinal("branch")) ? branch : reader.GetString("branch"),
                    OrderDate = reader.GetDateTime("order_date"),
                    AppliedAt = reader.IsDBNull(reader.GetOrdinal("applied_at")) ? null : reader.GetDateTime("applied_at"),
                    AppliedBy = reader.IsDBNull(reader.GetOrdinal("applied_by")) ? null : reader.GetInt64("applied_by"),
                    AppliedByName = reader.IsDBNull(reader.GetOrdinal("applied_by_name")) ? null : reader.GetString("applied_by_name")
                });
            }
            return list;
        }

        public List<ProductOrderDto> GetAppliedOrdersByDate(string branch, DateTime fromDate, DateTime toDate, string search = "")
        {
            var list = new List<ProductOrderDto>();
            using var conn = DbConfig.GetConnection();
            PayablesService.EnsureSchema(conn);

            string sql = @"
                SELECT po.id, po.admin_id, po.admin_name, po.supplier_id, s.name AS supplier_name,
                       po.status, po.branch, po.order_date, po.applied_at, po.applied_by, u.name AS applied_by_name,
                       COALESCE((SELECT SUM(quantity * price) FROM product_order_items WHERE order_id = po.id), 0) AS total_amount
                FROM product_orders po
                LEFT JOIN suppliers s ON po.supplier_id = s.id
                LEFT JOIN users u ON po.applied_by = u.id
                WHERE (po.branch = @branch OR (po.branch IS NULL AND @branch = 'Principal'))
                  AND po.status IN ('applied', 'in_transit')
                  AND po.order_date >= @fromDate AND po.order_date <= @toDate
                  AND (@search = '' OR s.name LIKE @likeSearch OR CAST(po.id AS CHAR) = @search)
                ORDER BY po.id DESC
                LIMIT 100;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@branch", branch);
            cmd.Parameters.AddWithValue("@fromDate", fromDate.Date);
            cmd.Parameters.AddWithValue("@toDate", toDate.Date.AddDays(1).AddSeconds(-1));
            cmd.Parameters.AddWithValue("@search", search.Trim());
            cmd.Parameters.AddWithValue("@likeSearch", $"%{search.Trim()}%");

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var dto = new ProductOrderDto
                {
                    Id = reader.GetInt64("id"),
                    AdminId = reader.IsDBNull(reader.GetOrdinal("admin_id")) ? null : reader.GetInt64("admin_id"),
                    AdminName = reader.IsDBNull(reader.GetOrdinal("admin_name")) ? null : reader.GetString("admin_name"),
                    SupplierId = reader.GetInt64("supplier_id"),
                    SupplierName = reader.IsDBNull(reader.GetOrdinal("supplier_name")) ? "Proveedor #" + reader.GetInt64("supplier_id") : reader.GetString("supplier_name"),
                    Status = reader.GetString("status"),
                    Branch = reader.IsDBNull(reader.GetOrdinal("branch")) ? branch : reader.GetString("branch"),
                    OrderDate = reader.GetDateTime("order_date"),
                    AppliedAt = reader.IsDBNull(reader.GetOrdinal("applied_at")) ? null : reader.GetDateTime("applied_at"),
                    AppliedBy = reader.IsDBNull(reader.GetOrdinal("applied_by")) ? null : reader.GetInt64("applied_by"),
                    AppliedByName = reader.IsDBNull(reader.GetOrdinal("applied_by_name")) ? null : reader.GetString("applied_by_name")
                };
                list.Add(dto);
            }
            return list;
        }

        public ProductOrderDto? GetOrderWithItems(long orderId)
        {
            using var conn = DbConfig.GetConnection();

            string sql = @"
                SELECT po.id, po.admin_id, po.admin_name, po.supplier_id, s.name AS supplier_name,
                       po.status, po.branch, po.order_date, po.applied_at, po.applied_by, u.name AS applied_by_name
                FROM product_orders po
                LEFT JOIN suppliers s ON po.supplier_id = s.id
                LEFT JOIN users u ON po.applied_by = u.id
                WHERE po.id = @id
                LIMIT 1;";

            ProductOrderDto? order = null;
            using (var cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@id", orderId);
                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    order = new ProductOrderDto
                    {
                        Id = reader.GetInt64("id"),
                        AdminId = reader.IsDBNull(reader.GetOrdinal("admin_id")) ? null : reader.GetInt64("admin_id"),
                        AdminName = reader.IsDBNull(reader.GetOrdinal("admin_name")) ? null : reader.GetString("admin_name"),
                        SupplierId = reader.GetInt64("supplier_id"),
                        SupplierName = reader.IsDBNull(reader.GetOrdinal("supplier_name")) ? "Proveedor" : reader.GetString("supplier_name"),
                        Status = reader.GetString("status"),
                        Branch = reader.IsDBNull(reader.GetOrdinal("branch")) ? "" : reader.GetString("branch"),
                        OrderDate = reader.GetDateTime("order_date"),
                        AppliedAt = reader.IsDBNull(reader.GetOrdinal("applied_at")) ? null : reader.GetDateTime("applied_at"),
                        AppliedBy = reader.IsDBNull(reader.GetOrdinal("applied_by")) ? null : reader.GetInt64("applied_by"),
                        AppliedByName = reader.IsDBNull(reader.GetOrdinal("applied_by_name")) ? null : reader.GetString("applied_by_name")
                    };
                }
            }

            if (order != null)
            {
                string itemsSql = @"
                    SELECT poi.id, poi.order_id, poi.product_id, poi.quantity, poi.price,
                           p.name AS product_name, p.barcode
                    FROM product_order_items poi
                    LEFT JOIN products p ON poi.product_id = p.id
                    WHERE poi.order_id = @order_id;";

                using var cmdItems = new MySqlCommand(itemsSql, conn);
                cmdItems.Parameters.AddWithValue("@order_id", orderId);
                using var rItems = cmdItems.ExecuteReader();
                while (rItems.Read())
                {
                    order.Items.Add(new ProductOrderItemDto
                    {
                        Id = rItems.GetInt64("id"),
                        OrderId = rItems.GetInt64("order_id"),
                        ProductId = rItems.GetInt64("product_id"),
                        ProductName = rItems.IsDBNull(rItems.GetOrdinal("product_name")) ? "Producto #" + rItems.GetInt64("product_id") : rItems.GetString("product_name"),
                        Barcode = rItems.IsDBNull(rItems.GetOrdinal("barcode")) ? "" : rItems.GetString("barcode"),
                        Quantity = rItems.GetInt32("quantity"),
                        Price = rItems.IsDBNull(rItems.GetOrdinal("price")) ? 0 : rItems.GetDecimal("price")
                    });
                }
            }

            return order;
        }
    }
}
