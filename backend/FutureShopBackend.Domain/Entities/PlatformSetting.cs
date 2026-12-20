namespace FutureShopBackend.Domain.Entities
{
    /// <summary>
    /// Persistent singleton entity storing configurable platform-wide limits, commission rate,
    /// and enabled delivery/payment methods managed by administrators.
    /// </summary>
    public class PlatformSetting
    {
        public int Id { get; set; }
        public int DefaultUserActiveListingsLimit { get; set; } = 20;
        public int VerifiedFopActiveListingsLimit { get; set; } = 200;
        public decimal CommissionPercentage { get; set; } = 5.0m;
        public string EnabledDeliveryMethods { get; set; } = "Courier,PostOffice,Pickup";
        public string EnabledPaymentMethods { get; set; } = "TestCard,CashOnDelivery";
        public DateTime UpdatedAt { get; set; }
    }
}
