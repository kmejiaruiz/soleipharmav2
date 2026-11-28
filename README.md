# 💊 Soleipharma - Aplicación de Escritorio Windows Forms (.NET 11)

Esta aplicación traslada y conecta directamente a la base de datos MySQL de **`soleipharmav2`** los siguientes módulos operativos:

1. **🛒 Punto de Venta (POS):**
   - Búsqueda ágil de productos por código de barras o nombre.
   - Carrito de compras con cálculo automático de subtotales, IVA (15%) y total.
   - Métodos de pago (Efectivo, Tarjeta, Transferencia), control de monto recibido y cálculo de cambio.
   - Registro de venta en `orders` y `order_items`.
   - Descuento automático de existencias en `products` y `branch_product_stock` para la sucursal activa.

2. **📥 Recepción de Entrada de Inventario:**
   - Selección de proveedor registrado en `suppliers`.
   - Captura de número de factura, notas y sucursal de destino.
   - Carga de productos recibidos con actualización de costo unitario y cantidad facturada/recibida.
   - Registro en `goods_entries` y `goods_entry_items`.
   - Incremento automático del stock en la sucursal seleccionada.

3. **📋 Conteos de Inventario por Sucursal:**
   - Carga en tiempo real de todos los productos y existencias de la sucursal seleccionada.
   - Escáner de código de barras para sumar automáticamente (+1) a las unidades contadas.
   - Edición manual del conteo físico con cálculo instantáneo de diferencias (faltantes/sobrantes) y valor monetario.
   - Guardado como **Borrador Preliminar** o **Aplicación Directa al Inventario** (ajusta el stock del sistema).

---

## 🚀 ¿Cómo ejecutar la aplicación?

1. **Asegúrate de que MySQL esté activo en el Panel de XAMPP** (puerto 3306).
2. Haz doble clic en el archivo:
   - `IniciarApp.bat` (o ejecuta `bin\Debug\net11.0-windows\SoleipharmaWin.exe`).
3. O desde la terminal en esta carpeta:
   ```powershell
   dotnet run
   ```

## ⚙️ Conexión a Base de Datos
Por defecto se conecta a:
- **Servidor:** `127.0.0.1`
- **Puerto:** `3306`
- **Base de Datos:** `soleipharmav2`
- **Usuario:** `root`
- **Contraseña:** (vacía)

*Puedes modificar o probar la conexión en cualquier momento haciendo clic en el botón "⚙️ Conexión MySQL" en la barra lateral de la aplicación.*
