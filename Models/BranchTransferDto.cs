using System;
using System.Collections.Generic;

namespace SoleipharmaWin.Models
{
    public class BranchTransferDto
    {
        public long Id { get; set; }
        public string FromBranch { get; set; } = "";
        public string ToBranch { get; set; } = "";
        public string Status { get; set; } = "pendiente";
        public string Notes { get; set; } = "";
        public long CreatedBy { get; set; }
        public string CreatedByName { get; set; } = "";
        public long? ReceivedBy { get; set; }
        public string? ReceivedByName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ReceivedAt { get; set; }
        public List<BranchTransferItemDto> Items { get; set; } = new();
    }

    public class BranchTransferItemDto
    {
        public long Id { get; set; }
        public long TransferId { get; set; }
        public long ProductId { get; set; }
        public string Barcode { get; set; } = "";
        public string ProductName { get; set; } = "";
        public decimal UnitCost { get; set; }
        public int QuantitySent { get; set; }
        public int? QuantityReceived { get; set; }
    }
}
