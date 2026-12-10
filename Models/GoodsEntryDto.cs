using System;
using System.Collections.Generic;

namespace SoleipharmaWin.Models
{
    public class GoodsEntryItemDto
    {
        public long ProductId { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public int QuantityOrdered { get; set; }
        public int QuantityFactured { get; set; }
        public int QuantityReceived { get; set; }
        public int QuantityBonus { get; set; } = 0;
        public decimal DiscountPercent { get; set; } = 0m;
        public decimal UnitCost { get; set; }
        public decimal ItemIvaRate { get; set; } = 0.15m;
        public decimal EffectiveUnitCost => Math.Round(UnitCost * (1m - Math.Clamp(DiscountPercent, 0m, 100m) / 100m), 4);
        public decimal Subtotal => Math.Round(QuantityReceived * EffectiveUnitCost, 2);
        public decimal Tax => Math.Round(Subtotal * ItemIvaRate, 2);
        public decimal Total => Subtotal + Tax;
        public int TotalUnitsToStock => QuantityReceived + Math.Max(0, QuantityBonus);
        public string? MissingReason { get; set; }
        public string? BatchNumber { get; set; }
        public DateTime? ExpirationDate { get; set; }
        public string UnitName { get; set; } = "Unidad";
        public bool IsOutsideOrder { get; set; } = false;
        public int PreviouslyReceived { get; set; } = 0;
    }

    public class GoodsEntryDto
    {
        public long OrderId { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public long SupplierId { get; set; }
        public string Branch { get; set; } = string.Empty;
        public decimal InvoiceSubtotal { get; set; }
        public decimal InvoiceTax { get; set; }
        public decimal SystemSubtotal { get; set; }
        public decimal SystemTax { get; set; }
        public decimal SystemTotal { get; set; }
        public decimal GlobalDiscountPercent { get; set; } = 0m;
        public string? Notes { get; set; }
        public long? CreatedBy { get; set; } = 1;
        public string PaymentCondition { get; set; } = "Contado";
        public int CreditDays { get; set; } = 0;
        public DateTime? DueDate { get; set; }
        public bool KeepInTransit { get; set; } = false;
        public List<GoodsEntryItemDto> Items { get; set; } = new();
    }

    public class SupplierPayableDto
    {
        public long EntryId { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public long SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public string Branch { get; set; } = string.Empty;
        public DateTime EntryDate { get; set; }
        public DateTime? DueDate { get; set; }
        public int CreditDays { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal Balance => Math.Max(0m, TotalAmount - PaidAmount);
        public string PaymentStatus { get; set; } = "Pendiente";
        public long OrderId { get; set; }
        public string AuthorizedByName { get; set; } = string.Empty;
        public string ReceivedByName { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public bool IsOverdue => Balance > 0 && DueDate.HasValue && DueDate.Value.Date < DateTime.Today;
        public string DisplayStatus => PaymentStatus == "Pagada" ? "Liquidado" : (PaymentStatus == "Parcial" ? "Abonado" : "Pendiente");
    }

    public class SupplierPaymentDto
    {
        public long Id { get; set; }
        public long GoodsEntryId { get; set; }
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; } = "Efectivo";
        public string Reference { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public string PaidByName { get; set; } = string.Empty;
        public DateTime PaymentDate { get; set; }
    }
}
