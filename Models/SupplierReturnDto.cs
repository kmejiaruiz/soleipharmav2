using System;
using System.Collections.Generic;

namespace SoleipharmaWin.Models
{
    public class SupplierReturnDto
    {
        public long Id { get; set; }
        public string ReturnNumber { get; set; } = string.Empty;
        public long SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public string Branch { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string? Notes { get; set; }
        public string Status { get; set; } = "pendiente";
        public decimal TotalCost { get; set; }
        public long CreatedById { get; set; }
        public string CreatedByName { get; set; } = string.Empty;
        public long? AuthorizedById { get; set; }
        public string? AuthorizedByName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? AppliedAt { get; set; }
        public List<SupplierReturnItemDto> Items { get; set; } = new();
    }

    public class SupplierReturnItemDto
    {
        public long ProductId { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public int AvailableStock { get; set; }
        public int Quantity { get; set; }
        public decimal UnitCost { get; set; }
        public decimal Subtotal => Math.Round(Quantity * UnitCost, 2);
    }
}
