using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaPOS.Services
{
    public class CachedAdminEntry
    {
        public long Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
    }

    public class OfflineOrderRecord
    {
        public long LocalId { get; set; }
        public long SessionId { get; set; }
        public long CashierUserId { get; set; }
        public string CashierName { get; set; } = string.Empty;
        public string Branch { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = "efectivo";
        public decimal CashAmount { get; set; }
        public decimal CardAmount { get; set; }
        public decimal AmountPaid { get; set; }
        public decimal ChangeGiven { get; set; }
        public long? DiscountAuthorizedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<PosCartItem> Items { get; set; } = new();
    }

    public class PosOfflineService
    {
        private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

        private static string OfflineDir
        {
            get
            {
                string dir = Path.Combine(AppConfig.ConfigDirectory, "Offline");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private static string SafeBranch(string branch) =>
            string.Concat((branch ?? "Principal").Trim().Select(c => char.IsLetterOrDigit(c) ? c : '_'));

        private static string CatalogPath(string branch) =>
            Path.Combine(OfflineDir, $"catalog_{SafeBranch(branch)}.json");

        private static string OrdersPath(string branch) =>
            Path.Combine(OfflineDir, $"pending_orders_{SafeBranch(branch)}.json");

        private static string AdminsPath =>
            Path.Combine(OfflineDir, "admins_cache.json");

        public void RefreshLocalCache(PosService posService, string branch)
        {
            var products = posService.SearchPosProducts("%%%%%", branch);
            File.WriteAllText(CatalogPath(branch), JsonSerializer.Serialize(products, JsonOpts));

            var admins = new List<CachedAdminEntry>();
            using var conn = DbConfig.GetConnection();
            using var cmd = new MySqlCommand(@"
                SELECT id, username, COALESCE(email, '') AS email, COALESCE(name, '') AS name,
                       LOWER(COALESCE(role, '')) AS role, password
                FROM users
                WHERE status = 'active' AND LOWER(COALESCE(role, '')) IN ('admin', 'superadmin');", conn);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                admins.Add(new CachedAdminEntry
                {
                    Id = r.GetInt64("id"),
                    Username = r.GetString("username"),
                    Email = r.GetString("email"),
                    Name = r.GetString("name"),
                    Role = r.GetString("role"),
                    PasswordHash = r.GetString("password")
                });
            }
            File.WriteAllText(AdminsPath, JsonSerializer.Serialize(admins, JsonOpts));
        }

        public (bool success, string message, User? user) AuthenticateOffline(string userOrEmail, string password)
        {
            if (!File.Exists(AdminsPath))
                return (false, "No hay credenciales en caché local para validar sin conexión.", null);

            try
            {
                var admins = JsonSerializer.Deserialize<List<CachedAdminEntry>>(File.ReadAllText(AdminsPath)) ?? new();
                var match = admins.FirstOrDefault(a =>
                    a.Username.Equals(userOrEmail.Trim(), StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(a.Email) && a.Email.Equals(userOrEmail.Trim(), StringComparison.OrdinalIgnoreCase)));

                if (match == null || string.IsNullOrWhiteSpace(match.PasswordHash))
                    return (false, "Usuario o contraseña incorrectos.", null);

                bool valid = false;
                try
                {
                    valid = BCrypt.Net.BCrypt.Verify(password, match.PasswordHash);
                }
                catch { }

                if (!valid)
                    return (false, "Usuario o contraseña incorrectos.", null);

                return (true, "OK", new User
                {
                    Id = match.Id,
                    Username = match.Username,
                    Email = match.Email,
                    Name = match.Name,
                    Role = match.Role,
                    Status = "active"
                });
            }
            catch (Exception ex)
            {
                return (false, $"Error validando credenciales locales: {ex.Message}", null);
            }
        }

        public List<Product> LoadCachedCatalog(string branch)
        {
            var path = CatalogPath(branch);
            if (!File.Exists(path)) return new List<Product>();
            try
            {
                return JsonSerializer.Deserialize<List<Product>>(File.ReadAllText(path)) ?? new();
            }
            catch
            {
                return new List<Product>();
            }
        }

        public Product? FindCachedByBarcode(string barcode, string branch)
        {
            if (string.IsNullOrWhiteSpace(barcode)) return null;
            var bc = barcode.Trim();
            return LoadCachedCatalog(branch)
                .FirstOrDefault(p => string.Equals(p.Barcode?.Trim(), bc, StringComparison.OrdinalIgnoreCase));
        }

        public List<Product> SearchCachedProducts(string query, string branch)
        {
            var catalog = LoadCachedCatalog(branch);
            string q = (query ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(q)) return new List<Product>();
            if (q == "%%%%%") return catalog;

            return catalog
                .Where(p =>
                    (!string.IsNullOrWhiteSpace(p.Barcode) && p.Barcode.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                    p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(p.Category) && p.Category.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrWhiteSpace(p.Brand) && p.Brand.Contains(q, StringComparison.OrdinalIgnoreCase)))
                .Take(60)
                .ToList();
        }

        public List<OfflineOrderRecord> LoadPendingOrders(string branch)
        {
            var path = OrdersPath(branch);
            if (!File.Exists(path)) return new List<OfflineOrderRecord>();
            try
            {
                return JsonSerializer.Deserialize<List<OfflineOrderRecord>>(File.ReadAllText(path)) ?? new();
            }
            catch
            {
                return new List<OfflineOrderRecord>();
            }
        }

        public int GetPendingOrdersCount(string branch) => LoadPendingOrders(branch).Count;

        public (bool success, PosOrderSummaryDto? summary, List<PosOrderItemDto> items, string message) SaveOfflineOrder(
            long sessionId,
            long cashierUserId,
            string cashierName,
            string branch,
            string paymentMethod,
            decimal cashAmount,
            decimal cardAmount,
            decimal amountPaid,
            decimal changeGiven,
            long? discountAuthorizedBy,
            List<PosCartItem> cartItems)
        {
            try
            {
                var catalog = LoadCachedCatalog(branch);
                foreach (var it in cartItems)
                {
                    var prod = catalog.FirstOrDefault(p => p.Id == it.ProductId);
                    if (prod != null)
                    {
                        if (prod.Stock < it.Quantity)
                            return (false, null, new(), $"Stock local insuficiente para '{it.ProductName}'. Disponible: {prod.Stock}.");
                    }
                }

                // Descontar del caché local
                foreach (var it in cartItems)
                {
                    var prod = catalog.FirstOrDefault(p => p.Id == it.ProductId);
                    if (prod != null)
                        prod.Stock = Math.Max(0, prod.Stock - it.Quantity);
                }
                File.WriteAllText(CatalogPath(branch), JsonSerializer.Serialize(catalog, JsonOpts));

                var pending = LoadPendingOrders(branch);
                long localId = pending.Count > 0 ? pending.Max(x => x.LocalId) + 1 : 1;

                var clonedItems = cartItems.Select(x => new PosCartItem
                {
                    ProductId = x.ProductId,
                    Barcode = x.Barcode,
                    ProductName = x.ProductName,
                    AvailableStock = x.AvailableStock,
                    Quantity = x.Quantity,
                    UnitPrice = x.UnitPrice,
                    DiscountPercent = x.DiscountPercent,
                    TaxPercent = x.TaxPercent
                }).ToList();

                var record = new OfflineOrderRecord
                {
                    LocalId = localId,
                    SessionId = sessionId,
                    CashierUserId = cashierUserId,
                    CashierName = cashierName,
                    Branch = branch,
                    PaymentMethod = paymentMethod,
                    CashAmount = cashAmount,
                    CardAmount = cardAmount,
                    AmountPaid = amountPaid,
                    ChangeGiven = changeGiven,
                    DiscountAuthorizedBy = discountAuthorizedBy,
                    CreatedAt = DateTime.Now,
                    Items = clonedItems
                };

                pending.Add(record);
                File.WriteAllText(OrdersPath(branch), JsonSerializer.Serialize(pending, JsonOpts));

                decimal total = Math.Round(clonedItems.Sum(x => x.LineTotal), 2);
                decimal disc = Math.Round(clonedItems.Sum(x => x.DiscountAmount), 2);
                var summary = new PosOrderSummaryDto
                {
                    OrderId = localId,
                    CreatedAt = record.CreatedAt,
                    Branch = branch,
                    CashierName = cashierName,
                    PaymentMethod = paymentMethod,
                    CashAmount = cashAmount,
                    CardAmount = cardAmount,
                    AmountPaid = amountPaid > 0 ? amountPaid : total,
                    ChangeGiven = changeGiven,
                    DiscountAmount = disc,
                    Total = total,
                    Status = "pendiente_sync",
                    ItemsCount = clonedItems.Count
                };

                var orderItems = clonedItems.Select(x => new PosOrderItemDto
                {
                    ProductId = x.ProductId,
                    Barcode = x.Barcode,
                    ProductName = x.ProductName,
                    Quantity = x.Quantity,
                    UnitPrice = x.EffectiveUnitPrice,
                    TaxPercent = x.TaxPercent
                }).ToList();

                return (true, summary, orderItems, $"Venta offline #{localId} guardada localmente. Se sincronizará al reconectar la BD.");
            }
            catch (Exception ex)
            {
                return (false, null, new(), $"Error al guardar venta offline: {ex.Message}");
            }
        }

        public (int synced, int failed, string lastError) SyncPendingOrders(PosService posService, string branch)
        {
            var pending = LoadPendingOrders(branch);
            if (pending.Count == 0) return (0, 0, string.Empty);

            int synced = 0;
            int failed = 0;
            string lastErr = string.Empty;
            var remaining = new List<OfflineOrderRecord>();

            foreach (var rec in pending)
            {
                var (ok, _, msg) = posService.CompleteSale(
                    rec.SessionId,
                    rec.CashierUserId,
                    rec.CashierName,
                    rec.Branch,
                    rec.PaymentMethod,
                    rec.CashAmount,
                    rec.CardAmount,
                    rec.Items,
                    rec.AmountPaid,
                    rec.ChangeGiven,
                    rec.DiscountAuthorizedBy);

                if (ok)
                {
                    synced++;
                }
                else
                {
                    failed++;
                    lastErr = msg;
                    remaining.Add(rec);
                }
            }

            File.WriteAllText(OrdersPath(branch), JsonSerializer.Serialize(remaining, JsonOpts));
            return (synced, failed, lastErr);
        }
    }
}
