using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using MySqlConnector;
using SoleipharmaWin.Database;

namespace SoleipharmaWin.Services
{
    public class DatabaseInstallerService
    {
        private static string BuildServerConnectionString(string server, uint port, string user, string password, string? database = null)
        {
            var builder = new MySqlConnectionStringBuilder
            {
                Server = server.Trim(),
                Port = port == 0 ? 3306 : port,
                UserID = user.Trim(),
                Password = password ?? "",
                CharacterSet = "utf8mb4",
                AllowZeroDateTime = true
            };
            if (!string.IsNullOrWhiteSpace(database))
                builder.Database = database.Trim();
            return builder.ConnectionString;
        }

        public bool TestServerConnection(string server, uint port, string user, string password, out string error)
        {
            try
            {
                using var conn = new MySqlConnection(BuildServerConnectionString(server, port, user, password));
                conn.Open();
                error = string.Empty;
                return true;
            }
            catch (Exception ex)
            {
                error = DbConfig.IsConnectionException(ex) ? DbConfig.ConnectionErrorMessage : ex.Message;
                return false;
            }
        }

        public List<string> GetExistingBranches(string server, uint port, string dbName, string user, string password)
        {
            var branches = new List<string>();
            try
            {
                using var conn = new MySqlConnection(BuildServerConnectionString(server, port, user, password, dbName));
                conn.Open();
                using var cmd = new MySqlCommand("SELECT name FROM branches ORDER BY name ASC;", conn);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    string name = reader.GetString("name").Trim();
                    if (!string.IsNullOrEmpty(name))
                        branches.Add(name);
                }
            }
            catch
            {
                // Si la BD o la tabla aún no existen, devolver lista vacía
            }
            return branches;
        }

        public (bool success, string message, bool createdDefaultAdmin) InstallAndSyncDatabase(
            string server,
            uint port,
            string dbName,
            string user,
            string password,
            string branchName,
            string currencyCode,
            string currencySymbol,
            Action<int, string>? onProgress = null)
        {
            string cleanDb = dbName.Trim();
            if (!Regex.IsMatch(cleanDb, @"^[a-zA-Z0-9_]+$"))
                return (false, "El nombre de la base de datos solo debe contener letras, números y guion bajo (_).", false);

            if (string.IsNullOrWhiteSpace(branchName))
                return (false, "Debe seleccionar o escribir el nombre de la sucursal.", false);

            bool createdDefaultAdmin = false;

            try
            {
                onProgress?.Invoke(10, "Conectando con el servidor MySQL...");
                using (var srvConn = new MySqlConnection(BuildServerConnectionString(server, port, user, password)))
                {
                    srvConn.Open();
                    onProgress?.Invoke(20, $"Creando / verificando base de datos '{cleanDb}'...");
                    using var cmdCreateDb = new MySqlCommand(
                        $"CREATE DATABASE IF NOT EXISTS `{cleanDb}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;",
                        srvConn);
                    cmdCreateDb.ExecuteNonQuery();
                }

                onProgress?.Invoke(35, "Instalando estructura de tablas del sistema...");
                using var conn = new MySqlConnection(BuildServerConnectionString(server, port, user, password, cleanDb));
                conn.Open();

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS branches (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        name VARCHAR(120) NOT NULL UNIQUE,
                        address VARCHAR(255) NULL,
                        phone VARCHAR(60) NULL,
                        created_at DATETIME NULL DEFAULT CURRENT_TIMESTAMP,
                        updated_at DATETIME NULL DEFAULT CURRENT_TIMESTAMP
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS users (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        username VARCHAR(120) NOT NULL UNIQUE,
                        email VARCHAR(180) NULL,
                        name VARCHAR(180) NOT NULL,
                        first_name VARCHAR(100) NULL,
                        last_name VARCHAR(100) NULL,
                        role VARCHAR(40) NOT NULL DEFAULT 'cajero',
                        branch VARCHAR(120) NULL,
                        password VARCHAR(255) NOT NULL,
                        is_locked TINYINT(1) NOT NULL DEFAULT 0,
                        status VARCHAR(30) NOT NULL DEFAULT 'active',
                        failed_login_attempts INT NOT NULL DEFAULT 0,
                        created_at DATETIME NULL DEFAULT CURRENT_TIMESTAMP,
                        updated_at DATETIME NULL DEFAULT CURRENT_TIMESTAMP
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS suppliers (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        name VARCHAR(180) NOT NULL,
                        contact_name VARCHAR(150) NULL,
                        phone VARCHAR(60) NULL,
                        email VARCHAR(150) NULL,
                        address VARCHAR(255) NULL,
                        notes VARCHAR(500) NULL,
                        created_at DATETIME NULL DEFAULT CURRENT_TIMESTAMP,
                        updated_at DATETIME NULL DEFAULT CURRENT_TIMESTAMP
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS products (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        barcode VARCHAR(100) NULL,
                        name VARCHAR(255) NOT NULL,
                        description VARCHAR(500) NULL,
                        cost DECIMAL(12,2) NOT NULL DEFAULT 0,
                        price DECIMAL(12,2) NOT NULL DEFAULT 0,
                        stock INT NOT NULL DEFAULT 0,
                        min_stock INT NOT NULL DEFAULT 0,
                        branch VARCHAR(120) NULL,
                        supplier_id BIGINT UNSIGNED NULL,
                        category VARCHAR(100) NULL,
                        brand VARCHAR(100) NULL,
                        purchase_unit VARCHAR(40) NULL DEFAULT 'Unidad',
                        conversion_factor INT NOT NULL DEFAULT 1,
                        created_at DATETIME NULL DEFAULT CURRENT_TIMESTAMP,
                        updated_at DATETIME NULL DEFAULT CURRENT_TIMESTAMP,
                        INDEX idx_prod_barcode (barcode),
                        INDEX idx_prod_name (name)
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS supplier_catalog (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        supplier_id BIGINT UNSIGNED NOT NULL,
                        product_id BIGINT UNSIGNED NOT NULL,
                        cost_price DECIMAL(10,2) NULL DEFAULT 0.00,
                        created_at DATETIME NULL DEFAULT CURRENT_TIMESTAMP,
                        updated_at DATETIME NULL DEFAULT CURRENT_TIMESTAMP,
                        UNIQUE KEY uq_sup_cat_pair (supplier_id, product_id),
                        INDEX idx_sup_cat_sup (supplier_id),
                        INDEX idx_sup_cat_prod (product_id)
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS branch_product_stock (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        product_id BIGINT UNSIGNED NOT NULL,
                        branch VARCHAR(120) NOT NULL,
                        stock INT NOT NULL DEFAULT 0,
                        created_at DATETIME NULL DEFAULT CURRENT_TIMESTAMP,
                        updated_at DATETIME NULL DEFAULT CURRENT_TIMESTAMP,
                        UNIQUE KEY uq_bps_prod_branch (product_id, branch)
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS inventory_log (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        product_id BIGINT UNSIGNED NOT NULL,
                        admin_id BIGINT UNSIGNED NULL,
                        admin_name VARCHAR(150) NULL,
                        branch VARCHAR(120) NULL,
                        change_type VARCHAR(60) NOT NULL,
                        previous_stock INT NOT NULL DEFAULT 0,
                        new_stock INT NOT NULL DEFAULT 0,
                        description VARCHAR(500) NULL,
                        created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS price_change_logs (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        product_id BIGINT UNSIGNED NOT NULL,
                        branch VARCHAR(120) NOT NULL,
                        old_cost DECIMAL(12,2) NOT NULL DEFAULT 0,
                        new_cost DECIMAL(12,2) NOT NULL DEFAULT 0,
                        old_price DECIMAL(12,2) NOT NULL DEFAULT 0,
                        new_price DECIMAL(12,2) NOT NULL DEFAULT 0,
                        changed_by BIGINT UNSIGNED NOT NULL,
                        reason VARCHAR(255) NULL,
                        created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
                    );");

                onProgress?.Invoke(50, "Creando tablas de pedidos, entradas, traslados y caja...");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS product_orders (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        order_number VARCHAR(50) NULL,
                        supplier_id BIGINT UNSIGNED NOT NULL,
                        branch VARCHAR(120) NOT NULL,
                        status VARCHAR(30) NOT NULL DEFAULT 'pendiente',
                        total DECIMAL(12,2) NOT NULL DEFAULT 0,
                        notes VARCHAR(500) NULL,
                        created_by BIGINT UNSIGNED NULL,
                        authorized_by BIGINT UNSIGNED NULL,
                        created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                        updated_at DATETIME NULL DEFAULT CURRENT_TIMESTAMP
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS product_order_items (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        order_id BIGINT UNSIGNED NOT NULL,
                        product_id BIGINT UNSIGNED NOT NULL,
                        quantity INT NOT NULL,
                        unit_cost DECIMAL(12,2) NOT NULL DEFAULT 0,
                        subtotal DECIMAL(12,2) NOT NULL DEFAULT 0
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS goods_entries (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        entry_number VARCHAR(50) NULL,
                        supplier_id BIGINT UNSIGNED NOT NULL,
                        order_id BIGINT UNSIGNED NULL,
                        branch VARCHAR(120) NOT NULL,
                        invoice_number VARCHAR(100) NULL,
                        notes VARCHAR(500) NULL,
                        total DECIMAL(12,2) NOT NULL DEFAULT 0,
                        created_by BIGINT UNSIGNED NULL,
                        authorized_by BIGINT UNSIGNED NULL,
                        created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS goods_entry_items (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        entry_id BIGINT UNSIGNED NOT NULL,
                        product_id BIGINT UNSIGNED NOT NULL,
                        ordered_qty INT NOT NULL DEFAULT 0,
                        invoiced_qty INT NOT NULL DEFAULT 0,
                        received_qty INT NOT NULL DEFAULT 0,
                        unit_cost DECIMAL(12,2) NOT NULL DEFAULT 0,
                        subtotal DECIMAL(12,2) NOT NULL DEFAULT 0
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS branch_transfers (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        from_branch VARCHAR(120) NOT NULL,
                        to_branch VARCHAR(120) NOT NULL,
                        status VARCHAR(30) NOT NULL DEFAULT 'pendiente',
                        notes VARCHAR(500) NULL,
                        created_by BIGINT UNSIGNED NULL,
                        received_by BIGINT UNSIGNED NULL,
                        created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                        received_at DATETIME NULL
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS branch_transfer_items (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        transfer_id BIGINT UNSIGNED NOT NULL,
                        product_id BIGINT UNSIGNED NOT NULL,
                        quantity_sent INT NOT NULL DEFAULT 0,
                        quantity_received INT NOT NULL DEFAULT 0
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS inventory_counts (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        branch VARCHAR(120) NOT NULL,
                        notes VARCHAR(500) NULL,
                        created_by BIGINT UNSIGNED NULL,
                        created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS inventory_count_items (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        count_id BIGINT UNSIGNED NOT NULL,
                        product_id BIGINT UNSIGNED NOT NULL,
                        system_stock INT NOT NULL DEFAULT 0,
                        counted_stock INT NOT NULL DEFAULT 0,
                        difference INT NOT NULL DEFAULT 0
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS cash_sessions (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        user_id BIGINT UNSIGNED NOT NULL,
                        branch VARCHAR(120) NOT NULL,
                        opening_amount DECIMAL(12,2) NOT NULL DEFAULT 0,
                        closing_amount DECIMAL(12,2) NULL,
                        closing_denominations_json TEXT NULL,
                        status VARCHAR(30) NOT NULL DEFAULT 'abierta',
                        opened_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                        closed_at DATETIME NULL
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS cash_withdrawals (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        session_id BIGINT UNSIGNED NOT NULL,
                        user_id BIGINT UNSIGNED NOT NULL,
                        authorized_by BIGINT UNSIGNED NULL,
                        branch VARCHAR(120) NOT NULL,
                        total_amount DECIMAL(12,2) NOT NULL DEFAULT 0,
                        notes VARCHAR(500) NULL,
                        created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS cash_subdeposits (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        withdrawal_id BIGINT UNSIGNED NULL,
                        session_id BIGINT UNSIGNED NULL,
                        branch VARCHAR(120) NOT NULL,
                        amount DECIMAL(12,2) NOT NULL DEFAULT 0,
                        is_manual_adjustment TINYINT(1) NOT NULL DEFAULT 0,
                        is_applied TINYINT(1) NOT NULL DEFAULT 1,
                        justification VARCHAR(500) NULL,
                        applied_by BIGINT UNSIGNED NULL,
                        authorized_by BIGINT UNSIGNED NULL,
                        applied_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS orders (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        user_id BIGINT UNSIGNED NULL,
                        cash_session_id BIGINT UNSIGNED NULL,
                        branch VARCHAR(120) NULL,
                        payment_method VARCHAR(50) NULL,
                        total DECIMAL(12,2) NOT NULL DEFAULT 0,
                        status VARCHAR(30) NOT NULL DEFAULT 'completado',
                        created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS order_items (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        order_id BIGINT UNSIGNED NOT NULL,
                        product_id BIGINT UNSIGNED NOT NULL,
                        quantity INT NOT NULL DEFAULT 1,
                        price DECIMAL(12,2) NOT NULL DEFAULT 0,
                        subtotal DECIMAL(12,2) NOT NULL DEFAULT 0
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS app_user_sessions (
                        id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
                        user_id BIGINT UNSIGNED NOT NULL,
                        username VARCHAR(120) NOT NULL,
                        session_token VARCHAR(64) NOT NULL,
                        machine_name VARCHAR(120) NOT NULL,
                        process_id INT NOT NULL,
                        is_active TINYINT(1) NOT NULL DEFAULT 1,
                        logged_in_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                        logged_out_at DATETIME NULL,
                        last_seen_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                        INDEX idx_aus_user_active (user_id, is_active),
                        INDEX idx_aus_token (session_token)
                    );");

                ExecuteNonQuery(conn, @"
                    CREATE TABLE IF NOT EXISTS app_settings (
                        setting_key VARCHAR(100) PRIMARY KEY,
                        setting_value VARCHAR(255) NOT NULL,
                        updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
                    );");

                onProgress?.Invoke(70, $"Sincronizando sucursal '{branchName.Trim()}'...");
                using (var cmdChkBr = new MySqlCommand("SELECT COUNT(*) FROM branches WHERE LOWER(name) = LOWER(@b);", conn))
                {
                    cmdChkBr.Parameters.AddWithValue("@b", branchName.Trim());
                    if (Convert.ToInt64(cmdChkBr.ExecuteScalar()) == 0)
                    {
                        using var cmdInsBr = new MySqlCommand(
                            "INSERT INTO branches (name, created_at, updated_at) VALUES (@b, NOW(), NOW());",
                            conn);
                        cmdInsBr.Parameters.AddWithValue("@b", branchName.Trim());
                        cmdInsBr.ExecuteNonQuery();
                    }
                }

                onProgress?.Invoke(82, $"Guardando moneda ({currencySymbol} - {currencyCode}) en configuración...");
                UpsertSetting(conn, "currency_code", currencyCode);
                UpsertSetting(conn, "currency_symbol", currencySymbol);
                UpsertSetting(conn, "default_branch", branchName.Trim());

                onProgress?.Invoke(90, "Verificando usuario administrador inicial...");
                using (var cmdUsers = new MySqlCommand("SELECT COUNT(*) FROM users;", conn))
                {
                    if (Convert.ToInt64(cmdUsers.ExecuteScalar()) == 0)
                    {
                        string hash = BCrypt.Net.BCrypt.HashPassword("admin123", workFactor: 12);
                        if (hash.StartsWith("$2a$") || hash.StartsWith("$2b$"))
                            hash = "$2y$" + hash.Substring(4);

                        using var cmdInsAdmin = new MySqlCommand(@"
                            INSERT INTO users (username, email, name, first_name, last_name, role, branch, password, is_locked, status, created_at, updated_at)
                            VALUES ('superadmin', 'superadmin@soleipharma.com', 'Super Administrador', 'Super', 'Administrador', 'superadmin', @b, @p, 0, 'active', NOW(), NOW());",
                            conn);
                        cmdInsAdmin.Parameters.AddWithValue("@b", branchName.Trim());
                        cmdInsAdmin.Parameters.AddWithValue("@p", hash);
                        cmdInsAdmin.ExecuteNonQuery();
                        createdDefaultAdmin = true;
                    }
                }

                // Asegurar tablas de devoluciones a proveedores
                AppConfig.Current.DbServer = server.Trim();
                AppConfig.Current.DbPort = port == 0 ? 3306 : port;
                AppConfig.Current.DbName = cleanDb;
                AppConfig.Current.DbUser = user.Trim();
                AppConfig.Current.DbPassword = password ?? "";
                AppConfig.Current.BranchName = branchName.Trim();
                AppConfig.Current.CurrencyCode = currencyCode;
                AppConfig.Current.CurrencySymbol = currencySymbol;
                AppConfig.Current.IsConfigured = true;
                AppConfig.Save();

                new SupplierReturnService().EnsureTables();
                ProductBatchService.EnsureTable(conn);
                InventoryDiscardService.EnsureTables(conn);

                onProgress?.Invoke(96, "Sincronizando datos iniciales...");
                long branchesCount = ExecuteScalarLong(conn, "SELECT COUNT(*) FROM branches;");
                long productsCount = ExecuteScalarLong(conn, "SELECT COUNT(*) FROM products;");
                long suppliersCount = ExecuteScalarLong(conn, "SELECT COUNT(*) FROM suppliers;");

                onProgress?.Invoke(100, "Instalación y sincronización completadas correctamente.");

                string summary =
                    $"Base de datos '{cleanDb}' instalada y sincronizada correctamente.\n" +
                    $"• Sucursal configurada: {branchName.Trim()}\n" +
                    $"• Moneda de precios: {currencySymbol} ({currencyCode})\n" +
                    $"• Registros sincronizados: {branchesCount} sucursales, {suppliersCount} proveedores, {productsCount} productos.";

                if (createdDefaultAdmin)
                {
                    summary += "\n\nSe creó el usuario inicial:\n• Usuario: superadmin\n• Contraseña: admin123";
                }

                return (true, summary, createdDefaultAdmin);
            }
            catch (Exception ex)
            {
                string err = DbConfig.IsConnectionException(ex)
                    ? DbConfig.ConnectionErrorMessage
                    : ex.Message;
                return (false, err, false);
            }
        }

        private static void ExecuteNonQuery(MySqlConnection conn, string sql)
        {
            using var cmd = new MySqlCommand(sql, conn);
            cmd.ExecuteNonQuery();
        }

        private static long ExecuteScalarLong(MySqlConnection conn, string sql)
        {
            using var cmd = new MySqlCommand(sql, conn);
            return Convert.ToInt64(cmd.ExecuteScalar());
        }

        private static void UpsertSetting(MySqlConnection conn, string key, string val)
        {
            using var cmd = new MySqlCommand(@"
                INSERT INTO app_settings (setting_key, setting_value, updated_at)
                VALUES (@k, @v, NOW())
                ON DUPLICATE KEY UPDATE setting_value = @v, updated_at = NOW();", conn);
            cmd.Parameters.AddWithValue("@k", key);
            cmd.Parameters.AddWithValue("@v", val);
            cmd.ExecuteNonQuery();
        }
    }
}
