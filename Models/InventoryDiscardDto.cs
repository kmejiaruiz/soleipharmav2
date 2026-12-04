using System;
using System.Collections.Generic;

namespace SoleipharmaWin.Models
{
    public class InventoryDiscardItemDto
    {
        public long ProductId { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public int AvailableStock { get; set; }
        public int Quantity { get; set; }
        public decimal UnitCost { get; set; }
        public string ItemReason { get; set; } = string.Empty;
        public decimal Subtotal => Math.Round(Quantity * UnitCost, 2);
    }

    public class InventoryDiscardDto
    {
        public long Id { get; set; }
        public string DiscardNumber { get; set; } = string.Empty;
        public string Branch { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public string Status { get; set; } = "pendiente";
        public decimal TotalCost { get; set; }
        public long CreatedById { get; set; }
        public string CreatedByName { get; set; } = string.Empty;
        public long? AuthorizedById { get; set; }
        public string AuthorizedByName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime? AppliedAt { get; set; }
        public List<InventoryDiscardItemDto> Items { get; set; } = new();
    }
}
