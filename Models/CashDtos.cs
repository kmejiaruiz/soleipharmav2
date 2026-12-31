using System;
using System.Collections.Generic;

namespace SoleipharmaWin.Models
{
    public class CashSessionDto
    {
        public long Id { get; set; }
        public string Branch { get; set; } = string.Empty;
        public long OpenedById { get; set; }
        public string OpenedByUsername { get; set; } = string.Empty;
        public string OpenedByName { get; set; } = string.Empty;
        public long? ClosedById { get; set; }
        public string ClosedByUsername { get; set; } = string.Empty;
        public string ClosedByName { get; set; } = string.Empty;
        public decimal OpeningAmount { get; set; }
        public decimal CashSales { get; set; }
        public decimal CardSales { get; set; }
        public decimal TransferSales { get; set; }
        public decimal GrossSales => CashSales + CardSales + TransferSales;
        public decimal TotalWithdrawals { get; set; }
        public decimal TotalReturns { get; set; }
        public decimal ExpectedCash => Math.Round(OpeningAmount + CashSales - TotalWithdrawals - TotalReturns, 2);
        public string Status { get; set; } = "open";
        public DateTime OpenedAt { get; set; }
        public DateTime? ClosedAt { get; set; }
        public int OrdersCount { get; set; }

        public decimal? ClosingCountedAmount { get; set; }
        public decimal? ClosingExpectedAmount { get; set; }
        public decimal? ClosingDifference { get; set; }
        public string? ClosingDenominationsJson { get; set; }
    }

    public class CashWithdrawalDto
    {
        public long Id { get; set; }
        public long SessionId { get; set; }
        public long WithdrawnById { get; set; }
        public string WithdrawnByUsername { get; set; } = string.Empty;
        public string WithdrawnByName { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public string? DenominationsJson { get; set; }
        public string Reason { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class CashierSalesSummaryDto
    {
        public long UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Branch { get; set; } = string.Empty;
        public int OrdersCount { get; set; }
        public decimal CashSales { get; set; }
        public decimal CardSales { get; set; }
        public decimal TransferSales { get; set; }
        public decimal GrossTotal => CashSales + CardSales + TransferSales;
        public decimal OpeningAmount { get; set; }
        public decimal TotalWithdrawals { get; set; }
        public decimal TotalReturns { get; set; }
        public decimal NetCashBox => Math.Round(OpeningAmount + CashSales - TotalWithdrawals - TotalReturns, 2);
        public long? LatestSessionId { get; set; }
        public string SessionStatus { get; set; } = "sin_sesion";
    }

    public class CashierOrderDetailDto
    {
        public long OrderId { get; set; }
        public DateTime CreatedAt { get; set; }
        public string ClientName { get; set; } = "Consumidor Final";
        public string PaymentMethod { get; set; } = string.Empty;
        public int ItemsCount { get; set; }
        public decimal Total { get; set; }
    }

    public class CashierOrderItemDto
    {
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Subtotal => Quantity * UnitPrice;
    }

    public class SubdepositItemDto
    {
        public long? SubdepositId { get; set; }
        public long? WithdrawalId { get; set; }
        public long? SessionId { get; set; }
        public string Branch { get; set; } = string.Empty;
        public string CashierUsername { get; set; } = string.Empty;
        public string ClosedByUsername { get; set; } = string.Empty;
        public string DocumentLabel { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public DateTime EventDate { get; set; }
        public bool IsApplied { get; set; }
        public bool IsManualAdjustment { get; set; }
    }

    public class PosReturnReportDto
    {
        public long ReturnId { get; set; }
        public long OrderId { get; set; }
        public DateTime? OrderCreatedAt { get; set; }
        public string OrderStatus { get; set; } = string.Empty;
        public long? ReturnSessionId { get; set; }
        public long? OriginalSessionId { get; set; }
        public string Branch { get; set; } = string.Empty;
        public string CashierName { get; set; } = string.Empty;
        public string AuthorizedByName { get; set; } = string.Empty;
        public string ItemsSummary { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public decimal TotalReturned { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool IsFromPreviousSession =>
            ReturnSessionId.HasValue && OriginalSessionId.HasValue && ReturnSessionId.Value != OriginalSessionId.Value;
    }

    public class PosReturnItemDetailDto
    {
        public long ProductId { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal LineTotal { get; set; }
    }

    public class ProfitabilityRowDto
    {
        public long ProductId { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Branch { get; set; } = string.Empty;
        public int QtySold { get; set; }
        public int QtyReturned { get; set; }
        public int NetQty => Math.Max(0, QtySold - QtyReturned);
        public decimal GrossSalesAmount { get; set; }
        public decimal ReturnedAmount { get; set; }
        public decimal NetSalesAmount => Math.Round(GrossSalesAmount - ReturnedAmount, 2);
        public decimal UnitCost { get; set; }
        public decimal TotalCost => Math.Round(NetQty * UnitCost, 2);
        public decimal NetProfit => Math.Round(NetSalesAmount - TotalCost, 2);
        public decimal MarginPercent => NetSalesAmount > 0
            ? Math.Round((NetProfit / NetSalesAmount) * 100m, 2)
            : 0m;
    }
}
