using System;
using System.Collections.Generic;

namespace SoleipharmaWin.Models
{
    public class InventoryCountItemDto
    {
        public long ProductId { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public int SystemStock { get; set; }
        public int CountedStock { get; set; }
        public int Difference => CountedStock - SystemStock;
        public decimal UnitCost { get; set; }
        public decimal TotalCostDiff => Difference * UnitCost;
        public string? Notes { get; set; }
    }

    public class InventoryCountDto
    {
        public long Id { get; set; }
        public string CountNumber { get; set; } = string.Empty;
        public string Branch { get; set; } = string.Empty;
        public string Status { get; set; } = "preliminar"; // preliminar, aplicado, cancelado
        public string? Notes { get; set; }
        public long CreatedBy { get; set; } = 1;
        public long? AppliedBy { get; set; }
        public int TotalItemsCounted { get; set; }
        public int TotalDiscrepancies { get; set; }
        public decimal NetCostDifference { get; set; }
        public DateTime? AppliedAt { get; set; }
        public List<InventoryCountItemDto> Items { get; set; } = new();
    }
}
