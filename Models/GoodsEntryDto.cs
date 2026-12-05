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
        public decimal UnitCost { get; set; }
        public decimal ItemIvaRate { get; set; } = 0.15m;
        public decimal Subtotal => QuantityReceived * UnitCost;
        public decimal Tax => Subtotal * ItemIvaRate;
        public decimal Total => Subtotal + Tax;
        public string? MissingReason { get; set; }
        public string? BatchNumber { get; set; }
        public DateTime? ExpirationDate { get; set; }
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
        public string? Notes { get; set; }
        public long? CreatedBy { get; set; } = 1;
        public string PaymentCondition { get; set; } = "Contado";
        public int CreditDays { get; set; } = 0;
        public DateTime? DueDate { get; set; }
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
        public bool IsOverdue => Balance > 0 && DueDate.HasValue && DueDate.Value.Date < DateTime.Today;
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
