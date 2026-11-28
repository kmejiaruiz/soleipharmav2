namespace SoleipharmaWin.Models
{
    public class Supplier
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? ContactName { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Address { get; set; }
        public string? Notes { get; set; }

        public override string ToString() => Name;
    }
}
