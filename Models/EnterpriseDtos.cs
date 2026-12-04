using System;

namespace SoleipharmaWin.Models
{
    public class ProductBatchDto
    {
        public long Id { get; set; }
        public long ProductId { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string Branch { get; set; } = string.Empty;
        public string BatchNumber { get; set; } = string.Empty;
        public DateTime ExpirationDate { get; set; }
        public int Quantity { get; set; }
        public long? GoodsEntryId { get; set; }
        public long? SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public decimal UnitCost { get; set; }
        public DateTime CreatedAt { get; set; }
        public int DaysToExpire => (int)(ExpirationDate.Date - DateTime.Today).TotalDays;
    }

    public class LowStockProductDto
    {
        public long ProductId { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string Branch { get; set; } = string.Empty;
        public int CurrentStock { get; set; }
        public int MinStock { get; set; }
        public int SuggestedQty => Math.Max(1, (MinStock * 2) - CurrentStock);
        public decimal UnitCost { get; set; }
    }

    public class InventoryLogDto
    {
        public long Id { get; set; }
        public long ProductId { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string Branch { get; set; } = string.Empty;
        public string AdminName { get; set; } = string.Empty;
        public string ChangeType { get; set; } = string.Empty;
        public int PreviousStock { get; set; }
        public int NewStock { get; set; }
        public int Difference => NewStock - PreviousStock;
        public string Description { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class PriceChangeLogDto
    {
        public long Id { get; set; }
        public long ProductId { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string Branch { get; set; } = string.Empty;
        public decimal OldCost { get; set; }
        public decimal NewCost { get; set; }
        public decimal OldPrice { get; set; }
        public decimal NewPrice { get; set; }
        public string ChangedByName { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class ActiveSessionDto
    {
        public long Id { get; set; }
        public long UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string Branch { get; set; } = string.Empty;
        public string MachineName { get; set; } = string.Empty;
        public int ProcessId { get; set; }
        public bool IsActive { get; set; }
        public DateTime LoggedInAt { get; set; }
        public DateTime? LoggedOutAt { get; set; }
        public DateTime LastSeenAt { get; set; }
    }

    public class InventoryValuationDto
    {
        public long ProductId { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string Branch { get; set; } = string.Empty;
        public int Stock { get; set; }
        public decimal UnitCost { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TotalCostValue => Math.Round(Stock * UnitCost, 2);
        public decimal TotalSaleValue => Math.Round(Stock * UnitPrice, 2);
        public decimal PotentialProfit => TotalSaleValue - TotalCostValue;
    }

    public class BatchAuditLogDto
    {
        public long Id { get; set; }
        public long BatchId { get; set; }
        public long ProductId { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string Branch { get; set; } = string.Empty;
        public string BatchNumber { get; set; } = string.Empty;
        public string MovementType { get; set; } = string.Empty;
        public int QuantityChange { get; set; }
        public int PreviousQty { get; set; }
        public int NewQty { get; set; }
        public string ReferenceType { get; set; } = string.Empty;
        public long? ReferenceId { get; set; }
        public string PerformedBy { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class GoodsEntrySummaryDto
    {
        public long EntryId { get; set; }
        public long OrderId { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public string SupplierName { get; set; } = string.Empty;
        public string Branch { get; set; } = string.Empty;
        public decimal SystemSubtotal { get; set; }
        public decimal SystemTax { get; set; }
        public decimal SystemTotal { get; set; }
        public string AdminName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }
}
