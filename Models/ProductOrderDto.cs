using System;
using System.Collections.Generic;

namespace SoleipharmaWin.Models
{
    public class ProductOrderItemDto
    {
        public long Id { get; set; }
        public long OrderId { get; set; }
        public long ProductId { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal Price { get; set; }
        public decimal Subtotal => Quantity * Price;
    }

    public class ProductOrderDto
    {
        public long Id { get; set; }
        public long? AdminId { get; set; }
        public string? AdminName { get; set; }
        public long SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public string Branch { get; set; } = string.Empty;
        public string Status { get; set; } = "pending"; // pending, applied, received
        public long? AppliedBy { get; set; }
        public string? AppliedByName { get; set; }
        public DateTime? AppliedAt { get; set; }
        public DateTime OrderDate { get; set; } = DateTime.Now;
        public decimal Total => Items.Count > 0 ? System.Linq.Enumerable.Sum(Items, x => x.Subtotal) : 0;
        public List<ProductOrderItemDto> Items { get; set; } = new();

        public override string ToString() => $"Pedido #{Id} - {SupplierName} ({Status.ToUpper()}) - Total: C$ {Total:N2}";
    }
}
