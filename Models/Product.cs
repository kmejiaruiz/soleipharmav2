namespace SoleipharmaWin.Models
{
    public class Product
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal Price { get; set; }
        public decimal Cost { get; set; }
        public decimal TaxPercent { get; set; } = 15.00m;
        public int Stock { get; set; }
        public string? Barcode { get; set; }
        public string? Branch { get; set; }
        public long? SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public string? Category { get; set; }
        public string? Brand { get; set; }
        public string PurchaseUnit { get; set; } = "Unidad";
        public int ConversionFactor { get; set; } = 1;
        public bool Available { get; set; } = true;

        public override string ToString() => $"{Name} (Stock: {Stock} | C$ {Price:N2})";
    }
}
